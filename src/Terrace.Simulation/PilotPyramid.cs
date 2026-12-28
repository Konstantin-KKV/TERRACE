using Terrace.Core;

namespace Terrace.Simulation;

public static class PilotPyramid
{
    public static readonly CompetitionId SecondCompetitionId = new(Guid.Parse("50000000-0000-0000-0000-000000000002"));
    public static readonly SeasonId SecondFoundingSeasonId = new(Guid.Parse("51000000-0000-0001-0000-000000000001"));
    public const string DecisionHistoryType = DivisionAppeal.PilotDecision;

    public static bool IsEnrolled(WorldState world) => world.Seasons.Any(season =>
        season.Id == SecondFoundingSeasonId && season.CompetitionId == SecondCompetitionId);

    public static FixtureId SecondFixtureIdFor(int year, int slot)
    {
        if (year is < 0 or > 9999) throw new ArgumentOutOfRangeException(nameof(year));
        if (slot < 1) throw new ArgumentOutOfRangeException(nameof(slot));
        return new(Guid.Parse($"40000000-0000-0001-{year:D4}-{slot:x12}"));
    }

    public static SeasonId SecondSeasonIdFor(int year)
    {
        if (year is < 0 or > 9999) throw new ArgumentOutOfRangeException(nameof(year));
        return new(Guid.Parse($"51000000-0000-0001-{year:D4}-000000000001"));
    }
}

public sealed partial class CampaignSimulator
{
    private LeagueSeason? PlanNextPyramidSeasons((RegionalLeagueDefinition Upper, RegionalLeagueDefinition Lower)? regional = null)
    {
        var upperId = regional?.Upper.Competition ?? PilotLeagueCalendar.CompetitionId;
        var lowerId = regional?.Lower.Competition ?? PilotPyramid.SecondCompetitionId;
        var upper = _world.Seasons.Where(season => season.CompetitionId == upperId).ToList();
        var lower = _world.Seasons.Where(season => season.CompetitionId == lowerId).ToList();
        if (upper.Count == 0 || lower.Count == 0 || upper[0].Id != (regional?.Upper.FoundingSeason ?? PilotLeagueCalendar.FoundingSeasonId)
            || lower[0].Id != (regional?.Lower.FoundingSeason ?? PilotPyramid.SecondFoundingSeasonId))
            return Reject("The two-division campaign needs both founding seasons.");
        var upperLast = upper[^1];
        var lowerLast = lower[^1];
        if (upperLast.Name != lowerLast.Name)
            return Reject("The divisions must complete the same season before another opens.");
        if (!upperLast.IsComplete || !lowerLast.IsComplete) return null;

        var upperRounds = FoundingSlotRounds(upper[0]);
        var lowerRounds = FoundingSlotRounds(lower[0]);
        var participants = upperLast.Participants.Concat(lowerLast.Participants).ToHashSet();
        if (upperRounds is null || lowerRounds is null || upperLast.Participants.Count != 4 || lowerLast.Participants.Count != 4
            || participants.Count != 8 || participants.Any(club => !_world.Clubs.ContainsKey(club)))
            return Reject("The divisions need eight distinct clubs and valid home-and-away rounds.");

        if (regional is { } pair && (!upper[0].Participants.ToHashSet().SetEquals(pair.Upper.Clubs)
            || !lower[0].Participants.ToHashSet().SetEquals(pair.Lower.Clubs)
            || !participants.SetEquals(pair.Upper.Clubs.Concat(pair.Lower.Clubs))))
            return Reject("The Serrandian divisions must retain the eight founding clubs.");

        var upperBottom = LeagueTable.Project(upperLast, SeasonFixtures(upperLast))[^1];
        var lowerTop = LeagueTable.Project(lowerLast, SeasonFixtures(lowerLast))[0];
        var exchange = !upperBottom.SharedPosition && !lowerTop.SharedPosition;
        var nextUpper = upperLast.Participants.Select(club => exchange && club == upperBottom.ClubId ? lowerTop.ClubId : club).ToList();
        var nextLower = lowerLast.Participants.Select(club => exchange && club == lowerTop.ClubId ? upperBottom.ClubId : club).ToList();
        var after = new[] { _world.CurrentDate, upperLast.CompletedOn!.Value, lowerLast.CompletedOn!.Value }.Max();
        var occupied = _world.Fixtures.Where(fixture => fixture.Kind == FootballFixtureKind.NationalFriendly
            || participants.Contains(fixture.HomeClubId) || participants.Contains(fixture.AwayClubId)).Select(fixture => fixture.Date).ToHashSet();
        var dates = regional.HasValue ? SerrandiaCalendar.Window(after, occupied)
            : PilotLeagueCalendar.ScheduleRounds(upperRounds.Count, after, occupied.Contains);
        var inlandDates = regional.HasValue && dates is not null ? SerrandiaCalendar.InlandDates(dates[0]) : dates;
        if (dates is null || inlandDates is null) return Reject("No shared fixture window is available for both divisions.");

        var year = dates[0].Year;
        var name = year.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (upper.Concat(lower).Any(season => season.Name == name)) return Reject("A proposed division already has that season.");
        var top = PlanFixtures(PilotLeagueCalendar.Rotate(upperRounds, upper.Count), nextUpper, dates, regional is { } topDivision ? topDivision.Upper.FixtureIdFor : PilotLeagueCalendar.FixtureIdFor);
        var bottom = PlanFixtures(PilotLeagueCalendar.Rotate(lowerRounds, lower.Count), nextLower, inlandDates, regional is { } lowerDivision ? lowerDivision.Lower.FixtureIdFor : PilotPyramid.SecondFixtureIdFor);
        var firstSeason = CreateSeason(upperLast, regional?.Upper.SeasonIdFor(year) ?? PilotLeagueCalendar.SeasonIdFor(year), name, nextUpper, top);
        var secondSeason = CreateSeason(lowerLast, regional?.Lower.SeasonIdFor(year) ?? PilotPyramid.SecondSeasonIdFor(year), name, nextLower, bottom);
        var ids = top.Concat(bottom).Select(fixture => fixture.Id.Value).Append(firstSeason.Id.Value).Append(secondSeason.Id.Value).ToList();
        var used = _world.Fixtures.Select(fixture => fixture.Id.Value).Concat(_world.Seasons.Select(season => season.Id.Value))
            .Concat(_world.Seasons.Select(season => season.CompetitionId.Value)).Concat(_world.Clubs.Keys.Select(club => club.Value))
            .Concat(_world.Seasons.SelectMany(season => season.FixtureIds.Select(id => id.Value))).ToHashSet();
        if (ids.Contains(Guid.Empty) || ids.Distinct().Count() != ids.Count || ids.Any(used.Contains))
            return Reject("A proposed division or fixture identifier is already in use.");

        try
        {
            _world.AddDivisionPair(firstSeason, top, secondSeason, bottom);
        }
        catch (InvalidOperationException exception)
        {
            return Reject(exception.Message);
        }
        var related = new[] { upperLast.Id.Value, lowerLast.Id.Value, firstSeason.Id.Value, secondSeason.Id.Value,
            firstSeason.CompetitionId.Value, secondSeason.CompetitionId.Value, upperLast.CompletionHistoryId!.Value.Value,
            lowerLast.CompletionHistoryId!.Value.Value };
        var message = exchange
            ? $"{ClubName(lowerTop.ClubId)} were promoted and {ClubName(upperBottom.ClubId)} were relegated after {upperLast.Name}."
            : $"The divisions remained unchanged after {upperLast.Name} because a promotion or relegation place was shared.";
        if (exchange) related = related.Concat(new[] { lowerTop.ClubId.Value, upperBottom.ClubId.Value }).ToArray();
        AddHistory(_world.CurrentDate, regional.HasValue ? SerrandiaPyramid.DecisionHistoryType : PilotPyramid.DecisionHistoryType, message, related);
        SetProblem(null);
        return firstSeason;

        LeagueSeason? Reject(string reason)
        {
            SetProblem(reason);
            return null;
        }

        void SetProblem(string? reason)
        {
            if (regional is null) PilotSeasonPlanningProblem = reason;
            else
            {
                _regionalSeasonPlanningProblems[upperId] = reason;
                _regionalSeasonPlanningProblems[lowerId] = reason;
            }
        }
    }

