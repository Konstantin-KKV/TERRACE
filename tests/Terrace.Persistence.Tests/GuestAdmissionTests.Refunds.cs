using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GuestAdmissionTests
{
    [Theory]
    [InlineData(4, 80)]
    [InlineData(3, 40)]
    [InlineData(1, 40)]
    public void Paired_return_releases_both_places_with_notice_and_does_not_create_repeat_credit(int days, int percent)
    {
        var (world, sim, a, b, first, last) = Start();
        var owner = world.Career!.CharacterId;
        Pay(world, sim, a, first);
        Pay(world, sim, b, first);
        sim.BookItinerary(first.Id, last.Id);
        Assert.Equal(2, sim.GuestTickets(first.Id, b)!.Allocated);
        var stale = sim.PreviewTicketReturn(first.Id)!;
        sim.AdvanceTo(first.Date.AddDays(-days));
        var cash = world.PersonalBalance(owner);
        Assert.Throws<InvalidOperationException>(() => sim.ReturnPersonalTicket(first.Id, stale));
        var quote = sim.PreviewTicketReturn(last.Id)!;
        Assert.Equal(2, quote.Tickets.Count);
        Assert.Equal(world.Career.Trips.Sum(t => decimal.Round(t.Cost * percent / 100m, 2, MidpointRounding.ToZero)), quote.Refund);
        Assert.True(sim.StopoverHours(first.Date.AddDays(1)) > 0);
        sim.ReturnPersonalTicket(last.Id, quote);
        Assert.Equal(cash + quote.Refund, world.PersonalBalance(owner));
        Assert.Equal(0, sim.StopoverHours(first.Date.AddDays(1)));
        Assert.Equal(3, sim.GuestTickets(first.Id, b)!.Allocated);
        Assert.Equal(8, sim.GuestTickets(last.Id)!.Remaining);
        Assert.Throws<InvalidOperationException>(() => sim.ReturnPersonalTicket(last.Id, quote));
        Assert.Throws<InvalidOperationException>(() => sim.BookItinerary(first.Id, last.Id));
        Assert.Throws<InvalidOperationException>(() => sim.BookPersonalTrip(last.Id, PersonalTravel.AwayExpress));
        var saved = Reload(world);
        var play = CampaignSimulator.ForLivePilot(saved);
        Assert.Null(play.PreviewTicketReturn(first.Id));
        play.AdvanceTo(last.Date);
        var done = Reload(saved);
        Assert.DoesNotContain(done.PassportStamps, s => s.CharacterId == owner);
        Assert.Equal(6, done.PassportStamps.Count(s => s.FixtureId == first.Id));
        Assert.Equal(2, done.Transactions.Count(t => t.Category == PersonalRefund.Category));
    }

    [Fact]
    public void A_return_after_departure_preserves_the_first_stamp_lodging_and_travel_home()
    {
        var (world, sim, _, _, first, last) = Start();
        var owner = world.Career!.CharacterId;
        sim.BookItinerary(first.Id, last.Id);
        sim.AdvanceTo(first.Date.AddDays(1));
        Assert.Null(sim.PreviewTicketReturn(first.Id));
        var quote = sim.PreviewTicketReturn(last.Id)!;
        Assert.True(quote.OnRoad);
        Assert.Equal(decimal.Round(world.Career.Trips[1].Cost / 10m, 2, MidpointRounding.ToZero), quote.Refund);
        var remaining = sim.PersonalFreeHours(last.Date);
        sim.ReturnPersonalTicket(last.Id, quote);
        var saved = Reload(world);
        var play = CampaignSimulator.ForLivePilot(saved);
        Assert.Equal(0, play.PersonalFreeHours(saved.CurrentDate));
        Assert.Equal(remaining + 3, play.PersonalFreeHours(last.Date));
        play.AdvanceTo(last.Date);
        var end = Reload(saved);
        Assert.Equal(first.Id, Assert.Single(end.PassportStamps, s => s.CharacterId == owner).FixtureId);
        Assert.Equal(1, end.Transactions.Count(t => t.Category == PersonalRefund.Category));
    }

    [Fact]
    public void A_missed_outward_departure_does_not_teleport_the_actor_to_the_second_match()
    {
        var (world, sim, _, _, first, last) = Start();
        sim.BookItinerary(first.Id, last.Id);
        sim.AdvanceTo(first.Date.AddDays(-1));
        world.Career!.Health = 1;
        sim.AdvanceTo(first.Date);
        var saved = Reload(world);
        Assert.Equal(PersonalTripResult.HealthConflict, saved.Career!.Trips[0].Result);
        Assert.Equal(PersonalTripResult.MissedDeparture, saved.Career.Trips[1].Result);
        var credit = Assert.Single(saved.Transactions, t => t.Category == PersonalRefund.Category);
        Assert.Equal(decimal.Round(saved.Career.Trips[1].Cost / 4m, 2, MidpointRounding.ToZero), credit.Amount);
        var live = CampaignSimulator.ForLivePilot(saved);
        Assert.Equal(0, live.StopoverHours(first.Date.AddDays(1)));
        saved.Career.Health = 90;
        live.AdvanceTo(last.Date);
        Assert.DoesNotContain(Reload(saved).PassportStamps, s => s.CharacterId == saved.Career.CharacterId);
    }

    [Fact]
    public void Single_return_retains_its_debit_and_rejects_downgrade_forged_credit_and_orphaned_places()
    {
        var (world, sim, _, _, first, _) = Start();
        sim.BookPersonalTrip(first.Id, PersonalTravel.AwayRail);
        var older = Reload(world);
        var game = CampaignSimulator.ForLivePilot(older);
        var debit = older.Career!.Trips[0].TransactionId;
        game.ReturnPersonalTicket(first.Id, game.PreviewTicketReturn(first.Id)!);
        Assert.Single(Reload(older).Transactions, t => t.Id == debit && t.Amount < 0);
        Assert.Throws<InvalidDataException>(() => Reload(older, j => j["FormatVersion"] = 51, 52));
        Assert.Throws<InvalidDataException>(() => Reload(older, j => j["Transactions"]!.AsArray()
            .Single(t => t!["Category"]!.GetValue<string>() == PersonalRefund.Category)!["Amount"] = 900, 52));
        Assert.Throws<InvalidDataException>(() => Reload(older, j => j["GuestSectors"]![0]!["Orders"]![0]!["ReturnedOn"] = null, 52));
        Assert.Throws<InvalidDataException>(() => Reload(older, j => j["PersonalCareer"]!["Trips"]![0]!["OutcomeId"] = null, 52));
    }

    [Fact]
    public void Releasing_a_paid_stay_allows_another_fixture_and_preserves_a_later_payday()
    {
        var (world, sim, _, _, first, last) = Start();
        var replacement = new Fixture(new FixtureId(world.NextDeterministicGuid()), first.HomeClubId,
            first.AwayClubId, first.Date.AddDays(3));
        world.Fixtures.Add(replacement);
        sim.BookItinerary(first.Id, last.Id);
        Assert.Throws<InvalidOperationException>(() => sim.BookPersonalTrip(replacement.Id, PersonalTravel.AwayRail));
        sim.ReturnPersonalTicket(first.Id, sim.PreviewTicketReturn(first.Id)!);
        sim.BookPersonalTrip(replacement.Id, PersonalTravel.AwayRail);
        var saved = Reload(world);
        var play = CampaignSimulator.ForLivePilot(saved);
        play.AdvanceTo(last.Date);
        var end = Reload(saved);
        var owner = end.Career!.CharacterId;
        Assert.Equal(replacement.Id, Assert.Single(end.PassportStamps, s => s.CharacterId == owner).FixtureId);
        Assert.Contains(end.Transactions, t => t.Destination == owner.Value.ToString()
            && t.Category == "Personal: Weekly pay" && t.Date > world.CurrentDate);
    }
}
