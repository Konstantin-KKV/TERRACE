using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

/// <summary>
/// B-004 generational intake: with the opt-in generateSupporterIntake option, each generated pilot season from 2027 brings one
/// newly adult simulated supporter per participant club on its first-round day, before that day's matches are settled.
/// </summary>
public class SupporterIntakeTests
{
    private static readonly DateOnly Opening2027 = new(2027, 7, 10);
    private static readonly DateOnly Opening2028 = new(2028, 7, 10);

    private static CampaignSimulator Live(WorldState world, bool intake = true) =>
        new(world, recurringPilotSeasons: true, autonomousMatchdayPlanning: true, boundRecurringAgenda: true, generateSupporterIntake: intake);

    [Fact]
    public void Default_simulators_add_nobody_and_match_an_explicitly_disabled_intake()
    {
        var implicitOff = CampaignFactory.CreateNewCampaign();
        var explicitOff = CampaignFactory.CreateNewCampaign();
        var charactersBefore = implicitOff.Characters.Count;
        new CampaignSimulator(implicitOff, recurringPilotSeasons: true, autonomousMatchdayPlanning: true, boundRecurringAgenda: true)
            .AdvanceTo(new DateOnly(2029, 1, 1));
        Live(explicitOff, intake: false).AdvanceTo(new DateOnly(2029, 1, 1));

        Assert.Equal(charactersBefore, implicitOff.Characters.Count);
        Assert.DoesNotContain(implicitOff.History, item => item.Type == SupporterIntake.HistoryType);
        Assert.Equal(implicitOff.IdentifierSequence, explicitOff.IdentifierSequence);
        Assert.Equal(implicitOff.Fixtures, explicitOff.Fixtures);
        Assert.Equal(History(implicitOff), History(explicitOff));
    }

    [Fact]
    public void Intake_without_generated_seasons_adds_nobody()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var charactersBefore = world.Characters.Count;
        var simulator = new CampaignSimulator(world, generateSupporterIntake: true);
        simulator.AdvanceTo(new DateOnly(2028, 1, 1));

