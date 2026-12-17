using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>
/// A read-only projection of one season for presentation. A round is the set of season fixtures scheduled on one date; rounds are
/// numbered by date. <see cref="Champions"/> is empty until the season is complete and holds several clubs only for a shared title.
/// </summary>
public sealed record LeagueSeasonStatus(
    LeagueSeason Season,
    IReadOnlyList<LeagueStandingRow> Standings,
    int FixturesPlayed,
    int FixturesTotal,
    int RoundsPlayed,
    int RoundsTotal,
    DateOnly? NextRoundDate,
    DateOnly FinalRoundDate,
    IReadOnlyList<ClubId> Champions);

public sealed partial class CampaignSimulator
{
    public LeagueSeasonStatus SeasonStatus(SeasonId seasonId)
    {
        var season = GetSeason(seasonId);
        var fixtures = SeasonFixtures(season);
        var standings = LeagueTable.Project(season, fixtures);
        var rounds = fixtures.GroupBy(fixture => fixture.Date).OrderBy(round => round.Key).ToList();
        var nextRound = rounds.FirstOrDefault(round => round.Any(fixture => fixture.Result is null))?.Key;
        return new LeagueSeasonStatus(season, standings,
            fixtures.Count(fixture => fixture.Result is not null), fixtures.Count,
            rounds.Count(round => round.All(fixture => fixture.Result is not null)), rounds.Count,
            nextRound, rounds[^1].Key,
            season.IsComplete ? LeagueTable.Leaders(standings) : Array.Empty<ClubId>());
    }

    /// <summary>One snapshot per calendar rebuild. Recreate it after a reschedule, split, or new draw.</summary>
    public IReadOnlyDictionary<FixtureId, (LeagueSeason Season, int Round)> SeasonRounds(DateOnly since)
    {
        var dates = _world.Fixtures.ToDictionary(f => f.Id, f => f.Date);
        var index = new Dictionary<FixtureId,(LeagueSeason,int)>();
        foreach (var season in _world.Seasons)
        {
            if (season.CompletedOn < since) continue;
            var numbers = season.FixtureIds.Select(id => dates[id]).Distinct().Order()
                .Select((day,i) => (day,i)).ToDictionary(x => x.day,x => x.i+1);
            foreach (var id in season.FixtureIds)
                if (dates[id] >= since) index.Add(id,(season,numbers[dates[id]]));
        }
        return index;
    }

    /// <summary>The season and 1-based round of a fixture, or null for fixtures outside any season (e.g. legacy saves).</summary>
    public (LeagueSeason Season, int Round)? SeasonRoundOf(FixtureId fixtureId)
    {
        var season = _world.Seasons.FirstOrDefault(item => item.FixtureIds.Contains(fixtureId));
        if (season is null) return null;
        var date = GetFixture(fixtureId).Date;
        var round = SeasonFixtures(season).Select(fixture => fixture.Date).Distinct().Count(roundDate => roundDate < date) + 1;
        return (season, round);
    }

    /// <summary>The earliest date after today with an unresolved fixture, or null when none remain.</summary>
    public DateOnly? NextFixtureDate() =>
        _world.Fixtures
            .Where(fixture => fixture.Result is null && fixture.Date > _world.CurrentDate)
            .Select(fixture => (DateOnly?)fixture.Date)
            .Min();

