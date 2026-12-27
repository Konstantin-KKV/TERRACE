using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static readonly DateOnly FairDay=new(2026,7,18);

    [Fact]
    public void Programme_fair_cannot_hand_over_a_home_copy_while_at_an_away_match()
    {
        var (world,sim,_)=StubCareer();
        var trip=sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(trip.Id,PersonalTravel.AwayRail);
        sim.AdvanceTo(FairDay);
        var paper=Assert.Single(sim.ProgrammeMarket().Listings);
        sim.ConfirmProgramme(sim.ReviewProgramme(ProgrammeAction.Purchase,paper.Serial));
        sim.AdvanceTo(trip.Date);
        Assert.Contains(world.PassportStamps,s=>s.CharacterId==Nikita && s.FixtureId==trip.Id);
        var peer=sim.ProgrammeMarket().Readers.First();
        var gift=sim.ReviewProgramme(ProgrammeAction.Gift,paper.Serial,recipient:peer.Id);
        Assert.Equal(ProgrammeBlock.Away,gift.Block);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmProgramme(gift));
        sim.AdvanceTo(trip.Date.AddDays(1));
        Assert.Null(sim.ReviewProgramme(ProgrammeAction.Gift,paper.Serial,recipient:peer.Id).Block);
    }

    [Fact]
    public void Programme_fair_cannot_charge_a_remote_visitor_but_family_can_release_a_copy_at_home()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(CampaignFactory.PilotVeraId);
        sim.BookPersonalTrip(sim.UpcomingPersonalFixtures().First().Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(FairDay);
        var issue=Assert.Single(sim.ProgrammeMarket().Listings);
        var blocked=sim.ReviewProgramme(ProgrammeAction.Purchase,issue.Serial);
        Assert.Equal(ProgrammeBlock.Elsewhere,blocked.Block);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmProgramme(blocked));
        sim.DoPersonalActivity(PersonalActionKind.Family);
        sim.RecordClubOrigin(sim.PreviewClubOrigin(ClubReason.Family)!);
        sim.AdvanceTo(FairDay.AddDays(28));
        sim.DoPersonalActivity(PersonalActionKind.Family);
        var legacy=sim.ProgrammeMarket().Legacy!;
        Assert.Equal(CampaignFactory.PilotVeraId,legacy.Beneficiary);
        var transfer=sim.ConfirmProgramme(sim.ReviewProgramme(ProgrammeAction.Inherit,legacy.Copy.Serial));
        Assert.Null(transfer.Debit);
        Assert.NotEqual(issue.Serial,transfer.Item.Serial);
        Assert.All(sim.ProgrammeMarket().Readers,r=>Assert.Equal("Kalinovka",r.Locality));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var restored=CampaignSimulator.ForLivePilot(store.Load(path));
            Assert.Equal(transfer,Assert.Single(restored.ProgrammeMarket().Owned));
        });
    }

    [Fact]
    public void Programme_fair_price_and_opening_hours_are_rechecked_before_payment()
    {
        var (world,sim,_)=StubCareer();
        sim.AdvanceTo(FairDay);
        var copy=Assert.Single(sim.ProgrammeMarket().Listings);
        var fresh=sim.ReviewProgramme(ProgrammeAction.Purchase,copy.Serial);
        var money=world.PersonalBalance(Nikita);
        world.Transactions.Add(new(Guid.NewGuid(),FairDay,1-money,Nikita.Value.ToString(),"test","Personal: QA"));
        var shortfall=sim.ReviewProgramme(ProgrammeAction.Purchase,copy.Serial);
        Assert.Equal(ProgrammeBlock.Short,shortfall.Block);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmProgramme(fresh));
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmProgramme(shortfall with { Block=null }));
        Assert.Null(world.Career!.Programmes);
        Assert.Empty(sim.ProgrammeMarket().Owned);
        Assert.Equal(1,world.PersonalBalance(Nikita));
    }

    [Fact]
    public void Programme_fair_buys_and_swaps_unique_issues_with_a_real_reader_after_reload()
    {
        var (world,sim,ticket)=StubCareer();
        var stall=Assert.Single(sim.ProgrammeMarket().Listings);
        Assert.Equal(ticket.Fixture,stall.Fixture);
        var closed=sim.ReviewProgramme(ProgrammeAction.Purchase,stall.Serial);
        Assert.Equal(ProgrammeBlock.Closed,closed.Block);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmProgramme(closed));
        Assert.Null(world.Career!.Programmes);
        var bank=world.PersonalBalance(Nikita);
        sim.AdvanceTo(FairDay);
        var quote=sim.ReviewProgramme(ProgrammeAction.Purchase,stall.Serial);
        var time=sim.PersonalFreeHours(FairDay);
        Assert.Null(quote.Block);
        var paymentCount=world.Transactions.Count;
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmProgramme(quote with {Move=quote.Move with {Paid=0}}));
        var purchase=sim.ConfirmProgramme(quote);
        Assert.Equal(stall.Ask(FairDay),purchase.Paid);
        Assert.Equal(bank-purchase.Paid,world.PersonalBalance(Nikita));
        Assert.Equal(time-1,sim.PersonalFreeHours(FairDay));
        Assert.Equal(paymentCount+1,world.Transactions.Count);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmProgramme(quote));
        Assert.Empty(sim.ProgrammeMarket().Listings);
        Assert.Equal(stall.Serial,Assert.Single(sim.PrivateCollection(),e=>e.Kind==CollectionType.Programme).Serial);
        sim.AdvanceTo(FairDay.AddDays(7));
        var next=Assert.Single(sim.ProgrammeMarket().Listings);
        Assert.NotEqual(stall.Fixture,next.Fixture);
        Assert.Throws<InvalidOperationException>(()=>sim.ReviewProgramme(ProgrammeAction.Exchange,next.Serial,ticket.Id));
        var swap=sim.ReviewProgramme(ProgrammeAction.Exchange,next.Serial,stall.Serial);
        var ledger=world.Transactions.ToArray();
        var change=sim.ConfirmProgramme(swap);
        Assert.Equal(purchase.Record,change.Previous);
        Assert.Equal(next.Serial,Assert.Single(sim.ProgrammeMarket().Owned).Item.Serial);
        Assert.Equal(ledger,world.Transactions);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmProgramme(swap));
        Assert.Throws<InvalidOperationException>(()=>sim.ReviewProgramme(ProgrammeAction.Gift,next.Serial,recipient:Nikita));
        var recipient=sim.ProgrammeMarket().Readers.First();
        var busy=sim.ReviewProgramme(ProgrammeAction.Gift,next.Serial,recipient:recipient.Id);
        Assert.Equal(ProgrammeBlock.AlreadyVisited,busy.Block);
        sim.AdvanceTo(FairDay.AddDays(8));
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmProgramme(busy));
        var gift=sim.ReviewProgramme(ProgrammeAction.Gift,next.Serial,recipient:recipient.Id);
        Assert.Null(gift.Block);
        var granted=sim.ConfirmProgramme(gift);
        Assert.Equal(change.Record,granted.Previous);
        Assert.Equal(ledger,world.Transactions);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmProgramme(gift));
        Assert.DoesNotContain(sim.PrivateCollection(),e=>e.Kind==CollectionType.Programme);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var json=File.ReadAllText(path);
            var restored=store.Load(path);
            var after=CampaignSimulator.ForLivePilot(restored);
            Assert.Empty(after.ProgrammeMarket().Listings);
            Assert.Empty(after.ProgrammeMarket().Owned);
            Assert.Equal(granted,restored.Career!.Programmes!.Last());
            Assert.Equal(ticket,Assert.Single(after.PersonalTickets()).Stub);
            void Reject(Action<JsonNode,JsonArray> mutate)
            {
                var node=JsonNode.Parse(json)!;
                mutate(node,node["PersonalCareer"]!["Programmes"]!.AsArray());
                File.WriteAllText(path,node.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((node,_)=>node["FormatVersion"]=185);
            Reject((_,rows)=>rows[0]!["Paid"]=1);
            Reject((_,rows)=>rows[1]!["Outgoing"]=next.Serial);
            Reject((_,rows)=>rows[1]!["Item"]!["Wear"]=1);
            Reject((_,rows)=>rows[2]!["Recipient"]!["Value"]=Nikita.Value);
            Reject((_,rows)=>rows.RemoveAt(2));
            Reject((node,_)=>node["Transactions"]!.AsArray().Single(t=>t!["Id"]!.GetValue<Guid>()==purchase.Debit)!["Amount"]=-40);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Programme_fair_family_release_requires_the_original_home_stamp_and_later_family_visit(bool family)
    {
        var (world,sim,ticket)=StubCareer();
        sim.DoPersonalActivity(PersonalActionKind.Family);
        var story=sim.RecordClubOrigin(sim.PreviewClubOrigin(family ? ClubReason.Family : ClubReason.Chosen)!);
        sim.AdvanceTo(FairDay);
        var stall=Assert.Single(sim.ProgrammeMarket().Listings);
        sim.ConfirmProgramme(sim.ReviewProgramme(ProgrammeAction.Purchase,stall.Serial));
        sim.AdvanceTo(story.On.AddDays(27));
        sim.DoPersonalActivity(PersonalActionKind.Family);
        Assert.Null(sim.ProgrammeMarket().Legacy);
        sim.AdvanceTo(story.On.AddDays(28));
        Assert.Null(sim.ProgrammeMarket().Legacy);
        sim.DoPersonalActivity(PersonalActionKind.Family);
        var claim=sim.ProgrammeMarket().Legacy;
        if (!family) { Assert.Null(claim); return; }
        Assert.NotNull(claim);
        Assert.Equal(ticket.Fixture,claim.Copy.Fixture);
        Assert.NotEqual(stall.Serial,claim.Copy.Serial);
        Assert.Equal(Nikita,claim.Beneficiary);
        var ledger=world.Transactions.ToArray();
        var entry=sim.ReviewProgramme(ProgrammeAction.Inherit,claim.Copy.Serial);
        var received=sim.ConfirmProgramme(entry);
        Assert.Equal(ledger,world.Transactions);
        Assert.Equal(2,sim.ProgrammeMarket().Owned.Count);
        Assert.Null(sim.ProgrammeMarket().Legacy);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmProgramme(entry));
        Assert.Single(sim.PersonalTickets());
        sim.AdvanceTo(story.On.AddDays(35));
        var reader=sim.ProgrammeMarket().Readers.First();
        var gift=sim.ConfirmProgramme(sim.ReviewProgramme(ProgrammeAction.Gift,received.Item.Serial,recipient:reader.Id));
        Assert.Equal(received.Record,gift.Previous);
        Assert.Equal(stall.Serial,Assert.Single(sim.ProgrammeMarket().Owned).Item.Serial);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var after=CampaignSimulator.ForLivePilot(store.Load(path));
            Assert.Null(after.ProgrammeMarket().Legacy);
            Assert.Equal(stall.Serial,Assert.Single(after.ProgrammeMarket().Owned).Item.Serial);
            var node=JsonNode.Parse(File.ReadAllText(path))!;
            node["PersonalCareer"]!["Programmes"]![1]!["Legacy"]!["Beneficiary"]!["Value"]=reader.Id.Value;
            File.WriteAllText(path,node.ToJsonString());
            Assert.Throws<InvalidDataException>(()=>store.Load(path));
        });
    }

    [Fact]
    public void Programme_fair_rejects_stale_terms_preserves_legacy_slots_and_withdraws_old_issues()
    {
        var (world,sim,_)=StubCareer();
        sim.AdvanceTo(FairDay);
        var original=Assert.Single(sim.ProgrammeMarket().Listings);
        var quote=sim.ReviewProgramme(ProgrammeAction.Purchase,original.Serial);
        sim.DoPersonalActivity(PersonalActionKind.Family);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmProgramme(quote));
        sim.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(()=>sim.ProgrammeMarket());
        sim.SetPersonalMode(true);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var json=File.ReadAllText(path);
            Assert.DoesNotContain("\"Programmes\"",json);
            var loaded=store.Load(path);
            var play=CampaignSimulator.ForLivePilot(loaded);
            Assert.Equal(original,Assert.Single(play.ProgrammeMarket().Listings));
            store.Save(loaded,path);
            Assert.Equal(json,File.ReadAllText(path));
        });
        sim.AdvanceTo(original.Printed.AddDays(MatchProgramme.DaysListed+1));
        Assert.DoesNotContain(sim.ProgrammeMarket().Listings,l=>l.Serial==original.Serial);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmProgramme(quote));
    }
}
