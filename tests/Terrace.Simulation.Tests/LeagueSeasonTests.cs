using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public class LeagueSeasonTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public LeagueSeasonTests(Xunit.Abstractions.ITestOutputHelper output) => _output = output;

    private static readonly ClubId RedStars = new(Guid.Parse("10000000-0000-0000-0000-000000000001"));
    private static readonly ClubId WhiteBorough = new(Guid.Parse("10000000-0000-0000-0000-000000000002"));
    private static readonly FixtureId HomeFixture = PilotFixture(1);
    private static readonly FixtureId AwayFixture = PilotFixture(2);
    private static readonly DateOnly FinalRound = new(2026, 9, 18);

    [Fact]
    public void Pilot_schedule_is_a_deterministic_paired_leg_double_round_robin_that_keeps_the_original_fixtures()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var season = Assert.Single(world.Seasons);
        Assert.Equal((CampaignFactory.PilotSeasonId, CampaignFactory.PilotLeagueId, DataProvenance.Fictional),
            (season.Id, season.CompetitionId, season.Provenance));
        Assert.Equal(4, season.Participants.Distinct().Count());
        Assert.All(season.Participants, club => Assert.Equal(DataProvenance.Fictional, world.Clubs[club].Provenance));
        Assert.Equal(Enumerable.Range(1, 12).Select(PilotFixture), season.FixtureIds);
        Assert.All(world.Fixtures, fixture => Assert.Equal(DataProvenance.Fictional, fixture.Provenance));

        // The established home/away pair keeps its IDs, clubs, and dates.
        Assert.Equal(new Fixture(HomeFixture, RedStars, WhiteBorough, new DateOnly(2026, 7, 10)) { Provenance = DataProvenance.Fictional },
            world.Fixtures.Single(fixture => fixture.Id == HomeFixture));
        Assert.Equal(new Fixture(AwayFixture, WhiteBorough, RedStars, new DateOnly(2026, 7, 24)) { Provenance = DataProvenance.Fictional },
            world.Fixtures.Single(fixture => fixture.Id == AwayFixture));

        // Every ordered pairing exactly once.
        var orderedPairs = world.Fixtures.Select(fixture => (fixture.HomeClubId, fixture.AwayClubId)).ToList();
        Assert.Equal(12, orderedPairs.Distinct().Count());
        Assert.All(orderedPairs, pair => Assert.NotEqual(pair.HomeClubId, pair.AwayClubId));
        foreach (var home in season.Participants)
        foreach (var away in season.Participants.Where(club => club != home))
            Assert.Contains((home, away), orderedPairs);

        // Six fortnightly rounds, two fixtures each, every club playing once per round, three home and three away.
        var rounds = world.Fixtures.GroupBy(fixture => fixture.Date).OrderBy(round => round.Key).ToList();
        Assert.Equal(Enumerable.Range(0, 6).Select(index => new DateOnly(2026, 7, 10).AddDays(14 * index)), rounds.Select(round => round.Key));
        Assert.Equal(FinalRound, rounds[^1].Key);
        Assert.All(rounds, round => Assert.Equal(season.Participants.OrderBy(club => club.Value),
            round.SelectMany(fixture => new[] { fixture.HomeClubId, fixture.AwayClubId }).OrderBy(club => club.Value)));
        Assert.All(season.Participants, club =>
        {
            Assert.Equal(3, world.Fixtures.Count(fixture => fixture.HomeClubId == club));
            Assert.Equal(3, world.Fixtures.Count(fixture => fixture.AwayClubId == club));
        });

        // Paired legs: each pairing's return leg is in the round immediately after its first leg.
        var roundOf = rounds.SelectMany((round, index) => round.Select(fixture => (fixture.Id, Round: index + 1))).ToDictionary(item => item.Id, item => item.Round);
        foreach (var fixture in world.Fixtures)
        {
            var returnLeg = world.Fixtures.Single(other => other.HomeClubId == fixture.AwayClubId && other.AwayClubId == fixture.HomeClubId);
            Assert.Equal(1, Math.Abs(roundOf[fixture.Id] - roundOf[returnLeg.Id]));
        }

        var simulator = new CampaignSimulator(world);
        Assert.All(world.Fixtures, fixture => Assert.Equal(roundOf[fixture.Id], simulator.SeasonRoundOf(fixture.Id)!.Value.Round));

        // Deterministic: a second campaign has the identical schedule.
        Assert.Equal(world.Fixtures, CampaignFactory.CreateNewCampaign().Fixtures);
    }

    [Fact]
    public void Original_pilot_fixtures_keep_their_deterministic_scores()
    {
        // A world shaped like the earlier two-fixture pilot (same seed, IDs, and dates) is the reference for the scores.
        var legacy = new WorldState(new DateOnly(2026, 7, 1), 2026);
        legacy.Clubs[RedStars] = new FootballClub(RedStars, "Red Stars", "Moscow");
        legacy.Clubs[WhiteBorough] = new FootballClub(WhiteBorough, "White Borough", "Saint Petersburg");
        legacy.Fixtures.Add(new Fixture(HomeFixture, RedStars, WhiteBorough, new DateOnly(2026, 7, 10)));
        legacy.Fixtures.Add(new Fixture(AwayFixture, WhiteBorough, RedStars, new DateOnly(2026, 7, 24)));
        new CampaignSimulator(legacy).AdvanceTo(new DateOnly(2026, 7, 25));

        var world = CampaignFactory.CreateNewCampaign();
        new CampaignSimulator(world).AdvanceTo(new DateOnly(2026, 7, 25));

        foreach (var id in new[] { HomeFixture, AwayFixture })
            Assert.Equal(legacy.Fixtures.Single(fixture => fixture.Id == id).Result, world.Fixtures.Single(fixture => fixture.Id == id).Result);
    }

    [Fact]
    public void Full_season_completes_exactly_once_with_linked_history_and_the_calendar_continues()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);

        var beforeFinal = simulator.AdvanceTo(FinalRound.AddDays(-1));
        Assert.Equal(0, beforeFinal.SeasonsCompleted);
        var midway = simulator.SeasonStatus(CampaignFactory.PilotSeasonId);
        Assert.Equal((5, 6, 10, 12, (DateOnly?)FinalRound), (midway.RoundsPlayed, midway.RoundsTotal, midway.FixturesPlayed, midway.FixturesTotal, midway.NextRoundDate));
        Assert.False(midway.Season.IsComplete);
        Assert.Empty(midway.Champions);
        Assert.DoesNotContain(world.History, item => item.Type == WorldState.SeasonCompletedHistoryType);
        Assert.Equal(FinalRound, simulator.NextFixtureDate());

        var finalDay = simulator.AdvanceTo(FinalRound);

        Assert.Equal((1, 2), (finalDay.SeasonsCompleted, finalDay.FixturesResolved));
        var status = simulator.SeasonStatus(CampaignFactory.PilotSeasonId);
        var season = status.Season;
        Assert.Equal(FinalRound, season.CompletedOn);
        Assert.Equal((6, 12, (DateOnly?)null), (status.RoundsPlayed, status.FixturesPlayed, status.NextRoundDate));
        Assert.NotEmpty(status.Champions);
        Assert.Equal(status.Standings.Where(row => row.Position == 1).Select(row => row.ClubId), status.Champions);

        // The standings agree with an independent tally of the 12 results.
        Assert.All(status.Standings, row =>
        {
            var games = world.Fixtures.Where(fixture => fixture.HomeClubId == row.ClubId || fixture.AwayClubId == row.ClubId)
                .Select(fixture => fixture.HomeClubId == row.ClubId
                    ? (For: fixture.Result!.Value.HomeGoals, Against: fixture.Result!.Value.AwayGoals)
                    : (For: fixture.Result!.Value.AwayGoals, Against: fixture.Result!.Value.HomeGoals))
                .ToList();
            Assert.Equal(6, row.Played);
            Assert.Equal(games.Sum(game => game.For), row.GoalsFor);
            Assert.Equal(games.Sum(game => game.Against), row.GoalsAgainst);
            Assert.Equal(games.Sum(game => game.For > game.Against ? 3 : game.For == game.Against ? 1 : 0), row.Points);
        });
        Assert.True(status.Standings.Zip(status.Standings.Skip(1)).All(pair => pair.First.Points >= pair.Second.Points));

        var completion = Assert.Single(world.History, item => item.Type == WorldState.SeasonCompletedHistoryType);
        Assert.Equal(season.CompletionHistoryId, completion.Id);
        Assert.Equal(FinalRound, completion.Date);
        Assert.Contains(season.Id.Value, completion.RelatedEntityIds);
        Assert.Contains(season.CompetitionId.Value, completion.RelatedEntityIds);
        Assert.All(status.Champions, club => Assert.Contains(club.Value, completion.RelatedEntityIds));
        foreach (var finalFixture in world.Fixtures.Where(fixture => fixture.Date == FinalRound))
        {
            Assert.Contains(finalFixture.Id.Value, completion.RelatedEntityIds);
            var result = world.History.Single(item => item.Type == "FixtureResult" && item.RelatedEntityIds.Contains(finalFixture.Id.Value));
            Assert.Contains(result.Id.Value, completion.RelatedEntityIds);
        }
        Assert.Contains(world.Clubs[status.Champions[0]].Name, completion.Description);
        Assert.Equal(DataProvenance.Simulated, completion.Provenance);

        // Supporters of participating clubs remember the outcome.
        var redStarsMembers = world.Organizations.Values.Where(organization => organization.ClubId == RedStars)
            .SelectMany(organization => organization.Members.Where(entry => WorldState.IsCurrentMember(entry.Value)).Select(entry => entry.Key))
            .ToList();
        Assert.NotEmpty(redStarsMembers);
        Assert.All(redStarsMembers, member => Assert.Contains(world.Memories, memory => memory.CharacterId == member && memory.HistoricalEventId == completion.Id));

        // Time keeps moving; the season is not repeated and no new season or fixture is created.
        Assert.Null(simulator.NextFixtureDate());
        var later = simulator.AdvanceTo(new DateOnly(2027, 7, 1));
        Assert.Equal((0, 0), (later.SeasonsCompleted, later.FixturesResolved));
        Assert.Equal(new DateOnly(2027, 7, 1), world.CurrentDate);
        Assert.Single(world.History, item => item.Type == WorldState.SeasonCompletedHistoryType);
        Assert.Equal(season, Assert.Single(world.Seasons));
        Assert.Equal(12, world.Fixtures.Count);
        Assert.True(later.TotalMembershipIncome > 0);
        Assert.Contains(world.History, item => item.Type == "MembershipIncome" && item.Date > FinalRound);
        Assert.Throws<InvalidOperationException>(() => world.RecordSeasonCompletion(season.Id, world.CurrentDate, completion.Id));
    }

    [Fact]
    public void New_league_fixtures_support_home_and_away_matchday_planning()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var simulator = new CampaignSimulator(world);
        var volgaHome = PilotFixture(5);   // Red Stars v Volga Rovers, 7 August
        var uralAway = PilotFixture(10);   // Ural Foundry v Red Stars, 18 September (final round)
        Assert.Equal(MatchdayVenue.Home, simulator.MatchdayVenueFor(player, volgaHome));
        Assert.Equal(MatchdayVenue.Away, simulator.MatchdayVenueFor(player, uralAway));
        Assert.Null(simulator.MatchdayVenueFor(player, PilotFixture(3))); // Volga Rovers v Ural Foundry: Red Stars not involved

        simulator.Execute(new ConfirmMatchdayPlanCommand(player, volgaHome, MatchdayPlanCatalog.HomeBanner));
        simulator.Execute(new ConfirmMatchdayPlanCommand(player, uralAway, MatchdayPlanCatalog.AwayRail));
        simulator.AdvanceTo(FinalRound);

        Assert.All(world.MatchdayPlans, plan => Assert.NotNull(plan.Outcome));
        Assert.Equal(new[] { new DateOnly(2026, 8, 7), FinalRound }, world.MatchdayPlans.Select(plan => plan.Outcome!.ResolvedOn).OrderBy(date => date));
        Assert.True(world.Seasons.Single().IsComplete);
    }

    [Fact]
    public void Standings_rank_by_points_then_goal_difference_then_goals_scored()
    {
        var (a, b, c, d) = Clubs();
        var byGoalDifference = Project(new[] { a, b, c, d }, (a, c, 2, 0), (b, d, 1, 0));
        Assert.Equal(new[] { a, b, d, c }, byGoalDifference.Select(row => row.ClubId));
        Assert.Equal(new StandingsCriterion?[] { StandingsCriterion.GoalDifference, StandingsCriterion.Points, StandingsCriterion.GoalDifference, null },
            byGoalDifference.Select(row => row.SeparatedFromNextBy));
        Assert.Equal(new[] { 1, 2, 3, 4 }, byGoalDifference.Select(row => row.Position));

        var byGoalsScored = Project(new[] { a, b, c, d }, (a, c, 3, 2), (b, d, 1, 0));
        Assert.Equal(new[] { a, b, c, d }, byGoalsScored.Select(row => row.ClubId));
        Assert.Equal(new StandingsCriterion?[] { StandingsCriterion.GoalsScored, StandingsCriterion.Points, StandingsCriterion.GoalsScored, null },
            byGoalsScored.Select(row => row.SeparatedFromNextBy));
        Assert.All(byGoalsScored, row => Assert.False(row.SharedPosition));
    }

    [Fact]
    public void Head_to_head_separates_clubs_level_on_points_goal_difference_and_goals_scored()
    {
        // a and b both finish on 3 points, goal difference 0, 2 goals scored; a beat b. b has the lower stable ID, so a ranking
        // above b proves head-to-head is applied before the display-only ID order.
        var (a, b, c, d) = Clubs();
        Assert.True(b.Value.CompareTo(a.Value) < 0);
        var standings = Project(new[] { a, b, c, d }, (a, b, 1, 0), (d, a, 2, 1), (b, c, 2, 1));

        Assert.Equal(new[] { d, a, b, c }, standings.Select(row => row.ClubId));
        Assert.Equal(new StandingsCriterion?[] { StandingsCriterion.GoalDifference, StandingsCriterion.HeadToHeadPoints, StandingsCriterion.Points, null },
            standings.Select(row => row.SeparatedFromNextBy));
        var (rowA, rowB) = (standings[1], standings[2]);
        Assert.Equal((rowA.Points, rowA.GoalDifference, rowA.GoalsFor), (rowB.Points, rowB.GoalDifference, rowB.GoalsFor));
        Assert.Equal((2, 3), (rowA.Position, rowB.Position));
    }

    [Fact]
    public void Clubs_level_on_every_criterion_share_a_position_listed_by_stable_id_and_unplayed_fixtures_are_ignored()
    {
        var (a, b, c, d) = Clubs();
        var unplayed = new Fixture(new FixtureId(Guid.Parse("4f000000-0000-0000-0000-0000000000ff")), a, c, new DateOnly(2026, 8, 1));
        var standings = Project(new[] { a, b, c, d }, new[] { unplayed }, (a, b, 1, 0), (b, a, 1, 0), (c, d, 0, 0));

        Assert.Equal(new[] { b, a, c, d }, standings.Select(row => row.ClubId)); // within a shared position: ascending ID
        Assert.Equal(new[] { 1, 1, 3, 3 }, standings.Select(row => row.Position));
        Assert.All(standings, row => Assert.True(row.SharedPosition));
        Assert.Equal(new StandingsCriterion?[] { StandingsCriterion.Level, StandingsCriterion.Points, StandingsCriterion.Level, null },
            standings.Select(row => row.SeparatedFromNextBy));
        Assert.Equal(new[] { 2, 2, 1, 1 }, standings.Select(row => row.Played));
        Assert.Equal(new[] { b, a }, LeagueTable.Leaders(standings));
    }

    [Fact]
    public void A_title_level_on_every_tie_break_is_recorded_as_shared()
    {
        // Two-club season whose final fixture is simulated. A probe run learns the deterministic score of that fixture; the first
        // leg is preset to the mirror score, so both clubs finish level on every criterion whatever the score is.
        var finalLegId = new FixtureId(Guid.Parse("4f000000-0000-0000-0000-000000000002"));
        var probe = TwoClubWorld(out var x, out var y);
        probe.Fixtures.Add(new Fixture(finalLegId, y, x, new DateOnly(2026, 7, 3)));
        new CampaignSimulator(probe).AdvanceTo(new DateOnly(2026, 7, 3));
        var (yGoals, xGoals) = probe.Fixtures.Single().Result!.Value;

        var world = TwoClubWorld(out x, out y);
        var firstLeg = new Fixture(new FixtureId(Guid.Parse("4f000000-0000-0000-0000-000000000001")), x, y, new DateOnly(2026, 7, 2))
        {
            Result = (yGoals, xGoals)
        };
        world.Fixtures.Add(firstLeg);
        world.Fixtures.Add(new Fixture(finalLegId, y, x, new DateOnly(2026, 7, 3)));
        var seasonId = new SeasonId(Guid.Parse("5f000000-0000-0000-0000-000000000001"));
        world.AddSeason(new LeagueSeason(seasonId, new CompetitionId(Guid.Parse("5e000000-0000-0000-0000-000000000001")), "Test League", "Tie",
            new[] { x, y }, new[] { firstLeg.Id, finalLegId }));
        var simulator = new CampaignSimulator(world);

        Assert.Equal(1, simulator.AdvanceTo(new DateOnly(2026, 7, 3)).SeasonsCompleted);

        var status = simulator.SeasonStatus(seasonId);
        Assert.Equal(new[] { x, y }.OrderBy(club => club.Value), status.Champions);
        Assert.All(status.Standings, row => Assert.Equal((1, true), (row.Position, row.SharedPosition)));
        var completion = Assert.Single(world.History, item => item.Type == WorldState.SeasonCompletedHistoryType);
        Assert.Contains("shared by", completion.Description);
        Assert.Contains(x.Value, completion.RelatedEntityIds);
        Assert.Contains(y.Value, completion.RelatedEntityIds);
    }

    [Fact]
    public void A_calendar_rejects_cross_season_collisions_atomically_and_reuses_no_stale_index()
    {
        var world = TwoClubWorld(out var x, out var y);
        var game = new Fixture(new FixtureId(Guid.NewGuid()), x, y, new DateOnly(2026, 8, 1));
        var next = new Fixture(new FixtureId(Guid.NewGuid()), y, x, new DateOnly(2027, 8, 1));
        world.Fixtures.AddRange([game, next]);
        var competition = new CompetitionId(Guid.NewGuid());
        var first = new LeagueSeason(new SeasonId(Guid.NewGuid()), competition, "League", "First", [x, y], [game.Id]);
        var second = new LeagueSeason(new SeasonId(Guid.NewGuid()), competition, "League", "Second", [x, y], [next.Id]);
        Assert.Throws<InvalidOperationException>(() => world.AddSeasons([first, second with { Id = first.Id }]));
        Assert.Throws<InvalidOperationException>(() => world.AddSeasons([first, second with { FixtureIds = first.FixtureIds }]));
        world.Fixtures.Add(game);
        Assert.Throws<InvalidOperationException>(() => world.AddSeasons([first, second]));
        Assert.Empty(world.Seasons);
        world.Fixtures.RemoveAt(2);
        world.AddSeasons([first, second]);
        Assert.Equal(new[] { first, second }, world.Seasons);
        Assert.Throws<InvalidOperationException>(() => world.AddSeason(first with { Id = new SeasonId(Guid.NewGuid()) }));
    }

    [Fact]
    public void Season_invariants_reject_inconsistent_seasons()
    {
        var world = TwoClubWorld(out var x, out var y);
        var unrelated = new ClubId(Guid.Parse("1f000000-0000-0000-0000-0000000000ff"));
        world.Clubs[unrelated] = new FootballClub(unrelated, "Fictional Unrelated", "Test City");
        var fixture = new Fixture(new FixtureId(Guid.Parse("4f000000-0000-0000-0000-000000000001")), x, y, new DateOnly(2026, 7, 2));
        var outsider = new Fixture(new FixtureId(Guid.Parse("4f000000-0000-0000-0000-000000000002")), x, unrelated, new DateOnly(2026, 7, 2));
        world.Fixtures.Add(fixture);
        world.Fixtures.Add(outsider);
        var competition = new CompetitionId(Guid.NewGuid());
        LeagueSeason Season(IReadOnlyList<FixtureId> fixtures, params ClubId[] clubs) =>
            new(new SeasonId(Guid.NewGuid()), competition, "Test League", "Invalid", clubs, fixtures);

        Assert.Throws<InvalidOperationException>(() => world.AddSeason(Season(new[] { fixture.Id }, x)));
        Assert.Throws<InvalidOperationException>(() => world.AddSeason(Season(new[] { fixture.Id }, x, x)));
        Assert.Throws<InvalidOperationException>(() => world.AddSeason(Season(Array.Empty<FixtureId>(), x, y)));
        Assert.Throws<InvalidOperationException>(() => world.AddSeason(Season(new[] { outsider.Id }, x, y)));
        Assert.Throws<InvalidOperationException>(() => world.AddSeason(Season(new[] { new FixtureId(Guid.NewGuid()) }, x, y)));
        Assert.Throws<InvalidOperationException>(() => world.AddSeason(Season(new[] { fixture.Id }, x, y) with { CompletedOn = world.CurrentDate }));
        Assert.Empty(world.Seasons);

        world.AddSeason(Season(new[] { fixture.Id }, x, y));
        Assert.Throws<InvalidOperationException>(() => world.AddSeason(Season(new[] { fixture.Id }, x, y)));
        Assert.Throws<InvalidOperationException>(() => world.RecordSeasonCompletion(world.Seasons[0].Id, world.CurrentDate, new EventId(Guid.NewGuid())));
        Assert.Single(world.Seasons);
    }

    [Fact]
    public void Headless_runs_are_deterministic_and_the_season_run_completes_the_season_once()
    {
        foreach (var mode in HeadlessCampaignRun.Modes)
            Assert.Equal(HeadlessCampaignRun.Run(mode), HeadlessCampaignRun.Run(mode));

        var season = HeadlessCampaignRun.Run("--season");
        _output.WriteLine(season); // the same text the harness prints for --season
        Assert.Contains("(--season): 2026-09-18", season);
        Assert.Contains("seasonsCompleted=1", season);
        Assert.Contains("completed 2026-09-18; champions=", season);
        Assert.Single(season.Split('\n'), line => line.StartsWith("History 2026-09-18 SeasonCompleted:", StringComparison.Ordinal));

        var month = HeadlessCampaignRun.Run("--month");
        Assert.Contains("seasonsCompleted=0", month);
        Assert.Contains("in progress; next round 2026-08-07", month);

        var year = HeadlessCampaignRun.Run("--year");
        Assert.Contains("(--year): 2027-07-01", year);
        Assert.Contains("seasonsCompleted=1", year);
        Assert.Single(year.Split('\n'), line => line.Contains(" SeasonCompleted:", StringComparison.Ordinal));

        Assert.Throws<ArgumentException>(() => HeadlessCampaignRun.Run("--decade"));
    }

    private static FixtureId PilotFixture(int number) => new(Guid.Parse($"40000000-0000-0000-0000-{number:x12}"));

    private static (ClubId A, ClubId B, ClubId C, ClubId D) Clubs() =>
        (new ClubId(Guid.Parse("1f000000-0000-0000-0000-000000000002")),
         new ClubId(Guid.Parse("1f000000-0000-0000-0000-000000000001")),
         new ClubId(Guid.Parse("1f000000-0000-0000-0000-000000000003")),
         new ClubId(Guid.Parse("1f000000-0000-0000-0000-000000000004")));

    private static IReadOnlyList<LeagueStandingRow> Project(ClubId[] clubs, params (ClubId Home, ClubId Away, int HomeGoals, int AwayGoals)[] results) =>
        Project(clubs, Array.Empty<Fixture>(), results);

    private static IReadOnlyList<LeagueStandingRow> Project(ClubId[] clubs, Fixture[] extra, params (ClubId Home, ClubId Away, int HomeGoals, int AwayGoals)[] results)
    {
        var fixtures = results
            .Select((result, index) => new Fixture(new FixtureId(Guid.Parse($"4f000000-0000-0000-0000-{index + 1:x12}")), result.Home, result.Away,
                new DateOnly(2026, 7, 10).AddDays(index)) { Result = (result.HomeGoals, result.AwayGoals) })
            .Concat(extra)
            .ToList();
        var season = new LeagueSeason(new SeasonId(Guid.NewGuid()), new CompetitionId(Guid.NewGuid()), "Test League", "Projection",
            clubs, fixtures.Select(fixture => fixture.Id).ToList());
        return LeagueTable.Project(season, fixtures);
    }

    private static WorldState TwoClubWorld(out ClubId x, out ClubId y)
    {
        var world = new WorldState(new DateOnly(2026, 7, 1), 2026);
        x = new ClubId(Guid.Parse("1f000000-0000-0000-0000-00000000000a"));
        y = new ClubId(Guid.Parse("1f000000-0000-0000-0000-00000000000b"));
        world.Clubs[x] = new FootballClub(x, "Fictional X", "Test City");
        world.Clubs[y] = new FootballClub(y, "Fictional Y", "Test City");
        return world;
    }
}
