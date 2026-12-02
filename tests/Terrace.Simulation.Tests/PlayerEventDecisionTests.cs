using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public class PlayerEventDecisionTests
{
    private static readonly EventDefinitionId FixtureReflection = new("fixture-reflection");

    [Fact]
    public void Selected_organization_events_stay_pending_while_npc_events_resolve_deterministically()
    {
        var first = CampaignFactory.CreateNewCampaign();
        var second = CampaignFactory.CreateNewCampaign();
        var player = first.SelectedOrganizationId!.Value;
        var firstSimulator = new CampaignSimulator(first);

        firstSimulator.AdvanceTo(new DateOnly(2026, 8, 1));
        new CampaignSimulator(second).AdvanceTo(new DateOnly(2026, 8, 1));

        Assert.True(firstSimulator.IsPlayerControlled(player));
        var pending = firstSimulator.PendingPlayerEvents();
        Assert.Equal(new[] { "fixture-reflection", "fixture-reflection", "dues-review" },
            pending.Select(item => item.DefinitionId.Value));
        Assert.All(pending, item =>
        {
            Assert.Equal(player, item.OrganizationId);
            Assert.Null(item.SelectedChoiceId);
            Assert.Null(item.ResolvedOn);
        });

        var npcEvents = first.TriggeredEvents.Where(item => item.OrganizationId != player).ToList();
        Assert.Equal(3, npcEvents.Count);
        Assert.All(npcEvents, item =>
        {
            Assert.NotNull(item.ResolvedOn);
            Assert.Equal(item.TriggeredOn, item.ResolvedOn);
            Assert.False(firstSimulator.IsPlayerControlled(item.OrganizationId));
        });

        Assert.Equal(Describe(first.TriggeredEvents), Describe(second.TriggeredEvents));
        Assert.Equal(first.History.Select(item => item.Id), second.History.Select(item => item.Id));
        Assert.Equal(first.Relationships, second.Relationships);
    }

    [Fact]
    public void Switching_player_organization_hands_its_pending_events_to_npc_resolution_on_next_advance()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var original = world.SelectedOrganizationId!.Value;
        var other = world.Organizations.Keys.Single(id => id != original);
        var simulator = new CampaignSimulator(world);
        simulator.AdvanceTo(new DateOnly(2026, 7, 10));
        var originalPending = Assert.Single(simulator.PendingPlayerEvents());

        world.SelectOrganization(other);

        Assert.Empty(simulator.PendingPlayerEvents());
        Assert.Null(world.TriggeredEvents.Single(item => item.Id == originalPending.Id).ResolvedOn);

        simulator.AdvanceTo(new DateOnly(2026, 7, 11));

        var handedOff = world.TriggeredEvents.Single(item => item.Id == originalPending.Id);
        Assert.Equal(new DateOnly(2026, 7, 11), handedOff.ResolvedOn);
        Assert.Equal("share-support", handedOff.SelectedChoiceId);
    }

    [Fact]
    public void Unaffordable_player_choice_is_rejected_and_preserves_pending_event_and_campaign_state()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var levyId = new EventDefinitionId("test-fixture-levy");
        // Fictional test-only definition. The affordable choice is listed first so NPC organizations resolve safely.
        world.EventDefinitions[levyId] = new EventDefinition(levyId, "A fictional travel levy",
            EventTriggerKind.FixtureResolved, EventEligibilityKind.OrganizationMembers,
            new[]
            {
                new EventChoice("decline", "Decline the levy", Array.Empty<EventEffect>()),
                new EventChoice("pay-levy", "Pay the levy", new[]
                {
                    new EventEffect(EventEffectKind.RelationshipChange, 10, 10),
                    new EventEffect(EventEffectKind.LeadershipConfidence, ConfidenceDelta: -20),
                    new EventEffect(EventEffectKind.OrganizationFinance, FinancialDelta: -5000m)
                })
            }, Repeatable: true);
        var simulator = new CampaignSimulator(world);
        simulator.AdvanceTo(new DateOnly(2026, 7, 10));
        var levy = Assert.Single(simulator.PendingPlayerEvents(), item => item.DefinitionId == levyId);

        var cash = world.Organizations.ToDictionary(pair => pair.Key, pair => pair.Value.Cash);
        var confidence = world.Organizations[player].LeadershipConfidence;
        var triggered = world.TriggeredEvents.ToList();
        var history = world.History.Select(item => item.Id).ToList();
        var memories = world.Memories.ToList();
        var relationships = world.Relationships.ToList();
        var transactions = world.Transactions.ToList();
        var sequence = world.IdentifierSequence;

        Assert.Throws<InvalidOperationException>(() => simulator.Execute(new ResolveEventCommand(levy.Id, "pay-levy")));

        Assert.Equal(cash, world.Organizations.ToDictionary(pair => pair.Key, pair => pair.Value.Cash));
        Assert.Equal(confidence, world.Organizations[player].LeadershipConfidence);
        Assert.Equal(triggered, world.TriggeredEvents);
        Assert.Equal(history, world.History.Select(item => item.Id));
        Assert.Equal(memories, world.Memories);
        Assert.Equal(relationships, world.Relationships);
        Assert.Equal(transactions, world.Transactions);
        Assert.Equal(sequence, world.IdentifierSequence);
        Assert.Contains(simulator.PendingPlayerEvents(), item => item.Id == levy.Id);

        simulator.Execute(new ResolveEventCommand(levy.Id, "decline"));

        Assert.Equal("decline", world.TriggeredEvents.Single(item => item.Id == levy.Id).SelectedChoiceId);
        Assert.DoesNotContain(simulator.PendingPlayerEvents(), item => item.Id == levy.Id);
    }

    [Fact]
    public void Player_choice_for_unknown_option_is_rejected_and_event_stays_pending()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.AdvanceTo(new DateOnly(2026, 7, 10));
        var pending = Assert.Single(simulator.PendingPlayerEvents());
        Assert.Equal(FixtureReflection, pending.DefinitionId);
        var sequence = world.IdentifierSequence;

        Assert.Throws<ArgumentException>(() => simulator.Execute(new ResolveEventCommand(pending.Id, "not-a-choice")));

        Assert.Equal(sequence, world.IdentifierSequence);
        Assert.Equal(pending, Assert.Single(simulator.PendingPlayerEvents()));
    }

    private static IEnumerable<string> Describe(IEnumerable<TriggeredEvent> events) =>
        events.Select(item => $"{item.Id.Value}|{item.DefinitionId.Value}|{item.OrganizationId.Value}|{item.TriggeredOn}|"
            + $"{item.TriggeringHistoryId.Value}|{string.Join(",", item.EligibleCharacters)}|{item.SelectedChoiceId}|{item.ResolvedOn}");
}
