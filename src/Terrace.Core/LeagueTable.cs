namespace Terrace.Core;

/// <summary>The ordered ranking criteria of <see cref="LeagueTable"/>; <see cref="Level"/> means every criterion was equal.</summary>
public enum StandingsCriterion
{
    Points,
    GoalDifference,
    GoalsScored,
    HeadToHeadPoints,
    HeadToHeadGoalDifference,
    HeadToHeadGoalsScored,
    Level,
    DivisionSplit,
    Wins
}

/// <summary>
/// One projected standings row. <see cref="SeparatedFromNextBy"/> is the first criterion that ranks this club above the next row
/// (null for the last row; <see cref="StandingsCriterion.Level"/> when the two clubs share a position).
/// </summary>
public sealed record LeagueStandingRow(
    int Position,
    bool SharedPosition,
    ClubId ClubId,
    int Played,
    int Won,
    int Drawn,
    int Lost,
    int GoalsFor,
    int GoalsAgainst,
    int Points,
    StandingsCriterion? SeparatedFromNextBy)
{
    public int GoalDifference => GoalsFor - GoalsAgainst;
}

/// <summary>
/// Projects league standings from resolved fixtures. Standings are never stored, so they cannot drift from the results.
///
/// Policy (pilot, reversible): 3 points for a win, 1 for a draw, 0 for a loss. Clubs are ranked by
/// 1. points, 2. goal difference, 3. goals scored; clubs still level on all three are then compared only among themselves
/// (a head-to-head mini-table over resolved fixtures between them) by 4. head-to-head points, 5. head-to-head goal difference,
/// 6. head-to-head goals scored. The mini-table is computed once for the whole level group and not re-applied recursively.
/// Clubs level on all six criteria share the position (e.g. a shared title). Within a shared position rows are listed by
/// ascending stable club ID; that order is for display only and is not a ranking.
/// </summary>
public static class LeagueTable
{
    public const int PointsForWin = 3;
    public const int PointsForDraw = 1;

    public static IReadOnlyList<LeagueStandingRow> Project(LeagueSeason season, IEnumerable<Fixture> fixtures)
    {
        var seasonFixtures = season.FixtureIds.ToHashSet();
        var played = fixtures.Where(fixture => seasonFixtures.Contains(fixture.Id) && fixture.Result is not null).ToList();
        var overall = Tally(season.Participants, played);
        int carry=LeagueCalendar.HalfCarryGames(season);
        if(carry>0)
        {
            var ids=season.FixtureIds.Take(carry).ToHashSet();
            var regular=played.Where(f=>ids.Contains(f.Id)).ToList();
            // The fictional Lana rule rounds an odd half up. Preserve every
            // goal, match and H2H result. Apply the deduction only once.
            if(regular.Count==carry)
                foreach(var (club,stats) in Tally(season.Participants,regular))
                    overall[club].Deduction=stats.Points/2;
        }

        // The Italian second division uses a mini-table over every club on the
        // same points, before comparing overall goal difference and goals scored.
        var italian=LeagueCalendar.ItalianSecond(season.CompetitionId);
        var brazilian=LeagueCalendar.BrazilianTable(season.CompetitionId);
        var keys = new Dictionary<ClubId, int[]>();
        foreach (var group in season.Participants.GroupBy(club => (overall[club].Points, brazilian ? overall[club].Won : 0,
            italian ? 0 : overall[club].GoalDifference, italian ? 0 : overall[club].GoalsFor)))
        {
            var members = group.ToList();
            var headToHead = members.Count > 1 && (!brazilian || members.Count==2) ? Tally(members, played) : null;
            foreach (var club in members)
            {
                var stats = overall[club];
                var h2h = headToHead?[club] ?? new Stats();
                keys[club] = brazilian
                    ? [stats.Points,stats.Won,stats.GoalDifference,stats.GoalsFor,h2h.Points,h2h.GoalDifference]
                    : italian
                    ? [stats.Points,h2h.Points,h2h.GoalDifference,stats.GoalDifference,stats.GoalsFor]
                    : new[] { stats.Points, stats.GoalDifference, stats.GoalsFor, h2h.Points, h2h.GoalDifference, h2h.GoalsFor };
            }
        }

        // Clubs cannot cross between the title and survival sections after the cut.
        var pool = LeagueCalendar.TitlePool(season, played);
        var ordered = season.Participants
            .OrderByDescending(club => pool?.Contains(club) ?? false)
            .ThenBy(club => club, Comparer<ClubId>.Create((left, right) => CompareKeys(keys[right], keys[left])))
            .ThenBy(club => club.Value)
            .ToList();

        var rows = new List<LeagueStandingRow>(ordered.Count);
        for (var index = 0; index < ordered.Count; index++)
        {
            var club = ordered[index];
            var levelWithPrevious = index > 0 && rows[index - 1].SeparatedFromNextBy == StandingsCriterion.Level;
            StandingsCriterion? separation = index + 1 == ordered.Count ? null
                : pool?.Contains(club) != pool?.Contains(ordered[index + 1]) ? StandingsCriterion.DivisionSplit
                : FirstDifference(keys[club], keys[ordered[index + 1]],italian,brazilian);
            var position = levelWithPrevious ? rows[index - 1].Position : index + 1;
            var shared = levelWithPrevious || separation == StandingsCriterion.Level;
            var stats = overall[club];
            rows.Add(new LeagueStandingRow(position, shared, club, stats.Played, stats.Won, stats.Drawn, stats.Lost,
                stats.GoalsFor, stats.GoalsAgainst, stats.Points, separation));
        }

        return rows;
    }

