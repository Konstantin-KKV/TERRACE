using Terrace.Core;

namespace Terrace.Simulation;

public sealed record CityClubDates(FootballClub Club, WorldVenue Ground, OrganizationId[] Groups,
    int HomeDays, int Projects, Fixture[] Dates);

public sealed partial class CampaignSimulator
{
    /// <summary>A public programme groups home fixtures by actual ground. Neither
    /// a shared town name nor a club's usual ground proves where a match is held.</summary>
    public IReadOnlyList<CityClubDates> CityProgramme(CityId city)
    {
        if (!_world.Cities.TryGetValue(city, out var where)) return [];
        var venues = _world.Venues.Values.Where(v => v.CityId == city).ToDictionary(v => v.Id);
        var teams = _world.Clubs.Values.Where(c => c.HomeVenueId is { } id && venues.ContainsKey(id) &&
            c.Id != PilotWorldGeography.DomesticSelect && c.Id != PilotWorldGeography.NorhavenSelect &&
            !_world.ClubDissolved(c.Id, _world.CurrentDate)).OrderBy(c => c.Name, StringComparer.Ordinal)
            .ThenBy(c => c.Id.Value).ToArray();
        if (teams.Length == 0) return [];
        var local = teams.Select(t => t.Id).ToHashSet();
        var dates = _world.Fixtures.Where(f => local.Contains(f.HomeClubId) && f.Kind != FootballFixtureKind.NationalFriendly &&
            f.Result == null && f.Date >= _world.CurrentDate && _world.GroundIdOf(f) is { } id && venues.ContainsKey(id))
            .OrderBy(f => f.Date).ThenBy(f => f.Id.Value).ToLookup(f => f.HomeClubId);
        var groups = _world.Organizations.Values.Where(g => local.Contains(g.ClubId) &&
            (g.Locality == null || g.Locality == where.Name) && !_world.IsDissolved(g.Id))
            .OrderBy(g => g.Name, StringComparer.Ordinal).ThenBy(g => g.Id.Value).ToLookup(g => g.ClubId);
        bool Recent(DateOnly day) => _world.CurrentDate.DayNumber - day.DayNumber is >= 0 and < 365;
        var visits = _world.MatchdayPlans.Where(p => p.Venue == MatchdayVenue.Home && p.Cancellation == null &&
            p.Outcome is { Attendees.Count: > 0 } outcome && Recent(outcome.ResolvedOn)).ToLookup(p => p.OrganizationId);
        var held = _world.CommunityEvents.Where(e => e.Locality == where.Name && Recent(e.EventDate) &&
            e.Outcome is { Result: CommunityEventResult.Completed, Participants.Count: > 0 }).ToLookup(e => e.OrganizationId);
        var grounds = _world.Fixtures.Where(f => local.Contains(f.HomeClubId) && Recent(f.Date) &&
            _world.GroundIdOf(f) is { } venue && venues.ContainsKey(venue)).Select(f => f.Id).ToHashSet();
        return teams.Select(t =>
        {
            var stands = groups[t.Id].Select(g => g.Id).ToArray();
            int attended = stands.SelectMany(id => visits[id]).Select(p => p.FixtureId).Where(grounds.Contains).Distinct().Count();
            return new CityClubDates(t, venues[t.HomeVenueId!.Value], stands, attended,
                stands.Sum(id => held[id].Count()), dates[t.Id].Take(2).ToArray());
        }).ToArray();
    }
}
