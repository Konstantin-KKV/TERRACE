using Terrace.Application;
using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class SecondSectorTests
{
    private static readonly DesignElement Stripe = new(DesignElementKind.Cards, 1, 2, 2, 5, DesignColour.Red, DesignMaterial.Card)
        { SecondaryColour = DesignColour.White, LayerId = Guid.Parse("93010000-0000-0000-0000-000000000001") };

    private static (WorldState World, CampaignSimulator Sim, OrganizationId Owner, Fixture Match, SectorAssignment Cut)
        Desk(int primaryRows = 1)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var match = sim.UpcomingMatchdays(owner).First();
        var design = sim.SaveStandDesign(owner, null, "North", StandSurface.LowerId,
            [Stripe with { Height = primaryRows, Row = 0, Column = 0, Width = 12 }]);
        var other = sim.SaveStandDesign(owner, null, "Columns", StandSurface.LowerId, [Stripe]);
        sim.ConfirmChoreography(owner, match.Id, StandDesignCatalog.LayoutIdFor(design.Id, 1));
        return (world, sim, owner, match, new SectorAssignment(other.Id, 1, StandSurface.CentreId, 1, 3, 1, 2));
    }

    private static WorldState Reload(WorldState world, Action<JsonObject>? alter = null)
    {
        var name = Path.GetTempFileName();
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world, name, compress: alter == null);
            if (alter != null)
            {
                var data = JsonNode.Parse(File.ReadAllText(name))!.AsObject();
                alter(data);
                File.WriteAllText(name, data.ToJsonString());
            }
            return store.Load(name);
        }
        finally { File.Delete(name); }
    }

    [Fact]
    public void Quote_is_pure_bounded_and_revalidated_at_payment()
    {
        var (world, sim, owner, match, cut) = Desk();
        var sequence = world.IdentifierSequence;
        SectorQuote Quote(SectorAssignment a) => sim.QuoteSecondSector(owner, match.Id, a);
        var quote = Quote(cut);
        Assert.Equal((SectorLimit.None, 40m, 20, 1, 1, world.CurrentDate.AddDays(2)),
            (quote.Limit, quote.Cost, quote.MaterialCells, quote.HandsPerCopy, quote.ExpectedCopies, quote.ReadyOn));
        Assert.Equal(SectorLimit.Source, Quote(cut with { Revision = 9 }).Limit);
        Assert.Equal(SectorLimit.WrongSurface, Quote(cut with { SectorId = StandSurface.LowerId }).Limit);
        foreach (var invalid in new[] {cut with { Row = 2 },cut with { Column = 13 },cut with { Column = -1 },
            cut with { Copies = 0 }, cut with { QuarterTurns = 4 },cut with { Copies = int.MaxValue }})
            Assert.Equal(SectorLimit.Outside, Quote(invalid).Limit);
        Assert.Throws<InvalidOperationException>(() => sim.OrderSecondSector(owner, match.Id, quote with { Cost = 1 }));
        var group = world.Organizations[owner];
        Assert.Equal(group.Cash - quote.Cost, quote.CashAfter);
        Assert.Equal(Assert.Single(world.Choreographies).Id, quote.PriorityOrder);
        Assert.Throws<InvalidOperationException>(() => sim.OrderSecondSector(owner, match.Id, quote with { PriorityOrder = default }));
        world.Organizations[owner] = group with { Cash = group.Cash - 1 };
        Assert.Equal(SectorLimit.None, Quote(cut).Limit);
        Assert.Throws<InvalidOperationException>(() => sim.OrderSecondSector(owner, match.Id, quote));
        world.Organizations[owner] = group with { Cash = 39 };
        Assert.Equal(SectorLimit.Funds, Quote(cut).Limit);
        Assert.Throws<InvalidOperationException>(() => sim.OrderSecondSector(owner, match.Id, quote));
        Assert.Equal(sequence, world.IdentifierSequence);
        world.Organizations[owner] = group;
        sim.AdvanceTo(match.Date.AddDays(-1));
        Assert.Equal(SectorLimit.TooLate, Quote(cut).Limit);
        Assert.Throws<InvalidOperationException>(() => sim.OrderSecondSector(owner, match.Id, quote));
        Assert.DoesNotContain(world.Transactions, t => t.Category == SecondSectorPrint.Category);
    }

    [Fact]
    public void Lower_bank_accepts_a_tight_fit_from_the_centre_and_rejects_an_overhang()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var match = sim.UpcomingMatchdays(owner).First();
        var design = sim.SaveStandDesign(owner, null, "Upper", StandSurface.CentreId, [Stripe]);
        sim.ConfirmChoreography(owner, match.Id, StandDesignCatalog.LayoutIdFor(design.Id, 1));
        var cut = new SectorAssignment(design.Id, 1, StandSurface.LowerId, 2, 2, 2, 2);
        Assert.Equal(SectorLimit.Outside, sim.QuoteSecondSector(owner, match.Id, cut with { Column = 3 }).Limit);
        Assert.Equal(SectorLimit.Outside, sim.QuoteSecondSector(owner, match.Id, cut with { QuarterTurns = 1 }).Limit);
        var paid = sim.OrderSecondSector(owner, match.Id, sim.QuoteSecondSector(owner, match.Id, cut));
        sim.AdvanceTo(match.Date);
        var outcome = Assert.Single(Reload(world).Choreographies);
        Assert.Equal(StandSurface.CentreId, outcome.Design!.SectorId);
        Assert.Equal(cut, outcome.SecondSector!.Assignment);
        Assert.Equal(paid.ItemIds, outcome.SecondSector.ItemIds);
        Assert.Equal(1, outcome.SecondSector.Issued);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public void Orientation_preserves_cell_art_and_does_not_close_the_gap_of_a_missing_copy(int turn, bool mirror)
    {
        var (_, sim, _, _, cut) = Desk();
        var revision = sim.GetStandDesign(cut.DesignId).Latest;
        var source = new DesignElement(DesignElementKind.Text, 1, 2, 1, 3, DesignColour.Blue, DesignMaterial.Cloth)
            { Text = "ABC", Mirrored = mirror };
        revision = revision with { Layers = [source, Stripe with { Hidden = true }] };
        var shape = cut with { QuarterTurns = turn };
        var painted = Assert.Single(shape.Place(revision, 1)!);
        Assert.Equal((1, 3), (painted.Row, painted.Column));
        var letters = Enumerable.Range(0, 3).Select(i => StandDesignGeometry.Letter(painted,
            painted.Row + (turn % 2 == 0 ? 0 : i), painted.Column + (turn % 2 == 0 ? i : 0))!.Value);
        Assert.Equal(mirror ^ (turn >= 2) ? "CBA" : "ABC", new string(letters.ToArray()));
        Assert.Empty(shape.Place(revision, 0)!);
        Assert.Equal(2, shape.Place(revision)!.Count);
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(1, 2, 1)]
    [InlineData(2, 2, 0)]
    public void Actual_holders_and_missing_copies_survive_revision_changes_and_reload(int rows, int quantity, int issued)
    {
        var (world, sim, owner, match, cut) = Desk(rows);
        var quote = sim.QuoteSecondSector(owner, match.Id, cut with { Copies = quantity });
        var before = world.Organizations[owner].Cash;
        var paid = sim.OrderSecondSector(owner, match.Id, quote);
        Assert.Equal(before - quote.Cost, world.Organizations[owner].Cash);
        Assert.Throws<InvalidOperationException>(() => sim.OrderSecondSector(owner, match.Id, quote));
        sim.OrderStandEdition(owner, match.Id, StandProgramme.Colours);
        sim.SaveStandDesign(owner, cut.DesignId, "Columns", StandSurface.LowerId, [Stripe with { Colour = DesignColour.Blue }]);
        var bank = Reload(world);
        var resumed = CampaignSimulator.ForLivePilot(bank);
        var pending = Assert.Single(bank.Choreographies);
        Assert.Equal(issued, resumed.PlannedSecondSectorCopies(pending));
        var primary = resumed.PreviewChoreographyOptions(owner, match.Id)
            .Single(q => q.Layout.Id == pending.LayoutId && q.PartnerId == null).ProjectedParticipants;
        Assert.Equal(2 - issued, primary);
        Assert.Equal(new StandProjection(2, 1),
            StandProjection.FromDisplay(pending, primary, [], resumed.PlannedSecondSectorCopies(pending)));
        resumed.AdvanceTo(match.Date);
        var loaded = Reload(Reload(bank));
        var result = Assert.Single(loaded.Choreographies);
        var side = result.SecondSector!;
        Assert.Equal(issued, side.Issued);
        var games=CampaignSimulator.ForLivePilot(loaded);
        var roll = games.StandSequence(owner,match.Id).Register!;
        var neighbours = loaded.PassportStamps.Where(s => s.FixtureId == match.Id && s.Venue == MatchdayVenue.Home)
            .Select(s => s.CharacterId).ToArray();
        Assert.Equal(2, neighbours.Length);
        Assert.Equal(4, neighbours.Union(result.Outcome!.OrganizerParticipants).Union(side.Deployment!.Holders).Count());
        Assert.Equal(4, roll.Home);
        Assert.Equal(2, roll.Others);
        Assert.True(roll.Background(.5f, 2) > .5f);
        Assert.Equal(issued,roll.SecondHolders);
        Assert.Equal(2-issued,roll.OwnHolders);
        Assert.Null(roll.PartnerHolders);
        var raised=games.ArtAppearances(cut.DesignId,cut.Revision);
        if(issued==0) Assert.Empty(raised);
        else
        {
            var show=Assert.Single(raised);
            Assert.Equal(side.Deployment!.HistoryId,show.Report);
            Assert.Equal(side.Deployment.Holders,show.Holders);
            Assert.Empty(show.Guests);
            Assert.Equal(side.ItemIds,show.Extra!.ItemIds);
            Assert.Equal(issued,show.Extra.Issued);
            Assert.Equal(issued*show.Edition.Layers.Count,show.DisplayLayers().Count);
            Assert.Equal(1,show.Edition.Number);
        }
        var lines=games.HomeEnds(owner);
        var centre=lines.Single(s=>s.Surface.Id==StandSurface.CentreId);
        Assert.Empty(centre.Returning);
        if (issued==0) Assert.Empty(centre.Shows);
        else
        {
            var appearance=Assert.Single(centre.Shows);
            Assert.True(appearance.Auxiliary);
            Assert.Equal(quantity,appearance.Allocated);
            Assert.Equal(1,appearance.Revision);
            Assert.Equal(side.Deployment!.HistoryId,appearance.Report);
            Assert.Equal(side.Deployment.Holders,appearance.Holders);
        }
        Assert.Equal(paid.ItemIds, side.ItemIds);
        Assert.Equal(paid.Assignment, side.Assignment);
        Assert.Equal(2, result.Outcome!.Participants + issued);
        // No plan: both recorded crews are present. An overlapping gate list adds nobody.
        Assert.Equal(new StandProjection(2, 1), StandProjection.FromDisplay(result, 0, []));
        var attendees = result.Outcome.OrganizerParticipants.Concat(side.Deployment!.Holders);
        Assert.Equal(new StandProjection(2, 1), StandProjection.FromDisplay(result, 0, attendees));
        if(result.Outcome.Result==ChoreographyResult.Complete && issued<quantity)
        {
            var report=DisplayShortfall.Read(result)!;
            Assert.Equal(DisplaySetback.SecondEnd,report.Reason);
            Assert.Equal(side.Deployment!.HistoryId,report.Record);
            Assert.Equal(issued,report.Present);
            Assert.Equal(quantity,report.Required);
        }
        Assert.Empty(result.Outcome.OrganizerParticipants.Intersect(side.Deployment!.Holders));
        Assert.Equal(issued, side.Deployment.Holders.Count);
        Assert.Single(loaded.Transactions, t => t.Category == SecondSectorPrint.Category && t.Id == paid.Payment);
        Assert.Single(loaded.History, h => h.Id == side.Deployment.HistoryId && h.Type == SecondSectorPrint.Played);
        var use = Assert.Single(resumed.StandDesignUses(cut.DesignId));
        Assert.Equal((1, issued, quote.Cost), (use.Revision, use.Participants, use.Paid));
        var original = CampaignSimulator.ForLivePilot(loaded).ReadRevisionUse(cut.DesignId, 1);
        Assert.Equal(issued == 0 ? 0 : 1, original.Shown);
        Assert.Equal(issued == 0 ? (DateOnly?)null : match.Date, original.LastDate);
        Assert.Equal(0, resumed.ReadRevisionUse(cut.DesignId, 2).Shown);
    }

    [Fact]
    public void A_late_absence_overrides_the_quote_and_does_not_send_one_member_to_both_ends()
    {
        var (world, sim, owner, match, cut) = Desk();
        var quote = sim.QuoteSecondSector(owner, match.Id, cut);
        Assert.Equal(1, quote.ExpectedCopies);
        sim.OrderSecondSector(owner, match.Id, quote);
        world.Organizations[owner].Members[sim.ProjectedMatchdayMembers(owner, match.Id).Last()] = MembershipStatus.InactiveMember;
        Assert.Equal(0, sim.PlannedSecondSectorCopies(Assert.Single(world.Choreographies)));
        sim.AdvanceTo(match.Date);
        var order = Assert.Single(Reload(world).Choreographies);
        Assert.Single(order.Outcome!.OrganizerParticipants);
        Assert.Empty(order.SecondSector!.Deployment!.Holders);
        Assert.Equal(ChoreographyResult.NotDisplayed, order.SecondSector.Result);
    }

    [Fact]
    public void Forecast_does_not_open_a_two_person_sheet_fully_after_a_late_absence()
    {
        var (world, sim, owner, game, cut) = Desk(2);
        sim.OrderSecondSector(owner, game.Id, sim.QuoteSecondSector(owner, game.Id, cut));
        world.Organizations[owner].Members[sim.ProjectedMatchdayMembers(owner, game.Id).Last()] = MembershipStatus.InactiveMember;
        var order = Assert.Single(world.Choreographies);
        var run = WorkshopRun.Reserved(sim, owner, game.Id)!;
        var forecast = StandProjection.FromDisplay(order, run.Hands, [], sim.PlannedSecondSectorCopies(order));
        Assert.Equal(new StandProjection(1, .5f), forecast);
        Assert.Equal(run.Extent, forecast.Extent);
        sim.AdvanceTo(game.Date);
        Assert.Equal(forecast, StandProjection.FromDisplay(Assert.Single(Reload(world).Choreographies), 0, []));
    }

    [Fact]
    public void Withdrawal_keeps_receipts_and_unissued_stock_without_spurious_reports()
    {
        var (world, sim, owner, match, cut) = Desk();
        sim.OrderSecondSector(owner, match.Id, sim.QuoteSecondSector(owner, match.Id, cut));
        sim.CancelChoreography(owner, match.Id, "Stand closed");
        var waiting = CampaignSimulator.ForLivePilot(Reload(world)).PrintMaterialsFor(owner, match.Id)!;
        Assert.Equal(PrintCustody.Retained, waiting.Custody);
        Assert.False(waiting.Ready);
        var order = Assert.Single(world.Choreographies);
        Assert.Equal(order.ConfirmedOn.AddDays(order.Design!.PreparationDays), waiting.ReadyOn);
        var money = world.Organizations[owner].Cash;
        sim.AdvanceTo(waiting.ReadyOn);
        Assert.True(sim.PrintMaterialsFor(owner, match.Id)!.Ready);
        Assert.Equal(money,world.Organizations[owner].Cash);
        sim.AdvanceTo(match.Date);
        var bank = Reload(world);
        var cancelled = Assert.Single(bank.Choreographies);
        Assert.Null(cancelled.SecondSector!.Deployment);
        Assert.Equal(new StandProjection(0, 0), StandProjection.FromDisplay(cancelled, 1, [], 1));
        Assert.Single(bank.Transactions, t => t.Category == SecondSectorPrint.Category);
        Assert.DoesNotContain(bank.History, h => h.Type == SecondSectorPrint.Played);
    }

    [Fact]
    public void Single_sector_keeps_older_format_and_side_receipts_require_exact_links()
    {
        var (world, sim, owner, match, cut) = Desk();
        Reload(world, j => {
            Assert.True(j["FormatVersion"]!.GetValue<int>() < 56);
            Assert.False(j["Choreographies"]![0]!.AsObject().ContainsKey("SecondSector"));
        });
        sim.OrderSecondSector(owner, match.Id, sim.QuoteSecondSector(owner, match.Id, cut));
        sim.AdvanceTo(match.Date);
        Assert.Throws<InvalidDataException>(() => Reload(world, j => j["FormatVersion"] = 52));
        foreach (Action<JsonNode> change in new Action<JsonNode>[] {
            s => s["Cost"] = 1, s => s["ReadyOn"] = "2026-07-14", s => s["Payment"] = Guid.NewGuid(),
            s => s["ItemIds"]![1] = s["ItemIds"]![0]!.DeepClone(), s => s["HandsPerCopy"] = 0,
            s => s["Assignment"]!["Revision"] = 2, s => s["Assignment"]!["QuarterTurns"] = 0,
            s => s["Assignment"]!["Row"] = 0, s => s["Assignment"]!["Copies"] = 1,
            s => s["Deployment"]!["Holders"] = new JsonArray(), s => s["Deployment"] = null })
            Assert.Throws<InvalidDataException>(() => Reload(world, j => change(j["Choreographies"]![0]!["SecondSector"]!)));
    }
}
