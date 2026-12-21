using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class TerraceCulturePersistenceTests
{
    private static readonly OrganizationId NorthStand = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly CharacterId Mikhail = new(Guid.Parse("30000000-0000-0000-0000-000000000001"));
    private static readonly FixtureId Home = new(Guid.Parse("40000000-0000-0000-0000-000000000001"));
    private static readonly FixtureId Away = new(Guid.Parse("40000000-0000-0000-0000-000000000002"));

    [Fact]
    public void Paid_second_revision_and_receipt_survive_new_art_observer_and_season()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var layer = new DesignElement(DesignElementKind.Cards, 0, 0, 2, 3, DesignColour.White, DesignMaterial.Card)
            { LayerId = Guid.NewGuid(), StencilId = "stripes-v1" };
        var first = sim.SaveStandDesign(NorthStand, null, "North end", StandDesignCatalog.LowerBlock, new[] { layer });
        void Revise(DesignColour colour) => sim.SaveStandDesign(NorthStand, first.Id, first.Name,
            StandDesignCatalog.LowerBlock, new[] { layer with { Colour = colour } });
        Revise(DesignColour.Blue);
        var layout = StandDesignCatalog.LayoutIdFor(first.Id, 2);
        var paid = sim.ConfirmChoreography(NorthStand, Home, layout);
        var balance = world.Organizations[NorthStand].Cash;
        Assert.Throws<InvalidOperationException>(() => sim.ConfirmChoreography(NorthStand, Home, layout));
        Revise(DesignColour.Red);
        Assert.Equal(balance, world.Organizations[NorthStand].Cash);
        sim.AdvanceTo(new DateOnly(2026, 7, 10));
        var report = world.Choreographies.Single(c => c.Id == paid.Id).Outcome!;
        world.SelectOrganization(new OrganizationId(Guid.Parse("20000000-0000-0000-0000-000000000002")));
        sim.AdvanceTo(new DateOnly(2027, 7, 1));
        WithSaves((path, _) =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var restored = store.Load(path);
            restored.SelectOrganization(NorthStand);
            var design = restored.StandDesigns.Single(d => d.Id == first.Id);
            var order = restored.Choreographies.Single(c => c.Id == paid.Id);
            Assert.Equal(3, design.Latest.Number);
            Assert.Equal(2, order.Design!.Revision);
            Assert.Equal(DesignColour.Blue, design.Revisions[1].Layers.Single().Colour);
            Assert.Equal(DesignColour.Red, design.Latest.Layers.Single().Colour);
            Assert.Equal(layer.LayerId, design.Revisions[1].Layers.Single().LayerId);
            Assert.Equal("stripes-v1", design.Revisions[1].Layers.Single().StencilId);
            Assert.Equal(paid.Pattern, order.Pattern);
            Assert.Equal(report.HistoryId, order.Outcome!.HistoryId);
            Assert.Equal(report.OrganizerParticipants, order.Outcome.OrganizerParticipants);
            Assert.Equal(report.Quality, order.Outcome.Quality);
            Assert.Equal(-paid.Cost, restored.Transactions.Single(t => t.Id == paid.TransactionId).Amount);
            Assert.Single(restored.History, h => h.Id == report.HistoryId);
        });
    }

    [Fact]
    public void Mirrored_prints_require_a_reader_that_preserves_cell_order()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var layer = new DesignElement(DesignElementKind.Text, 0, 0, 2, 3, DesignColour.White, DesignMaterial.Cloth)
            { Text = "NORTH!", LayerId = Guid.NewGuid(), Mirrored = true };
        for (int angle = 0; angle < 4; angle++)
        {
            var turn = layer with { QuarterTurns = angle, Width = angle % 2 == 0 ? 3 : 2, Height = angle % 2 == 0 ? 2 : 3 };
            for (int y = 0; y < turn.Height; y++)
                for (int x = 0; x < turn.Width; x++)
                    Assert.Equal(StandDesignGeometry.Letter(turn with { Mirrored = false }, y, turn.Width - x - 1),
                        StandDesignGeometry.Letter(turn, y, x));
        }
        new CampaignSimulator(world).SaveStandDesign(NorthStand, null, "Reflection", StandDesignCatalog.LowerBlock, new[] { layer });
        WithSaves((path, _) =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var saved = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(30, saved["FormatVersion"]!.GetValue<int>());
            Assert.Equal(layer, Assert.Single(store.Load(path).StandDesigns).Latest.Layers[0]);
            saved["FormatVersion"] = 29;
            File.WriteAllText(path, saved.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
    }

    [Fact]
    public void Hidden_artwork_preserves_identity_but_contributes_no_material_or_preparation()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var baseLayer = new DesignElement(DesignElementKind.Cards, 0, 0, 2, 3, DesignColour.White, DesignMaterial.Card)
            { LayerId = Guid.NewGuid() };
        var flags = new DesignElement(DesignElementKind.Flags, 0, 0, 3, 4, DesignColour.Blue, DesignMaterial.Cloth)
            { LayerId = Guid.NewGuid(), Hidden = true, StencilId = "flags-v1" };
        var expected = simulator.EstimateStandDesign(NorthStand, StandDesignCatalog.LowerBlock, new[] { baseLayer });
        var actual = simulator.EstimateStandDesign(NorthStand, StandDesignCatalog.LowerBlock, new[] { baseLayer, flags });
        Assert.True(actual.IsValid);
        Assert.Equal(expected.Pattern, actual.Pattern);
        Assert.Equal(expected.MaterialCells, actual.MaterialCells);
        Assert.Equal((expected.Budget, expected.MinimumParticipants, expected.PreparationDays, expected.EstimatedQuality),
            (actual.Budget, actual.MinimumParticipants, actual.PreparationDays, actual.EstimatedQuality));
        var design = simulator.SaveStandDesign(NorthStand, null, "Archive", StandDesignCatalog.LowerBlock, new[] { baseLayer, flags });
        simulator.SaveStandDesign(NorthStand, design.Id, design.Name, StandDesignCatalog.LowerBlock, new[] { flags with { Hidden = false }, baseLayer });
        WithSaves((path, _) =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var saved = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(29, saved["FormatVersion"]!.GetValue<int>());
            var loaded = Assert.Single(store.Load(path).StandDesigns);
            Assert.Equal(StandPrintFormat.Workshop, loaded.Latest.PrintFormat);
            Assert.Equal(flags, loaded.Revisions[0].Layers[1]);
            Assert.Equal(flags with { Hidden = false }, loaded.Latest.Layers[0]);
            saved["FormatVersion"] = 28;
            File.WriteAllText(path, saved.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            saved["FormatVersion"] = 29;
            var sheet = saved["StandDesigns"]![0]!["Revisions"]![0]!["PrintFormat"]!;
            sheet["WidthMm"] = -1;
            File.WriteAllText(path, saved.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            sheet["WidthMm"] = 34000;
            var layers = saved["StandDesigns"]![0]!["Revisions"]![0]!["Layers"]!;
            layers[1]!["LayerId"] = baseLayer.LayerId!.Value.ToString();
            File.WriteAllText(path, saved.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
    }

    [Fact]
    public void Physical_print_bounds_are_independent_of_viewport_and_exclude_bleed()
    {
        var sheet = StandPrintFormat.Workshop;
        var layer = new DesignElement(DesignElementKind.Cards, 0, 0, 3, 8, DesignColour.White, DesignMaterial.Card);
        Assert.Equal((34.6m, 12.6m), (sheet.CanvasWidthM, sheet.CanvasHeightM));
        Assert.Equal((17m, 6m), sheet.SizeOf(layer, 16, 6));
        Assert.Equal((34m, 12m), sheet.SizeOf(layer with { Width = 12, Height = 4 }, 12, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => sheet.SizeOf(layer with { Column = int.MaxValue }, 16, 6));
    }

    [Fact]
    public void Assigning_ids_to_a_legacy_design_is_not_a_revision()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var cut = new DesignElement(DesignElementKind.Cards, 0, 0, 2, 3, DesignColour.White, DesignMaterial.Card);
        var design = simulator.SaveStandDesign(NorthStand, null, "Legacy", StandDesignCatalog.LowerBlock, new[] { cut });
        var draft = new[] { cut with { LayerId = Guid.NewGuid() } };
        Assert.True(StandDesignGeometry.SameArtwork(design.Latest.Layers, draft));
        Assert.NotNull(simulator.StandDesignUnavailableReason(NorthStand, design.Id, design.Name, StandDesignCatalog.LowerBlock, draft));
        Assert.Null(design.Latest.Layers[0].LayerId);
        Assert.Single(design.Revisions);
    }

    [Fact]
    public void All_hidden_or_duplicate_layers_are_rejected_before_mutation()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var cut = new DesignElement(DesignElementKind.Cards, 0, 0, 2, 3, DesignColour.White, DesignMaterial.Card)
            { LayerId = Guid.NewGuid() };
        foreach (var layers in new[] { new[] { cut with { Hidden = true } }, new[] { cut, cut }, new[] { cut with { LayerId = Guid.Empty } }, new[] { cut with { StencilId = "../outside.png" } } })
            Assert.Throws<InvalidOperationException>(() => simulator.SaveStandDesign(NorthStand, null, "Invalid", StandDesignCatalog.LowerBlock, layers));
        Assert.Empty(world.StandDesigns);
    }

    [Fact]
    public void Rotated_letters_and_transparent_upper_material_survive_save_and_reload()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var backing = new DesignElement(DesignElementKind.Cards, 0, 0, 2, 2, DesignColour.White, DesignMaterial.Card);
        var letters = new DesignElement(DesignElementKind.Text, 0, 0, 2, 2, DesignColour.Red, DesignMaterial.Cloth)
            { Text = "АБВГ", QuarterTurns = 1, TransparencyPercent = 50 };
        Assert.Equal('А', StandDesignGeometry.Letter(letters, 0, 1));
        Assert.Null(StandDesignGeometry.Letter(letters, 0, 0));
        Assert.Equal(new[] { "WR", "RW" }, StandDesignGeometry.Pattern(2, 2, new[] { backing, letters }));
        simulator.SaveStandDesign(NorthStand, null, "Поворот", StandDesignCatalog.LowerBlock, new[] { backing, letters });
        WithSaves((path, _) =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var saved = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(24, saved["FormatVersion"]!.GetValue<int>());
            var revision = Assert.Single(store.Load(path).StandDesigns).Latest;
            Assert.Equal(letters, revision.Layers[1]);
            saved["FormatVersion"] = 23;
            File.WriteAllText(path, saved.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
    }

    [Fact]
    public void Committed_revision_banner_bookings_and_stamps_round_trip_and_continue_identically()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var original = new DesignElement(DesignElementKind.Text, 0, 0, 1, 3, DesignColour.Red, DesignMaterial.Paper) { Text = "RED" };
        var design = simulator.SaveStandDesign(NorthStand, null, "Red Steps", StandDesignCatalog.LowerBlock, new[] { original }, Mikhail);
        simulator.ConfirmMatchdayPlan(NorthStand, Home, MatchdayPlanCatalog.HomeBanner);
        simulator.ConfirmMatchdayPlan(NorthStand, Away, MatchdayPlanCatalog.AwayRail);
        var committed = simulator.ConfirmChoreography(NorthStand, Home, StandDesignCatalog.LayoutIdFor(design.Id, 1));
        var replacement = original with { Colour = DesignColour.Blue, Text = "SKY" };
        simulator.SaveStandDesign(NorthStand, design.Id, design.Name, StandDesignCatalog.LowerBlock, new[] { replacement }, Mikhail);
        var banner = simulator.CreateBanner(NorthStand, new BannerSpecification("North Bank Banner", "NORTH",
            BannerMaterial.PaintedCloth, DesignColour.Red, DesignColour.White, 3, 1, Mikhail));
        simulator.BookBanner(NorthStand, banner.Id, Home);
        simulator.BookBanner(NorthStand, banner.Id, Away);

        WithSaves((path, second) =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            store.Save(loaded, second);
            Assert.Equal(File.ReadAllText(path), File.ReadAllText(second));
            var resumed = new CampaignSimulator(loaded);
            Assert.Equal(2, Assert.Single(loaded.StandDesigns).Latest.Number);
            Assert.Equal(1, Assert.Single(loaded.Choreographies).Design!.Revision);
            Assert.Equal(committed.Pattern, Assert.Single(loaded.Choreographies).Pattern);
            Assert.Equal(2, Assert.Single(loaded.Banners).Bookings.Count);
            Assert.Empty(loaded.PassportStamps);

            simulator.AdvanceTo(new DateOnly(2026, 7, 24));
            resumed.AdvanceTo(new DateOnly(2026, 7, 24));
            Assert.Equal(2, resumed.OrganizationPassport(NorthStand).Matches);
            Assert.Equal(1, resumed.IndividualPassport(Mikhail).AwayMatches);
            Assert.Equal("White Borough Oval", resumed.OrganizationPassport(NorthStand).Entries.Last().Ground);
            Assert.All(loaded.MatchdayPlans, plan => Assert.Empty(loaded.StampPassports(plan.Id)));
            var displayed = Assert.Single(loaded.Banners);
            Assert.Equal(2, displayed.Appearances.Count);
            Assert.Equal(78, displayed.Condition);
            Assert.Empty(displayed.Bookings);
            Assert.Single(loaded.Transactions, payment => payment.Id == displayed.TransactionId);
            Assert.Equal(committed.Design!.EstimatedQuality, Assert.Single(loaded.Choreographies).Outcome!.Quality);

            store.Save(world, path);
            store.Save(loaded, second);
            Assert.Equal(File.ReadAllText(path), File.ReadAllText(second));
            Assert.Equal(4, store.Load(second).PassportStamps.Count);
        });
    }

    [Fact]
    public void A_worn_banner_can_be_restored_once_and_keeps_its_original_appearance_and_receipt()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var banner = simulator.CreateBanner(NorthStand, new BannerSpecification("North Bank Banner", "NORTH",
            BannerMaterial.PaintedCloth, DesignColour.Red, DesignColour.White, 3, 1, Mikhail));
        Assert.Equal(BannerRestorationBlock.Intact, simulator.PreviewBannerRestoration(NorthStand, banner.Id).Block);
        simulator.ConfirmMatchdayPlan(NorthStand, Home, MatchdayPlanCatalog.HomeBanner);
        simulator.BookBanner(NorthStand, banner.Id, Home);
        Assert.Equal(BannerRestorationBlock.Booked, simulator.PreviewBannerRestoration(NorthStand, banner.Id).Block);
        simulator.AdvanceTo(new DateOnly(2026, 7, 10));
        var worn = simulator.GetBanner(banner.Id);
        var cost = simulator.PreviewBannerRestoration(NorthStand, banner.Id).Cost;
        Assert.Equal(4m,cost);
        Assert.True(cost < banner.Cost);
        var cash = world.Organizations[NorthStand].Cash;
        simulator.Execute(new RestoreBannerCommand(NorthStand, banner.Id));
        var repaired = simulator.GetBanner(banner.Id);
        var receipt = Assert.Single(repaired.Restorations);
        Assert.Equal(worn.Condition, receipt.PreviousCondition);
        Assert.Equal(100, repaired.Condition);
        Assert.Equal(worn.Appearances, repaired.Appearances);
        Assert.Equal(cash - cost, world.Organizations[NorthStand].Cash);
        Assert.Throws<InvalidOperationException>(() => simulator.RestoreBanner(NorthStand, banner.Id));
        Assert.Equal(cash - cost, world.Organizations[NorthStand].Cash);
        var other = world.Organizations.Keys.First(id => id != NorthStand);
        Assert.DoesNotContain(simulator.VisibleHistory(other), entry => entry.Id == receipt.HistoryId);

        WithSaves((path, _) =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(170, json["FormatVersion"]!.GetValue<int>());
            var current=Assert.Single(store.Load(path).Banners);
            Assert.Equal(receipt,Assert.Single(current.Restorations));
            Assert.Equal((worn.Id,worn.OwnerId,worn.CreatorId,worn.TransactionId,worn.CreationHistoryId,worn.Cut),
                (current.Id,current.OwnerId,current.CreatorId,current.TransactionId,current.CreationHistoryId,current.Cut));
            Assert.Equal(worn.Trail,current.Trail.Take(worn.Trail.Count));
            Assert.Equal(receipt.HistoryId,current.Trail.Last().HistoryId);
            Assert.Equal(BannerProvenanceKind.Restored,current.Trail.Last().Kind);
            Assert.Single(Assert.Single(current.Appearances).Assigned!);

            // Original v20 recorded total gate attendance and four public keys.
            // Re-saving a legacy exhibit must not invent names or upgrade it.
            var legacy=json.DeepClone();
            legacy["FormatVersion"]=167;
            legacy["Banners"]![0]!.AsObject().Remove("Cut");
            var creation=legacy["History"]!.AsArray().Single(h=>h!["Type"]!.GetValue<string>()=="BannerCreated")!
                ["RelatedEntityIds"]!.AsArray();
            while(creation.Count>4) creation.RemoveAt(creation.Count-1);
            File.WriteAllText(path,legacy.ToJsonString());
            var unlinked=store.Load(path);
            Assert.Null(Assert.Single(unlinked.Banners).Cut);
            Assert.NotNull(Assert.Single(Assert.Single(unlinked.Banners).Appearances).Assigned);
            store.Save(unlinked,path);
            Assert.Equal(167,JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!.GetValue<int>());
            legacy["FormatVersion"]=20;
            var old=legacy["Banners"]![0]!["Appearances"]![0]!.AsObject();
            old.Remove("Assigned");
            old["Carriers"]=simulator.MatchdayPlanFor(NorthStand,Home)!.Outcome!.Attendees.Count;
            var keys=legacy["History"]!.AsArray().Single(h=>h!["Type"]!.GetValue<string>()=="BannerDisplayed")!
                ["RelatedEntityIds"]!.AsArray();
            while(keys.Count>4) keys.RemoveAt(keys.Count-1);
            File.WriteAllText(path,legacy.ToJsonString());
            var previous=store.Load(path);
            Assert.Null(Assert.Single(Assert.Single(previous.Banners).Appearances).Assigned);
            store.Save(previous,path);
            Assert.Equal(20,JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!.GetValue<int>());
            Assert.Equal(receipt,Assert.Single(Assert.Single(store.Load(path).Banners).Restorations));
            json["Banners"]![0]!["Restorations"]![0]!["Cost"] = cost + 1;
            File.WriteAllText(path, json.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
    }

    [Fact]
    public void Version_eight_keeps_old_results_and_only_stamps_future_attendance()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.ConfirmMatchdayPlan(NorthStand, Home, MatchdayPlanCatalog.HomeBanner);
        simulator.ConfirmMatchdayPlan(NorthStand, Away, MatchdayPlanCatalog.AwayRail);
        simulator.ConfirmChoreography(NorthStand, Home, ChoreographyCatalog.CoordinatedFlags);
        simulator.AdvanceTo(new DateOnly(2026, 7, 10));

        WithSaves((path, _) =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            LegacySaveShape.Downgrade(json, 8);
            File.WriteAllText(path, json.ToJsonString());

            var loaded = store.Load(path);
            Assert.Empty(loaded.PassportStamps);
            Assert.Empty(loaded.Banners);
            Assert.Empty(loaded.StandDesigns);
            Assert.Null(Assert.Single(loaded.Choreographies).Outcome!.Quality);
            Assert.NotNull(loaded.Fixtures.Single(fixture => fixture.Id == Home).Result);
            new CampaignSimulator(loaded).AdvanceTo(new DateOnly(2026, 7, 24));
            Assert.Equal(2, loaded.PassportStamps.Count);
            Assert.All(loaded.PassportStamps, stamp => Assert.Equal(Away, stamp.FixtureId));
        });
    }

    [Fact]
    public void A_passport_stamp_without_attendance_is_rejected()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.ConfirmMatchdayPlan(NorthStand, Home, MatchdayPlanCatalog.HomeBanner);
        simulator.AdvanceTo(new DateOnly(2026, 7, 10));
        WithSaves((path, _) =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            json["PassportStamps"]![0]!["CharacterId"] = CampaignFactory.PilotVeraId.Value.ToString();
            File.WriteAllText(path, json.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
    }

    [Theory]
    [InlineData(StandPrintTemplates.Station, 8, 3)]
    [InlineData(StandPrintTemplates.Floodlights, 7, 2)]
    public void Print_templates_fit_both_stands_in_each_palette_without_shared_layer_ids(string id, int count, int smallCrew)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var sequence = world.IdentifierSequence;
        foreach (var sector in StandDesignCatalog.PilotSectors)
        foreach (var ink in Enum.GetValues<DesignColour>())
        foreach (var russian in new[] { false, true })
        {
            DesignElement[] Copy() => StandPrintTemplates.Create(id, sector.Rows, sector.Columns, ink, russian);
            var layers = Copy();
            var again = Copy();
            Assert.Equal(count, layers.Length);
            Assert.True(StandDesignGeometry.SameArtwork(layers, again));
            Assert.Empty(layers.Select(l => l.LayerId).Intersect(again.Select(l => l.LayerId)));
            Assert.All(layers, layer =>
            {
                Assert.Equal(id, layer.StencilId);
                Assert.False(string.IsNullOrWhiteSpace(layer.LayerName));
                Assert.NotNull(layer.LayerId);
            });
            var visible = StandDesignGeometry.Compose(sector.Rows, sector.Columns, layers);
            Assert.Equal(count, visible.Cast<int>().Where(i => i >= 0).Distinct().Count());
            var lettering = layers[^1];
            Assert.Equal(DesignElementKind.Text, lettering.Kind);
            Assert.Equal(id == StandPrintTemplates.Station ? (russian ? "ВЫЕЗД" : "AWAY")
                : (russian ? "ДОМА" : "HOME"), lettering.Text);
            Assert.Equal(ink, layers[^2].Colour);
            Assert.NotEqual(ink, lettering.Colour);
            var quote = sim.EstimateStandDesign(NorthStand, sector.Id, layers);
            Assert.True(quote.IsValid, string.Join(", ", quote.Problems));
            if (sector.Id == StandSurface.LowerId) Assert.Equal(smallCrew, quote.MinimumParticipants);
        }
        Assert.Equal(sequence, world.IdentifierSequence);
        Assert.Throws<ArgumentException>(() => StandPrintTemplates.Create(id, 3, 12, DesignColour.Red, false));
        Assert.Throws<ArgumentException>(() => StandPrintTemplates.Create(id, 4, 11, DesignColour.Red, false));
    }

    [Theory]
    [InlineData(StandPrintTemplates.Station, StandSurface.CentreId)]
    [InlineData(StandPrintTemplates.Floodlights, StandSurface.LowerId)]
    public void Template_edits_keep_the_paid_revision_and_reject_unknown_plate_versions(string id, string sectorId)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var area = StandSurface.Find(sectorId)!;
        var cuts = StandPrintTemplates.Create(id, area.Rows, area.Columns, DesignColour.Red, true);
        var quote = sim.EstimateStandDesign(NorthStand, sectorId, cuts);
        var title = StandPrintTemplates.Title(id, true);
        var art = sim.SaveStandDesign(NorthStand, null, title, sectorId, cuts);
        var paid = sim.ConfirmChoreography(NorthStand, Home, StandDesignCatalog.LayoutIdFor(art.Id, 1));
        Assert.Equal(quote.Budget, paid.Cost);
        var edited = cuts.ToArray();
        edited[^1] = edited[^1] with { Text = "1967", Colour = DesignColour.Yellow };
        edited[0] = edited[0] with { Hidden = true };
        sim.SaveStandDesign(NorthStand, art.Id, title, sectorId, edited);
        WithSaves((path, copy) =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            store.Save(store.Load(path), copy, compress: true);
            var restored = store.Load(copy);
            var drawing = Assert.Single(restored.StandDesigns);
            Assert.Equal(cuts, drawing.Revisions[0].Layers.ToArray());
            Assert.Equal(edited, drawing.Latest.Layers.ToArray());
            var order = Assert.Single(restored.Choreographies);
            Assert.Equal(1, order.Design!.Revision);
            Assert.Equal(quote.Pattern, order.Pattern);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            json["StandDesigns"]![0]!["Revisions"]![1]!["Layers"]![0]!["StencilId"] = id + "-unknown";
            File.WriteAllText(path, json.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
    }

    private static void WithSaves(Action<string, string> action)
    {
        var directory = Directory.CreateTempSubdirectory("terrace-culture-");
        try
        {
            action(Path.Combine(directory.FullName, "first.json"), Path.Combine(directory.FullName, "second.json"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
