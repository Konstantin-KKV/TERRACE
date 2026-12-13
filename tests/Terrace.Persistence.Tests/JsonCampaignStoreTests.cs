using Terrace.Core;
using Terrace.Application;
using Terrace.Simulation;
using System.Text;
using System.Text.Json.Nodes;
using Terrace.Persistence;

namespace Terrace.Persistence.Tests;

public class JsonCampaignStoreTests
{
    [Theory]
    [InlineData("null-organizations", "Organizations is null")]
    [InlineData("null-record", "Organizations contains a null record")]
    [InlineData("null-members", "null member list")]
    [InlineData("orphan-member", "unknown member")]
    [InlineData("duplicate-organization", "Duplicate organization")]
    [InlineData("unknown-selection", "Selected organization")]
    [InlineData("negative-sequence", "identifier sequence is negative")]
    public void Invalid_campaign_structure_is_rejected(string mutation, string reason)
    {
        var directory = Directory.CreateTempSubdirectory("terrace-invalid-save");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            var world = CampaignFactory.CreateNewCampaign(123);
            store.Save(world, path);
            Assert.Equal(world.Organizations.Count, store.Load(path).Organizations.Count);
            var snapshot = JsonNode.Parse(File.ReadAllText(path))!;
            var organizations = snapshot["Organizations"]!.AsArray();
            switch (mutation)
            {
                case "null-organizations":
                    snapshot["Organizations"] = null;
                    break;
                case "null-record":
                    organizations.Add((JsonNode?)null);
                    break;
                case "null-members":
                    organizations[0]!["Members"] = null;
                    break;
                case "orphan-member":
                    var members = organizations[0]!["Members"]!.AsObject();
                    members.Add(Guid.Empty.ToString(), members.First().Value!.DeepClone());
                    break;
                case "duplicate-organization":
                    organizations.Add(organizations[0]!.DeepClone());
                    break;
                case "unknown-selection":
                    snapshot["SelectedOrganizationId"] = Guid.Empty.ToString();
                    break;
                case "negative-sequence":
                    snapshot["IdentifierSequence"] = -1;
                    break;
            }
            File.WriteAllText(path, snapshot.ToJsonString());

            var error = Assert.Throws<InvalidDataException>(() => store.Load(path));
            Assert.Contains(reason, error.Message);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void Replacing_a_save_publishes_the_new_snapshot_without_truncating_an_open_read()
    {
        var directory = Directory.CreateTempSubdirectory("terrace-atomic-save");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(CampaignFactory.CreateNewCampaign(123), path);
            using var previous = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            store.Save(CampaignFactory.CreateNewCampaign(456), path);

            Assert.Equal(123, JsonNode.Parse(previous)!["RandomSeed"]!.GetValue<int>());
            Assert.Equal(456, store.Load(path).RandomSeed);
            Assert.Single(directory.EnumerateFiles());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void A_blocked_replacement_cleans_up_its_staged_file()
    {
        var directory = Directory.CreateTempSubdirectory("terrace-blocked-save");
        try
        {
            var path = Directory.CreateDirectory(Path.Combine(directory.FullName, "campaign.json")).FullName;
            var marker = Path.Combine(path, "existing.txt");
            File.WriteAllText(marker, "The existing destination remains intact.");
            var exception = Record.Exception(() => new JsonCampaignStore().Save(CampaignFactory.CreateNewCampaign(), path));
            Assert.True(exception is IOException or UnauthorizedAccessException);
            Assert.Empty(directory.EnumerateFiles());
            Assert.Equal("The existing destination remains intact.", File.ReadAllText(marker));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void Failed_replacement_of_a_locked_save_preserves_the_original_and_recovers_after_unlock()
    {
        var directory = Directory.CreateTempSubdirectory("terrace-locked-save");
        try
        {
            var store = new JsonCampaignStore();
            if (OperatingSystem.IsWindows())
            {
                var path = Path.Combine(directory.FullName, "campaign.json");
                store.Save(CampaignFactory.CreateNewCampaign(123), path);
                var originalBytes = File.ReadAllBytes(path);

                using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    var exception = Record.Exception(() => store.Save(CampaignFactory.CreateNewCampaign(456), path));
                    Assert.True(exception is IOException or UnauthorizedAccessException);
                    Assert.Equal(originalBytes, File.ReadAllBytes(path));
                    Assert.Equal(123, store.Load(path).RandomSeed);
                    Assert.Empty(directory.EnumerateFiles(".terrace-save-*.tmp"));
                }

                store.Save(CampaignFactory.CreateNewCampaign(456), path);
                Assert.Equal(456, store.Load(path).RandomSeed);
                Assert.Empty(directory.EnumerateFiles(".terrace-save-*.tmp"));
            }
            else
            {
                var path = Directory.CreateDirectory(Path.Combine(directory.FullName, "campaign.json")).FullName;
                var exception = Record.Exception(() => store.Save(CampaignFactory.CreateNewCampaign(456), path));
                Assert.True(exception is IOException or UnauthorizedAccessException);
                Assert.True(Directory.Exists(path));
                Assert.Empty(directory.EnumerateFiles(".terrace-save-*.tmp"));
            }
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(65001)]
    [InlineData(1200)]
    [InlineData(1201)]
    [InlineData(12000)]
    [InlineData(12001)]
    public void Loads_an_existing_save_with_a_Unicode_signature(int codePage)
    {
        var directory = Directory.CreateTempSubdirectory("terrace-save-encoding");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(CampaignFactory.CreateNewCampaign(), path);
            var text = File.ReadAllText(path);
            var encoding = Encoding.GetEncoding(codePage);
            var signature = encoding.GetPreamble();
            Assert.NotEmpty(signature);
            File.WriteAllBytes(path, signature.Concat(encoding.GetBytes(text)).ToArray());
            Assert.Equal(CampaignFactory.PilotRandomSeed, store.Load(path).RandomSeed);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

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
    public void Player_fixture_reflection_choice_survives_save_reload_and_deterministic_continuation()
    {
        var world = CampaignFactory.CreateNewCampaign();
        // Railway Terrace Group has two active-or-higher members, so the relationship consequence is observable.
        var player = world.Organizations.Values.Single(item => item.Name == "Railway Terrace Group").Id;
        world.SelectOrganization(player);
        var simulator = new CampaignSimulator(world);

        simulator.AdvanceTo(new DateOnly(2026, 7, 10));
        var reflection = Assert.Single(simulator.PendingPlayerEvents());
        Assert.Equal("fixture-reflection", reflection.DefinitionId.Value);
        Assert.Equal(2, reflection.EligibleCharacters.Count);
        var triggerHistory = world.History.Single(item => item.Type == "EventTriggered" && item.RelatedEntityIds.Contains(reflection.Id.Value));
        Assert.Contains(reflection.TriggeringHistoryId.Value, triggerHistory.RelatedEntityIds);

        simulator.AdvanceTo(new DateOnly(2026, 7, 11));
        Assert.Equal(reflection, Assert.Single(simulator.PendingPlayerEvents()));
        var relationshipsBefore = world.Relationships.ToList();

        simulator.Execute(new ResolveEventCommand(reflection.Id, "share-support"));

        var resolved = world.TriggeredEvents.Single(item => item.Id == reflection.Id);
        Assert.Equal("share-support", resolved.SelectedChoiceId);
        Assert.Equal(new DateOnly(2026, 7, 11), resolved.ResolvedOn);
        Assert.Empty(simulator.PendingPlayerEvents());
        var newEdge = Assert.Single(world.Relationships.Except(relationshipsBefore));
        Assert.Equal((5, 2, true), (newEdge.Trust, newEdge.Affinity, newEdge.IsKnown));
        Assert.Equal(reflection.EligibleCharacters.OrderBy(id => id.Value), new[] { newEdge.From, newEdge.To }.OrderBy(id => id.Value));
        var outcome = world.History.Single(item => item.Type == "EventResolved" && item.RelatedEntityIds.Contains(reflection.Id.Value));
        Assert.Equal(new DateOnly(2026, 7, 11), outcome.Date);
        Assert.Contains(player.Value, outcome.RelatedEntityIds);
        Assert.Contains(reflection.TriggeringHistoryId.Value, outcome.RelatedEntityIds);
        Assert.All(reflection.EligibleCharacters, characterId => Assert.Contains(world.Memories,
            memory => memory.CharacterId == characterId && memory.HistoricalEventId == outcome.Id && memory.Summary == "Share the experience"));

        var path = Path.Combine(Path.GetTempPath(), $"terrace-player-event-{Guid.NewGuid():N}.json");
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var loadedSimulator = new CampaignSimulator(loaded);

            Assert.Equal(player, loaded.SelectedOrganizationId);
            Assert.Equal(world.IdentifierSequence, loaded.IdentifierSequence);
            Assert.Equal(DescribeEvents(world), DescribeEvents(loaded));
            Assert.Equal(world.Relationships, loaded.Relationships);
            Assert.Equal(world.Memories, loaded.Memories);
            Assert.Equal(world.History.Select(item => item.Id), loaded.History.Select(item => item.Id));
            Assert.Empty(loadedSimulator.PendingPlayerEvents());

            var target = new DateOnly(2026, 9, 1);
            simulator.AdvanceTo(target);
            loadedSimulator.AdvanceTo(target);

            Assert.Equal(DescribeEvents(world), DescribeEvents(loaded));
            Assert.Equal(world.History.Select(item => item.Id), loaded.History.Select(item => item.Id));
            Assert.Equal(world.Memories, loaded.Memories);
            Assert.Equal(world.Transactions, loaded.Transactions);
            Assert.Equal(world.Relationships, loaded.Relationships);
            Assert.Equal(world.IdentifierSequence, loaded.IdentifierSequence);
            Assert.Equal(simulator.PendingPlayerEvents().Select(item => item.Id), loadedSimulator.PendingPlayerEvents().Select(item => item.Id));
            Assert.NotEmpty(loadedSimulator.PendingPlayerEvents());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Pending_player_vacancy_survives_save_reload_and_resolves_identically()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var leader = world.Organizations[player].LeaderId!.Value;
        var simulator = new CampaignSimulator(world);
        simulator.Execute(new ChangeMembershipStatusCommand(player, leader, MembershipStatus.InactiveMember));
        simulator.AdvanceTo(world.CurrentDate.AddDays(1));
        var vacancy = Assert.Single(simulator.PendingPlayerEvents(), item => item.DefinitionId.Value == "leadership-crisis");

        var path = Path.Combine(Path.GetTempPath(), $"terrace-vacancy-{Guid.NewGuid():N}.json");
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var loadedSimulator = new CampaignSimulator(loaded);
            Assert.Null(loaded.Organizations[player].LeaderId);
            Assert.Contains(loadedSimulator.PendingPlayerEvents(), item => item.Id == vacancy.Id);
            Assert.NotNull(loadedSimulator.ChoiceUnavailableReason(vacancy.Id, "renew-confidence"));

            simulator.Execute(new ResolveEventCommand(vacancy.Id, "elect-successor"));
            loadedSimulator.Execute(new ResolveEventCommand(vacancy.Id, "elect-successor"));
            var target = new DateOnly(2026, 8, 15);
            simulator.AdvanceTo(target);
            loadedSimulator.AdvanceTo(target);

            Assert.NotNull(world.Organizations[player].LeaderId);
            Assert.Equal(world.Organizations[player].LeaderId, loaded.Organizations[player].LeaderId);
            Assert.Equal(world.Organizations[player].Cash, loaded.Organizations[player].Cash);
            Assert.Equal(DescribeEvents(world), DescribeEvents(loaded));
            Assert.Equal(world.History.Select(item => item.Id), loaded.History.Select(item => item.Id));
            Assert.Equal(world.Memories, loaded.Memories);
            Assert.Equal(world.IdentifierSequence, loaded.IdentifierSequence);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static IEnumerable<string> DescribeEvents(WorldState world) =>
        world.TriggeredEvents.Select(item => $"{item.Id.Value}|{item.DefinitionId.Value}|{item.OrganizationId.Value}|{item.TriggeredOn}|"
            + $"{item.TriggeringHistoryId.Value}|{string.Join(",", item.EligibleCharacters)}|{item.SelectedChoiceId}|{item.ResolvedOn}");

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
