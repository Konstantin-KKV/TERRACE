using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public const string SoldOut = "No tickets remain in the visitors' allocation.";
    public const string OpenSaleOnly = "The last ticket is still protected for individual buyers.";

    public GuestAvailability? GuestTickets(FixtureId id, OrganizationId? group = null)
    {
        if (!CityJourneyRegistry.Covers(_world)) return null;
        return GuestWindow(GetFixture(id))?.Availability(_world.CurrentDate, group);
    }

    private GuestSector? GuestWindow(Fixture fixture)
    {
        if (!CityJourneyRegistry.Covers(_world) || fixture.Kind != FootballFixtureKind.Club) return null;
        if (_world.GuestSectors.TryGetValue(fixture.Id, out var saved)) return saved;
        if (fixture.Result != null || GuestSector.For(_world, fixture) is not { } pool) return null;
        // Never reinterpret a pre-inventory promise or debit, even when a later campaign uses the new format.
        if (_world.MatchdayPlans.Any(plan => plan.FixtureId == fixture.Id && plan.Venue == MatchdayVenue.Away)
            || _world.Career?.Trips.Any(trip => trip.FixtureId == fixture.Id && trip.Venue == MatchdayVenue.Away) == true) return null;
        return pool;
    }

    private GuestAvailability? GroupWindow(Organization group, Fixture fixture) =>
        group.ClubId == fixture.AwayClubId ? GuestWindow(fixture)?.Availability(_world.CurrentDate, group.Id) : null;

    private void IssueGuestTicket(GuestSector? pool, Guid payment, Guid customer, OrganizationId? group, int demand)
    {
        if (pool == null) return;
        var available = pool.Availability(_world.CurrentDate, group).OpenTo(group);
        var order = new GuestOrder(payment, group, _world.CurrentDate, demand, Math.Min(demand, available));
        pool.Orders.Add(order);
        _world.GuestSectors[pool.Match] = pool;
        var description = $"Visitors' allocation · {order.Guaranteed} of {demand} issued at purchase.";
        _world.History.Add(new HistoricalEvent(order.Receipt(pool.Match, pool.Ground), _world.CurrentDate, GuestOrder.Evidence,
            description, [customer, pool.Match.Value, pool.Ground.Value, payment])
            { RestrictedTo = group is { } owner ? [owner] : [], Provenance = DataProvenance.Simulated });
    }

    private void ReturnGuestTickets(MatchdayPlan booking)
    {
        if (!_world.GuestSectors.TryGetValue(booking.FixtureId, out var pool)) return;
        int index = pool.Orders.FindIndex(item => item.Payment == booking.TransactionId);
        pool.Orders[index] = pool.Orders[index] with { ReturnedOn = _world.CurrentDate };
    }

    private MatchdayPlan? WithGuestLimit(MatchdayPlan? plan)
    {
        if (plan is not { Venue: MatchdayVenue.Away } || !_world.GuestSectors.TryGetValue(plan.FixtureId, out var pool))
            return plan;
        var limit = pool.Availability(_world.CurrentDate, plan.OrganizationId).Allocated;
        return plan with { Capacity = Math.Min(plan.Capacity ?? limit, limit) };
    }
}