    private IReadOnlyList<IReadOnlyList<(int Home, int Away)>>? FoundingSlotRounds(LeagueSeason founding)
    {
        var fixtures = SeasonFixtures(founding);
        if (founding.Participants.Count != 4 || fixtures.Count != 12 || fixtures.Any(fixture => fixture.Kind != FootballFixtureKind.Club))
            return null;
        var slots = founding.Participants.Select((club, index) => (club, index)).ToDictionary(entry => entry.club, entry => entry.index);
        if (fixtures.Any(fixture => !slots.ContainsKey(fixture.HomeClubId) || !slots.ContainsKey(fixture.AwayClubId)
            || fixture.HomeClubId == fixture.AwayClubId)
            || fixtures.Select(fixture => (fixture.HomeClubId, fixture.AwayClubId)).Distinct().Count() != 12) return null;
        var rounds = fixtures.GroupBy(fixture => fixture.Date).OrderBy(round => round.Key).ToList();
        if (rounds.Count != 6 || rounds.Any(round => round.Count() != 2
            || round.SelectMany(fixture => new[] { fixture.HomeClubId, fixture.AwayClubId }).Distinct().Count() != 4)) return null;
        return rounds.Select(round => (IReadOnlyList<(int, int)>)round.Select(fixture =>
            (slots[fixture.HomeClubId], slots[fixture.AwayClubId])).ToList()).ToList();
    }

    private static List<Fixture> PlanFixtures(IReadOnlyList<IReadOnlyList<(int Home, int Away)>> rounds,
        IReadOnlyList<ClubId> clubs, IReadOnlyList<DateOnly> dates, Func<int, int, FixtureId> makeId)
    {
        var fixtures = new List<Fixture>();
        for (var index = 0; index < rounds.Count; index++)
            foreach (var (home, away) in rounds[index])
                fixtures.Add(new Fixture(makeId(dates[0].Year, fixtures.Count + 1), clubs[home], clubs[away], dates[index])
                { Kind = FootballFixtureKind.Club, Provenance = DataProvenance.Simulated });
        return fixtures;
    }

    private static LeagueSeason CreateSeason(LeagueSeason previous, SeasonId id, string name, IReadOnlyList<ClubId> participants,
        IReadOnlyList<Fixture> fixtures) => new(id, previous.CompetitionId, previous.CompetitionName, name, participants,
        fixtures.Select(fixture => fixture.Id).ToList()) { Provenance = DataProvenance.Simulated };
}
