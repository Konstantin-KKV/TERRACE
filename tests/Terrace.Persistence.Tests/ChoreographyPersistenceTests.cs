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

    [Theory]
    [InlineData(ChoreographyCatalog.CardStripes, StandProgramme.Panorama, EditionResult.ClothOnly)]
    [InlineData(ChoreographyCatalog.CoordinatedFlags, StandProgramme.Panorama, EditionResult.AsOrdered)]
    [InlineData(ChoreographyCatalog.CoordinatedFlags, StandProgramme.Colours, EditionResult.AsOrdered)]
    [InlineData(ChoreographyCatalog.CoordinatedFlags, StandProgramme.Lights, EditionResult.AsOrdered)]
    [InlineData(ChoreographyCatalog.CoordinatedFlags, StandProgramme.Paper, EditionResult.AsOrdered)]
    public void Programme_settles_only_once_and_rejects_rewritten_receipts(string layout, StandProgramme choice, EditionResult expected)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var order = sim.ConfirmChoreography(NorthStand, HomeFixture, layout);
        var before = world.Organizations[NorthStand].Cash;
        var edition = sim.OrderStandEdition(NorthStand, HomeFixture, choice);
        Assert.Throws<InvalidOperationException>(() => sim.OrderStandEdition(NorthStand, HomeFixture, choice));
        Assert.Equal(before - StandEdition.Price(choice), world.Organizations[NorthStand].Cash);
        Assert.Equal(order, sim.ChoreographyFor(NorthStand, HomeFixture)! with { Edition = null });
        WithTempFile("programme", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var active = store.Load(path);
            var replay = new CampaignSimulator(active);
            replay.AdvanceTo(Matchday);
            store.Save(active, path, compress: true);
            var settled = store.Load(path);
            Assert.Equal(edition with { Result = expected }, new CampaignSimulator(settled).ChoreographyFor(NorthStand, HomeFixture)!.Edition);
            Assert.Single(settled.Transactions.Where(t => t.Category == StandEdition.Category));
            foreach (var field in new[] { "Result", "Programme", "Cost", "Payment", "Receipt" })
            {
                Mutate(store, settled, path, json =>
                {
                    var written = json["Choreographies"]![0]!["Edition"]!;
                    if (field is "Payment" or "Receipt") written[field] = Guid.NewGuid().ToString();
                    else written[field] = 192;
                });
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Mutate(store, settled, path, json => json["Choreographies"]![0]!["Outcome"]!["ResolvedOn"] = "2099-01-01");
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            Mutate(store, settled, path, json => json["Choreographies"]![0]!["Outcome"]!["OrganizerParticipantIds"]![0] = Guid.NewGuid());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            Mutate(store, settled, path, json => json["FormatVersion"] = 39);
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Matchday_approval_is_rebuilt_from_dated_decisions_even_when_the_crew_was_complete(bool transfer)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        sim.ConfirmChoreography(NorthStand, HomeFixture, ChoreographyCatalog.CoordinatedFlags);
        sim.OrderStandEdition(NorthStand, HomeFixture, StandProgramme.Panorama);
        if (transfer)
        {
            sim.FollowClubTransition(NorthStand);
            sim.AdvanceTo(Matchday.AddDays(-4));
            sim.RequestSupporterCredentials(NorthStand);
        }
        sim.AdvanceTo(Matchday);
        var expected = transfer ? EditionResult.PermissionWithdrawn : EditionResult.AsOrdered;
        WithTempFile("programme-policy", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            Assert.Equal(expected,store.Load(path).Choreographies[0].Edition!.Result);
            Mutate(store,world,path,json => json["Choreographies"]![0]!["Edition"]!["Result"] =
                (int)(transfer ? EditionResult.AsOrdered : EditionResult.PermissionWithdrawn));
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
    }

    [Theory]
    [InlineData(false, "Изменились планы группы")]
    [InlineData(true, "Not enough time for rehearsal")]
    public void Withdrawal_records_the_complete_paid_total_and_original_note(bool extra,string reason)
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=new CampaignSimulator(world);
        var original=sim.ConfirmChoreography(NorthStand,HomeFixture,ChoreographyCatalog.CardStripes);
        var edition=extra ? sim.OrderStandEdition(NorthStand,HomeFixture,StandProgramme.Panorama) : null;
        var paid=world.Transactions.ToArray();
        var stop=sim.CancelChoreography(NorthStand,HomeFixture," "+reason+" ");
        Assert.Equal(paid,world.Transactions);
        var notice=world.History.Single(h=>h.Id==stop.Cancellation!.HistoryId);
        Assert.EndsWith(reason,notice.Description);
        Assert.Contains(extra ? "(188.00 units)" : "(140.00 units)",notice.Description);
        Assert.Equal(original.TransactionId,stop.TransactionId);
        sim.AdvanceTo(Matchday);
        WithTempFile("withdrawn-price",path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var restored=store.Load(path);
            var after=restored.Choreographies.Single(c=>c.Id==stop.Id);
            Assert.Equal(reason,after.Cancellation!.Reason);
            Assert.Equal(edition,after.Edition);
            Assert.Null(after.Outcome);
            Assert.Equal(notice.Description,restored.History.Single(h=>h.Id==notice.Id).Description);
        });
    }

    [Fact]
    public void Programme_cannot_be_charged_to_a_partner_or_an_unfunded_or_cancelled_print()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        Assert.Equal(StandPermission.NoMandate, sim.EditionPermission(NorthStand, HomeFixture, StandProgramme.Paper));
        sim.ConfirmChoreography(NorthStand, HomeFixture, ChoreographyCatalog.CoordinatedFlags);
        Assert.Equal(StandPermission.NoMandate, sim.EditionPermission(RailwayTerrace, HomeFixture, StandProgramme.Paper));
        world.Organizations[NorthStand] = world.Organizations[NorthStand] with { Cash = 24 };
        Assert.Equal(StandPermission.Funds, sim.EditionPermission(NorthStand, HomeFixture, StandProgramme.Lights));
        var paid = sim.OrderStandEdition(NorthStand, HomeFixture, StandProgramme.Paper);
        sim.CancelChoreography(NorthStand, HomeFixture, "Withdrawn before the match");
        sim.AdvanceTo(Matchday);
        Assert.Equal(StandPermission.NoMandate, sim.EditionPermission(NorthStand, HomeFixture, StandProgramme.Colours));
        WithTempFile("withdrawn", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var result = new CampaignSimulator(store.Load(path)).ChoreographyFor(NorthStand, HomeFixture)!;
            Assert.Equal(paid, result.Edition);
            Assert.NotNull(result.Cancellation);
            Assert.Null(result.Outcome);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Printed_lot_counts_even_covered_cells_and_checks_both_receipts_after_reload(bool joint)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var cards = new DesignElement(DesignElementKind.Cards, 0, 0, 2, 3, DesignColour.White, DesignMaterial.Card) { LayerId = Guid.NewGuid() };
        var foil = cards with { LayerId = Guid.NewGuid(), Material = DesignMaterial.Foil, Colour = DesignColour.Red };
        var design = sim.SaveStandDesign(NorthStand, null, "Paper trail", StandDesignCatalog.LowerBlock,
            [cards, foil, cards with { LayerId = Guid.NewGuid(), Hidden = true }]);
        var layout = StandDesignCatalog.LayoutIdFor(design.Id, 1);
        Assert.Null(sim.PrintMaterialsFor(NorthStand, HomeFixture));
        if (joint) Assert.Equal(ProposalResponse.Accepted, sim.ProposeJointChoreography(NorthStand, HomeFixture, layout, RailwayTerrace).Response);
        else sim.ConfirmChoreography(NorthStand, HomeFixture, layout);
        sim.SaveStandDesign(NorthStand, design.Id, design.Name, StandDesignCatalog.LowerBlock, [foil with { Width = 4 }]);
        Assert.Throws<InvalidOperationException>(() => sim.ConfirmChoreography(NorthStand, HomeFixture, layout));
        WithTempFile("print-lot", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path, compress: true);
            var reloaded = store.Load(path);
            var client = new CampaignSimulator(reloaded);
            var lot = Assert.IsType<PrintMaterialLot>(client.PrintMaterialsFor(NorthStand, HomeFixture));
            Assert.Equal(1, lot.Revision);
            Assert.Equal(12, lot.Total);
            Assert.Equal(6, lot.Cells[DesignMaterial.Card]);
            Assert.Equal(6, lot.Cells[DesignMaterial.Foil]);
            Assert.Equal(PrintCustody.Reserved, lot.Custody);
            var partner = client.PrintMaterialsFor(RailwayTerrace, HomeFixture);
            if (joint) Assert.Equal(lot.OrderId, partner!.OrderId);
            else Assert.Null(partner);
            Assert.Equal(joint ? 2 : 1, reloaded.Transactions.Count(t => t.Category == ChoreographyCatalog.LedgerCategory));
            client.AdvanceTo(Matchday);
            var issued = client.PrintMaterialsFor(NorthStand, HomeFixture)!;
            Assert.Equal(PrintCustody.Issued, issued.Custody);
            Assert.Equal(lot.ReceiptId, issued.ReceiptId);
            Assert.Equal(lot.Total, issued.Total);

            var charge = reloaded.Transactions.Single(t => t.Id == (lot.PartnerReceiptId ?? lot.ReceiptId));
            reloaded.Transactions.Add(charge);
            Assert.Null(client.PrintMaterialsFor(NorthStand, HomeFixture));
            reloaded.Transactions.Remove(charge);
            reloaded.Transactions.Remove(charge);
            Assert.Null(client.PrintMaterialsFor(NorthStand, HomeFixture));
            reloaded.Transactions.Add(charge with { Amount = charge.Amount + 1m });
            Assert.Null(client.PrintMaterialsFor(NorthStand, HomeFixture));
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cancelled_revision_survives_reload_on_both_sides_of_kickoff(bool compress)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var layer = new DesignElement(DesignElementKind.Cards, 0, 0, 2, 3, DesignColour.White, DesignMaterial.Card);
        var design = sim.SaveStandDesign(NorthStand, null, "North end", StandDesignCatalog.LowerBlock, [layer]);
        var layout = StandDesignCatalog.LayoutIdFor(design.Id, 1);
        var paid = sim.ConfirmChoreography(NorthStand, HomeFixture, layout);
        WithTempFile("withdrawn-design", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var old = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.True(old["FormatVersion"]!.GetValue<int>() < 31);
            Assert.False(old["Choreographies"]![0]!.AsObject().ContainsKey("Cancellation"));
            var migrated = store.Load(path);
            var resumed = new CampaignSimulator(migrated);
            Assert.Null(resumed.ChoreographyFor(NorthStand, HomeFixture)!.Cancellation);
            resumed.AdvanceTo(Matchday.AddDays(-2));
            var withdrawn = resumed.CancelChoreography(NorthStand, HomeFixture, "Переносим показ на следующий матч");
            resumed.SaveStandDesign(NorthStand, design.Id, design.Name, StandDesignCatalog.LowerBlock,
                [layer with { Colour = DesignColour.Red }]);
            store.Save(migrated, path, compress: compress);
            if (!compress) Assert.Equal(31, JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!.GetValue<int>());
            var before = store.Load(path);
            var replay = new CampaignSimulator(before);
            Assert.Throws<InvalidOperationException>(() => replay.ConfirmChoreography(NorthStand, HomeFixture, layout));
            replay.AdvanceTo(Matchday);
            store.Save(before, path, compress: compress);
            var after = store.Load(path);
            var record = Assert.Single(after.Choreographies);
            Assert.Equal(withdrawn.Cancellation, record.Cancellation);
            Assert.Equal(paid.ConfirmationHistoryId, record.ConfirmationHistoryId);
            Assert.Equal(paid.Design, record.Design);
            Assert.Equal(paid.Pattern, record.Pattern);
            Assert.Null(record.Outcome);
            Assert.Single(after.Transactions.Where(item => item.Id == paid.TransactionId && item.Amount == -paid.Cost));
            var use = Assert.Single(new CampaignSimulator(after).StandDesignUses(design.Id));
            Assert.Equal(1, use.Revision);
            Assert.Equal(withdrawn.Cancellation, use.Cancellation);
            Assert.Null(use.Result);
            var project = new CampaignSimulator(after).ReadRevisionUse(design.Id, 1);
            Assert.Equal(0, project.Shown);
            Assert.Null(project.LastDate);
            Assert.Equal(0, project.Inventory!.Bookings);
            var stored = new CampaignSimulator(after).PrintMaterialsFor(NorthStand, HomeFixture)!;
            Assert.Equal(PrintCustody.Retained, stored.Custody);
            Assert.Equal(6, stored.Total);
            Assert.Equal(paid.TransactionId, stored.ReceiptId);
            Assert.Null(use.Participants);
            Assert.Null(use.Quality);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_joint_display_cannot_be_loaded_as_a_cancelled_solo_order(bool dropPartner)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var proposal = simulator.ProposeJointChoreography(NorthStand, HomeFixture, ChoreographyCatalog.CardStripes, RailwayTerrace);
        Assert.Equal(ProposalResponse.Accepted, proposal.Response);
        WithTempFile("withdrawn-partnership", path =>
        {
            var store = new JsonCampaignStore();
            Mutate(store, world, path, json =>
            {
                var order = json["Choreographies"]![0]!;
                json["FormatVersion"] = 31;
                if (dropPartner) order["Partner"] = null;
                order["Cancellation"] = new JsonObject
                {
                    ["CancelledOn"] = "2026-07-01", ["Reason"] = "No consent", ["HistoryId"] = Guid.NewGuid()
                };
            });
            var exception = Assert.Throws<InvalidDataException>(() => store.Load(path));
            Assert.Contains("does not permit this cancellation", exception.Message, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData("old-version")]
    [InlineData("no-record")]
    [InlineData("orphaned")]
    [InlineData("missing-payment")]
    [InlineData("wrong-confirmation")]
    [InlineData("lost-reason")]
    [InlineData("changed-reason")]
    [InlineData("wrong-date")]
    [InlineData("matchday")]
    [InlineData("false-result")]
    [InlineData("duplicate-record")]
    public void Cancelled_display_requires_its_original_order_and_one_matching_decision(string issue)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var paid = sim.ConfirmChoreography(NorthStand, HomeFixture, ChoreographyCatalog.CardStripes);
        sim.AdvanceTo(Matchday.AddDays(-2));
        sim.CancelChoreography(NorthStand, HomeFixture, "Crew unavailable");
        WithTempFile("damaged-withdrawal", path =>
        {
            var store = new JsonCampaignStore();
            Mutate(store, world, path, json =>
            {
                var order = json["Choreographies"]![0]!;
                var saved = order["Cancellation"]!;
                var history = json["History"]!.AsArray();
                var record = history.Single(h => h!["Type"]!.GetValue<string>() == ChoreographyCancellation.HistoryType)!;
                switch (issue)
                {
                    case "old-version": json["FormatVersion"] = 30; break;
                    case "no-record": history.Remove(record); break;
                    case "orphaned": order["Cancellation"] = null; break;
                    case "missing-payment": order["TransactionId"] = Guid.NewGuid(); break;
                    case "wrong-confirmation": order["ConfirmationHistoryId"] = saved["HistoryId"]!.DeepClone(); break;
                    case "lost-reason": saved["Reason"] = " "; break;
                    case "changed-reason": saved["Reason"] = "Someone else"; break;
                    case "wrong-date": saved["CancelledOn"] = paid.ConfirmedOn.AddDays(-1).ToString("yyyy-MM-dd"); break;
                    case "matchday": saved["CancelledOn"] = "2026-07-10"; break;
                    case "false-result": order["Outcome"] = new JsonObject(); break;
                    case "duplicate-record":
                        var duplicate = record.DeepClone();
                        duplicate["Id"] = Guid.NewGuid();
                        history.Add(duplicate);
                        break;
                }
            });
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
    }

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
