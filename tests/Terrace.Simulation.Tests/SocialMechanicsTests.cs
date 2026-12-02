using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public class SocialMechanicsTests
{
    [Fact]
    public void Pilot_content_and_generated_history_are_provenance_labeled()
    {
        var world = CampaignFactory.CreateNewCampaign();

        Assert.All(world.Characters.Values, character => Assert.Equal(DataProvenance.Fictional, character.Provenance));
        Assert.All(world.Organizations.Values, organization => Assert.Equal(DataProvenance.Fictional, organization.Provenance));
        Assert.All(world.Clubs.Values, club => Assert.Equal(DataProvenance.Fictional, club.Provenance));
        Assert.Equal(DataProvenance.Fictional, world.History.Single().Provenance);

        new CampaignSimulator(world).AdvanceTo(new DateOnly(2026, 7, 11));

        Assert.All(world.History.Where(history => history.Type != "CampaignStarted"),
            history => Assert.Equal(DataProvenance.Simulated, history.Provenance));
    }

    [Fact]
    public void Relationships_are_sparse_directional_and_validated_through_commands()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var first = world.Characters.Keys.OrderBy(id => id.Value).First();
        var second = world.Characters.Keys.OrderBy(id => id.Value).Skip(1).First();
        var simulator = new CampaignSimulator(world);

        simulator.Execute(new SetRelationshipCommand(first, second, 45, -12, true));

        var relationship = Assert.Single(world.Relationships);
        Assert.Equal(first, relationship.From);
        Assert.Equal(second, relationship.To);
        Assert.Null(world.Relationships.SingleOrDefault(edge => edge.From == second && edge.To == first));
        Assert.Throws<ArgumentOutOfRangeException>(() => simulator.Execute(new SetRelationshipCommand(first, second, 101, 0, true)));
        Assert.Single(world.Relationships);
    }

    [Fact]
    public void Recruitment_governance_and_finance_create_personal_memories()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var organization = world.Organizations[world.SelectedOrganizationId!.Value];
        var newCharacter = world.Characters.Values.Single(character => character.Name == "Nikita Lebedev");

        simulator.Execute(new NominateCandidateCommand(organization.Id, newCharacter.Id));
        simulator.Execute(new ChangeMembershipStatusCommand(organization.Id, newCharacter.Id, MembershipStatus.RegularMember));
        simulator.Execute(new DecideGovernanceCommand(organization.Id, GovernanceKind.CollectiveCouncil));
        simulator.Execute(new SpendCommand(organization.Id, 25m, "Fictional travel fund"));

        Assert.Equal(4, world.Memories.Count(memory => memory.CharacterId == newCharacter.Id));
        Assert.Contains(world.Memories, memory => memory.CharacterId == newCharacter.Id
            && memory.Summary.Contains("candidate", StringComparison.Ordinal));
        Assert.Contains(world.Memories, memory => memory.HistoricalEventId == world.History.Single(history => history.Type == "OrganizationalExpense").Id);
    }

    [Fact]
    public void Membership_transitions_cover_candidate_to_former_and_expelled_terminal_states()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var organization = world.Organizations[world.SelectedOrganizationId!.Value];
        var candidates = world.Characters.Values
            .Where(character => world.Organizations.Values.All(group => !group.Members.ContainsKey(character.Id)))
            .Take(2)
            .ToArray();

        simulator.Execute(new NominateCandidateCommand(organization.Id, candidates[0].Id));
        simulator.Execute(new ChangeMembershipStatusCommand(organization.Id, candidates[0].Id, MembershipStatus.RegularMember));
        simulator.Execute(new ChangeMembershipStatusCommand(organization.Id, candidates[0].Id, MembershipStatus.ActiveMember));
        simulator.Execute(new ChangeMembershipStatusCommand(organization.Id, candidates[0].Id, MembershipStatus.Organizer));
        simulator.Execute(new ChangeMembershipStatusCommand(organization.Id, candidates[0].Id, MembershipStatus.Veteran));
        simulator.Execute(new ChangeMembershipStatusCommand(organization.Id, candidates[0].Id, MembershipStatus.InactiveMember));
        simulator.Execute(new ChangeMembershipStatusCommand(organization.Id, candidates[0].Id, MembershipStatus.FormerMember));
        simulator.Execute(new NominateCandidateCommand(organization.Id, candidates[1].Id));
        simulator.Execute(new ChangeMembershipStatusCommand(organization.Id, candidates[1].Id, MembershipStatus.ExpelledMember));

        Assert.Equal(MembershipStatus.FormerMember, organization.Members[candidates[0].Id]);
        Assert.Equal(MembershipStatus.ExpelledMember, organization.Members[candidates[1].Id]);
        Assert.Throws<InvalidOperationException>(() => simulator.Execute(new RecruitMemberCommand(organization.Id, candidates[1].Id)));
    }

    [Fact]
    public void Factions_are_derived_from_skill_and_current_membership()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var organization = world.Organizations[world.SelectedOrganizationId!.Value];
        var members = organization.Members.Keys.ToArray();
        world.Characters[members[1]] = world.Characters[members[1]] with
        {
            Skills = new() { CharacterSkill.Strategy }
        };

        var faction = Assert.Single(world.DeriveFactions(organization.Id));

        Assert.Equal(OrganizationFactionKind.Skill, faction.Kind);
        Assert.Equal(CharacterSkill.Strategy, faction.Skill);
        Assert.Equal(2, faction.Members.Count);
    }

    [Fact]
    public void Pilot_events_obey_eligibility_and_create_directional_relationships()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var selectedOrganization = world.Organizations[world.SelectedOrganizationId!.Value];
        foreach (var member in selectedOrganization.Members.Keys.ToArray())
            selectedOrganization.Members[member] = MembershipStatus.InactiveMember;

        var result = new CampaignSimulator(world).AdvanceTo(new DateOnly(2026, 8, 1));

        Assert.True(result.EventsTriggered > 0);
        Assert.Equal(result.EventsTriggered, result.EventsResolved);
        Assert.DoesNotContain(world.TriggeredEvents, eventInstance => eventInstance.OrganizationId == selectedOrganization.Id);
        Assert.Contains(world.TriggeredEvents, eventInstance => eventInstance.DefinitionId.Value == "fixture-reflection");
        Assert.Contains(world.Relationships, relationship => relationship.From != relationship.To);
        Assert.Contains(world.Memories, memory => memory.Summary == "A fixture was played.");
    }

    [Fact]
    public void Event_choice_validation_and_financial_consequences_are_atomic_and_ledgered()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var organization = world.Organizations[world.SelectedOrganizationId!.Value];
        var sourceHistory = new HistoricalEvent(EventId.New(), world.CurrentDate, "TestTrigger", "Fictional test trigger.", Array.Empty<Guid>());
        world.History.Add(sourceHistory);
        var definitionId = new EventDefinitionId("test-event-consequence");
        world.EventDefinitions[definitionId] = new EventDefinition(definitionId, "A test event",
            EventTriggerKind.MembershipIncome, EventEligibilityKind.OrganizationMembers,
            new[]
            {
                new EventChoice("overspend", "Overspend", new[] { new EventEffect(EventEffectKind.OrganizationFinance, FinancialDelta: -2000m) }),
                new EventChoice("fund", "Fund activity", new[] { new EventEffect(EventEffectKind.OrganizationFinance, FinancialDelta: -50m) })
            });
        var eventId = new TriggeredEventId(Guid.NewGuid());
        world.TriggeredEvents.Add(new TriggeredEvent(eventId, definitionId, organization.Id, world.CurrentDate,
            sourceHistory.Id, organization.Members.Keys.ToArray(), null, null));
        var simulator = new CampaignSimulator(world);

        Assert.Throws<InvalidOperationException>(() => simulator.Execute(new ResolveEventCommand(eventId, "overspend")));
        Assert.Null(world.TriggeredEvents.Single().ResolvedOn);
        Assert.Equal(1000m, world.Organizations[organization.Id].Cash);
        Assert.Empty(world.Transactions);

        simulator.Execute(new ResolveEventCommand(eventId, "fund"));

        Assert.Equal("fund", world.TriggeredEvents.Single().SelectedChoiceId);
        Assert.Equal(950m, world.Organizations[organization.Id].Cash);
        Assert.Contains(world.Transactions, transaction => transaction.Amount == -50m && transaction.Category == "Simulation event");
    }

    [Fact]
    public void Low_confidence_causes_successor_choice_without_losing_organization()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var organization = world.Organizations.Values.Single(item => item.Governance == GovernanceKind.CollectiveCouncil);
        var originalLeader = organization.LeaderId;
        var simulator = new CampaignSimulator(world);

        simulator.Execute(new SetLeadershipConfidenceCommand(organization.Id, 20));
        simulator.AdvanceTo(world.CurrentDate.AddDays(1));

        var successor = world.Organizations[organization.Id];
        Assert.NotEqual(originalLeader, successor.LeaderId);
        Assert.Equal(70, successor.LeadershipConfidence);
        Assert.Contains(world.History, history => history.Type == "LeadershipSuccession");
        Assert.True(world.Organizations.ContainsKey(organization.Id));
    }

    [Fact]
    public void Retiring_leader_triggers_a_successor_without_dissolving_the_organization()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var organization = world.Organizations.Values.Single(item => item.Governance == GovernanceKind.CollectiveCouncil);
        var originalLeaderId = organization.LeaderId!.Value;
        var originalLeader = world.Characters[originalLeaderId];
        world.Characters[originalLeaderId] = originalLeader with { BirthDate = new DateOnly(1950, 2, 20) };

        new CampaignSimulator(world).AdvanceTo(world.CurrentDate.AddDays(1));

        Assert.NotEqual(originalLeaderId, world.Organizations[organization.Id].LeaderId);
        Assert.Contains(world.History, history => history.Type == "LeadershipCrisisDetected");
        Assert.True(world.Organizations.ContainsKey(organization.Id));
    }

    [Fact]
    public void Finance_ledger_conserves_each_organizations_balance()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var openingBalances = world.Organizations.ToDictionary(pair => pair.Key, pair => pair.Value.Cash);
        var simulator = new CampaignSimulator(world);
        var organization = world.Organizations[world.SelectedOrganizationId!.Value];

        simulator.Execute(new SpendCommand(organization.Id, 75m, "Test expense"));
        simulator.AdvanceTo(new DateOnly(2026, 8, 1));

        foreach (var (organizationId, startingBalance) in openingBalances)
        {
            var ledgerDelta = world.Transactions
                .Where(transaction => transaction.Source == organizationId.Value.ToString()
                    || transaction.Destination == organizationId.Value.ToString())
                .Sum(transaction => transaction.Amount);
            Assert.Equal(startingBalance + ledgerDelta, world.Organizations[organizationId].Cash);
        }
    }
}