    /// <summary>
    /// Runs after every fixture of <paramref name="date"/> has been resolved. A season touched by today's results whose fixtures are
    /// now all resolved is completed exactly once: one SeasonCompleted record linking the season, competition, champion club(s),
    /// and today's season fixtures and their result records; memories for supporters of participating clubs; and the season's
    /// completion fields. Seasons not touched today are not re-examined, so completion is never repeated or back-dated.
    /// </summary>
    private int CompleteSeasons(DateOnly date, IReadOnlyList<(Fixture Fixture, HistoricalEvent History)> resolvedToday)
    {
        var completed = 0;
        foreach (var season in _world.Seasons.ToList())
        {
            if (season.IsComplete) continue;
            var today = resolvedToday.Where(entry => season.FixtureIds.Contains(entry.Fixture.Id)).ToList();
            if (today.Count == 0) continue;
            var fixtures = SeasonFixtures(season);
            if (fixtures.Any(fixture => fixture.Result is null)) continue;

            var standings = LeagueTable.Project(season, fixtures);
            var champions = LeagueTable.Leaders(standings);
            var related = new List<Guid> { season.Id.Value, season.CompetitionId.Value };
            related.AddRange(champions.Select(club => club.Value));
            foreach (var (fixture, history) in today)
            {
                related.Add(fixture.Id.Value);
                related.Add(history.Id.Value);
            }

            var record = AddHistory(date, WorldState.SeasonCompletedHistoryType, CompletionDescription(season, standings), related.ToArray());
            foreach (var organization in _world.Organizations.Values
                         .Where(item => season.Participants.Contains(item.ClubId))
                         .OrderBy(item => item.Id.Value))
            {
                var won = champions.Contains(organization.ClubId);
                var summary = won
                    ? (champions.Count == 1
                        ? $"{ClubName(organization.ClubId)} won the {season.DisplayName} title."
                        : $"{ClubName(organization.ClubId)} shared the {season.DisplayName} title.")
                    : $"The {season.DisplayName} ended with {ClubName(organization.ClubId)} in position {standings.Single(row => row.ClubId == organization.ClubId).Position}.";
                var members = organization.Members.Where(entry => WorldState.IsCurrentMember(entry.Value)).Select(entry => entry.Key);
                AddMemories(members, record, summary, won ? 4 : 2, true);
            }

            _world.RecordSeasonCompletion(season.Id, date, record.Id);
            completed++;
        }

        return completed;
    }

    private string CompletionDescription(LeagueSeason season, IReadOnlyList<LeagueStandingRow> standings)
    {
        var leaders = standings.Where(row => row.Position == 1).ToList();
        var top = leaders[0];
        var record = $"{top.Points} points, goal difference {top.GoalDifference:+0;-0;0}";
        if (leaders.Count>1 && LeagueCalendar.BrazilianTable(season.CompetitionId))
            return $"{season.DisplayName} completed: {string.Join(" and ",leaders.Select(row=>ClubName(row.ClubId)))} share the title with {record} and {top.Won} wins.";
        if (leaders.Count > 1)
            return $"{season.DisplayName} completed: the title is shared by {string.Join(" and ", leaders.Select(row => ClubName(row.ClubId)))} "
                + $"({record} each), level on points, goal difference, goals scored, and head-to-head record.";

        var decidedBy = top.SeparatedFromNextBy switch
        {
            StandingsCriterion.Points or null => string.Empty,
            StandingsCriterion.Wins => " on number of wins",
            StandingsCriterion.GoalDifference => " on goal difference",
            StandingsCriterion.GoalsScored => " on goals scored",
            _ => " on head-to-head record"
        };
        var runnerUp = standings.Count > 1 ? $" {ClubName(standings[1].ClubId)} finished second with {standings[1].Points} points." : string.Empty;
        return $"{season.DisplayName} completed: {ClubName(top.ClubId)} won the title{decidedBy} with {record}.{runnerUp}";
    }

    /// <summary>Why the latest attempt to schedule the next pilot season added nothing; null when none failed.</summary>
    public string? PilotSeasonPlanningProblem { get; private set; }

