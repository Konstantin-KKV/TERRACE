using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public class RecurringPilotSeasonTests
{
    private static readonly DateOnly FinalRound = new(2026, 9, 18);
    private static readonly DateOnly NextWindow = new(2027, 7, 10);

    [Fact]
    public void Calendar_constants_match_the_repository_pilot_league()
    {
        Assert.Equal(CampaignFactory.PilotLeagueId, PilotLeagueCalendar.CompetitionId);
        Assert.Equal(CampaignFactory.PilotSeasonId, PilotLeagueCalendar.FoundingSeasonId);
        Assert.Equal(CampaignFactory.PilotDaysBetweenRounds, PilotLeagueCalendar.DaysBetweenRounds);
        Assert.Equal((CampaignFactory.PilotFirstRoundDate.Month, CampaignFactory.PilotFirstRoundDate.Day),
            (PilotLeagueCalendar.WindowMonth, PilotLeagueCalendar.WindowDay));
    }

    [Fact]
    public void Default_simulator_never_schedules_another_season_and_matches_an_explicitly_disabled_one()
    {
        var implicitOff = CampaignFactory.CreateNewCampaign();
        var explicitOff = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(implicitOff);
        simulator.AdvanceTo(new DateOnly(2028, 1, 1));
        new CampaignSimulator(explicitOff, recurringPilotSeasons: false).AdvanceTo(new DateOnly(2028, 1, 1));

        Assert.Single(implicitOff.Seasons);
        Assert.Equal(12, implicitOff.Fixtures.Count);
        Assert.Null(simulator.NextFixtureDate());
        Assert.Null(simulator.PilotSeasonPlanningProblem);
        Assert.Equal(implicitOff.Fixtures, explicitOff.Fixtures);
        Assert.Equal(implicitOff.History.Select(item => (item.Id, item.Type, item.Description)),
            explicitOff.History.Select(item => (item.Id, item.Type, item.Description)));
        Assert.Equal(implicitOff.IdentifierSequence, explicitOff.IdentifierSequence);
    }

    [Fact]
    public void Next_season_is_planned_on_the_final_result_day_with_unplayed_distinct_fixtures()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world, recurringPilotSeasons: true);

        simulator.AdvanceTo(FinalRound.AddDays(-1));
        Assert.Single(world.Seasons);

        var result = simulator.AdvanceTo(FinalRound);
        Assert.Equal(1, result.SeasonsCompleted);
        Assert.Equal(2, world.Seasons.Count);
        Assert.Null(simulator.PilotSeasonPlanningProblem);

        var founding = world.Seasons[0];
        var next = world.Seasons[1];
        Assert.True(founding.IsComplete);
        Assert.False(next.IsComplete);
        Assert.Equal((PilotLeagueCalendar.CompetitionId, founding.CompetitionName, "2027", DataProvenance.Simulated),
            (next.CompetitionId, next.CompetitionName, next.Name, next.Provenance));
        Assert.Equal(founding.Participants, next.Participants);
        Assert.Equal(NextWindow, simulator.NextFixtureDate());

        var nextFixtures = next.FixtureIds.Select(id => world.Fixtures.Single(fixture => fixture.Id == id)).ToList();
        Assert.Equal(12, nextFixtures.Count);
        Assert.All(nextFixtures, fixture =>
        {
            Assert.Null(fixture.Result);
            Assert.Equal(FootballFixtureKind.Club, fixture.Kind);
            Assert.Equal(DataProvenance.Simulated, fixture.Provenance);
            Assert.Null(fixture.VenueId);
        });
        Assert.Empty(next.FixtureIds.Intersect(founding.FixtureIds));
        Assert.Equal(world.Fixtures.Count, world.Fixtures.Select(fixture => fixture.Id).Distinct().Count());
        Assert.DoesNotContain(next.Id, world.Seasons.Take(1).Select(season => season.Id));

        var status = simulator.SeasonStatus(next.Id);
        Assert.Equal((0, 6, 0, 12, (DateOnly?)NextWindow, NextWindow.AddDays(70)),
            (status.RoundsPlayed, status.RoundsTotal, status.FixturesPlayed, status.FixturesTotal, status.NextRoundDate, status.FinalRoundDate));
        Assert.Empty(status.Champions);
        Assert.Equal((next, 1), simulator.SeasonRoundOf(next.FixtureIds[0])!.Value);
    }

    [Fact]
    public void Several_seasons_follow_deterministically_with_rotated_rounds_and_a_preserved_first_season()
    {
        var target = new DateOnly(2030, 1, 1);
        var world = CampaignFactory.CreateNewCampaign();
        var twin = CampaignFactory.CreateNewCampaign();
        var reference = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world, recurringPilotSeasons: true);
        var result = simulator.AdvanceTo(target);
        new CampaignSimulator(twin, recurringPilotSeasons: true).AdvanceTo(target);
        new CampaignSimulator(reference).AdvanceTo(target);

        // 2026, 2027, 2028 and 2029 are complete; 2030 is scheduled.
        Assert.Equal(4, result.SeasonsCompleted);
        Assert.Equal(new[] { "2026", "2027", "2028", "2029", "2030" }, world.Seasons.Select(season => season.Name));
        Assert.Equal(new[] { true, true, true, true, false }, world.Seasons.Select(season => season.IsComplete));
        Assert.Equal(4, world.History.Count(item => item.Type == WorldState.SeasonCompletedHistoryType));

        // Deterministic: an identical campaign produces the identical seasons, fixtures, results and identifiers.
        Assert.Equal(Describe(world), Describe(twin));
        Assert.Equal(world.Fixtures, twin.Fixtures);
        Assert.Equal(world.IdentifierSequence, twin.IdentifierSequence);

        // The first season, its fixtures and its completion record are what they would be without recurring seasons.
        Assert.Equal(Describe(reference).Single(), Describe(world).First());
        Assert.Equal(reference.Fixtures, world.Fixtures.Take(12));
        var expectedRecord = reference.History.Single(item => item.Type == WorldState.SeasonCompletedHistoryType);
        var actualRecord = world.History.First(item => item.Type == WorldState.SeasonCompletedHistoryType);
        // HistoricalEvent equality compares RelatedEntityIds by reference, so compare scalars and the ID sequence separately.
        Assert.Equal((expectedRecord.Id, expectedRecord.Date, expectedRecord.Type, expectedRecord.Description, expectedRecord.Provenance),
            (actualRecord.Id, actualRecord.Date, actualRecord.Type, actualRecord.Description, actualRecord.Provenance));
        Assert.True(expectedRecord.RelatedEntityIds.SequenceEqual(actualRecord.RelatedEntityIds));

        var foundingRounds = Rounds(world, world.Seasons[0]);
        IReadOnlyList<(ClubId, ClubId)[]>? previousRounds = null;
        for (var index = 1; index < world.Seasons.Count; index++)
        {
            var season = world.Seasons[index];
            var fixtures = season.FixtureIds.Select(id => world.Fixtures.Single(fixture => fixture.Id == id)).ToList();
            var opening = new DateOnly(2026 + index, 7, 10);
            Assert.Equal(Enumerable.Range(0, 6).Select(round => opening.AddDays(14 * round)), fixtures.Select(f => f.Date).Distinct());

            // Same participants and ordered pairings (home/away kept), with the round order rotated by the season number.
            var rounds = Rounds(world, season);
            Assert.Equal(PilotLeagueCalendar.Rotate(foundingRounds, index), rounds);
            Assert.Equal(12, fixtures.Select(f => (f.HomeClubId, f.AwayClubId)).Distinct().Count());
            Assert.All(season.Participants, club =>
            {
                Assert.Equal(3, fixtures.Count(f => f.HomeClubId == club));
                Assert.Equal(3, fixtures.Count(f => f.AwayClubId == club));
            });
            if (previousRounds is not null) Assert.NotEqual(previousRounds, rounds);
            previousRounds = rounds;
        }

        // No identifier is reused across seasons or fixtures.
        var ids = world.Fixtures.Select(f => f.Id.Value).Concat(world.Seasons.Select(s => s.Id.Value)).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void A_completed_season_from_before_recurring_seasons_resumes_on_the_first_day_advanced()
    {
        var world = CampaignFactory.CreateNewCampaign();
        new CampaignSimulator(world).AdvanceTo(new DateOnly(2026, 12, 1));
        Assert.Single(world.Seasons);

        var simulator = new CampaignSimulator(world, recurringPilotSeasons: true);
        simulator.AdvanceTo(world.CurrentDate); // no day advanced, nothing planned
        Assert.Single(world.Seasons);

        simulator.AdvanceTo(new DateOnly(2026, 12, 2));
        Assert.Equal(2, world.Seasons.Count);
        Assert.Equal(NextWindow, simulator.NextFixtureDate());

        // Same dates and pairings as a campaign that had recurring seasons from the start.
        var always = CampaignFactory.CreateNewCampaign();
        new CampaignSimulator(always, recurringPilotSeasons: true).AdvanceTo(new DateOnly(2026, 12, 2));
        Assert.Equal(Rounds(always, always.Seasons[1]), Rounds(world, world.Seasons[1]));
        Assert.Equal(Dates(always, always.Seasons[1]), Dates(world, world.Seasons[1]));

        // Further days never add another season while it is unplayed.
        simulator.AdvanceTo(new DateOnly(2027, 7, 1));
        Assert.Equal(2, world.Seasons.Count);
    }

    [Fact]
    public void A_save_resumed_after_the_usual_window_starts_the_following_year()
    {
        var world = CampaignFactory.CreateNewCampaign();
        new CampaignSimulator(world).AdvanceTo(new DateOnly(2027, 8, 1));

        new CampaignSimulator(world, recurringPilotSeasons: true).AdvanceTo(new DateOnly(2027, 8, 2));

        Assert.Equal("2028", world.Seasons[1].Name);
        Assert.Equal(new DateOnly(2028, 7, 10), Dates(world, world.Seasons[1])[0]);
    }

    [Fact]
    public void Dates_used_by_participants_or_national_friendlies_shift_the_season()
    {
        var participantClash = CampaignFactory.CreateNewCampaign();
        var participant = participantClash.Seasons[0].Participants[2];
        var other = participantClash.Seasons[0].Participants[3];
        participantClash.Fixtures.Add(new Fixture(new FixtureId(Guid.Parse("4f000000-0000-0000-0000-000000000001")), participant, other,
            NextWindow.AddDays(28)));
        new CampaignSimulator(participantClash, recurringPilotSeasons: true).AdvanceTo(FinalRound);
        Assert.Equal(NextWindow.AddDays(1), Dates(participantClash, participantClash.Seasons[1])[0]);

        var nationalClash = CampaignFactory.CreateNewCampaign();
        var (home, away) = AddOutsideClubs(nationalClash);
        nationalClash.Fixtures.Add(new Fixture(new FixtureId(Guid.Parse("4f000000-0000-0000-0000-000000000002")), home, away, NextWindow)
        {
            Kind = FootballFixtureKind.NationalFriendly
        });
        // A club fixture between non-participants does not block a date.
        nationalClash.Fixtures.Add(new Fixture(new FixtureId(Guid.Parse("4f000000-0000-0000-0000-000000000003")), home, away, NextWindow.AddDays(1)));
        new CampaignSimulator(nationalClash, recurringPilotSeasons: true).AdvanceTo(FinalRound);
        Assert.Equal(NextWindow.AddDays(1), Dates(nationalClash, nationalClash.Seasons[1])[0]);
    }

    [Fact]
    public void A_fully_occupied_window_skips_to_the_next_year_within_the_limit()
    {
        var world = CampaignFactory.CreateNewCampaign();
        BlockWindows(world, 2027);
        new CampaignSimulator(world, recurringPilotSeasons: true).AdvanceTo(FinalRound);

        Assert.Equal("2028", world.Seasons[1].Name);
        Assert.Equal(new DateOnly(2028, 7, 10), Dates(world, world.Seasons[1])[0]);
    }

    [Fact]
    public void When_no_window_fits_nothing_is_added_and_identifiers_are_untouched()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var reference = CampaignFactory.CreateNewCampaign();
        BlockWindows(world, 2027, 2028, 2029, 2030);
        BlockWindows(reference, 2027, 2028, 2029, 2030);

        var simulator = new CampaignSimulator(world, recurringPilotSeasons: true);
        simulator.AdvanceTo(FinalRound.AddDays(1));
        new CampaignSimulator(reference).AdvanceTo(FinalRound.AddDays(1));

        Assert.Single(world.Seasons);
        Assert.NotNull(simulator.PilotSeasonPlanningProblem);
        Assert.Equal(reference.Fixtures, world.Fixtures);
        Assert.Equal(reference.IdentifierSequence, world.IdentifierSequence);
    }

    [Fact]
    public void Colliding_generated_identifiers_are_rejected_atomically()
    {
        // The actual reserved identifiers of the 2027 season: its season ID (squatted by a fixture) and its sixth fixture slot.
        Assert.Equal(Guid.Parse("51000000-0000-0000-2027-000000000001"), PilotLeagueCalendar.SeasonIdFor(2027).Value);
        Assert.Equal(Guid.Parse("40000000-0000-0000-2027-000000000006"), PilotLeagueCalendar.FixtureIdFor(2027, 6).Value);
        foreach (var collidingId in new[] { PilotLeagueCalendar.SeasonIdFor(2027).Value, PilotLeagueCalendar.FixtureIdFor(2027, 6).Value })
        {
            var world = CampaignFactory.CreateNewCampaign();
            var reference = CampaignFactory.CreateNewCampaign();
            var (home, away) = AddOutsideClubs(world);
            AddOutsideClubs(reference);
            var squatter = new Fixture(new FixtureId(collidingId), home, away, new DateOnly(2040, 1, 1));
            world.Fixtures.Add(squatter);
            reference.Fixtures.Add(squatter);

            var simulator = new CampaignSimulator(world, recurringPilotSeasons: true);
            simulator.AdvanceTo(FinalRound);
            new CampaignSimulator(reference).AdvanceTo(FinalRound);

            Assert.Single(world.Seasons);
            Assert.Contains("identifier", simulator.PilotSeasonPlanningProblem);
            Assert.Equal(reference.Fixtures, world.Fixtures);
            Assert.Equal(reference.IdentifierSequence, world.IdentifierSequence);
        }
    }

    [Fact]
    public void Generated_identifiers_and_scores_do_not_depend_on_unrelated_ledger_activity()
    {
        var quiet = CampaignFactory.CreateNewCampaign();
        var busy = CampaignFactory.CreateNewCampaign();
        var quietSimulator = new CampaignSimulator(quiet, recurringPilotSeasons: true);
        var busySimulator = new CampaignSimulator(busy, recurringPilotSeasons: true);

        // Unrelated purchases draw world identifiers (transactions, history, memories) before the season is planned.
        var spender = busy.Organizations.Values.OrderBy(item => item.Id.Value).First().Id;
        busySimulator.Spend(spender, 5m, "Flask of tea");
        busySimulator.AdvanceTo(new DateOnly(2026, 8, 1));
        busySimulator.Spend(spender, 7m, "Stand paint");
        quietSimulator.AdvanceTo(new DateOnly(2026, 8, 1));
        Assert.NotEqual(quiet.IdentifierSequence, busy.IdentifierSequence);

        var target = new DateOnly(2028, 1, 1);
        quietSimulator.AdvanceTo(target);
        busySimulator.AdvanceTo(target);

        Assert.Equal(quiet.Seasons.Select(season => season.Id), busy.Seasons.Select(season => season.Id));
        Assert.Equal(PilotLeagueCalendar.SeasonIdFor(2027), quiet.Seasons[1].Id);
        Assert.Equal(Enumerable.Range(1, 12).Select(slot => PilotLeagueCalendar.FixtureIdFor(2027, slot)), quiet.Seasons[1].FixtureIds);
        foreach (var season in quiet.Seasons.Skip(1))
        {
            Assert.Equal(season.FixtureIds, busy.Seasons.Single(item => item.Id == season.Id).FixtureIds);
            foreach (var id in season.FixtureIds)
                Assert.Equal(quiet.Fixtures.Single(f => f.Id == id), busy.Fixtures.Single(f => f.Id == id)); // dates, clubs and scores
        }
        Assert.All(quiet.Seasons[1].FixtureIds, id => Assert.NotNull(quiet.Fixtures.Single(f => f.Id == id).Result));
    }

    [Fact]
    public void Only_the_founding_four_club_pilot_season_is_accepted()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var founding = world.Seasons[0];
        var fixtures = founding.FixtureIds.Select(id => world.Fixtures.Single(fixture => fixture.Id == id)).ToList();

        Assert.NotNull(PilotLeagueCalendar.FoundingRounds(founding, fixtures, out var none));
        Assert.Null(none);

        Assert.Null(PilotLeagueCalendar.FoundingRounds(founding with { Id = new SeasonId(Guid.NewGuid()) }, fixtures, out var otherSeason));
        Assert.NotNull(otherSeason);
        Assert.Null(PilotLeagueCalendar.FoundingRounds(founding with { CompetitionId = new CompetitionId(Guid.NewGuid()) }, fixtures, out var otherCompetition));
        Assert.NotNull(otherCompetition);
        Assert.Null(PilotLeagueCalendar.FoundingRounds(founding with { Participants = founding.Participants.Take(3).ToList() }, fixtures, out var threeClubs));
        Assert.NotNull(threeClubs);
        Assert.Null(PilotLeagueCalendar.FoundingRounds(founding, fixtures.Take(11).ToList(), out var missingFixture));
        Assert.NotNull(missingFixture);
        var duplicated = fixtures.Take(11).Append(fixtures[0] with { Id = new FixtureId(Guid.NewGuid()) }).ToList();
        Assert.Null(PilotLeagueCalendar.FoundingRounds(founding, duplicated, out var duplicatePairing));
        Assert.NotNull(duplicatePairing);
    }

    [Fact]
    public void Round_dates_respect_the_end_of_the_calendar()
    {
        var lastYear = PilotLeagueCalendar.ScheduleRounds(6, new DateOnly(9999, 6, 1), _ => false);
        Assert.Equal(new DateOnly(9999, 9, 18), lastYear![^1]);
        Assert.Null(PilotLeagueCalendar.ScheduleRounds(6, new DateOnly(9999, 8, 1), _ => false));
        Assert.Null(PilotLeagueCalendar.ScheduleRounds(1000, new DateOnly(9990, 1, 1), _ => false));
        Assert.Null(PilotLeagueCalendar.ScheduleRounds(0, new DateOnly(2027, 1, 1), _ => false));
        // The first round is strictly after the given day.
        Assert.Equal(new DateOnly(2027, 7, 11), PilotLeagueCalendar.ScheduleRounds(6, NextWindow, _ => false)![0]);
    }

    private static void BlockWindows(WorldState world, params int[] years)
    {
        var participant = world.Seasons[0].Participants[0];
        var opponent = world.Seasons[0].Participants[1];
        var number = 0;
        foreach (var year in years)
            for (var day = 0; day <= PilotLeagueCalendar.MaxShiftDays; day++)
                world.Fixtures.Add(new Fixture(new FixtureId(Guid.Parse($"4e000000-0000-0000-0000-{++number:x12}")), participant, opponent,
                    new DateOnly(year, 7, 10).AddDays(day)));
    }

    private static (ClubId Home, ClubId Away) AddOutsideClubs(WorldState world)
    {
        var home = new ClubId(Guid.Parse("1f000000-0000-0000-0000-000000000001"));
        var away = new ClubId(Guid.Parse("1f000000-0000-0000-0000-000000000002"));
        world.Clubs[home] = new FootballClub(home, "Outside Home", "Elsewhere");
        world.Clubs[away] = new FootballClub(away, "Outside Away", "Elsewhere");
        return (home, away);
    }

    private static List<(ClubId, ClubId)[]> Rounds(WorldState world, LeagueSeason season) =>
        season.FixtureIds.Select(id => world.Fixtures.Single(fixture => fixture.Id == id))
            .GroupBy(fixture => fixture.Date)
            .OrderBy(round => round.Key)
            .Select(round => round.Select(fixture => (fixture.HomeClubId, fixture.AwayClubId)).ToArray())
            .ToList();

    private static List<DateOnly> Dates(WorldState world, LeagueSeason season) =>
        season.FixtureIds.Select(id => world.Fixtures.Single(fixture => fixture.Id == id).Date).Distinct().OrderBy(date => date).ToList();

    private static List<string> Describe(WorldState world) =>
        world.Seasons.Select(season => $"{season.Id.Value}|{season.CompetitionId.Value}|{season.CompetitionName}|{season.Name}|"
            + $"{string.Join(",", season.Participants.Select(club => club.Value))}|{string.Join(",", season.FixtureIds.Select(id => id.Value))}|"
            + $"{season.Provenance}|{season.CompletedOn}|{season.CompletionHistoryId?.Value}").ToList();
}
