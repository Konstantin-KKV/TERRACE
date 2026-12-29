using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>Simulated journey for a known corridor or city pair. Kilometres are one-way and prices cover the group's booking.</summary>
public sealed record RegionalAwayJourney(string Origin, string Destination, int Kilometres, int Minutes, int BookingDays)
{
    internal decimal Fare(string option) => option switch
    {
        LeagueCalendar.LocalBus => LeagueCalendar.BusBlock(Kilometres),
        LeagueCalendar.PlayoffSeat => LeagueCalendar.SingleSeat(Kilometres),
        MatchdayPlanCatalog.AwayRail => RailPair.Block(Kilometres),
        RailPair.Id => RailPair.Fare(Kilometres),
        MatchdayPlanCatalog.AwayCharter => 130m + Kilometres * 0.95m,
        _ => throw new ArgumentOutOfRangeException(nameof(option))
    };
}

public sealed partial class CampaignSimulator
{
    // Distance along a single fictional line from its coastal terminus. Clubs retain their station after changing tier.
    private static readonly Lazy<IReadOnlyDictionary<ClubId, int>> SerrandiaStops = new(() =>
        RegionalLeagueCatalog.Installed.Where(league => league.Competition == SerrandiaPyramid.Upper || league.Competition == SerrandiaPyramid.Lower)
            .SelectMany(league => league.StationKilometres).ToDictionary(station => station.Key, station => station.Value));

    public RegionalAwayJourney? RegionalJourneyFor(OrganizationId owner, FixtureId id)
    {
        if (!CityJourneyRegistry.Covers(_world) && !SerrandiaPyramid.IsEnrolled(_world)) return null;
        return RegionalJourneyFor(_world, GetOrganization(owner), GetFixture(id));
    }

    /// <summary>Read the corridor without starting a campaign, assigning control or registering events.</summary>
    public static RegionalAwayJourney? RegionalJourneyFor(WorldState world, Organization group, Fixture fixture)
    {
        var coverage = CityJourneyRegistry.Covers(world);
        if (!coverage && !SerrandiaPyramid.IsEnrolled(world)) return null;
        if (fixture.Kind != FootballFixtureKind.Club || world.SupporterVenueOf(group,fixture)!=MatchdayVenue.Away) return null;
        if (coverage && MunicipalJourneyFor(world,group.ClubId, fixture) is { } journey) return journey;
        if ((coverage && !SerrandiaPyramid.IsEnrolled(world))
            || !SerrandiaStops.Value.TryGetValue(fixture.AwayClubId, out var from)
            || !SerrandiaStops.Value.TryGetValue(fixture.HomeClubId, out var to)) return null;
        var distance = Math.Abs(to - from);
        var minutes = 15 + (int)Math.Ceiling(distance * 1.15 / 5) * 5;
        return new(world.Clubs[fixture.AwayClubId].City, world.Clubs[fixture.HomeClubId].City,
            distance, minutes, distance >= 250 ? 3 : distance >= 110 ? 2 : 1);
    }

    private RegionalAwayJourney? MunicipalJourneyFor(ClubId club, Fixture fixture) =>
        MunicipalJourneyFor(_world,club,fixture);

    private static RegionalAwayJourney? MunicipalJourneyFor(WorldState world, ClubId club, Fixture fixture)
    {
        if (CityJourneyRegistry.ForVisitor(world, club, fixture) is not { } route) return null;
        return new(route.Origin.Name, route.Destination.Name, route.Journey.Kilometres,
            route.Journey.Minutes, route.Journey.BookingDays);
    }
}
