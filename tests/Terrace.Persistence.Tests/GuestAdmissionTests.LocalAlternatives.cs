using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GuestAdmissionTests
{
    [Fact]
    public void Returned_dates_offer_local_activities_without_rejoining_the_waiting_party()
    {
        var (world, sim, a, b, first, last) = Start();
        var actor = world.Career!.CharacterId;
        world.Organizations[a].Members.Add(actor, MembershipStatus.RegularMember);
        Assert.Contains(sim.PersonalAwayOffers(first.Id), o => o.Choice == AwayDayChoice.WithGroup);
        sim.BookItinerary(first.Id, last.Id);
        Pay(world, sim, a, first);
        Pay(world, sim, b, first);
        Assert.Empty(sim.PersonalAwayOffers(first.Id));
        sim.ReturnPersonalTicket(last.Id, sim.PreviewTicketReturn(last.Id)!);
        Assert.Contains(sim.DecisionJournal(), d => d.Fixture == first.Id && d.Topic == DecisionTopic.TravelResponse);
        var funds = world.PersonalBalance(actor);
        Assert.Equal(3, sim.GuestTickets(first.Id,b)!.Allocated);
        foreach (var date in new[] { first, last })
        {
            var choices = sim.PersonalAwayOffers(date.Id);
            Assert.Equal(new[] { AwayDayChoice.StationShift, AwayDayChoice.AtHome, AwayDayChoice.ScoreDesk }, choices.Select(o => o.Choice));
            Assert.All(choices, o => Assert.Null(o.Block));
            Assert.Throws<InvalidOperationException>(() => sim.CommitPersonalAwayDay(date.Id, AwayDayChoice.WithGroup, a));
        }
        sim.CommitPersonalAwayDay(last.Id, AwayDayChoice.AtHome);
        sim.CommitPersonalAwayDay(first.Id, AwayDayChoice.StationShift);
        Assert.Equal(funds, world.PersonalBalance(actor));
        Assert.False(sim.PersonalAwayOffers(first.Id).Any());
        Assert.Throws<InvalidOperationException>(() => sim.CommitPersonalAwayDay(first.Id, AwayDayChoice.AtHome));
        Assert.Throws<InvalidOperationException>(() => sim.BookPersonalTrip(last.Id, PersonalTravel.AwayExpress));
        var loaded = Reload(world);
        var game = CampaignSimulator.ForLivePilot(loaded);
        Assert.Contains(game.DecisionJournal(), d => d.Fixture == first.Id && d.Topic == DecisionTopic.Match);
        game.AdvanceTo(last.Date);
        var end = Reload(loaded);
        var days = end.Career!.AwayDays!;
        Assert.Equal(AwayDayResult.Worked, days.Single(d => d.Fixture == first.Id).Result);
        Assert.Equal(AwayDayResult.FamilyTime, days.Single(d => d.Fixture == last.Id).Result);
        var wage = Assert.Single(end.Transactions, t => t.Category == "Personal: " + PersonalAwayDay.WageCategory);
        Assert.Equal(first.Date, wage.Date);
        Assert.Equal(2, end.Transactions.Count(t => t.Category == PersonalRefund.Category));
        Assert.Equal(6, end.PassportStamps.Count(s => s.FixtureId == first.Id));
        Assert.DoesNotContain(end.PassportStamps, s => s.CharacterId == actor);
        Assert.Equal(0, game.CareerPractice().CompletedAwayTrips);
    }

    [Fact]
    public void A_station_shift_needs_the_actual_prior_return_receipt_even_on_the_same_day()
    {
        var (world, sim, _, _, first, _) = Start();
        sim.BookPersonalTrip(first.Id, PersonalTravel.AwayRail);
        sim.ReturnPersonalTicket(first.Id, sim.PreviewTicketReturn(first.Id)!);
        sim.CommitPersonalAwayDay(first.Id, AwayDayChoice.StationShift);
        var decision = world.Career!.AwayDays!.Single().Decision;
        var refund = world.Career.Trips.Single().OutcomeId!.Value;
        int choice = world.History.FindIndex(h => h.Id == decision);
        int returned = world.History.FindIndex(h => h.Id == refund);
        Assert.Contains(refund.Value, Reload(world).History[choice].RelatedEntityIds);
        Assert.Throws<InvalidDataException>(() => Reload(world, j =>
            j["History"]![choice]!["RelatedEntityIds"]![2] = decision.Value, 52));
        Assert.Throws<InvalidDataException>(() => Reload(world, j =>
        {
            var history = j["History"]!.AsArray();
            var swap = history[returned]!.DeepClone();
            history[returned] = history[choice]!.DeepClone();
            history[choice] = swap;
        }, 52));
    }

    [Fact]
    public void A_partial_return_keeps_the_traveller_away_but_a_missed_connection_frees_the_second_date()
    {
        var (world, sim, _, _, first, last) = Start();
        sim.BookItinerary(first.Id, last.Id);
        sim.AdvanceTo(first.Date.AddDays(-1));
        var missed = Reload(world);
        sim.AdvanceTo(first.Date.AddDays(1));
        sim.ReturnPersonalTicket(last.Id, sim.PreviewTicketReturn(last.Id)!);
        Assert.Empty(sim.PersonalAwayOffers(last.Id));
        Assert.Throws<InvalidOperationException>(() => sim.CommitPersonalAwayDay(last.Id, AwayDayChoice.AtHome));
        Assert.Contains(sim.DecisionJournal(), d => d.Fixture == last.Id && d.Topic == DecisionTopic.Match);
        var live = CampaignSimulator.ForLivePilot(missed);
        missed.Career!.Health = 1;
        live.AdvanceTo(first.Date);
        Assert.Equal(PersonalTripResult.MissedDeparture, missed.Career.Trips[1].Result);
        live.CommitPersonalAwayDay(last.Id, AwayDayChoice.AtHome);
        live.AdvanceTo(last.Date);
        Assert.Equal(AwayDayResult.FamilyTime, Reload(missed).Career!.AwayDays!.Single().Result);
    }
}
