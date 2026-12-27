using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, CampaignSimulator Sim, TicketStub Ticket, OrganizationId Group) MemberTicket()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var member = world.Characters.Values.Single(c => c.Name == "Aida Karimova").Id;
        sim.BeginPersonalCareer(member);
        var home = sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(home.Id,PersonalTravel.HomeTicket);
        sim.SetPersonalMode(false);
        sim.AdvanceTo(new DateOnly(2026,7,15));
        sim.SetPersonalMode(true);
        var ticket = Assert.Single(sim.PersonalTickets()).Stub;
        var group = world.SelectedOrganizationId!.Value;
        Assert.Equal(group,Assert.Single(sim.TicketMuseums(ticket.Id)).Id);
        return (world,sim,ticket,group);
    }

    [Fact]
    public void Ticket_gift_uses_the_same_physical_id_with_an_anonymous_accession_and_real_exhibition()
    {
        var (world,sim,ticket,group) = MemberTicket();
        var other = world.Organizations.Keys.First(id => id != group);
        var member = ticket.FirstOwner;
        sim.FilePassportKeepsake(ticket.Fixture, PassportKeepsakeKind.TicketCollection,"Private caption.");
        var hours = sim.PersonalFreeHours(world.CurrentDate);
        var payments = world.Transactions.ToArray();
        var gift = sim.DonateTicket(ticket.Id,group);
        Assert.Equal(hours-1,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(payments,world.Transactions);
        Assert.Null(world.Career!.Charity);
        var donor = Assert.Single(sim.PersonalTickets());
        Assert.Null(donor.Owner);
        Assert.Equal(gift,donor.Donation);
        Assert.Equal(StubBlock.Transferred,donor.Block);
        Assert.Throws<InvalidOperationException>(() => sim.OfferTicketForCharity(ticket.Id,StubReserve.Open));
        Assert.Throws<InvalidOperationException>(() => sim.DonateTicket(ticket.Id,group));
        Assert.Empty(sim.TicketMuseums(ticket.Id));
        var piece = Assert.Single(sim.MuseumTicketsOf(group));
        Assert.Equal(ticket.Id,piece.Id);
        Assert.Equal(ticket.Acquired,piece.Used);
        Assert.Equal(ticket.Condition(gift.On),piece.Condition(gift.On));
        Assert.Equal(ticket.Fixture,piece.Fixture);
        Assert.Empty(sim.MuseumTicketsOf(other));
        Assert.Null(sim.HistoryTextFor(gift.Receipt,group));
        Assert.Null(sim.HistoryTextFor(gift.Accession,other));
        Assert.Contains(sim.PersonalHistory(member),h => h.Id == gift.Receipt);
        var received = world.History.Single(h => h.Id == gift.Accession);
        Assert.Equal(piece.Receipt(),sim.HistoryTextFor(gift.Accession,group));
        Assert.Equal(new[]{group.Value,ticket.Id,ticket.Fixture.Value},received.RelatedEntityIds);
        Assert.DoesNotContain(world.Characters[member].Name,received.Description);
        Assert.DoesNotContain("Private caption",received.Description);
        Assert.Throws<InvalidOperationException>(() => sim.OpenMuseumExhibition(group,[ticket.Id]));
        sim.SetPersonalMode(false);
        world.SelectOrganization(other);
        Assert.Throws<InvalidOperationException>(() => sim.OpenMuseumExhibition(other,[ticket.Id]));
        world.SelectOrganization(group);
        Assert.Throws<InvalidOperationException>(() => sim.OpenMuseumExhibition(group,[ticket.Id,ticket.Id]));
        sim.OpenMuseumExhibition(group,[ticket.Id]);
        var show = Assert.Single(sim.MuseumExhibitionsOf(group));
        Assert.Equal(ticket.Id,Assert.Single(show.ArtifactIds));
        Assert.Equal(payments,world.Transactions);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var active = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(active);
            Assert.Equal(piece,Assert.Single(resumed.MuseumTicketsOf(group)));
            Assert.Equal(ticket.Id,Assert.Single(Assert.Single(resumed.MuseumExhibitionsOf(group)).ArtifactIds));
            resumed.CloseMuseumExhibition(group,show.Id);
            resumed.SetPersonalMode(true);
            resumed.DoCareerChoice(CareerCommitmentKind.Resign,group);
            Assert.Equal("Private caption.",Assert.Single(active.Career!.Keepsakes!).Caption);
            Assert.Contains(active.PassportStamps,s => s.HistoryId == ticket.Stamp);
            store.Save(active,path);
            var restored = store.Load(path);
            Assert.Equal(gift,Assert.Single(restored.Career!.TicketGifts!));
            var final = CampaignSimulator.ForLivePilot(restored);
            Assert.NotNull(Assert.Single(final.MuseumExhibitionsOf(group)).ClosedOn);
            var timeline=final.Timeline(group);
            var subject=Assert.Single(timeline.Subjects,s=>s.Domain==TimelineDomain.Object && s.Id==ticket.Id);
            var fixture=Assert.Single(timeline.Subjects,s=>s.Domain==TimelineDomain.Fixture && s.Id==ticket.Fixture.Value);
            Assert.Equal(piece.Used,fixture.Day);
            Assert.Equal(piece.Acquired,subject.Day);
            Assert.True(timeline.Matches(gift.Accession,fixture));
            Assert.False(timeline.Matches(gift.Receipt,fixture));
            var trail=final.VisibleHistory(group).Where(e=>timeline.Matches(e.Id,subject)).ToArray();
            Assert.Equal(new[]{CampaignSimulator.MuseumExhibitionClosedHistoryType,CampaignSimulator.MuseumExhibitionOpenedHistoryType,
                MuseumTicket.Received},trail.Select(t=>t.Type));
            Assert.DoesNotContain(final.Timeline(other).Subjects,t=>t.Domain==TimelineDomain.Object && t.Id==ticket.Id);
            if(Environment.GetEnvironmentVariable("TERRACE_QA_INDEX_OUT") is { } folder)
                store.Save(restored,Path.Combine(folder,"ticket.json.gz"),compress:true);
            Assert.Equal(piece,Assert.Single(final.MuseumTicketsOf(group)));
            Assert.Throws<InvalidOperationException>(() => final.OfferTicketForCharity(ticket.Id,StubReserve.Open));
            var baseline = File.ReadAllText(path);
            Assert.Equal(61,JsonNode.Parse(baseline)!["FormatVersion"]!.GetValue<int>());
            void Reject(Action<JsonNode,JsonNode,JsonArray> change)
            {
                var node = JsonNode.Parse(baseline)!;
                change(node,node["PersonalCareer"]!["TicketGifts"]![0]!,node["History"]!.AsArray());
                File.WriteAllText(path,node.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            JsonNode Find(JsonArray history, string type) => history.Single(h => h!["Type"]!.GetValue<string>() == type)!;
            Reject((node,_,_) => node["FormatVersion"] = 59);
            Reject((node,_,_) => node["PersonalCareer"]!["TicketGifts"] = null);
            Reject((node,g,_) => node["PersonalCareer"]!["TicketGifts"]!.AsArray().Add(g.DeepClone()));
            Reject((_,g,_) => g["Group"]!["Value"] = other.Value);
            Reject((_,g,_) => g["Stub"]!["Wear"] = 0);
            Reject((_,g,_) => g["Standing"] = (int)MembershipStatus.Candidate);
            Reject((_,_,history) => Find(history,MuseumTicket.Received)["Description"] = "Private caption.");
            Reject((_,_,history) => Find(history,MuseumTicket.Received)["RelatedEntityIds"]!.AsArray().Add(member.Value));
            Reject((_,_,history) => Find(history,TicketGift.Given)["RestrictedTo"] = new JsonArray(group.Value));
            Reject((_,_,history) => Find(history,CampaignSimulator.MuseumExhibitionOpenedHistoryType)["Date"] = "2026-07-14");
            Reject((_,_,history) => Find(history,CampaignSimulator.MuseumExhibitionOpenedHistoryType)["RelatedEntityIds"]![0] = other.Value);
        });
    }

    [Fact]
    public void Ticket_gift_refuses_outsiders_candidates_distant_groups_and_auctioned_items_without_side_effects()
    {
        var (world,sim,ticket,group) = MemberTicket();
        var member = ticket.FirstOwner;
        var target = world.Organizations[group];
        var original = target.Members[member];
        var sequence = world.IdentifierSequence;
        var hours = sim.PersonalFreeHours(world.CurrentDate);
        Assert.Throws<InvalidOperationException>(() => sim.DonateTicket(ticket.Id,world.Organizations.Keys.First(id => id != group)));
        Assert.Throws<InvalidOperationException>(() => sim.DonateTicket(Guid.Empty,group));
        foreach (var role in new[]{MembershipStatus.Candidate,MembershipStatus.FormerMember,MembershipStatus.ExpelledMember,MembershipStatus.InactiveMember})
        {
            target.Members[member] = role;
            Assert.Throws<InvalidOperationException>(() => sim.DonateTicket(ticket.Id,group));
        }
        target.Members[member] = original;
        world.Organizations[group] = target with { Locality = "Another city" };
        Assert.Throws<InvalidOperationException>(() => sim.DonateTicket(ticket.Id,group));
        world.Organizations[group] = target;
        sim.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(() => sim.DonateTicket(ticket.Id,group));
        sim.SetPersonalMode(true);
        Assert.Equal(sequence,world.IdentifierSequence);
        Assert.Equal(hours,sim.PersonalFreeHours(world.CurrentDate));
        var open = sim.OfferTicketForCharity(ticket.Id,StubReserve.Open);
        Assert.Throws<InvalidOperationException>(() => sim.DonateTicket(ticket.Id,group));
        sim.AdvanceTo(open.Ends());
        Assert.NotNull(Assert.Single(world.Career!.Charity!.Auctions).Result!.Buyer);
        Assert.Throws<InvalidOperationException>(() => sim.DonateTicket(ticket.Id,group));
        Assert.Null(world.Career.TicketGifts);
        Assert.Empty(sim.MuseumTicketsOf(group));
    }

    [Fact]
    public void Ticket_gift_after_an_unsold_listing_blocks_relisting_without_moving_restricted_funds()
    {
        var (world,sim,ticket,group) = MemberTicket();
        var first = world.CurrentDate;
        // A reserve may be met. Choose a real, unsuccessful round without altering the ledger.
        for (int i = 0; i < 30; i++)
        {
            var day = first.AddDays(i);
            var circle = world.Characters.Values.Where(p => StubAuction.Eligible(p,world.Characters[ticket.FirstOwner],day)).Select(p => p.Id).ToArray();
            if (new StubAuction(ticket,day,StubReserve.Collector,default,circle).Winner(world.RandomSeed,[]) != null) continue;
            sim.AdvanceTo(day);
            break;
        }
        var offer = sim.OfferTicketForCharity(ticket.Id,StubReserve.Collector);
        sim.AdvanceTo(offer.Ends());
        Assert.Equal(StubBlock.Cooling,Assert.Single(sim.PersonalTickets()).Block);
        var before = world.Transactions.Count;
        var gift = sim.DonateTicket(ticket.Id,group);
        Assert.Equal(before,world.Transactions.Count);
        sim.AdvanceTo(gift.On.AddDays(10));
        Assert.Throws<InvalidOperationException>(() => sim.OfferTicketForCharity(ticket.Id,StubReserve.Open));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var reloaded = store.Load(path);
            Assert.Equal(0m,reloaded.Career!.Charity!.Balance());
            Assert.Equal(gift,Assert.Single(reloaded.Career.TicketGifts!));
        });
    }
}
