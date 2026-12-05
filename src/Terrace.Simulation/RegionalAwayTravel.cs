using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>Published game timetable for a fictional rail corridor. Kilometres are one-way and prices cover the group's booking.</summary>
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
        if (!SerrandiaPyramid.IsEnrolled(_world)) return null;
        var fixture = GetFixture(id);
        var group = GetOrganization(owner);
        if (group.ClubId != fixture.AwayClubId || fixture.Kind != FootballFixtureKind.Club
            || !SerrandiaStops.Value.TryGetValue(fixture.AwayClubId, out var from) || !SerrandiaStops.Value.TryGetValue(fixture.HomeClubId, out var to)) return null;
        var distance = Math.Abs(to - from);
        var minutes = 15 + (int)Math.Ceiling(distance * 1.15 / 5) * 5;
        return new(_world.Clubs[fixture.AwayClubId].City, _world.Clubs[fixture.HomeClubId].City,
            distance, minutes, distance >= 250 ? 3 : distance >= 110 ? 2 : 1);
    }
}
