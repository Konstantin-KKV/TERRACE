using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Passage_clock_reprices_an_intentionally_skipped_fare_without_an_expired_reminder()
    {
        var (world,game) = PassageStart(CoastStart.Partnership,late:2);
        var sim = CampaignSimulator.ForLivePilot(world);
        SavePriorities(world,"rail-only");
        var stamp = (world.IdentifierSequence,world.History.Count,world.Transactions.Count);
        Assert.Equal(PersonalTravel.AwayRail,Assert.Single(sim.DecisionJournal(),x=>x.Fixture==game.Id).Crossing!.Travel);
        Assert.Equal(stamp,(world.IdentifierSequence,world.History.Count,world.Transactions.Count));
        sim.AdvanceTo(game.Date.AddDays(-1));
        var express = Assert.Single(sim.DecisionJournal(),x=>x.Fixture==game.Id);
        Assert.Equal(PersonalTravel.AwayExpress,express.Crossing!.Travel);
        Assert.Equal(world.CurrentDate,express.On);
        Assert.Equal(express,sim.DecisionStop());
        sim.AdvanceTo(game.Date);
        Assert.DoesNotContain(sim.DecisionJournal(),x=>x.Fixture==game.Id);
        Assert.Empty(world.Career!.Trips);
    }

    [Fact]
    public void Passage_clock_never_interrupts_for_an_unaffordable_or_expired_crossing()
    {
        foreach (var (opening,late) in new[] { (CareerOpening.Trainee,6), (CareerOpening.Regular,4) })
        {
            var (world,game) = PassageStart(CoastStart.Application,opening,late);
            var sim = CampaignSimulator.ForLivePilot(world);
            Assert.All(sim.PersonalTripOffers(game.Id),t=>Assert.NotNull(t.UnavailableReason));
            Assert.DoesNotContain(sim.DecisionJournal(),e=>e.Fixture==game.Id);
            Assert.Empty(world.Career!.Trips);
        }
    }

    [Theory]
    [InlineData(CoastStart.Application,5)]
    [InlineData(CoastStart.Partnership,2)]
    public void Passage_clock_stops_in_time_for_the_first_available_fare(CoastStart kind,int lead)
    {
        var (world,game) = PassageStart(kind,late:lead+1);
        var sim = CampaignSimulator.ForLivePilot(world);
        var due = game.Date.AddDays(-lead);
        // Resolve the nearby home choice. Its result can still coincide with the permit deadline.
        var home = world.Fixtures.Single(f=>f.Date==new DateOnly(2026,7,10) && f.HomeClubId==game.AwayClubId);
        sim.BookPersonalTrip(home.Id,PersonalTravel.HomeTicket);
        SavePriorities(world,"before-"+kind);
        Assert.Contains(sim.PersonalTripOffers(game.Id),t => t.UnavailableReason == null && t.Passage?.Deadline == due);
        var entry = Assert.Single(sim.DecisionJournal(),e => e.Fixture == game.Id);
        Assert.Equal(due,entry.On);
        Assert.Equal(game.Date,entry.Due);
        Assert.Equal(DecisionPriority.Deadline,entry.Priority);
        Assert.Equal(1,sim.AdvanceToDecision().DaysAdvanced);
        var loaded = CivicSave(world);
        var again = CampaignSimulator.ForLivePilot(loaded);
        Assert.Equal(due,loaded.CurrentDate);
        Assert.Equal(entry,again.DecisionStop());
        Assert.Equal(0,again.AdvanceToDecision().DaysAdvanced);
        var budget = loaded.PersonalBalance(loaded.Career!.CharacterId);
        again.BookPersonalTrip(game.Id,PersonalTravel.AwayRail);
        Assert.DoesNotContain(again.DecisionJournal(),e => e.Fixture == game.Id && e.Priority == DecisionPriority.Deadline);
        Assert.Equal(budget-Assert.Single(loaded.Career.Trips,t=>t.FixtureId==game.Id).Cost,loaded.PersonalBalance(loaded.Career.CharacterId));
        again.AdvanceTo(game.Date);
        Assert.Equal(PersonalTripResult.Attended,Assert.Single(CivicSave(loaded).Career!.Trips,t=>t.FixtureId==game.Id).Result);
    }
}
