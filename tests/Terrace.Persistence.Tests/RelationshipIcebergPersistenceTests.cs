using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public class RelationshipIcebergPersistenceTests
{
    private static readonly OrganizationId NorthStand = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId RailwayTerrace = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly FixtureId HomeFixture = new(Guid.Parse("40000000-0000-0000-0000-000000000001"));
    private static readonly DateOnly Start = new(2026, 7, 1);

    [Fact]
    public void Private_obligation_does_not_change_the_other_observers_dossiers_or_history_after_reload()
    {
        var baseline = CampaignFactory.CreateNewCampaign();
        var changed = CampaignFactory.CreateNewCampaign();
        var index = changed.RelationshipFacts.FindIndex(f => f.Id == CampaignFactory.PilotPrivateCommitmentId);
        Assert.True(index >= 0);
        var original = changed.RelationshipFacts[index];
        Assert.Equal(FactVisibility.Private, original.Visibility);
        changed.RelationshipFacts[index] = original with { Amount = 321m, Description = "Private obligation for 321 units" };

        static string Visible(WorldState world)
        {
            var sim = new CampaignSimulator(world);
            var views = world.Organizations.Keys.Where(id => id != NorthStand)
                .Select(id => sim.ViewIceberg(NorthStand, id)).ToArray();
            return System.Text.Json.JsonSerializer.Serialize(new { views, History = sim.VisibleHistory(NorthStand) });
        }

        var expected = Visible(baseline);
        Assert.Equal(expected, Visible(changed));
        WithTempFile("observer-pair", path =>
        {
            var store = new JsonCampaignStore();
            foreach (var world in new[] { baseline, changed })
            {
                store.Save(world, path);
                var restored = store.Load(path);
                Assert.Equal(world.RelationshipFacts[index], restored.RelationshipFacts[index]);
                Assert.Equal(expected, Visible(restored));
            }
        });
    }

    [Fact]
    public void Claims_evidence_and_an_open_advance_survive_reload_and_continue_identically()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var finances = simulator.InquireAboutOrganization(NorthStand, RailwayTerrace);
        simulator.CorroborateClaim(NorthStand, finances.Id, EvidenceMethod.SecondSource);
        simulator.CorroborateClaim(NorthStand, finances.Id, EvidenceMethod.DirectQuestion); // evaded
        simulator.HoldOpenMeeting(NorthStand, RailwayTerrace);
        simulator.Execute(new ResolveEventCommand(simulator.PendingPlayerEvents().Single().Id, "advance-funds"));
        simulator.AdvanceTo(Start.AddDays(10));

        WithTempFile("iceberg-open-advance", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(JsonCampaignStore.StandardFormatVersion, json["FormatVersion"]!.GetValue<int>());
            Assert.Single(json["KnowledgeClaims"]!.AsArray());

            var loaded = store.Load(path);
            var loadedSimulator = new CampaignSimulator(loaded);
            Assert.Equal(Describe(world), Describe(loaded));
            Assert.Equal(Render(simulator.ViewIceberg(NorthStand, RailwayTerrace)), Render(loadedSimulator.ViewIceberg(NorthStand, RailwayTerrace)));
            Assert.Equal(Render(simulator.ViewIceberg(RailwayTerrace, NorthStand)), Render(loadedSimulator.ViewIceberg(RailwayTerrace, NorthStand)));
            Assert.Equal(simulator.VisibleHistory(RailwayTerrace), loadedSimulator.VisibleHistory(RailwayTerrace));

            // The advance falls due after the reload: the same missed repayment, grievance, and identifiers either way.
            var target = Start.AddDays(40);
            simulator.AdvanceTo(target);
            loadedSimulator.AdvanceTo(target);
            Assert.Single(loaded.History, item => item.Type == "ObligationMissed");
            Assert.Equal(Describe(world), Describe(loaded));
            Assert.Equal(world.Transactions, loaded.Transactions);
            Assert.Equal(world.OrganizationRelationships, loaded.OrganizationRelationships);
            Assert.Equal(world.IdentifierSequence, loaded.IdentifierSequence);
        });
    }

    [Fact]
    public void Pending_request_keeps_its_counterpart_and_knowledge_gated_choice_after_reload()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var finances = simulator.InquireAboutOrganization(NorthStand, RailwayTerrace);
        simulator.CorroborateClaim(NorthStand, finances.Id, EvidenceMethod.SecondSource);
        simulator.HoldOpenMeeting(NorthStand, RailwayTerrace);
        var request = simulator.PendingPlayerEvents().Single();

        WithTempFile("iceberg-pending-request", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var loadedSimulator = new CampaignSimulator(loaded);

            var reloaded = loadedSimulator.PendingPlayerEvents().Single();
            Assert.Equal((request.Id, (OrganizationId?)RailwayTerrace), (reloaded.Id, reloaded.CounterpartOrganizationId));
            Assert.Equal(simulator.OfferedChoices(request.Id).Select(choice => choice.Id), loadedSimulator.OfferedChoices(request.Id).Select(choice => choice.Id));
            Assert.Contains(loadedSimulator.OfferedChoices(request.Id), choice => choice.Id == "support-in-kind");
            Assert.Equal(ClaimTopic.Finances, loaded.EventDefinitions[RelationshipIcebergPolicy.AdvanceRequest].Choices
                .Single(choice => choice.Id == "support-in-kind").RequiresCorroboratedTopic);
            Assert.Equal(RelationshipIcebergPolicy.AdvanceRepaymentDays, loaded.EventDefinitions[RelationshipIcebergPolicy.AdvanceRequest].Choices
                .Single(choice => choice.Id == "advance-funds").Effects[0].Days);

            simulator.Execute(new ResolveEventCommand(request.Id, "support-in-kind"));
            loadedSimulator.Execute(new ResolveEventCommand(request.Id, "support-in-kind"));
            Assert.Equal(Describe(world), Describe(loaded));
            Assert.Equal(world.OrganizationRelationships, loaded.OrganizationRelationships);
        });
    }

    [Fact]
    public void Version_5_save_keeps_its_edges_and_history_and_gains_no_invented_knowledge()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.ProposeJointChoreography(NorthStand, HomeFixture, ChoreographyCatalog.CoordinatedFlags, RailwayTerrace);
        simulator.AdvanceTo(new DateOnly(2026, 7, 12));

        WithTempFile("iceberg-legacy-v5", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            LegacySaveShape.Downgrade(json, 5);
            File.WriteAllText(path, json.ToJsonString());

            var loaded = store.Load(path);
            var loadedSimulator = new CampaignSimulator(loaded);
            Assert.Empty(loaded.RelationshipFacts);
            Assert.Empty(loaded.HiddenMotives);
            Assert.Empty(loaded.InformationLeads);
            Assert.Empty(loaded.KnowledgeClaims);
            Assert.Equal(world.OrganizationRelationships, loaded.OrganizationRelationships);
            Assert.Equal(world.History.Select(item => (item.Id, item.Type, item.Description)), loaded.History.Select(item => (item.Id, item.Type, item.Description)));
            Assert.All(loaded.History, item => Assert.Null(item.RestrictedTo));

            // Each side sees its own edge, never the other's; the old record is shown by its cause only.
            var view = loadedSimulator.ViewIceberg(NorthStand, RailwayTerrace);
            var text = Render(view);
            Assert.Contains("Our own assessment of Railway Terrace Group: trust +6, affinity +4, reliability +5", text, StringComparison.Ordinal);
            Assert.DoesNotContain("now regards", text, StringComparison.Ordinal);
            Assert.Equal(RelationshipTier.B, view.Tier.Visible);
            Assert.DoesNotContain(loadedSimulator.VisibleHistory(NorthStand), entry => entry.Text.Contains("now regards", StringComparison.Ordinal));
            Assert.Contains("nothing new", view.InquiryUnavailableReason, StringComparison.Ordinal);

            // Without the authored motive, a meeting raises no request; nothing about the past is fabricated.
            var historyBefore = loaded.History.Count;
            loadedSimulator.HoldOpenMeeting(NorthStand, RailwayTerrace);
            Assert.Empty(loadedSimulator.PendingPlayerEvents().Where(item => item.DefinitionId == RelationshipIcebergPolicy.AdvanceRequest));
            Assert.Equal(new[] { "OpenMeetingHeld" }, loaded.History.Skip(historyBefore).Select(item => item.Type));

            store.Save(loaded, path);
            var resaved = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(JsonCampaignStore.StandardFormatVersion, resaved["FormatVersion"]!.GetValue<int>());
            Assert.Empty(resaved["HiddenMotives"]!.AsArray());
            Assert.Empty(resaved["KnowledgeClaims"]!.AsArray());
        });
    }

    [Fact]
    public void Invalid_or_impossible_iceberg_data_rejects_the_whole_load()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.InquireAboutOrganization(NorthStand, RailwayTerrace);
        simulator.HoldOpenMeeting(NorthStand, RailwayTerrace);
        var store = new JsonCampaignStore();

        WithTempFile("iceberg-invalid", path =>
        {
            void Rejects(Action<JsonObject> change)
            {
                Mutate(store, world, path, change);
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }

            Rejects(json => json["FormatVersion"] = 5);
            Rejects(json => json["KnowledgeClaims"]![0]!["SubjectId"] = NorthStand.Value.ToString());
            Rejects(json => json["KnowledgeClaims"]![0]!["LeadId"] = CampaignFactory.PilotStandRumorLeadId.Value.ToString());
            Rejects(json => json["KnowledgeClaims"]!.AsArray().Add(json["KnowledgeClaims"]![0]!.DeepClone()));
            Rejects(json => json["InformationLeads"]![0]!["BasisId"] = Guid.NewGuid().ToString());
            Rejects(json => json["HiddenMotives"]![0]!["HolderId"] = Guid.NewGuid().ToString());
            Rejects(json => json["RelationshipFacts"]![0]!["From"] = Guid.NewGuid().ToString());
            Rejects(json => json["TriggeredEvents"]!.AsArray().Single(item => item!["CounterpartOrganizationId"] is not null)!["CounterpartOrganizationId"] = NorthStand.Value.ToString());

            // The unchanged save still loads.
            store.Save(world, path);
            Assert.Equal(Describe(world), Describe(store.Load(path)));
        });
    }

    private static string Describe(WorldState world) =>
        string.Join("\n", new[]
            {
                $"{world.CurrentDate}|{world.IdentifierSequence}|{world.Organizations[NorthStand].Cash}|{world.Organizations[RailwayTerrace].Cash}"
            }
            .Concat(world.RelationshipFacts.Select(fact => fact.ToString()))
            .Concat(world.HiddenMotives.Select(motive => motive.ToString()))
            .Concat(world.InformationLeads.Select(lead => lead.ToString()))
            .Concat(world.KnowledgeClaims.Select(claim => $"{claim with { Evidence = Array.Empty<ClaimEvidence>() }}|{string.Join(";", claim.Evidence)}"))
            .Concat(world.History.Select(item => $"{item.Id}|{item.Type}|{item.Description}|{string.Join(",", item.RestrictedTo?.Select(id => id.Value) ?? Array.Empty<Guid>())}"))
            .Concat(world.TriggeredEvents.Select(item => $"{item with { EligibleCharacters = Array.Empty<CharacterId>() }}|{string.Join(",", item.EligibleCharacters)}")));

    private static string Render(RelationshipIcebergView view) =>
        string.Join("\n", new[] { RelationshipTierPolicy.Label(view.Tier.Visible), view.Tier.Uncertainty, view.TheirView,
                view.InquiryUnavailableReason ?? string.Empty, view.MeetingUnavailableReason ?? string.Empty }
            .Concat(view.Tier.Reasons)
            .Concat(view.AboveSurface.Select(entry => $"{entry.Basis}: {entry.Text}"))
            .Concat(view.BelowSurface.Select(entry => $"{entry.Basis}: {entry.Text}"))
            .Concat(view.Claims.SelectMany(claim => new[] { claim.Statement, claim.Status.ToString() }.Concat(claim.Evidence))));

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
}
