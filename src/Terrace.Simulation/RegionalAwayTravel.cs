using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>Simulated journey for a known corridor or city pair. Kilometres are one-way and prices cover the group's booking.</summary>
public sealed record RegionalAwayJourney(string Origin, string Destination, int Kilometres, int Minutes, int BookingDays)
{
    internal decimal Fare(string option) => option switch
    {
        MatchdayPlanCatalog.AwayRail => 45m + Kilometres * 0.42m,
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
        var coverage = CityJourneyRegistry.Covers(_world);
        if (!coverage && !SerrandiaPyramid.IsEnrolled(_world)) return null;
        var fixture = GetFixture(id);
        var group = GetOrganization(owner);
        if (group.ClubId != fixture.AwayClubId || fixture.Kind != FootballFixtureKind.Club) return null;
        if (coverage && MunicipalJourneyFor(group.ClubId, fixture) is { } journey) return journey;
        if ((coverage && !SerrandiaPyramid.IsEnrolled(_world))
            || !SerrandiaStops.Value.TryGetValue(fixture.AwayClubId, out var from)
            || !SerrandiaStops.Value.TryGetValue(fixture.HomeClubId, out var to)) return null;
        var distance = Math.Abs(to - from);
        var minutes = 15 + (int)Math.Ceiling(distance * 1.15 / 5) * 5;
        return new(_world.Clubs[fixture.AwayClubId].City, _world.Clubs[fixture.HomeClubId].City,
            distance, minutes, distance >= 250 ? 3 : distance >= 110 ? 2 : 1);
    }

    private RegionalAwayJourney? MunicipalJourneyFor(ClubId club, Fixture fixture)
    {
        if (club != fixture.AwayClubId || fixture.Kind != FootballFixtureKind.Club ||
            _world.Clubs[club].HomeVenueId is not { } departure || _world.GroundIdOf(fixture) is not { } destination ||
            !_world.Venues.TryGetValue(departure, out var home) || !_world.Venues.TryGetValue(destination, out var ground) ||
            CityJourneyRegistry.Between(home.CityId, ground.CityId) is not { } trip) return null;
        return new(_world.Cities[home.CityId].Name, _world.Cities[ground.CityId].Name,
            trip.Kilometres, trip.Minutes, trip.BookingDays);
    }
}
