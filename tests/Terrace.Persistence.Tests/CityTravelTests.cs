using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class CityTravelTests
{
    private static CityId City(int region, int slot) =>
        new(Guid.Parse($"72000000-0000-0008-{region:x4}-{slot:x12}"));

    [Fact]
    public void Every_city_pair_has_a_symmetric_domestic_estimate_and_no_invented_cross_border_rail()
    {
        var points = CityJourneyRegistry.Positions;
        Assert.Equal(45, points.Count);
        Assert.Equal(45, points.Values.Select(p => p.GeoNamesId).Distinct().Count());
        var pairs = 0;
        foreach (var from in points.Values)
        foreach (var to in points.Values)
        {
            var route = CityJourneyRegistry.Between(from.City, to.City);
            if (from.Country != to.Country)
            {
                Assert.Null(route);
                continue;
            }
            pairs++;
            Assert.Equal(route, CityJourneyRegistry.Between(to.City, from.City));
            Assert.InRange(route!.Value.Kilometres, 10, 1100);
            Assert.InRange(route.Value.BookingDays, 1, 3);
            Assert.True(route.Value.Minutes > 0);
        }
        Assert.Equal(34 * 34 + 11 * 11, pairs);
        Assert.Null(CityJourneyRegistry.Between(default, City(2, 1)));
    }

    [Theory]
    [InlineData(1, 1, 4, 20, 40, 1)]     // Beograd to Pančevo
    [InlineData(1, 1, 5, 330, 285, 3)]   // Beograd to Surdulica
    [InlineData(1, 10, 11, 80, 85, 1)]   // Lučani to Ub
    [InlineData(2, 8, 8, 10, 30, 1)]     // Hamburg, separate grounds
    [InlineData(2, 6, 16, 195, 180, 2)]  // Freiburg to Sinsheim
    [InlineData(2, 14, 2, 615, 515, 3)]  // München to Berlin
    [InlineData(2, 26, 34, 10, 30, 1)]   // Fürth in Bavaria to Nürnberg
    public void Distances_resolve_municipalities_and_distinguish_homonyms(int region, int from, int to, int km, int minutes, int days)
    {
        Assert.Equal(new CityJourney(km, minutes, days), CityJourneyRegistry.Between(City(region, from), City(region, to)));
    }

    private static (WorldState World, Organization Group, Fixture Fixture, Fixture Alternate) Away(bool select)
    {
        var world = CampaignFactory.CreateNewCampaign(94);
        using var pack = typeof(RegionalCircuitCampaign).Assembly.GetManifestResourceStream("Terrace.Content.regional-rhine.json")!;
        var clubs = FootballContentImporter.Import(world, pack);
        Assert.Equal(36, clubs.Count);
        var cities = clubs.Select(c => world.Venues[world.Clubs[c].HomeVenueId!.Value].CityId).ToHashSet();
        Assert.Equal(34, cities.Count);
        Assert.All(cities, key => Assert.Equal(world.Cities[key].CountryId, CityJourneyRegistry.Positions[key].Country));
        var origin = clubs[13];
        var host = clubs[1];
        var owner = new OrganizationId(world.NextDeterministicGuid());
        var member = new CharacterId(world.NextDeterministicGuid());
        var group = new Organization(owner, "Test travellers", origin, 1000m, GovernanceKind.Democratic)
            { LeaderId = member, Provenance = DataProvenance.Fictional };
        world.Characters.Add(member, new Character(member, "Test traveller", new DateOnly(1990, 7, 1), origin));
        group.Members.Add(member, MembershipStatus.Organizer);
        world.Organizations.Add(owner, group);
        var trip = new Fixture(new FixtureId(world.NextDeterministicGuid()), host, origin, world.CurrentDate.AddDays(7));
        var alternate = trip with { Id = new FixtureId(world.NextDeterministicGuid()), Date = trip.Date.AddDays(10),
            VenueId = world.Clubs[clubs[0]].HomeVenueId };
        world.Fixtures.AddRange([trip, alternate]);
        if (select) world.SelectOrganization(owner);
        return (world, group, trip, alternate);
    }

    [Fact]
    public void Effective_venue_drives_fares_and_deadlines_and_settlement_preserves_the_original_payment()
    {
        var (world, group, trip, alternate) = Away(true);
        var sim = CampaignSimulator.ForLivePilot(world);
        var route = sim.RegionalJourneyFor(group.Id, trip.Id)!;
        var detour = sim.RegionalJourneyFor(group.Id, alternate.Id)!;
        Assert.Equal(("München", "Berlin", 3), (route.Origin, route.Destination, route.BookingDays));
        Assert.Equal(("Augsburg", 1), (detour.Destination, detour.BookingDays));
        var rail = sim.PreviewMatchdayOptions(group.Id, trip.Id).Single(o => o.Option.Id == MatchdayPlanCatalog.AwayRail);
        var charter = sim.PreviewMatchdayOptions(group.Id, trip.Id).Single(o => o.Option.Id == MatchdayPlanCatalog.AwayCharter);
        var rates = world.EconomyAt(group.ClubId, world.CurrentDate, group.Id);
        Assert.Equal(rates.Quote(45m + .42m * route.Kilometres, true), rail.Option.Cost);
        Assert.Equal(rates.Quote(130m + .95m * route.Kilometres, true), charter.Option.Cost);
        Assert.Equal(3, rail.BookingDays);
        Assert.Equal(3, charter.BookingDays);
        var paid = sim.ConfirmMatchdayPlan(group.Id, trip.Id, rail.Option.Id);
        Assert.Equal(group.Cash - rail.Option.Cost, world.Organizations[group.Id].Cash);
        var store = new JsonCampaignStore();
        var path = Path.Combine(Path.GetTempPath(), $"terrace-distance-{Guid.NewGuid():N}.json");
        try
        {
            store.Save(world, path, compress: true);
            var reloaded = store.Load(path);
            var replay = CampaignSimulator.ForLivePilot(reloaded);
            Assert.Equal(route, replay.RegionalJourneyFor(group.Id, trip.Id));
            replay.AdvanceTo(trip.Date);
            var final = replay.MatchdayPlanFor(group.Id, trip.Id)!;
            Assert.Equal(1, final.Outcome!.Attendance);
            Assert.Equal(paid.Cost, final.Cost);
            Assert.Single(reloaded.Transactions, t => t.Id == paid.TransactionId && t.Amount == -paid.Cost);
            Assert.Throws<InvalidOperationException>(() => replay.ConfirmMatchdayPlan(group.Id, trip.Id, rail.Option.Id));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Npc_reserves_at_the_same_distance_deadline_as_a_player()
    {
        var (world, group, trip, _) = Away(false);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(trip.Date.AddDays(-4));
        Assert.Null(sim.MatchdayPlanFor(group.Id, trip.Id));
        sim.AdvanceTo(trip.Date.AddDays(-3));
        var receipt = sim.MatchdayPlanFor(group.Id, trip.Id)!;
        Assert.Equal(trip.Date.AddDays(-3), world.Transactions.Single(t => t.Id == receipt.TransactionId).Date);
        sim.AdvanceTo(trip.Date.AddDays(-1));
        Assert.Single(world.MatchdayPlans, p => p.OrganizationId == group.Id && p.FixtureId == trip.Id);

        var player = Away(true);
        var own = CampaignSimulator.ForLivePilot(player.World);
        own.AdvanceTo(player.Fixture.Date.AddDays(-3));
        Assert.Null(own.MatchdayPlanUnavailableReason(player.Group.Id, player.Fixture.Id, MatchdayPlanCatalog.AwayRail));
        own.AdvanceTo(player.Fixture.Date.AddDays(-2));
        Assert.NotNull(own.MatchdayPlanUnavailableReason(player.Group.Id, player.Fixture.Id, MatchdayPlanCatalog.AwayRail));
        Assert.Throws<InvalidOperationException>(() =>
            own.ConfirmMatchdayPlan(player.Group.Id, player.Fixture.Id, MatchdayPlanCatalog.AwayRail));
        Assert.Equal(player.Group.Cash, player.World.Organizations[player.Group.Id].Cash);
    }
}
