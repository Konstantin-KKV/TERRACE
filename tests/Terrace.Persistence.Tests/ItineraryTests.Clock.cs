using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class ItineraryTests
{
    [Fact]
    public void Linked_clock_preserves_the_transfer_deadline_before_the_local_departure()
    {
        var (world, sim, group, first, last) = SetUp();
        var offer = sim.PreviewItinerary(first.Id,last.Id)!;
        Assert.Null(offer.Block);
        Assert.True(offer.Journey.Transfer.BookingDays > offer.Journey.Depart.BookingDays);
        var due = offer.Journey.Deadline;
        var before = (world.IdentifierSequence,world.Transactions.Count,world.History.Count);
        JourneySlot(world,"connection");
        var connection = Assert.Single(sim.DecisionJournal(),x=>x.Connection==last.Id);
        Assert.Equal(first.Id,connection.Fixture);
        Assert.Equal(DecisionPriority.Deadline,connection.Priority);
        Assert.Equal(due,connection.On);
        Assert.Equal(offer.Total,connection.ThroughFare);
        Assert.Equal(before,(world.IdentifierSequence,world.Transactions.Count,world.History.Count));
        Assert.True(sim.AdvanceToDecision().DaysAdvanced>0);
        Assert.Equal(due,world.CurrentDate);
        var restored = RoundTrip(world);
        var game = CampaignSimulator.ForLivePilot(restored);
        Assert.Equal(connection,game.DecisionStop());
        Assert.Equal(0,game.AdvanceToDecision().DaysAdvanced);
        var owner = restored.Career!.CharacterId;
        var funds = restored.PersonalBalance(owner);
        var treasury = restored.Organizations[group.Id].Cash;
        game.BookItinerary(first.Id,last.Id);
        Assert.Equal(funds-offer.Total,restored.PersonalBalance(owner));
        Assert.Equal(treasury,restored.Organizations[group.Id].Cash);
        Assert.DoesNotContain(game.DecisionJournal(),x=>x.Priority==DecisionPriority.Deadline &&
            (x.Fixture==first.Id || x.Fixture==last.Id));
        game.AdvanceTo(last.Date);
        var settled = RoundTrip(restored);
        Assert.Equal(2,settled.PassportStamps.Count(p=>p.CharacterId==owner));
        Assert.Equal(2,settled.Career!.Trips.Count);
        Assert.All(settled.Career.Trips,t=>Assert.Equal(PersonalTripResult.Attended,t.Result));
    }

    [Theory]
    [InlineData(0,7,CareerOpening.Regular,ItineraryBlock.Funds)]
    [InlineData(12,7,CareerOpening.Trainee,ItineraryBlock.Home)]
    [InlineData(12,1,CareerOpening.Regular,ItineraryBlock.Hours)]
    public void Linked_clock_requires_the_whole_connection_to_be_viable(int elapsed, int gap,
        CareerOpening opening, ItineraryBlock reason)
    {
        var (world, sim, _, first, last) = SetUp(elapsed:elapsed,gap:gap,opening:opening);
        var quote = Assert.Single(sim.ItineraryConnections(first.Id));
        Assert.Equal(last.Id,quote.Journey.Last.Id);
        Assert.Equal(reason,quote.Block);
        Assert.DoesNotContain(sim.DecisionJournal(),e=>e.Connection!=null);
        Assert.Empty(world.Career!.Trips);
    }

    [Fact]
    public void Linked_clock_does_not_repeat_a_lapsed_connection_or_remove_local_choices()
    {
        var (world, sim, _, first, last) = SetUp();
        var due = sim.PreviewItinerary(first.Id,last.Id)!.Journey.Deadline;
        sim.AdvanceTo(due.AddDays(1));
        Assert.Equal(ItineraryBlock.Deadline,sim.PreviewItinerary(first.Id,last.Id)!.Block);
        Assert.Contains(sim.DecisionJournal(),e => e.Fixture==first.Id && e.On > due);
        Assert.DoesNotContain(sim.DecisionJournal(),e => e.Connection!=null);
        Assert.Empty(world.Career!.Trips);
    }
}
