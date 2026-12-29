using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play,Fixture First,OrganizationId Group) AtHomeAccess(int level)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var play=CampaignSimulator.ForLivePilot(world);
        var g=world.SelectedOrganizationId!.Value;
        play.BeginPersonalCareer(Mikhail);
        var first=play.UpcomingPersonalFixtures().First();
        if(level>0) play.BuyHomeBook(play.PreviewHomeBook(first.Id)!);
        if(level>1) play.BuyHomeBook(play.PreviewHomeBook(first.Id)!);
        play.BookPersonalTrip(first.Id,PersonalTravel.HomeTicket);
        Assert.Null(play.PreviewTicketReturn(first.Id));
        play.SetPersonalMode(false);
        var transfer=play.FollowClubTransition(g);
        play.SetPersonalMode(true);
        var quote=play.PreviewTicketReturn(first.Id)!;
        Assert.Equal(transfer.TransferOn,quote.Tickets.Single().Home!.Effective);
        Assert.Equal(transfer.AnnouncementId,quote.Tickets.Single().Home!.Notice);
        Assert.True(world.RequiresIdentification(first,Mikhail));
        return (world,play,first,g);
    }

    [Theory]
    [InlineData(0, 22)]
    [InlineData(1, 20)]
    [InlineData(2, 13)]
    public void Home_access_changed_notice_protects_the_last_day_of_the_reserved_seat(int level, int cost)
    {
        var (world, sim, first, group) = AtHomeAccess(level);
        var cutoff = first.Date.AddDays(-1);
        var warning = Assert.Single(sim.DecisionJournal(), d => d.Fixture == first.Id && d.Priority == DecisionPriority.Deadline);
        Assert.Equal(cutoff, warning.On);
        Assert.Equal(first.Date, warning.Due);
        Assert.Equal(cost, warning.Recoverable);
        Assert.Null(sim.DecisionStop());
        sim.SetPersonalMode(false);
        Assert.DoesNotContain(sim.DecisionJournal(), d => d == warning);
        sim.SetPersonalMode(true);
        sim.AdvanceTo(world.ClubTransitions.Single().TransferOn);
        Assert.Equal(DecisionTopic.HomeAccess, warning.Topic);
        Assert.Equal(world.ClubTransitions.Single().AnnouncementId, warning.Admission!.Notice);
        var control = CoastsLoad(world);
        CampaignSimulator.ForLivePilot(control).AdvanceTo(cutoff);
        var cash = control.Organizations[group].Cash;
        var person = control.PersonalBalance(Mikhail);
        sim.AdvanceToDecision();
        Assert.Equal(cutoff, world.CurrentDate);
        Assert.Equal(warning, sim.DecisionStop());
        Assert.Equal(cash, world.Organizations[group].Cash);
        Assert.Equal(person, world.PersonalBalance(Mikhail));
        var again = CoastsLoad(world);
        sim = CampaignSimulator.ForLivePilot(again);
        sim.AdvanceToDecision();
        Assert.Equal(cutoff, again.CurrentDate);
        Assert.Equal(warning, sim.DecisionStop());
        sim.ReturnPersonalTicket(first.Id, sim.PreviewTicketReturn(first.Id)!);
        Assert.Equal(person + cost, again.PersonalBalance(Mikhail));
        Assert.DoesNotContain(sim.DecisionJournal(), d => d.Fixture == first.Id);
    }

    [Theory]
    [InlineData(0,22)]
    [InlineData(1,20)]
    [InlineData(2,13)]
    public void Home_access_changed_after_reserving_returns_only_the_paid_place(int level,int cost)
    {
        var (world,play,first,group)=AtHomeAccess(level);
        var pending=play.PreviewTicketReturn(first.Id)!;
        Assert.Equal(cost,pending.Refund);
        Assert.Equal(0m,pending.Loss);
        Assert.True(world.RequiresIdentification(first,Mikhail));
        var after=CoastsLoad(world);
        play=CampaignSimulator.ForLivePilot(after);
        var stale=play.PreviewTicketReturn(first.Id)!;
        play.AdvanceTo(world.ClubTransitions.Single().TransferOn);
        var quote=play.PreviewTicketReturn(first.Id)!;
        Assert.Throws<InvalidOperationException>(()=>play.ReturnPersonalTicket(first.Id,stale));
        if(Environment.GetEnvironmentVariable("TERRACE_QA_HOMEACCESS_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,$"entrance{level}.json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(after,path,compress:false);
        }
        var balance=after.PersonalBalance(Mikhail);
        var treasury=after.Organizations[group].Cash;
        var hours=play.PersonalFreeHours(first.Date);
        play.ReturnPersonalTicket(first.Id,quote);
        Assert.Equal(hours+3,play.PersonalFreeHours(first.Date));
        Assert.Null(play.PreviewTicketReturn(first.Id));
        Assert.Throws<InvalidOperationException>(()=>play.ReturnPersonalTicket(first.Id,quote));
        Assert.Throws<InvalidOperationException>(()=>play.BookPersonalTrip(first.Id,PersonalTravel.HomeTicket));
        Assert.Equal(balance+cost,after.PersonalBalance(Mikhail));
        Assert.Equal(treasury,after.Organizations[group].Cash);
        Assert.Single(after.Transactions,t=>t.Id==quote.Tickets[0].Credit && t.Amount==cost);
        Assert.Empty(after.History.Single(h=>h.Id==quote.Tickets[0].Receipt).RestrictedTo!);
        // Same-day credentials arrive after the refund and cannot rescind it.
        play.SetPersonalMode(false);
        play.RequestSupporterCredentials(group);
        play.SetPersonalMode(true);
        Assert.False(after.RequiresIdentification(first,Mikhail));
        var restored=CoastsLoad(after);
        play=CampaignSimulator.ForLivePilot(restored);
        var second=restored.Fixtures.Where(f=>f.HomeClubId==first.HomeClubId && f.Kind==FootballFixtureKind.Club && f.Date>first.Date)
            .OrderBy(f=>f.Date).First();
        if(level==2)
        {
            Assert.Equal(0m,play.PersonalTripOffers(second.Id).Single().Cost);
            play.BookPersonalTrip(second.Id,PersonalTravel.HomeTicket);
        }
        play.AdvanceTo(first.Date.AddYears(5));
        var end=CoastsLoad(restored);
        Assert.DoesNotContain(end.PassportStamps,s=>s.FixtureId==first.Id && s.CharacterId==Mikhail);
        Assert.Equal(PersonalTripResult.Cancelled,end.Career!.Trips[0].Result);
        Assert.Single(end.Transactions,t=>t.Id==quote.Tickets[0].Credit);
        if(level==2)
        {
            Assert.Equal(3,end.Career.HomeBooks!.Single().Pass!.Places.Length);
            Assert.Single(end.PassportStamps,s=>s.FixtureId==second.Id && s.CharacterId==Mikhail);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Home_access_credential_closes_refund_and_the_pass_works_at_original_price(bool personal)
    {
        var (w,sim,first,g)=AtHomeAccess(2);
        sim.AdvanceTo(w.ClubTransitions.Single().TransferOn);
        var old=sim.PreviewTicketReturn(first.Id)!;
        var balance=w.PersonalBalance(Mikhail);
        if(personal) sim.RegisterPersonalCredential();
        else
        {
            sim.SetPersonalMode(false);
            sim.RequestSupporterCredentials(g);
            sim.SetPersonalMode(true);
        }
        Assert.Equal(balance-(personal ? ClubTransition.CredentialPrice : 0m),w.PersonalBalance(Mikhail));
        Assert.Null(sim.PreviewTicketReturn(first.Id));
        Assert.DoesNotContain(sim.DecisionJournal(), d => d.Topic == DecisionTopic.HomeAccess);
        Assert.Throws<InvalidOperationException>(()=>sim.ReturnPersonalTicket(first.Id,old));
        sim.AdvanceTo(first.Date);
        var final=CoastsLoad(w);
        Assert.Single(final.PassportStamps,s=>s.CharacterId==Mikhail && s.FixtureId==first.Id);
        Assert.DoesNotContain(final.Transactions,t=>t.Category==PersonalRefund.Category);
    }

    [Fact]
    public void Home_access_receipt_rejects_price_source_policy_or_identity_changes()
    {
        var (w,sim,first,_)=AtHomeAccess(2);
        var q=sim.PreviewTicketReturn(first.Id)!;
        sim.ReturnPersonalTicket(first.Id,q);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path,compress:false);
            var baseline=File.ReadAllText(path);
            JsonNode Credit(JsonNode j)=>j["Transactions"]!.AsArray().Single(t=>t!["Category"]!.GetValue<string>()==PersonalRefund.Category)!;
            JsonNode Note(JsonNode j)=>j["History"]!.AsArray().Single(t=>t!["Type"]!.GetValue<string>()==PersonalRefund.Evidence)!;
            foreach(Action<JsonNode> edit in new Action<JsonNode>[] {
                j=>j["FormatVersion"]=153,
                j=>Credit(j)["Amount"]=39,
                j=>Credit(j)["Destination"]=Guid.Empty.ToString(),
                j=>Note(j)["RelatedEntityIds"]![5]=Guid.Empty.ToString(),
                j=>Note(j)["RestrictedTo"]=null,
                j=>j["PersonalCareer"]!["Trips"]![0]!["ClubCard"]=null})
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(154,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