    /// <summary>Clubs sharing first position. Meaningful as champions only once the season is complete.</summary>
    public static IReadOnlyList<ClubId> Leaders(IReadOnlyList<LeagueStandingRow> standings) =>
        standings.Where(row => row.Position == 1).Select(row => row.ClubId).ToList();

    private static int CompareKeys(int[] left, int[] right)
    {
        for (var index = 0; index < left.Length; index++)
        {
            var comparison = left[index].CompareTo(right[index]);
            if (comparison != 0) return comparison;
        }

        return 0;
    }

    private static StandingsCriterion FirstDifference(int[] above, int[] below, bool italian,bool brazilian)
    {
        for (var index = 0; index < above.Length; index++)
            if (above[index] != below[index])
                return brazilian ? index switch
                {
                    1=>StandingsCriterion.Wins,
                    2=>StandingsCriterion.GoalDifference,
                    3=>StandingsCriterion.GoalsScored,
                    4=>StandingsCriterion.HeadToHeadPoints,
                    5=>StandingsCriterion.HeadToHeadGoalDifference,
                    _=>StandingsCriterion.Points
                } : italian ? index switch
                {
                    1=>StandingsCriterion.HeadToHeadPoints,
                    2=>StandingsCriterion.HeadToHeadGoalDifference,
                    3=>StandingsCriterion.GoalDifference,
                    4=>StandingsCriterion.GoalsScored,
                    _=>StandingsCriterion.Points
                } : (StandingsCriterion)index;
        return StandingsCriterion.Level;
    }

    /// <summary>Tallies results of resolved fixtures played between two clubs of <paramref name="clubs"/>.</summary>
    private static Dictionary<ClubId, Stats> Tally(IEnumerable<ClubId> clubs, IReadOnlyList<Fixture> played)
    {
        var table = clubs.ToDictionary(club => club, _ => new Stats());
        foreach (var fixture in played)
        {
            if (!table.TryGetValue(fixture.HomeClubId, out var home) || !table.TryGetValue(fixture.AwayClubId, out var away))
                continue;
            var (homeGoals, awayGoals) = fixture.Result!.Value;
            home.Add(homeGoals, awayGoals);
            away.Add(awayGoals, homeGoals);
        }

        return table;
    }

    private sealed class Stats
    {
        public int Played { get; private set; }
        public int Won { get; private set; }
        public int Drawn { get; private set; }
        public int Lost { get; private set; }
        public int GoalsFor { get; private set; }
        public int GoalsAgainst { get; private set; }
        public int Deduction { get; set; }
        public int Points => Won * PointsForWin + Drawn * PointsForDraw - Deduction;
        public int GoalDifference => GoalsFor - GoalsAgainst;

        public void Add(int scored, int conceded)
        {
            Played++;
            GoalsFor += scored;
            GoalsAgainst += conceded;
            if (scored > conceded) Won++;
            else if (scored == conceded) Drawn++;
            else Lost++;
        }
    }
}
