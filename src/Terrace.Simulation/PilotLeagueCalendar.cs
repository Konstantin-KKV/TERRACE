using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>
/// Calendar policy for recurring seasons of the repository pilot league only (pilot, reversible). No other competition recurs.
///
/// Rounds: the founding season's actual rounds (its fixtures grouped by date) are reused as they were played, with each round's
/// home and away clubs unchanged, so every season keeps every ordered pairing exactly once and every club once per round. The
/// order of the rounds is rotated by one more place each season (season n starts with founding round n mod rounds).
///
/// Dates: rounds stay fortnightly. Round 1 is placed on the usual 10 July window of the earliest year in which it falls after both
/// the previous season's final round and today. If any round date is already used by a fixture of a participating club or by a
/// national friendly, the whole season is moved later by up to <see cref="MaxShiftDays"/> days; if no shift fits, the next calendar
/// year is tried, at most <see cref="MaxYearsSkipped"/> times. Results are never copied: every generated fixture is unplayed.
/// </summary>
public static class PilotLeagueCalendar
{
    /// <summary>Same value as the application's pilot league ID; duplicated because the simulation cannot reference the factory.</summary>
    public static readonly CompetitionId CompetitionId = new(Guid.Parse("50000000-0000-0000-0000-000000000001"));
    public static readonly SeasonId FoundingSeasonId = new(Guid.Parse("51000000-0000-0000-0000-000000000001"));
    public const int ParticipantCount = 4;
    public const int WindowMonth = 7;
    public const int WindowDay = 10;
    public const int DaysBetweenRounds = 14;
    public const int MaxShiftDays = 7;
    public const int MaxYearsSkipped = 3;

    /// <summary>
    /// Season ID for the season opening in <paramref name="year"/>: 51000000-0000-0000-YYYY-000000000001. The founding season
    /// (…-0000-000000000001) keeps its ID; the year group is written in decimal digits for readability.
    /// </summary>
    public static SeasonId SeasonIdFor(int year) => new(Guid.Parse($"51000000-0000-0000-{CheckedYear(year):D4}-000000000001"));

    /// <summary>
    /// Fixture ID for slot 1..n (round order, then fixture order) of the season opening in <paramref name="year"/>, following the
    /// founding contract 40000000-0000-0000-0000-0000000000NN with the year group set: 40000000-0000-0000-YYYY-NNNNNNNNNNNN.
    /// </summary>
    public static FixtureId FixtureIdFor(int year, int slot)
    {
        if (slot < 1) throw new ArgumentOutOfRangeException(nameof(slot));
        return new(Guid.Parse($"40000000-0000-0000-{CheckedYear(year):D4}-{slot:x12}"));
    }

    private static int CheckedYear(int year) =>
        year is >= 1 and <= 9999 ? year : throw new ArgumentOutOfRangeException(nameof(year));

    /// <summary>
    /// The founding season's rounds in date order, each listing (home, away) in season fixture order; or null with a reason when the
    /// founding season is not the supported four-club double round robin.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<(ClubId Home, ClubId Away)>>? FoundingRounds(
        LeagueSeason founding, IReadOnlyList<Fixture> fixtures, out string? problem)
    {
        problem = null;
        if (founding.Id != FoundingSeasonId || founding.CompetitionId != CompetitionId)
        {
            problem = "Only the repository pilot league, from its founding season, can continue.";
            return null;
        }

        var participants = founding.Participants.ToHashSet();
        if (founding.Participants.Count != ParticipantCount || participants.Count != ParticipantCount)
        {
            problem = $"The pilot league must have exactly {ParticipantCount} distinct participants.";
            return null;
        }

        if (fixtures.Count != founding.FixtureIds.Count
            || fixtures.Any(fixture => fixture.Kind != FootballFixtureKind.Club || fixture.HomeClubId == fixture.AwayClubId
                || !participants.Contains(fixture.HomeClubId) || !participants.Contains(fixture.AwayClubId)))
        {
            problem = "The founding season contains a fixture that is not a league match between two participants.";
            return null;
        }

        var orderedPairs = fixtures.Select(fixture => (fixture.HomeClubId, fixture.AwayClubId)).ToList();
        if (orderedPairs.Count != ParticipantCount * (ParticipantCount - 1) || orderedPairs.Distinct().Count() != orderedPairs.Count)
        {
            problem = "The founding season is not a double round robin with every ordered pairing exactly once.";
            return null;
        }

        var rounds = fixtures
            .GroupBy(fixture => fixture.Date)
            .OrderBy(round => round.Key)
            .Select(round => (IReadOnlyList<(ClubId Home, ClubId Away)>)round
                .Select(fixture => (Home: fixture.HomeClubId, Away: fixture.AwayClubId)).ToList())
            .ToList();
        if (rounds.Any(round => round.Count != ParticipantCount / 2
                || round.SelectMany(pair => new[] { pair.Home, pair.Away }).Distinct().Count() != ParticipantCount))
        {
            problem = "Every founding round must have each participant play exactly once.";
            return null;
        }

        return rounds;
    }

    /// <summary>The rounds starting from index <paramref name="rotation"/> (mod round count), wrapping around.</summary>
    public static IReadOnlyList<T> Rotate<T>(IReadOnlyList<T> rounds, int rotation)
    {
        if (rounds.Count == 0) return rounds;
        var start = (int)((uint)rotation % (uint)rounds.Count);
        return rounds.Skip(start).Concat(rounds.Take(start)).ToList();
    }

    /// <summary>
    /// Fortnightly round dates whose first date is strictly after <paramref name="after"/> and none of which is
    /// <paramref name="occupied"/>; or null when no window fits within the shift and year-skip limits or the calendar ends.
    /// </summary>
    public static IReadOnlyList<DateOnly>? ScheduleRounds(int roundCount, DateOnly after, Func<DateOnly, bool> occupied)
    {
        if (roundCount < 1) return null;
        var span = (long)DaysBetweenRounds * (roundCount - 1);
        var yearsTried = 0;
        for (var year = after.Year; year <= DateOnly.MaxValue.Year; year++)
        {
            long window = new DateOnly(year, WindowMonth, WindowDay).DayNumber;
            var tried = false;
            for (var shift = 0; shift <= MaxShiftDays; shift++)
            {
                var first = window + shift;
                if (first + span > DateOnly.MaxValue.DayNumber) return null;
                if (first <= after.DayNumber) continue;
                tried = true;
                var dates = Enumerable.Range(0, roundCount)
                    .Select(round => DateOnly.FromDayNumber((int)(first + (long)round * DaysBetweenRounds)))
                    .ToList();
                if (!dates.Any(occupied)) return dates;
            }

            if (tried && ++yearsTried > MaxYearsSkipped) return null;
        }

        return null;
    }
}
