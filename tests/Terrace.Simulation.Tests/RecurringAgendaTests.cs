using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

/// <summary>
/// B-003a bounded repeating agenda: with the opt-in boundRecurringAgenda option, each organization has at most one undecided
/// "dues-review" and one undecided "fixture-reflection" prompt. Without it (including recurring seasons alone) nothing changes.
/// </summary>
public class RecurringAgendaTests
{
    private static readonly EventDefinitionId DuesReview = new("dues-review");
    private static readonly EventDefinitionId FixtureReflection = new("fixture-reflection");
    private static readonly EventDefinitionId[] AgendaPrompts = { DuesReview, FixtureReflection };
    private static readonly DateOnly Start = new(2026, 7, 1);

    [Fact]
    public void Five_live_years_keep_at_most_one_undecided_prompt_of_each_kind_per_organization()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var npc = world.Organizations.Keys.Single(id => id != player);
        var simulator = Bounded(world);

        for (var year = 1; year <= 5; year++)
        {
            simulator.AdvanceTo(Start.AddYears(year));
            foreach (var organization in world.Organizations.Keys)
                foreach (var prompt in AgendaPrompts)
                    Assert.True(Pending(world, organization, prompt).Count <= 1, $"{prompt.Value} for {organization.Value} in year {year}");
        }

        // Football and dues really did recur for five years.
        Assert.Equal(5, world.Seasons.Count(season => season.IsComplete));
        Assert.Equal(60, world.History.Count(item => item.Type == "FixtureResult"));
        Assert.True(IncomeRecords(world, player) > 12);

        // The player's oldest prompts are kept untouched; nothing newer was stacked on top of them.
        var dues = Assert.Single(Triggered(world, player, DuesReview));
        var reflection = Assert.Single(Triggered(world, player, FixtureReflection));
        Assert.Equal((new DateOnly(2026, 8, 1), (string?)null, (DateOnly?)null), (dues.TriggeredOn, dues.SelectedChoiceId, dues.ResolvedOn));
        Assert.Equal((new DateOnly(2026, 7, 10), (string?)null, (DateOnly?)null), (reflection.TriggeredOn, reflection.SelectedChoiceId, reflection.ResolvedOn));

