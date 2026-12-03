using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public class LeadershipSuccessionTests
{
    private static readonly EventDefinitionId LeadershipCrisis = new("leadership-crisis");

    // Pilot roster: North Stand (player) = Mikhail (Active, leader), Aida (Regular).
    // Railway Terrace (NPC) = Pavel (Organizer, leader), Elena (Active).
    private static (WorldState World, CampaignSimulator Simulator, Organization North, Organization Railway) Pilot()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var north = world.Organizations[world.SelectedOrganizationId!.Value];
        var railway = world.Organizations.Values.Single(o => o.Id != north.Id);
        return (world, new CampaignSimulator(world), north, railway);
    }

    private static CharacterId Member(Organization organization, MembershipStatus status) =>
        organization.Members.Single(entry => entry.Value == status).Key;

    [Fact]
    public void Inactive_leader_vacates_office_and_npc_policy_appoints_an_eligible_successor()
    {
        var (world, simulator, _, railway) = Pilot();
        var pavel = railway.LeaderId!.Value;
        var elena = Member(railway, MembershipStatus.ActiveMember);
        var cash = railway.Cash;

        simulator.Execute(new ChangeMembershipStatusCommand(railway.Id, pavel, MembershipStatus.InactiveMember));

        Assert.Null(world.Organizations[railway.Id].LeaderId);
        var membershipChange = world.History.Single(h => h.Type == "MembershipChanged");
        var vacated = world.History.Single(h => h.Type == "LeadershipVacated");
        Assert.Contains(pavel.Value, vacated.RelatedEntityIds);
        Assert.Contains(world.Memories, m => m.CharacterId == pavel && m.HistoricalEventId == vacated.Id);

        simulator.AdvanceTo(world.CurrentDate.AddDays(1));

        var organization = world.Organizations[railway.Id];
        Assert.Equal(elena, organization.LeaderId);
        Assert.Equal(70, organization.LeadershipConfidence);
        Assert.Equal(cash, organization.Cash);
        Assert.Equal(railway.Id, organization.Id);
        var vacancy = Assert.Single(world.TriggeredEvents, e => e.OrganizationId == railway.Id && e.DefinitionId == LeadershipCrisis);
        Assert.Equal("elect-successor", vacancy.SelectedChoiceId);
        Assert.Contains(world.History, h => h.Id == membershipChange.Id);
        Assert.Contains(world.History, h => h.Id == vacated.Id);
    }

    [Fact]
    public void Direct_and_event_appointments_share_history_memory_and_confidence_effects()
    {
        var (direct, directSimulator, _, directRailway) = Pilot();
        var elena = Member(directRailway, MembershipStatus.ActiveMember);
        directSimulator.Execute(new SetLeaderCommand(directRailway.Id, elena));

        var (evented, eventSimulator, _, eventRailway) = Pilot();
        eventSimulator.Execute(new SetLeadershipConfidenceCommand(eventRailway.Id, 20));
        eventSimulator.AdvanceTo(evented.CurrentDate.AddDays(1));

        foreach (var (world, organizationId) in new[] { (direct, directRailway.Id), (evented, eventRailway.Id) })
        {
            var organization = world.Organizations[organizationId];
            Assert.Equal(elena, organization.LeaderId);
            Assert.Equal(70, organization.LeadershipConfidence);
            var succession = Assert.Single(world.History, h => h.Type == "LeadershipSuccession");
            Assert.Equal("Elena Sokolova succeeded to leadership of Railway Terrace Group.", succession.Description);
            Assert.Equal(new[] { elena.Value, organizationId.Value }, succession.RelatedEntityIds);
            var remembered = world.Memories.Where(m => m.HistoricalEventId == succession.Id).Select(m => m.CharacterId).OrderBy(id => id.Value);
            Assert.Equal(organization.Members.Keys.OrderBy(id => id.Value), remembered);
            Assert.All(world.Memories.Where(m => m.HistoricalEventId == succession.Id),
                m => Assert.Equal(succession.Date, m.Date));
        }
    }

    [Fact]
    public void Direct_appointment_uses_the_same_eligibility_and_rejects_inactive_members_without_mutation()
    {
        var (world, simulator, _, railway) = Pilot();
        var elena = Member(railway, MembershipStatus.ActiveMember);
        simulator.Execute(new ChangeMembershipStatusCommand(railway.Id, elena, MembershipStatus.InactiveMember));
        var sequence = world.IdentifierSequence;

        Assert.Throws<InvalidOperationException>(() => simulator.Execute(new SetLeaderCommand(railway.Id, elena)));

        Assert.Equal(railway.LeaderId, world.Organizations[railway.Id].LeaderId);
        Assert.Equal(sequence, world.IdentifierSequence);
        Assert.False(simulator.IsEligibleLeader(railway.Id, elena));
        Assert.True(simulator.IsEligibleLeader(railway.Id, railway.LeaderId!.Value));
    }

    [Fact]
    public void Vacancy_without_eligible_successor_stays_quiet_until_a_member_becomes_eligible()
    {
        var (world, simulator, north, _) = Pilot();
        var mikhail = north.LeaderId!.Value;
        var aida = Member(north, MembershipStatus.RegularMember);
        simulator.Execute(new ChangeMembershipStatusCommand(north.Id, aida, MembershipStatus.InactiveMember));
        simulator.Execute(new ChangeMembershipStatusCommand(north.Id, mikhail, MembershipStatus.InactiveMember));
        Assert.Null(world.Organizations[north.Id].LeaderId);

        simulator.AdvanceTo(world.CurrentDate.AddDays(45));

        Assert.DoesNotContain(world.TriggeredEvents, e => e.OrganizationId == north.Id && e.DefinitionId == LeadershipCrisis);
        Assert.DoesNotContain(world.History, h => h.Type == "LeadershipVacancyDetected");
        Assert.Null(world.Organizations[north.Id].LeaderId);
        Assert.Equal(north.Id, world.SelectedOrganizationId);

        simulator.Execute(new ChangeMembershipStatusCommand(north.Id, aida, MembershipStatus.RegularMember));
        simulator.AdvanceTo(world.CurrentDate.AddDays(3));

        var vacancy = Assert.Single(simulator.PendingPlayerEvents(), e => e.DefinitionId == LeadershipCrisis);
        Assert.Single(world.History, h => h.Type == "LeadershipVacancyDetected");
        simulator.Execute(new ResolveEventCommand(vacancy.Id, "elect-successor"));
        Assert.Equal(aida, world.Organizations[north.Id].LeaderId);
    }

    [Fact]
    public void Player_vacancy_rejects_unavailable_choices_without_mutation_and_waits_for_a_viable_route()
    {
        var (world, simulator, north, _) = Pilot();
        var mikhail = north.LeaderId!.Value;
        var aida = Member(north, MembershipStatus.RegularMember);
        simulator.Execute(new ChangeMembershipStatusCommand(north.Id, mikhail, MembershipStatus.FormerMember));
        simulator.AdvanceTo(world.CurrentDate.AddDays(1));
        var vacancy = Assert.Single(simulator.PendingPlayerEvents(), e => e.DefinitionId == LeadershipCrisis);

        Assert.NotNull(simulator.ChoiceUnavailableReason(vacancy.Id, "renew-confidence"));
        Assert.Null(simulator.ChoiceUnavailableReason(vacancy.Id, "elect-successor"));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new ResolveEventCommand(vacancy.Id, "renew-confidence")));

        // The only candidate becomes ineligible while the choice is pending: the offered succession is now stale.
        simulator.Execute(new ChangeMembershipStatusCommand(north.Id, aida, MembershipStatus.InactiveMember));
        Assert.NotNull(simulator.ChoiceUnavailableReason(vacancy.Id, "elect-successor"));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new ResolveEventCommand(vacancy.Id, "elect-successor")));

        var eventsBefore = world.TriggeredEvents.Count(e => e.DefinitionId == LeadershipCrisis);
        simulator.AdvanceTo(world.CurrentDate.AddDays(10));
        Assert.Equal(eventsBefore, world.TriggeredEvents.Count(e => e.DefinitionId == LeadershipCrisis));
        Assert.Contains(simulator.PendingPlayerEvents(), e => e.Id == vacancy.Id);

        simulator.Execute(new ChangeMembershipStatusCommand(north.Id, aida, MembershipStatus.RegularMember));
        simulator.Execute(new ResolveEventCommand(vacancy.Id, "elect-successor"));
        Assert.Equal(aida, world.Organizations[north.Id].LeaderId);
        Assert.DoesNotContain(simulator.PendingPlayerEvents(), e => e.Id == vacancy.Id);
    }

    [Fact]
    public void Later_vacancy_is_supported_after_a_resolved_crisis_without_duplicate_pending_events()
    {
        var (world, simulator, _, railway) = Pilot();
        var pavel = railway.LeaderId!.Value;
        simulator.Execute(new SetLeadershipConfidenceCommand(railway.Id, 20));
        simulator.AdvanceTo(world.CurrentDate.AddDays(1));
        var elena = world.Organizations[railway.Id].LeaderId!.Value;
        Assert.NotEqual(pavel, elena);

        simulator.Execute(new ChangeMembershipStatusCommand(railway.Id, elena, MembershipStatus.FormerMember));
        simulator.AdvanceTo(world.CurrentDate.AddDays(5));

        Assert.Equal(pavel, world.Organizations[railway.Id].LeaderId);
        Assert.Equal(2, world.TriggeredEvents.Count(e => e.OrganizationId == railway.Id && e.DefinitionId == LeadershipCrisis));
        Assert.All(world.TriggeredEvents.Where(e => e.DefinitionId == LeadershipCrisis), e => Assert.NotNull(e.ResolvedOn));
    }

    [Fact]
    public void Ineligible_leader_from_an_older_state_is_vacated_and_succeeded()
    {
        var (world, simulator, _, railway) = Pilot();
        var pavel = railway.LeaderId!.Value;
        railway.Members[pavel] = MembershipStatus.InactiveMember; // state that predates the vacancy rule

        simulator.AdvanceTo(world.CurrentDate.AddDays(1));

        Assert.Equal(Member(railway, MembershipStatus.ActiveMember), world.Organizations[railway.Id].LeaderId);
        Assert.Single(world.History, h => h.Type == "LeadershipVacated");
    }

    [Fact]
    public void Composite_choice_preflight_projects_leader_through_effects_in_order()
    {
        var (world, simulator, north, _) = Pilot();
        var aida = Member(north, MembershipStatus.RegularMember);
        var compositeId = new EventDefinitionId("test-composite-succession");
        // Fictional test-only definition raised by the same vacancy trigger.
        world.EventDefinitions[compositeId] = new EventDefinition(compositeId, "A fictional composite succession",
            EventTriggerKind.LeadershipCrisis, EventEligibilityKind.OrganizationMembers,
            new[]
            {
                new EventChoice("double", "Appoint twice", new[]
                {
                    new EventEffect(EventEffectKind.LeadershipSuccession), new EventEffect(EventEffectKind.LeadershipSuccession)
                }),
                new EventChoice("confidence-first", "Back a leader, then appoint", new[]
                {
                    new EventEffect(EventEffectKind.LeadershipConfidence, ConfidenceDelta: 10), new EventEffect(EventEffectKind.LeadershipSuccession)
                }),
                new EventChoice("appoint-then-back", "Appoint, then back them", new[]
                {
                    new EventEffect(EventEffectKind.LeadershipSuccession), new EventEffect(EventEffectKind.LeadershipConfidence, ConfidenceDelta: 10)
                })
            }, Repeatable: true);
        simulator.Execute(new ChangeMembershipStatusCommand(north.Id, north.LeaderId!.Value, MembershipStatus.FormerMember));
        simulator.AdvanceTo(world.CurrentDate.AddDays(1));
        var composite = Assert.Single(simulator.PendingPlayerEvents(), e => e.DefinitionId == compositeId);

        // One eligible candidate: the second appointment has nobody left, so nothing may be applied.
        Assert.NotNull(simulator.ChoiceUnavailableReason(composite.Id, "double"));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new ResolveEventCommand(composite.Id, "double")));
        Assert.NotNull(simulator.ChoiceUnavailableReason(composite.Id, "confidence-first"));
        AssertRejectedWithoutMutation(world, () => simulator.Execute(new ResolveEventCommand(composite.Id, "confidence-first")));
        Assert.Null(world.TriggeredEvents.Single(e => e.Id == composite.Id).ResolvedOn);

        Assert.Null(simulator.ChoiceUnavailableReason(composite.Id, "appoint-then-back"));
        simulator.Execute(new ResolveEventCommand(composite.Id, "appoint-then-back"));

        Assert.Equal(aida, world.Organizations[north.Id].LeaderId);
        Assert.Equal(80, world.Organizations[north.Id].LeadershipConfidence);
        Assert.Equal("appoint-then-back", world.TriggeredEvents.Single(e => e.Id == composite.Id).SelectedChoiceId);
    }

    [Fact]
    public void Direct_appointment_supersedes_a_stale_pending_vacancy_event_and_later_vacancies_still_trigger()
    {
        var (world, simulator, north, _) = Pilot();
        var aida = Member(north, MembershipStatus.RegularMember);
        simulator.Execute(new ChangeMembershipStatusCommand(north.Id, north.LeaderId!.Value, MembershipStatus.FormerMember));
        simulator.AdvanceTo(world.CurrentDate.AddDays(1));
        var vacancy = Assert.Single(simulator.PendingPlayerEvents(), e => e.DefinitionId == LeadershipCrisis);
        var cause = world.History.Single(h => h.Id == vacancy.TriggeringHistoryId);
        Assert.Equal("LeadershipVacancyDetected", cause.Type);

        simulator.Execute(new SetLeaderCommand(north.Id, aida));

        Assert.Equal(aida, world.Organizations[north.Id].LeaderId);
        var closed = world.TriggeredEvents.Single(e => e.Id == vacancy.Id);
        Assert.Equal(vacancy with { ResolvedOn = world.CurrentDate }, closed);
        Assert.Null(closed.SelectedChoiceId);
        Assert.Empty(simulator.PendingPlayerEvents());
        var appointment = world.History.Single(h => h.Type == "LeadershipSuccession");
        var superseded = world.History.Single(h => h.Type == "EventSuperseded");
        Assert.Equal(new[] { vacancy.Id.Value, north.Id.Value, cause.Id.Value, appointment.Id.Value }, superseded.RelatedEntityIds);
        Assert.Contains(world.History, h => h == cause);
        Assert.Contains(world.Memories, m => m.CharacterId == aida && m.HistoricalEventId == superseded.Id);
        Assert.Throws<InvalidOperationException>(() => simulator.Execute(new ResolveEventCommand(vacancy.Id, "elect-successor")));
        Assert.Equal(aida, world.Organizations[north.Id].LeaderId);

        // A new vacancy after the direct appointment raises a fresh, actionable event.
        simulator.Execute(new ChangeMembershipStatusCommand(north.Id, aida, MembershipStatus.InactiveMember));
        var recruit = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000005"));
        simulator.Execute(new RecruitMemberCommand(north.Id, recruit));
        simulator.AdvanceTo(world.CurrentDate.AddDays(1));
        var second = Assert.Single(simulator.PendingPlayerEvents(), e => e.DefinitionId == LeadershipCrisis);
        Assert.NotEqual(vacancy.Id, second.Id);
        simulator.Execute(new ResolveEventCommand(second.Id, "elect-successor"));
        Assert.Equal(recruit, world.Organizations[north.Id].LeaderId);
    }

    [Fact]
    public void Repeat_after_resolution_applies_only_to_the_built_in_leadership_crisis()
    {
        var (world, simulator, _, railway) = Pilot();
        var oneTimeId = new EventDefinitionId("test-one-time-leadership-note");
        world.EventDefinitions[oneTimeId] = new EventDefinition(oneTimeId, "A fictional one-time leadership note",
            EventTriggerKind.LeadershipCrisis, EventEligibilityKind.OrganizationMembers,
            new[] { new EventChoice("note", "Note it", Array.Empty<EventEffect>()) });
        simulator.Execute(new ChangeMembershipStatusCommand(railway.Id, railway.LeaderId!.Value, MembershipStatus.FormerMember));
        simulator.AdvanceTo(world.CurrentDate.AddDays(1));
        var elena = world.Organizations[railway.Id].LeaderId!.Value;

        simulator.Execute(new ChangeMembershipStatusCommand(railway.Id, elena, MembershipStatus.FormerMember));
        simulator.Execute(new RecruitMemberCommand(railway.Id, new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000006"))));
        simulator.AdvanceTo(world.CurrentDate.AddDays(1));

        Assert.Equal(2, world.TriggeredEvents.Count(e => e.OrganizationId == railway.Id && e.DefinitionId == LeadershipCrisis));
        Assert.Single(world.TriggeredEvents, e => e.OrganizationId == railway.Id && e.DefinitionId == oneTimeId);
        Assert.NotNull(world.Organizations[railway.Id].LeaderId);
    }

    [Fact]
    public void Npc_skips_vacancy_events_superseded_by_another_choice_during_the_same_advance()
    {
        var (world, simulator, north, railway) = Pilot();
        var leader = north.LeaderId!.Value;
        var successor = Member(north, MembershipStatus.RegularMember);
        var additionalEvent = new EventDefinitionId("test-additional-vacancy-event");
        world.EventDefinitions[additionalEvent] = new EventDefinition(additionalEvent, "Another vacancy event",
            EventTriggerKind.LeadershipCrisis, EventEligibilityKind.OrganizationMembers,
            new[] { new EventChoice("appoint", "Appoint successor", new[] { new EventEffect(EventEffectKind.LeadershipSuccession) }) });
        simulator.Execute(new ChangeMembershipStatusCommand(north.Id, leader, MembershipStatus.InactiveMember));
        simulator.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Equal(2, simulator.PendingPlayerEvents().Count);

        world.SelectOrganization(railway.Id);
        simulator.AdvanceTo(world.CurrentDate.AddDays(1));

        Assert.Equal(successor, world.Organizations[north.Id].LeaderId);
        Assert.All(world.TriggeredEvents.Where(e => e.OrganizationId == north.Id), item => Assert.NotNull(item.ResolvedOn));
        Assert.Single(world.History, item => item.Type == "LeadershipSuccession");
        Assert.Single(world.History, item => item.Type == "EventSuperseded");
    }

    private static void AssertRejectedWithoutMutation(WorldState world, Action action)
    {
        var organizations = world.Organizations.Values.Select(o => (o.Id, o.Cash, o.LeaderId, o.LeadershipConfidence)).ToList();
        var triggered = world.TriggeredEvents.ToList();
        var history = world.History.Select(h => h.Id).ToList();
        var memories = world.Memories.ToList();
        var sequence = world.IdentifierSequence;

        Assert.Throws<InvalidOperationException>(action);

        Assert.Equal(organizations, world.Organizations.Values.Select(o => (o.Id, o.Cash, o.LeaderId, o.LeadershipConfidence)));
        Assert.Equal(triggered, world.TriggeredEvents);
        Assert.Equal(history, world.History.Select(h => h.Id));
        Assert.Equal(memories, world.Memories);
        Assert.Equal(sequence, world.IdentifierSequence);
    }
}