        Assert.Equal(charactersBefore, world.Characters.Count);
        Assert.Null(simulator.SupporterIntakeProblem);
    }

    [Fact]
    public void Scheduling_a_season_adds_nobody_and_its_first_round_day_adds_one_newcomer_per_participant()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = Live(world);
        var charactersBefore = world.Characters.Count;

        // The 2027 season is scheduled on 18 September 2026, but nobody arrives until its first round.
        simulator.AdvanceTo(Opening2027.AddDays(-1));
        Assert.Equal(2, world.Seasons.Count);
        Assert.Equal(charactersBefore, world.Characters.Count);

        simulator.AdvanceTo(Opening2027);
        Assert.Null(simulator.SupporterIntakeProblem);
        var season = world.Seasons[1];
        Assert.Equal(charactersBefore + season.Participants.Count, world.Characters.Count);

        for (var slot = 1; slot <= season.Participants.Count; slot++)
        {
            var id = SupporterIntake.CharacterIdFor(2027, slot);
            var newcomer = world.Characters[id];
            Assert.Equal(season.Participants[slot - 1], newcomer.ClubAffinity);
            Assert.Equal(18, newcomer.Age(Opening2027));
            Assert.Equal(DataProvenance.Simulated, newcomer.Provenance);
            Assert.Empty(newcomer.Skills);
            Assert.Null(newcomer.Locality);

            // No forced membership, relationship, belief, background, motive or memory.
            Assert.DoesNotContain(world.Organizations.Values, organization => organization.Members.ContainsKey(id));
            Assert.DoesNotContain(world.Relationships, edge => edge.From == id || edge.To == id);
            Assert.DoesNotContain(world.CharacterBeliefs, belief => belief.CharacterId == id);
            Assert.DoesNotContain(world.SupporterBackgrounds, background => background.CharacterId == id);
            Assert.DoesNotContain(world.HiddenMotives, motive => motive.HolderId == id);
            Assert.DoesNotContain(world.Memories, memory => memory.CharacterId == id);

            var history = world.History.Single(item => item.Id == SupporterIntake.HistoryIdFor(2027, slot));
            Assert.Equal((Opening2027, SupporterIntake.HistoryType, DataProvenance.Simulated), (history.Date, history.Type, history.Provenance));
            Assert.Equal(new[] { id.Value, season.Participants[slot - 1].Value, season.Id.Value }, history.RelatedEntityIds);
            Assert.Contains(newcomer.Name, history.Description);
        }

        // The arrival records precede the day's settled matches.
        var lastArrival = world.History.FindLastIndex(item => item.Type == SupporterIntake.HistoryType);
        var firstResult = world.History.FindIndex(item => item.Type == "FixtureResult" && item.Date == Opening2027);
        Assert.True(firstResult > lastArrival);
    }

    [Fact]
    public void Intake_draws_no_world_identifier_and_changes_no_match_or_record_outside_itself()
    {
        var with = CampaignFactory.CreateNewCampaign();
        var without = CampaignFactory.CreateNewCampaign();
        var target = new DateOnly(2029, 1, 1);
        Live(with).AdvanceTo(target);
        Live(without, intake: false).AdvanceTo(target);

        Assert.Equal(without.IdentifierSequence, with.IdentifierSequence);
        Assert.Equal(without.Fixtures, with.Fixtures);
        Assert.Equal(History(without), History(with).Where(entry => entry.Type != SupporterIntake.HistoryType));
        Assert.Equal(8, with.Characters.Count - without.Characters.Count); // 2027 and 2028, four clubs each
    }

    [Fact]
    public void Identifiers_are_reserved_by_year_and_slot_and_never_coincide_with_fixtures_or_the_sequence()
    {
        Assert.Equal(Guid.Parse("31000000-0000-0000-2027-000000000003"), SupporterIntake.CharacterIdFor(2027, 3).Value);
        Assert.Equal(Guid.Parse("31100000-0000-0000-2027-000000000003"), SupporterIntake.HistoryIdFor(2027, 3).Value);

        var world = CampaignFactory.CreateNewCampaign();
        Live(world).AdvanceTo(new DateOnly(2030, 1, 1));
        var intakeIds = IntakeCharacters(world).Select(character => character.Id.Value)
            .Concat(world.History.Where(item => item.Type == SupporterIntake.HistoryType).Select(item => item.Id.Value))
            .ToList();
        Assert.Equal(24, intakeIds.Count); // 2027, 2028, 2029: four characters and four records each
        Assert.Equal(intakeIds.Count, intakeIds.Distinct().Count());
        var otherIds = world.Fixtures.Select(f => f.Id.Value).Concat(world.Seasons.Select(s => s.Id.Value))
            .Concat(world.Memories.Select(m => m.Id.Value)).Concat(world.Transactions.Select(t => t.Id))
            .Concat(world.TriggeredEvents.Select(e => e.Id.Value))
            .Concat(world.History.Where(item => item.Type != SupporterIntake.HistoryType).Select(item => item.Id.Value))
            .ToHashSet();
        Assert.DoesNotContain(intakeIds, otherIds.Contains);
    }

    [Fact]
    public void Advancing_in_chunks_or_rebuilding_the_simulator_never_duplicates_and_matches_one_run()
    {
        var oneRun = CampaignFactory.CreateNewCampaign();
        Live(oneRun).AdvanceTo(new DateOnly(2028, 8, 1));

        var chunked = CampaignFactory.CreateNewCampaign();
        Live(chunked).AdvanceTo(Opening2027.AddDays(-1));
        for (var day = Opening2027; day <= Opening2027.AddDays(2); day = day.AddDays(1))
            Live(chunked).AdvanceTo(day); // a fresh simulator each day, as after a reload
        Live(chunked).AdvanceTo(Opening2027.AddDays(2)); // no day advanced
        Live(chunked).AdvanceTo(Opening2028);
        Live(chunked).AdvanceTo(new DateOnly(2028, 8, 1));

        Assert.Equal(Describe(oneRun), Describe(chunked));
        Assert.Equal(IntakeHistory(oneRun), IntakeHistory(chunked));
        Assert.Equal(8, IntakeCharacters(chunked).Count);
        Assert.Equal(8, chunked.History.Count(item => item.Type == SupporterIntake.HistoryType));
    }

    [Fact]
    public void A_world_past_the_opening_backfills_only_the_latest_started_season_with_coherent_dates()
    {
        // Before the option existed: recurring seasons, but no intake, until after the 2027 opening.
        var resumed = CampaignFactory.CreateNewCampaign();
        Live(resumed, intake: false).AdvanceTo(new DateOnly(2027, 8, 1));
        Assert.Empty(IntakeCharacters(resumed));

        var simulator = Live(resumed);
        simulator.AdvanceTo(resumed.CurrentDate); // no day advanced, nothing added
        Assert.Empty(IntakeCharacters(resumed));
        simulator.AdvanceTo(new DateOnly(2027, 8, 2));

        var reference = CampaignFactory.CreateNewCampaign();
        Live(reference).AdvanceTo(Opening2027);
        Assert.Equal(4, IntakeCharacters(resumed).Count);
        // Identity and birth follow the opening; the arrival record carries the actual arrival date.
        Assert.Equal(IntakeCharacters(reference).Select(c => (c.Id, c.BirthDate, c.ClubAffinity)),
            IntakeCharacters(resumed).Select(c => (c.Id, c.BirthDate, c.ClubAffinity)));
        Assert.All(IntakeCharacters(resumed), character => Assert.Equal(18, character.Age(Opening2027)));
        Assert.All(resumed.History.Where(item => item.Type == SupporterIntake.HistoryType),
            record => Assert.Equal(new DateOnly(2027, 8, 2), record.Date));

        // Later days, later chunks and a rebuilt simulator never add them again; the next season arrives normally.
        Live(resumed).AdvanceTo(new DateOnly(2027, 8, 3));
        Live(resumed).AdvanceTo(Opening2028);
        Assert.Equal(8, IntakeCharacters(resumed).Count);
        Assert.Equal(4, resumed.History.Count(item => item.Type == SupporterIntake.HistoryType && item.Date == Opening2028));

        // A world that passed two generated openings without intake gets only the latest one.
        var twoBehind = CampaignFactory.CreateNewCampaign();
        Live(twoBehind, intake: false).AdvanceTo(new DateOnly(2028, 8, 1));
        Live(twoBehind).AdvanceTo(new DateOnly(2028, 8, 2));
        Assert.Equal(Enumerable.Range(1, 4).Select(slot => SupporterIntake.CharacterIdFor(2028, slot)),
            IntakeCharacters(twoBehind).Select(character => character.Id));
        Assert.All(IntakeCharacters(twoBehind), character => Assert.Equal(18, character.Age(Opening2028)));
    }

    [Fact]
    public void Intake_is_independent_of_the_recurring_option_once_generated_seasons_exist()
    {
        var world = CampaignFactory.CreateNewCampaign();
        new CampaignSimulator(world, recurringPilotSeasons: true).AdvanceTo(Opening2027.AddDays(-1));
        new CampaignSimulator(world, generateSupporterIntake: true).AdvanceTo(Opening2027);
        Assert.Equal(4, IntakeCharacters(world).Count);
    }

    [Fact]
    public void Newcomers_appear_in_existing_career_and_recruitment_paths()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = Live(world);
        simulator.AdvanceTo(Opening2027);

        var newcomers = IntakeCharacters(world);
        Assert.All(newcomers, character => Assert.Contains(simulator.CareerChoices(), choice => choice.Id == character.Id));

        var selected = world.SelectedOrganizationId!.Value;
        var club = world.Organizations[selected].ClubId;
        var local = newcomers.Single(character => character.ClubAffinity == club);
        Assert.Contains(simulator.RecruitmentProspects(selected), prospect => prospect.Id == local.Id);
        Assert.Null(simulator.NominationUnavailableReason(selected, local.Id));
        Assert.All(newcomers.Where(character => character.ClubAffinity != club),
            other => Assert.DoesNotContain(simulator.RecruitmentProspects(selected), prospect => prospect.Id == other.Id));

        // The ordinary nomination path accepts them without any special handling.
        simulator.NominateCandidate(selected, local.Id);
        Assert.Equal(MembershipStatus.Candidate, world.Organizations[selected].Members[local.Id]);
        Assert.NotNull(simulator.OpenCandidacy(selected, local.Id));
        simulator.ViewCandidacy(selected, local.Id);
    }

    [Fact]
    public void Names_are_deterministic_and_avoid_repeating_existing_names()
    {
        var target = new DateOnly(2036, 1, 1);
        var world = CampaignFactory.CreateNewCampaign();
        var twin = CampaignFactory.CreateNewCampaign();
        Live(world).AdvanceTo(target);
        Live(twin).AdvanceTo(target);

        var newcomers = IntakeCharacters(world);
        Assert.Equal(36, newcomers.Count); // 2027 to 2035
        Assert.Equal(newcomers.Select(c => (c.Id, c.Name, c.BirthDate)), IntakeCharacters(twin).Select(c => (c.Id, c.Name, c.BirthDate)));
        var names = world.Characters.Values.Select(character => character.Name).ToList();
        Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(newcomers, character => Assert.Matches(@"^[A-Z][a-z]+ [A-Z][a-z]+$", character.Name));

        // A different seed draws different names or birth dates for the same reserved identifiers.
        var otherSeed = CampaignFactory.CreateNewCampaign(7);
        Live(otherSeed).AdvanceTo(Opening2027);
        Assert.Equal(IntakeCharacters(otherSeed).Select(c => c.Id), newcomers.Take(4).Select(c => c.Id));
        Assert.NotEqual(IntakeCharacters(otherSeed).Select(c => (c.Name, c.BirthDate)), newcomers.Take(4).Select(c => (c.Name, c.BirthDate)));
    }

    [Fact]
    public void The_name_policy_walks_past_taken_names_and_repeats_only_when_exhausted()
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < SupporterIntake.NameCombinations; index++)
            Assert.True(taken.Add(SupporterIntake.NameFor(0, taken)));
        Assert.Equal(SupporterIntake.NameCombinations, taken.Count);
        Assert.Contains(SupporterIntake.NameFor(0, taken), taken); // exhausted: a repeat is allowed
    }

    [Fact]
    public void Birth_dates_give_exactly_eighteen_at_opening_including_leap_days()
    {
        foreach (var opening in new[] { Opening2027, new DateOnly(2028, 2, 29), new DateOnly(2027, 1, 1), new DateOnly(2030, 12, 31) })
            foreach (var draw in new uint[] { 0, 1, 180, 364, 365, 366, uint.MaxValue })
            {
                var birth = SupporterIntake.BirthDateFor(opening, draw);
                var character = new Character(new CharacterId(Guid.NewGuid()), "Test", birth, new ClubId(Guid.NewGuid()));
                Assert.Equal(18, character.Age(opening));
            }
    }

    [Fact]
    public void A_squatted_identifier_leaves_the_world_unchanged_and_reports_a_problem()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = Live(world);
        simulator.AdvanceTo(Opening2027.AddDays(-1));
        var squatterId = SupporterIntake.CharacterIdFor(2027, 2);
        var squatter = new Character(squatterId, "Placeholder Supporter", new DateOnly(1980, 1, 1), world.Seasons[0].Participants[0])
        {
            Provenance = DataProvenance.Fictional
        };
        world.Characters[squatterId] = squatter;
        var charactersBefore = world.Characters.Count;

        simulator.AdvanceTo(Opening2027);

        Assert.NotNull(simulator.SupporterIntakeProblem);
        Assert.Equal(charactersBefore, world.Characters.Count);
        Assert.Same(squatter, world.Characters[squatterId]);
        Assert.DoesNotContain(world.History, item => item.Type == SupporterIntake.HistoryType);
    }

    private static List<Character> IntakeCharacters(WorldState world) =>
        world.Characters.Values
            .Where(character => character.Id.Value.ToString().StartsWith("31000000-", StringComparison.Ordinal))
            .OrderBy(character => character.Id.Value.ToString(), StringComparer.Ordinal)
            .ToList();

    private static List<string> Describe(WorldState world) =>
        IntakeCharacters(world).Select(c => $"{c.Id.Value}|{c.Name}|{c.BirthDate}|{c.ClubAffinity.Value}|{c.Provenance}").ToList();

    private static List<string> IntakeHistory(WorldState world) =>
        world.History.Where(item => item.Type == SupporterIntake.HistoryType)
            .Select(item => $"{item.Id.Value}|{item.Date}|{item.Description}|{string.Join(",", item.RelatedEntityIds)}").ToList();

    private static List<(EventId Id, DateOnly Date, string Type, string Description)> History(WorldState world) =>
        world.History.Select(item => (item.Id, item.Date, item.Type, item.Description)).ToList();
}