        // The NPC organization still receives and decides one prompt per dues collection and per fixture, the same day.
        Assert.Equal(IncomeRecords(world, npc), Triggered(world, npc, DuesReview).Count);
        Assert.Equal(FixturesOf(world, world.Organizations[npc].ClubId), Triggered(world, npc, FixtureReflection).Count);
        Assert.All(world.TriggeredEvents.Where(item => item.OrganizationId == npc && AgendaPrompts.Contains(item.DefinitionId)),
            item => Assert.Equal(item.TriggeredOn, item.ResolvedOn));
    }

    [Fact]
    public void Organizations_are_bounded_separately_and_a_prompt_reopens_only_after_its_decision()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var npc = world.Organizations.Keys.Single(id => id != player);
        Assert.Equal(world.Organizations[player].ClubId, world.Organizations[npc].ClubId); // both react to the same fixtures
        var simulator = Bounded(world);

        simulator.AdvanceTo(new DateOnly(2026, 8, 31)); // rounds on 07-10, 07-24, 08-07, 08-21; dues on 08-01
        var reflection = Assert.Single(Pending(world, player, FixtureReflection));
        var dues = Assert.Single(Pending(world, player, DuesReview));
        Assert.Equal(new DateOnly(2026, 7, 10), reflection.TriggeredOn);
        Assert.Single(Triggered(world, player, FixtureReflection));
        // The player's undecided prompts do not hold back the other organization.
        Assert.Equal(4, Triggered(world, npc, FixtureReflection).Count);
        Assert.Empty(Pending(world, npc, FixtureReflection));
        Assert.Empty(Pending(world, npc, DuesReview));

        // Deciding the retained prompt keeps its record and lets the next fixture raise a new one.
        simulator.Execute(new ResolveEventCommand(reflection.Id, "keep-distance"));
        var decided = world.TriggeredEvents.Single(item => item.Id == reflection.Id);
        Assert.Equal((reflection.TriggeredOn, reflection.TriggeringHistoryId, "keep-distance", (DateOnly?)new DateOnly(2026, 8, 31)),
            (decided.TriggeredOn, decided.TriggeringHistoryId, decided.SelectedChoiceId, decided.ResolvedOn));

        simulator.AdvanceTo(new DateOnly(2026, 9, 4)); // round on 09-04, dues on 09-01
        var reopened = Assert.Single(Pending(world, player, FixtureReflection));
        Assert.NotEqual(reflection.Id, reopened.Id);
        Assert.Equal(new DateOnly(2026, 9, 4), reopened.TriggeredOn);
        // The undecided dues prompt from August is still the only one; September's was held back.
        Assert.Equal(dues, Assert.Single(Triggered(world, player, DuesReview)));

        simulator.Execute(new ResolveEventCommand(dues.Id, "record-only"));
        simulator.AdvanceTo(new DateOnly(2026, 10, 1));
        var nextDues = Assert.Single(Pending(world, player, DuesReview));
        Assert.Equal(new DateOnly(2026, 10, 1), nextDues.TriggeredOn);
        Assert.Equal(2, Triggered(world, player, DuesReview).Count);

        // Handing control to the other organization: the former player organization's prompts go to NPC resolution,
        // and the newly selected organization is bounded on its own.
        world.SelectOrganization(npc);
        simulator.AdvanceTo(new DateOnly(2026, 12, 1));
        Assert.Empty(Pending(world, player, DuesReview));
        Assert.Empty(Pending(world, player, FixtureReflection));
        Assert.Equal(new DateOnly(2026, 10, 2), world.TriggeredEvents.Single(item => item.Id == nextDues.Id).ResolvedOn);
        Assert.Equal(new DateOnly(2026, 12, 1), Triggered(world, player, DuesReview).Max(item => item.TriggeredOn));
        var npcDues = Assert.Single(Pending(world, npc, DuesReview));
        Assert.Equal(new DateOnly(2026, 11, 1), npcDues.TriggeredOn);
    }

    [Fact]
    public void Prompts_already_stacked_by_legacy_play_are_preserved_and_new_ones_wait_until_all_are_decided()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        new CampaignSimulator(world).AdvanceTo(new DateOnly(2026, 10, 1));
        var legacyDues = Pending(world, player, DuesReview);
        var legacyReflections = Pending(world, player, FixtureReflection);
        Assert.True(legacyDues.Count > 1);
        Assert.True(legacyReflections.Count > 1);

        var simulator = Bounded(world);
        simulator.AdvanceTo(new DateOnly(2027, 1, 1));
        // Nothing consolidated, overwritten or closed; nothing added.
        Assert.Equal(legacyDues, Triggered(world, player, DuesReview));
        Assert.Equal(legacyReflections, Triggered(world, player, FixtureReflection));

        // Deciding all but one still leaves an undecided prompt, so none is added.
        foreach (var item in legacyDues.Skip(1))
            simulator.Execute(new ResolveEventCommand(item.Id, "record-only"));
        simulator.AdvanceTo(new DateOnly(2027, 2, 1));
        Assert.Equal(legacyDues.Count, Triggered(world, player, DuesReview).Count);
        Assert.Equal(legacyDues[0], Assert.Single(Pending(world, player, DuesReview)));

        simulator.Execute(new ResolveEventCommand(legacyDues[0].Id, "keep-transparent"));
        simulator.AdvanceTo(new DateOnly(2027, 3, 1));
        var fresh = Assert.Single(Pending(world, player, DuesReview));
        Assert.Equal(new DateOnly(2027, 3, 1), fresh.TriggeredOn);
        Assert.Equal(legacyDues.Count + 1, Triggered(world, player, DuesReview).Count);
    }

    [Fact]
    public void Legacy_mode_keeps_stacking_prompts_and_live_mode_differs_only_once_the_bound_applies()
    {
        var legacy = CampaignFactory.CreateNewCampaign();
        var player = legacy.SelectedOrganizationId!.Value;
        new CampaignSimulator(legacy).AdvanceTo(Start.AddYears(5));
        Assert.Equal(IncomeRecords(legacy, player), Pending(legacy, player, DuesReview).Count);
        Assert.Equal(FixturesOf(legacy, legacy.Organizations[player].ClubId), Pending(legacy, player, FixtureReflection).Count);
        Assert.True(Pending(legacy, player, DuesReview).Count > 1);
        Assert.True(Pending(legacy, player, FixtureReflection).Count > 1);

        // Until the player's second fixture, both modes produce identical events, history and identifiers.
        var frozen = CampaignFactory.CreateNewCampaign();
        var live = CampaignFactory.CreateNewCampaign();
        var frozenSimulator = new CampaignSimulator(frozen);
        var liveSimulator = Bounded(live);
        frozenSimulator.AdvanceTo(new DateOnly(2026, 7, 23));
        liveSimulator.AdvanceTo(new DateOnly(2026, 7, 23));
        Assert.Equal(Describe(frozen.TriggeredEvents), Describe(live.TriggeredEvents));
        Assert.Equal(frozen.History.Select(item => item.Id), live.History.Select(item => item.Id));
        Assert.Equal(frozen.IdentifierSequence, live.IdentifierSequence);

        // On the second round the legacy campaign stacks a second reflection for the player; the live one does not.
        frozenSimulator.AdvanceTo(new DateOnly(2026, 7, 24));
        liveSimulator.AdvanceTo(new DateOnly(2026, 7, 24));
        Assert.Equal(2, Pending(frozen, player, FixtureReflection).Count);
        Assert.Single(Pending(live, player, FixtureReflection));
        // The other organization's prompt for the same fixture is raised and decided in both modes.
        var npc = frozen.Organizations.Keys.Single(id => id != player);
        Assert.Equal(Triggered(frozen, npc, FixtureReflection).Select(item => (item.TriggeredOn, item.SelectedChoiceId, item.ResolvedOn)),
            Triggered(live, npc, FixtureReflection).Select(item => (item.TriggeredOn, item.SelectedChoiceId, item.ResolvedOn)));
    }

    [Fact]
    public void A_standalone_recurring_league_keeps_the_unbounded_agenda_and_the_option_defaults_off()
    {
        // Recurring seasons alone: prompts still stack for the player across seasons, exactly as before B-003a.
        var standalone = CampaignFactory.CreateNewCampaign();
        var player = standalone.SelectedOrganizationId!.Value;
        new CampaignSimulator(standalone, recurringPilotSeasons: true).AdvanceTo(Start.AddYears(3));
        Assert.Equal(IncomeRecords(standalone, player), Pending(standalone, player, DuesReview).Count);
        Assert.Equal(FixturesOf(standalone, standalone.Organizations[player].ClubId), Pending(standalone, player, FixtureReflection).Count);
        Assert.True(Pending(standalone, player, FixtureReflection).Count > 6); // more than one season's worth

        // Explicitly disabling the agenda bound is identical to the default, with every other option kept.
        var explicitOff = CampaignFactory.CreateNewCampaign();
        new CampaignSimulator(explicitOff, recurringPilotSeasons: true, autonomousMatchdayPlanning: false, boundRecurringAgenda: false)
            .AdvanceTo(Start.AddYears(3));
        Assert.Equal(Describe(standalone.TriggeredEvents), Describe(explicitOff.TriggeredEvents));
        Assert.Equal(standalone.History.Select(item => item.Id), explicitOff.History.Select(item => item.Id));
        Assert.Equal(standalone.IdentifierSequence, explicitOff.IdentifierSequence);

        // The bound does not depend on recurring seasons either: on the frozen pilot calendar it still applies.
        var frozenBounded = CampaignFactory.CreateNewCampaign();
        new CampaignSimulator(frozenBounded, boundRecurringAgenda: true).AdvanceTo(new DateOnly(2026, 12, 1));
        Assert.Single(Pending(frozenBounded, player, DuesReview));
        Assert.Single(Pending(frozenBounded, player, FixtureReflection));
        Assert.Single(frozenBounded.Seasons);
    }

    private static CampaignSimulator Bounded(WorldState world) =>
        new(world, recurringPilotSeasons: true, boundRecurringAgenda: true);

    private static List<TriggeredEvent> Triggered(WorldState world, OrganizationId organization, EventDefinitionId definition) =>
        world.TriggeredEvents.Where(item => item.OrganizationId == organization && item.DefinitionId == definition).ToList();

    private static List<TriggeredEvent> Pending(WorldState world, OrganizationId organization, EventDefinitionId definition) =>
        Triggered(world, organization, definition).Where(item => item.ResolvedOn is null).ToList();

    private static int IncomeRecords(WorldState world, OrganizationId organization) =>
        world.History.Count(item => item.Type == "MembershipIncome" && item.RelatedEntityIds.Contains(organization.Value));

    private static int FixturesOf(WorldState world, ClubId club) =>
        world.History.Count(item => item.Type == "FixtureResult" && item.RelatedEntityIds.Contains(club.Value));

    private static IEnumerable<string> Describe(IEnumerable<TriggeredEvent> events) =>
        events.Select(item => $"{item.Id.Value}|{item.DefinitionId.Value}|{item.OrganizationId.Value}|{item.TriggeredOn}|"
            + $"{item.TriggeringHistoryId.Value}|{string.Join(",", item.EligibleCharacters)}|{item.SelectedChoiceId}|{item.ResolvedOn}");
}