    /// <summary>
    /// With recurring pilot seasons enabled, schedules the next season of the repository pilot league once its latest season is
    /// complete (see <see cref="PilotLeagueCalendar"/>). Runs after the final result is recorded and on the first day advanced,
    /// so saves completed earlier resume. A scheduled season is incomplete, so this never schedules twice. Identifiers are fixed by
    /// <see cref="PilotLeagueCalendar.SeasonIdFor"/> and <see cref="PilotLeagueCalendar.FixtureIdFor"/> and checked before anything
    /// is added; on any failure (including a collision) the world is left unchanged. No world identifier is drawn.
    /// Returns the new season, or null.
    /// </summary>
    private LeagueSeason? PlanNextPilotSeason()
    {
        if (!_recurringPilotSeasons) return null;
        if (PilotPyramid.IsEnrolled(_world)) return PlanNextPyramidSeasons();
        var seasons = _world.Seasons.Where(season => season.CompetitionId == PilotLeagueCalendar.CompetitionId).ToList();
        if (seasons.Count == 0 || !seasons[^1].IsComplete) return null;

        var founding = seasons[0];
        var foundingFixtures = founding.FixtureIds
            .Select(id => _world.Fixtures.FirstOrDefault(fixture => fixture.Id == id))
            .Where(fixture => fixture is not null)
            .Select(fixture => fixture!)
            .ToList();
        var rounds = PilotLeagueCalendar.FoundingRounds(founding, foundingFixtures, out var problem);
        if (rounds is null) return Reject(problem!);
        var participants = founding.Participants.ToHashSet();
        if (seasons.Any(season => !season.Participants.ToHashSet().SetEquals(participants)))
            return Reject("A pilot league season has different participants; promotion and relegation are not supported.");
        if (participants.Any(club => !_world.Clubs.ContainsKey(club)))
            return Reject("A pilot league participant no longer exists.");

        var previousFinal = seasons[^1].CompletedOn!.Value;
        var after = previousFinal > _world.CurrentDate ? previousFinal : _world.CurrentDate;
        var occupied = _world.Fixtures
            .Where(fixture => fixture.Kind == FootballFixtureKind.NationalFriendly
                || participants.Contains(fixture.HomeClubId) || participants.Contains(fixture.AwayClubId))
            .Select(fixture => fixture.Date)
            .ToHashSet();
        var ordered = PilotLeagueCalendar.Rotate(rounds, seasons.Count);
        var dates = PilotLeagueCalendar.ScheduleRounds(ordered.Count, after, occupied.Contains);
        if (dates is null)
            return Reject($"No free fortnightly window from {PilotLeagueCalendar.WindowDay} July was found within "
                + $"{PilotLeagueCalendar.MaxShiftDays} days' shift and {PilotLeagueCalendar.MaxYearsSkipped} skipped years.");

        var name = dates[0].Year.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (seasons.Any(season => season.Name == name))
            return Reject($"A pilot league season named {name} already exists.");

        // Identifiers come from the competition namespace, opening year and slot, never from the world sequence, so unrelated
        // activity (purchases, memories, events) cannot change them or the fixture-seeded scores.
        var year = dates[0].Year;
        var seasonId = PilotLeagueCalendar.SeasonIdFor(year);
        var planned = new List<Fixture>();
        var slot = 0;
        for (var round = 0; round < ordered.Count; round++)
            foreach (var (home, away) in ordered[round])
                planned.Add(new Fixture(PilotLeagueCalendar.FixtureIdFor(year, ++slot), home, away, dates[round])
                {
                    Kind = FootballFixtureKind.Club,
                    Provenance = DataProvenance.Simulated
                });

        var drawn = planned.Select(fixture => fixture.Id.Value).Append(seasonId.Value).ToList();
        var taken = _world.Fixtures.Select(fixture => fixture.Id.Value)
            .Concat(_world.Seasons.Select(season => season.Id.Value))
            .Append(PilotLeagueCalendar.CompetitionId.Value)
            .ToHashSet();
        if (drawn.Contains(Guid.Empty) || drawn.Distinct().Count() != drawn.Count || drawn.Any(taken.Contains))
        {
            return Reject("A generated season or fixture identifier is empty or already in use.");
        }

        var season = new LeagueSeason(seasonId, PilotLeagueCalendar.CompetitionId, founding.CompetitionName, name,
            founding.Participants.ToList(), planned.Select(fixture => fixture.Id).ToList())
        {
            Provenance = DataProvenance.Simulated
        };
        var fixturesBefore = _world.Fixtures.Count;
        try
        {
            _world.Fixtures.AddRange(planned);
            _world.AddSeason(season);
        }
        catch (InvalidOperationException exception)
        {
            _world.Fixtures.RemoveRange(fixturesBefore, _world.Fixtures.Count - fixturesBefore);
            return Reject(exception.Message);
        }

        PilotSeasonPlanningProblem = null;
        return season;

        LeagueSeason? Reject(string reason)
        {
            PilotSeasonPlanningProblem = reason;
            return null;
        }
    }

    private IReadOnlyList<Fixture> SeasonFixtures(LeagueSeason season)
    {
        var byId = _world.Fixtures.ToDictionary(f => f.Id);
        return season.FixtureIds.Select(id => byId[id]).ToList();
    }

    private LeagueSeason GetSeason(SeasonId seasonId) =>
        _world.Seasons.SingleOrDefault(season => season.Id == seasonId)
        ?? throw new KeyNotFoundException($"Season {seasonId.Value} does not exist.");
}
