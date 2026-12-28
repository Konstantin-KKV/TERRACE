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
        var teams = _world.Clubs.Values.Where(c => _world.HomeGroundOn(c, _world.CurrentDate) is { } id && venues.ContainsKey(id) &&
            !NationsCup.IsSelect(c.Id) &&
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
            return new CityClubDates(t, venues[_world.HomeGroundOn(t, _world.CurrentDate)!.Value], stands, attended,
                stands.Sum(id => held[id].Count()), dates[t.Id].Take(2).ToArray());
        }).ToArray();
    }
}

/// <summary>Public football results only. The community figure counts active
/// people once across chapters and never estimates the size of the crowd.</summary>
public sealed record ClubEdition(LeagueSeason Season, LeagueStandingRow Row);
public sealed record ClubPairing(FootballClub Opponent, bool SameCity, int Played, int CloseLastFive,
    Fixture? Last, EventId? Result, Fixture? Next)
{
    public bool CloseDerby => SameCity && Played >= 2 && CloseLastFive > 0;
}
public sealed record ClubRegister(FootballClub Team, WorldVenue Home, OrganizationId[] Groups,
    int ActivePeople, int Played, int Won, int Drawn, int Lost, ClubEdition? Previous, ClubPairing[] Pairings);

public sealed partial class CampaignSimulator
{
    public ClubRegister? ClubRegisterFor(ClubId id)
    {
        if (!_world.Clubs.TryGetValue(id, out var team) || NationsCup.IsSelect(id) ||
            _world.ClubDissolved(id, _world.CurrentDate) || _world.HomeGroundOn(team, _world.CurrentDate) is not { } address ||
            !_world.Venues.TryGetValue(address, out var home)) return null;
        var groups = _world.Organizations.Values.Where(g => g.ClubId == id && !_world.IsDissolved(g.Id))
            .OrderBy(g => g.Name, StringComparer.Ordinal).ThenBy(g => g.Id.Value).ToArray();
        int people = groups.SelectMany(g => g.Members).Where(m => CampaignOpening.ActiveMember(m.Value))
            .Select(m => m.Key).Distinct().Count();
        var dates = _world.Fixtures.Where(f => f.Kind == FootballFixtureKind.Club &&
            (f.HomeClubId == id || f.AwayClubId == id)).OrderBy(f => f.Date).ThenBy(f => f.Id.Value).ToArray();
        var games = dates.Where(f => f.Result != null).ToArray();
        int draws = games.Count(f => f.Result!.Value.HomeGoals == f.Result.Value.AwayGoals);
        int wins = games.Count(f => f.HomeClubId == id ? f.Result!.Value.HomeGoals > f.Result.Value.AwayGoals
            : f.Result!.Value.AwayGoals > f.Result.Value.HomeGoals);
        var previous = _world.Seasons.Where(s => s.IsComplete && s.CompletionHistoryId.HasValue && s.Participants.Contains(id))
            .OrderByDescending(s => s.CompletedOn).ThenBy(s => s.Id.Value).FirstOrDefault();
        ClubEdition? edition = null;
        if (previous != null)
        {
            var ids = previous.FixtureIds.ToHashSet();
            var matches = _world.Fixtures.Where(f => ids.Contains(f.Id)).ToList();
            if (matches.All(f => f.Kind == FootballFixtureKind.Club))
                edition = new(previous, LeagueTable.Project(previous, matches).Single(r => r.ClubId == id));
        }

        // Do not turn a shared city alone into a rivalry. Reuse the public
        // close-score criterion from SportingOutlook, never private opinions.
        var results = _world.History.Where(h => h.Type == "FixtureResult" && h.RestrictedTo == null && h.RelatedEntityIds.Count == 3)
            .ToLookup(h => h.RelatedEntityIds.First());
        var opponents = dates.GroupBy(f => f.HomeClubId == id ? f.AwayClubId : f.HomeClubId).Select(pair =>
        {
            var other = _world.Clubs[pair.Key];
            var local = _world.HomeGroundOn(other, _world.CurrentDate) is { } ground && _world.Venues[ground].CityId == home.CityId;
            var played = pair.Where(f => f.Result.HasValue).ToArray();
            int close = played.TakeLast(5).Count(f => Math.Abs(f.Result!.Value.HomeGoals - f.Result.Value.AwayGoals) <= 1);
            var last = played.LastOrDefault();
            var record = last == null ? null : results[last.Id.Value].FirstOrDefault(h => h.Date == last.Date &&
                h.RelatedEntityIds.SequenceEqual([last.Id.Value, last.HomeClubId.Value, last.AwayClubId.Value]));
            return new ClubPairing(other, local, played.Length, close, last, record?.Id,
                pair.FirstOrDefault(f => f.Result == null && f.Date >= _world.CurrentDate));
        }).OrderByDescending(x => x.CloseDerby).ThenByDescending(x => x.SameCity)
            .ThenByDescending(x => x.Played).ThenBy(x => x.Next?.Date ?? DateOnly.MaxValue)
            .ThenBy(x => x.Opponent.Id.Value).ToArray();
        return new(team, home, groups.Select(g => g.Id).ToArray(), people, games.Length, wins, draws,
            games.Length - wins - draws, edition, opponents);
    }
}
