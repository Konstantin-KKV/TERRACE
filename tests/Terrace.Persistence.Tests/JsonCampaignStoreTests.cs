using Terrace.Core;
using Terrace.Application;
using Terrace.Simulation;
using System.Text.Json.Nodes;
using Terrace.Persistence;

namespace Terrace.Persistence.Tests;

public class JsonCampaignStoreTests
{
    [Fact]
    public void Save_and_load_preserves_world_state()
    {
        var world = new WorldState(new DateOnly(2026, 7, 1), 77);
        var club = new FootballClub(ClubId.New(), "Fictional Club", "Test City");
        var character = new Character(CharacterId.New(), "Test Supporter", new DateOnly(2000, 1, 1), club.Id)
        {
            Skills = new() { CharacterSkill.Mentorship, CharacterSkill.CommunityWork }
        };
        var organization = new Organization(OrganizationId.New(), "Fictional Organization", club.Id, 500m, GovernanceKind.SingleLeader)
        {
            Principles = new() { "Fictional mutual support" },
            LeaderId = character.Id,
            LeadershipConfidence = 72
        };
        world.Clubs[club.Id] = club;
        world.Organizations[organization.Id] = organization;
        world.SelectOrganization(organization.Id);
        world.Characters[character.Id] = character;
        organization.Members[character.Id] = MembershipStatus.ActiveMember;
        var history = new HistoricalEvent(EventId.New(), world.CurrentDate, "TestEvent", "Persisted history.", new[] { organization.Id.Value });
        world.History.Add(history);
        world.Transactions.Add(new FinancialTransaction(Guid.NewGuid(), world.CurrentDate, 25m, "Test source", organization.Id.Value.ToString(), "Test income"));
        var otherCharacter = new Character(CharacterId.New(), "Second Fictional Supporter", new DateOnly(2001, 1, 1), club.Id);
        world.Characters[otherCharacter.Id] = otherCharacter;
        world.Relationships.Add(new Relationship(character.Id, otherCharacter.Id, 35, -5, true));
        world.Memories.Add(new PersonalMemory(new MemoryId(Guid.NewGuid()), character.Id, world.CurrentDate, history.Id,
            "A fictional test memory.", 4, true));
        var definitionId = new EventDefinitionId("persisted-test-event");
        world.EventDefinitions[definitionId] = new EventDefinition(definitionId, "A fictional test event",
            EventTriggerKind.MembershipIncome, EventEligibilityKind.OrganizationMembers,
            new[] { new EventChoice("accept", "Accept", new[] { new EventEffect(EventEffectKind.LeadershipConfidence, ConfidenceDelta: 5) }) });
        world.TriggeredEvents.Add(new TriggeredEvent(new TriggeredEventId(Guid.NewGuid()), definitionId, organization.Id,
            world.CurrentDate, history.Id, new[] { character.Id }, "accept", world.CurrentDate));
        world.RestoreIdentifierSequence(12);

        var path = Path.Combine(Path.GetTempPath(), $"terrace-{Guid.NewGuid():N}.json");
        try
        {
            new JsonCampaignStore().Save(world, path);
            var restored = new JsonCampaignStore().Load(path);

            Assert.Equal(world.CurrentDate, restored.CurrentDate);
            Assert.Equal(world.RandomSeed, restored.RandomSeed);
            Assert.Equal(organization.Id, restored.SelectedOrganizationId);
            Assert.Equal("Fictional Club", restored.Clubs.Values.Single().Name);
            Assert.Equal(MembershipStatus.ActiveMember, restored.Organizations.Values.Single().Members.Values.Single());
            Assert.Single(restored.History);
            Assert.Single(restored.Transactions);
            Assert.Equal(25m, restored.Transactions.Single().Amount);
            Assert.Equal(72, restored.Organizations.Values.Single().LeadershipConfidence);
            Assert.Equal(new[] { "Fictional mutual support" }, restored.Organizations.Values.Single().Principles);
            Assert.Equal(character.Id, restored.Organizations.Values.Single().LeaderId);
            Assert.Equal(character.Skills, restored.Characters[character.Id].Skills);
            Assert.Equal(DataProvenance.Unverified, restored.Characters[character.Id].Provenance);
            Assert.Equal(DataProvenance.Unverified, restored.Organizations[organization.Id].Provenance);
            Assert.Equal(world.Relationships, restored.Relationships);
            Assert.Equal(world.Memories, restored.Memories);
            Assert.Equal("persisted-test-event", restored.EventDefinitions.Keys.Single().Value);
            Assert.Equal("accept", restored.EventDefinitions.Values.Single().Choices.Single().Id);
            Assert.Equal(world.TriggeredEvents.Select(item => (
                    item.Id, item.DefinitionId, item.OrganizationId, item.TriggeredOn, item.TriggeringHistoryId,
                    string.Join(",", item.EligibleCharacters), item.SelectedChoiceId, item.ResolvedOn)),
                restored.TriggeredEvents.Select(item => (
                    item.Id, item.DefinitionId, item.OrganizationId, item.TriggeredOn, item.TriggeringHistoryId,
                    string.Join(",", item.EligibleCharacters), item.SelectedChoiceId, item.ResolvedOn)));
            Assert.Equal(12, restored.IdentifierSequence);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Version_one_save_loads_with_optional_social_fields_defaulted()
    {
        var world = new WorldState(new DateOnly(2026, 7, 1), 81);
        var club = new FootballClub(ClubId.New(), "Fictional Club", "Test City");
        var organization = new Organization(OrganizationId.New(), "Fictional Organization", club.Id, 125m, GovernanceKind.Democratic);
        var character = new Character(CharacterId.New(), "Test Supporter", new DateOnly(2000, 1, 1), club.Id);
        world.Clubs[club.Id] = club;
        world.Organizations[organization.Id] = organization;
        organization.Members[character.Id] = MembershipStatus.RegularMember;
        world.Characters[character.Id] = character;

        var path = Path.Combine(Path.GetTempPath(), $"terrace-v1-{Guid.NewGuid():N}.json");
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var snapshot = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            snapshot["FormatVersion"] = 1;
            snapshot.Remove("IdentifierSequence");
            snapshot.Remove("Memories");
            snapshot.Remove("EventDefinitions");
            snapshot.Remove("TriggeredEvents");
            snapshot["Organizations"]![0]!.AsObject().Remove("Principles");
            snapshot["Organizations"]![0]!.AsObject().Remove("LeaderId");
            snapshot["Organizations"]![0]!.AsObject().Remove("LeadershipConfidence");
            snapshot["Characters"]![0]!.AsObject().Remove("Skills");
            File.WriteAllText(path, snapshot.ToJsonString());

            var restored = store.Load(path);

            Assert.Equal(125m, restored.Organizations[organization.Id].Cash);
            Assert.Equal(MembershipStatus.RegularMember, restored.Organizations[organization.Id].Members[character.Id]);
            Assert.Null(restored.Organizations[organization.Id].LeaderId);
            Assert.Equal(100, restored.Organizations[organization.Id].LeadershipConfidence);
            Assert.Empty(restored.Characters[character.Id].Skills);
            Assert.Equal(DataProvenance.Unverified, restored.Characters[character.Id].Provenance);
            Assert.Empty(restored.Memories);
            Assert.Empty(restored.EventDefinitions);
            Assert.Equal(0, restored.IdentifierSequence);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Save_load_continuation_preserves_deterministic_simulation()
    {
        var uninterrupted = CampaignFactory.CreateNewCampaign();
        var checkpointed = CampaignFactory.CreateNewCampaign();
        new CampaignSimulator(uninterrupted).AdvanceTo(new DateOnly(2026, 8, 1));
        new CampaignSimulator(checkpointed).AdvanceTo(new DateOnly(2026, 8, 1));

        var path = Path.Combine(Path.GetTempPath(), $"terrace-continuation-{Guid.NewGuid():N}.json");
        try
        {
            var store = new JsonCampaignStore();
            store.Save(checkpointed, path);
            var loaded = store.Load(path);
            var target = new DateOnly(2027, 7, 1);
            new CampaignSimulator(uninterrupted).AdvanceTo(target);
            new CampaignSimulator(loaded).AdvanceTo(target);

            Assert.Equal(uninterrupted.Organizations.ToDictionary(pair => pair.Key, pair => pair.Value.Cash),
                loaded.Organizations.ToDictionary(pair => pair.Key, pair => pair.Value.Cash));
            Assert.Equal(uninterrupted.History.Select(item => item.Id), loaded.History.Select(item => item.Id));
            Assert.Equal(uninterrupted.Transactions, loaded.Transactions);
            Assert.Equal(uninterrupted.Memories, loaded.Memories);
            Assert.Equal(uninterrupted.Relationships, loaded.Relationships);
            Assert.Equal(uninterrupted.TriggeredEvents.Select(item => (
                    item.Id, item.DefinitionId, item.OrganizationId, item.TriggeredOn, item.TriggeringHistoryId,
                    string.Join(",", item.EligibleCharacters), item.SelectedChoiceId, item.ResolvedOn)),
                loaded.TriggeredEvents.Select(item => (
                    item.Id, item.DefinitionId, item.OrganizationId, item.TriggeredOn, item.TriggeringHistoryId,
                    string.Join(",", item.EligibleCharacters), item.SelectedChoiceId, item.ResolvedOn)));
            Assert.Equal(uninterrupted.Fixtures, loaded.Fixtures);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
