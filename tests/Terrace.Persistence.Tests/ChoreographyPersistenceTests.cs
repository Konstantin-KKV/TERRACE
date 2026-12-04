using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public class ChoreographyPersistenceTests
{
    private static readonly FixtureId HomeFixture = new(Guid.Parse("40000000-0000-0000-0000-000000000001"));
    private static readonly FixtureId SecondHomeFixture = new(Guid.Parse("40000000-0000-0000-0000-000000000005"));
    private static readonly OrganizationId NorthStand = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId RailwayTerrace = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly DateOnly Matchday = new(2026, 7, 10);

    [Fact]
    public void Headquarters_uses_its_own_committed_preparation_and_recent_display()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var display = simulator.ConfirmChoreography(NorthStand, HomeFixture, ChoreographyCatalog.CoordinatedFlags);
        Assert.Equal(HeadquartersSituation.Normal, simulator.InspectHeadquartersOperations(NorthStand).Situation);
        simulator.AdvanceTo(Matchday.AddDays(-7));

        Assert.Equal(new HeadquartersOperatingStatus(HeadquartersSituation.Preparing, Matchday, display.ConfirmationHistoryId),
            simulator.InspectHeadquartersOperations(NorthStand));
        Assert.Equal(HeadquartersSituation.Normal, simulator.InspectHeadquartersOperations(RailwayTerrace).Situation);

        simulator.AdvanceTo(Matchday);
        var outcome = Assert.Single(world.Choreographies).Outcome!;
        Assert.Equal(new HeadquartersOperatingStatus(HeadquartersSituation.Celebrating, Matchday, outcome.HistoryId),
            simulator.InspectHeadquartersOperations(NorthStand));
        Assert.Equal(HeadquartersSituation.Normal, simulator.InspectHeadquartersOperations(RailwayTerrace).Situation);
        simulator.AdvanceTo(Matchday.AddDays(3));
        Assert.NotEqual(HeadquartersSituation.Celebrating, simulator.InspectHeadquartersOperations(NorthStand).Situation);
    }

    [Fact]
    public void Pending_joint_display_survives_save_load_and_reaches_the_same_relationship_outcome()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.Execute(new ProposeJointChoreographyCommand(NorthStand, HomeFixture, ChoreographyCatalog.CardStripes, RailwayTerrace));
        simulator.AdvanceTo(Matchday.AddDays(-1));
        Assert.Null(world.Choreographies.Single().Outcome);

        WithTempFile("choreography-pending", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(JsonCampaignStore.StandardFormatVersion, json["FormatVersion"]!.GetValue<int>());
            Assert.Single(json["Choreographies"]!.AsArray());
            Assert.Single(json["ChoreographyProposals"]!.AsArray());
            Assert.Empty(json["OrganizationRelationships"]!.AsArray());

            var loaded = store.Load(path);
            var loadedSimulator = new CampaignSimulator(loaded);
            Assert.Equal(Describe(world), Describe(loaded));
            Assert.Equal((910m, 570m), (loaded.Organizations[NorthStand].Cash, loaded.Organizations[RailwayTerrace].Cash));

            // A retry after reload is still rejected and charges nobody.
            var sequence = loaded.IdentifierSequence;
            Assert.Throws<InvalidOperationException>(() => loadedSimulator.Execute(
                new ProposeJointChoreographyCommand(NorthStand, HomeFixture, ChoreographyCatalog.CardStripes, RailwayTerrace)));
            Assert.Throws<InvalidOperationException>(() => loadedSimulator.Execute(
                new ConfirmChoreographyCommand(NorthStand, HomeFixture, ChoreographyCatalog.CoordinatedFlags)));
            Assert.Equal((910m, 570m, sequence), (loaded.Organizations[NorthStand].Cash, loaded.Organizations[RailwayTerrace].Cash, loaded.IdentifierSequence));

            var target = Matchday.AddDays(5);
            simulator.AdvanceTo(target);
            loadedSimulator.AdvanceTo(target);

            var outcome = loaded.Choreographies.Single().Outcome!;
            Assert.Equal((ChoreographyResult.Complete, 4), (outcome.Result, outcome.Participants));
            var edge = loadedSimulator.OrganizationRelationshipBetween(RailwayTerrace, NorthStand)!;
            Assert.Equal((6, 4, 5, outcome.RelationshipHistoryId), (edge.Trust, edge.Affinity, edge.Reliability, edge.LastHistoryId));
            Assert.Contains(loaded.History, item => item.Id == edge.LastHistoryId && item.Type == "OrganizationRelationshipChanged");
            Assert.Equal(Describe(world), Describe(loaded));
            Assert.Equal(world.OrganizationRelationships, loaded.OrganizationRelationships);
            Assert.Equal(world.History.Select(item => (item.Id, item.Type, item.Description)), loaded.History.Select(item => (item.Id, item.Type, item.Description)));
            Assert.Equal(world.Transactions, loaded.Transactions);
            Assert.Equal(world.Memories, loaded.Memories);
            Assert.Equal(world.Relationships, loaded.Relationships);
            Assert.Equal(world.Fixtures, loaded.Fixtures);
            Assert.Equal(world.IdentifierSequence, loaded.IdentifierSequence);
        });
    }

    [Fact]
    public void Resolved_outcome_declined_proposal_and_relationship_are_still_there_after_reload()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.ProposeJointChoreography(NorthStand, HomeFixture, ChoreographyCatalog.CoordinatedFlags, RailwayTerrace);
        simulator.AdvanceTo(Matchday);
        // Round 3 (7 August) is asked for too late, on 5 August: a recorded refusal.
        simulator.AdvanceTo(new DateOnly(2026, 8, 5));
        var declined = simulator.ProposeJointChoreography(NorthStand, SecondHomeFixture, ChoreographyCatalog.CardStripes, RailwayTerrace);
        Assert.Equal(ProposalResponse.Declined, declined.Response);

        WithTempFile("choreography-resolved", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var loadedSimulator = new CampaignSimulator(loaded);

            Assert.Equal(Describe(world), Describe(loaded));
            Assert.Equal(world.OrganizationRelationships, loaded.OrganizationRelationships);
            Assert.Equal(2, loaded.OrganizationRelationships.Count);
            var settled = loadedSimulator.ChoreographyFor(NorthStand, HomeFixture)!;
            Assert.Equal(ChoreographyResult.Complete, settled.Outcome!.Result);
            Assert.Equal(ChoreographyCatalog.Find(ChoreographyCatalog.CoordinatedFlags)!.Pattern, settled.Pattern);
            Assert.Contains(loaded.History, item => item.Id == settled.Outcome.HistoryId && item.Type == "ChoreographyOutcome");
            Assert.Equal(new[] { ProposalResponse.Accepted, ProposalResponse.Declined }, loaded.ChoreographyProposals.Select(item => item.Response));
            Assert.Equal(declined, loaded.ChoreographyProposals[1]);
            Assert.Null(loadedSimulator.ChoreographyFor(NorthStand, SecondHomeFixture));

            // Play continues identically: nothing about the settled display is repeated.
            var target = new DateOnly(2026, 8, 20);
            simulator.AdvanceTo(target);
            loadedSimulator.AdvanceTo(target);
            Assert.Equal(Describe(world), Describe(loaded));
            Assert.Equal(world.OrganizationRelationships, loaded.OrganizationRelationships);
            Assert.Single(loaded.History, item => item.Type == "ChoreographyOutcome");
            Assert.Single(loaded.History, item => item.Type == "OrganizationRelationshipChanged");
            Assert.Equal(world.Transactions, loaded.Transactions);
            Assert.Equal(world.IdentifierSequence, loaded.IdentifierSequence);
        });
    }

    [Fact]
    public void Version_four_save_loads_without_choreography_state_and_can_start_the_loop()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.ConfirmMatchdayPlan(NorthStand, HomeFixture, MatchdayPlanCatalog.HomeBanner);
        simulator.AdvanceTo(new DateOnly(2026, 7, 3));

        WithTempFile("v4", path =>
        {
            var store = new JsonCampaignStore();
            Mutate(store, world, path, json => LegacySaveShape.Downgrade(json, 4));
            Assert.Null(JsonNode.Parse(File.ReadAllText(path))!["Choreographies"]);

            var loaded = store.Load(path);
            Assert.Empty(loaded.Choreographies);
            Assert.Empty(loaded.ChoreographyProposals);
            Assert.Empty(loaded.OrganizationRelationships);
            Assert.Single(loaded.Seasons);
            Assert.Equal(world.Fixtures, loaded.Fixtures);
            Assert.Equal(world.MatchdayPlans.Single().Id, loaded.MatchdayPlans.Single().Id);
            Assert.Equal(world.IdentifierSequence, loaded.IdentifierSequence);

            // The uninterrupted campaign and the upgraded version 4 save play the new loop identically.
            var loadedSimulator = new CampaignSimulator(loaded);
            foreach (var each in new[] { simulator, loadedSimulator })
            {
                Assert.Equal(ProposalResponse.Accepted,
                    each.ProposeJointChoreography(NorthStand, HomeFixture, ChoreographyCatalog.CardStripes, RailwayTerrace).Response);
                each.AdvanceTo(Matchday);
            }

            Assert.Equal(Describe(world), Describe(loaded));
            Assert.Equal(world.OrganizationRelationships, loaded.OrganizationRelationships);
            Assert.Equal(2, loaded.OrganizationRelationships.Count);
            Assert.Equal(world.Fixtures, loaded.Fixtures);
            Assert.NotNull(loaded.MatchdayPlans.Single().Outcome);
        });
    }

    [Fact]
    public void Inconsistent_or_misversioned_choreography_data_is_rejected_on_load()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.ProposeJointChoreography(NorthStand, HomeFixture, ChoreographyCatalog.CoordinatedFlags, RailwayTerrace);
        simulator.AdvanceTo(Matchday);

        WithTempFile("choreography-invalid", path =>
        {
            var store = new JsonCampaignStore();

            // An older writer could not have produced choreography or organization-relationship state.
            Mutate(store, world, path, json => json["FormatVersion"] = 4);
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            Mutate(store, world, path, json => json["FormatVersion"] = JsonCampaignStore.CurrentFormatVersion + 1);
            Assert.Throws<InvalidDataException>(() => store.Load(path));

            Mutate(store, world, path, json => json["Choreographies"]![0]!["FixtureId"] = Guid.NewGuid().ToString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            // Away fixture for the organizer.
            Mutate(store, world, path, json => json["Choreographies"]![0]!["FixtureId"] = "40000000-0000-0000-0000-000000000002");
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            // A partner without the accepted proposal behind it.
            Mutate(store, world, path, json => json["ChoreographyProposals"]!.AsArray().Clear());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            Mutate(store, world, path, json => json["ChoreographyProposals"]![0]!["Response"] = (int)ProposalResponse.Declined);
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            // The same organization committed twice at one fixture (here: the partner also saved as an organizer).
            Mutate(store, world, path, json =>
            {
                var copy = JsonNode.Parse(json["Choreographies"]![0]!.ToJsonString())!.AsObject();
                copy["Id"] = Guid.NewGuid().ToString();
                copy["OrganizationId"] = RailwayTerrace.Value.ToString();
                copy["Partner"] = null;
                json["Choreographies"]!.AsArray().Add(copy);
            });
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            // A participant counted on both sides.
            Mutate(store, world, path, json =>
            {
                var outcome = json["Choreographies"]![0]!["Outcome"]!;
                outcome["PartnerParticipantIds"]!.AsArray().Add(outcome["OrganizerParticipantIds"]![0]!.GetValue<string>());
            });
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            // Relationship edges: out of range, duplicated, or pointing at a missing organization.
            Mutate(store, world, path, json => json["OrganizationRelationships"]![0]!["Reliability"] = 101);
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            Mutate(store, world, path, json => json["OrganizationRelationships"]!.AsArray()
                .Add(JsonNode.Parse(json["OrganizationRelationships"]![0]!.ToJsonString())));
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            Mutate(store, world, path, json => json["OrganizationRelationships"]![0]!["To"] = Guid.NewGuid().ToString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));

            // The unmodified save still loads, so a failed load is a clean rejection rather than a partial state.
            store.Save(world, path);
            Assert.Equal(Describe(world), Describe(store.Load(path)));
        });
    }

    private static void Mutate(JsonCampaignStore store, WorldState world, string path, Action<JsonObject> change)
    {
        store.Save(world, path);
        var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        change(json);
        File.WriteAllText(path, json.ToJsonString());
    }

    private static void WithTempFile(string label, Action<string> body)
    {
        var path = Path.Combine(Path.GetTempPath(), $"terrace-{label}-{Guid.NewGuid():N}.json");
        try
        {
            body(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static IEnumerable<string> Describe(WorldState world) =>
        world.Choreographies.Select(item =>
                $"C|{item.Id.Value}|{item.OrganizationId.Value}|{item.FixtureId.Value}|{item.LayoutId}|{item.LayoutLabel}|{string.Join("/", item.Pattern)}|"
                + $"{item.MinimumParticipants}|{item.Cost}|{item.ConfirmedOn}|{item.TransactionId}|{item.ConfirmationHistoryId.Value}|"
                + (item.Partner is not { } partner ? "solo" : $"{partner.OrganizationId.Value}|{partner.ProposalId.Value}|{partner.Cost}|{partner.TransactionId}") + "|"
                + (item.Outcome is not { } outcome
                    ? "pending"
                    : $"{outcome.ResolvedOn}|{outcome.Result}|{string.Join(",", outcome.OrganizerParticipants)}|{string.Join(",", outcome.PartnerParticipants)}|"
                      + $"{outcome.HistoryId.Value}|{outcome.RelationshipHistoryId?.Value}"))
            .Concat(world.ChoreographyProposals.Select(item => $"P|{item}"));
}
