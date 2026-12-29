using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private Button _pairStudy;

    private Choreography PendingPair(Organization group) => _world.Choreographies
        .Where(o => o.OrganizationId == group.Id && o is { Design: not null, Partner: null, Outcome: null,
            Cancellation: null, SecondSector: null })
        .Join(_world.Fixtures, o => o.FixtureId, f => f.Id, (o, f) => (Order: o, Match: f))
        .Where(x => x.Match.Date > _world.CurrentDate &&
            (!_workshopFixture.HasValue || x.Match.Id == _workshopFixture.Value))
        .OrderBy(x => x.Match.Date).Select(x => x.Order).FirstOrDefault();

    private void BuildSectorStudy(Container job)
    {
        _pairStudy = AddButton(job, "", () =>
        {
            if (PendingPair(GetSelectedOrganization()) is { } primary && _editedDesign is { } source)
                OpenSectorSheet(_pairStudy, primary, source);
        });
        _pairStudy.Name = "design-pair";
        _pairStudy.Hide();
    }

    private void RefreshSectorStudy(Organization group)
    {
        if (_pairStudy == null) return;
        _pairStudy.Hide();
        if (_editedDesign is not { } id || PendingPair(group) is not { } order) return;
        var date = OverviewDate(_world.Fixtures.Single(f => f.Id == order.FixtureId).Date);
        _pairStudy.Text = BiographyText($"Second sector · {date}", $"Второй сектор · {date}");
        _pairStudy.SetMeta("fixture_id", order.FixtureId.Value.ToString("N"));
        _pairStudy.Show();
        SetAvailability(_pairStudy, SavedStandMatchesDraft(_simulator.GetStandDesign(id)) ? null :
            BiographyText("Save the current changes first.", "Сначала сохраните изменения."));
    }

    private static ChoreographyResult AllSectors(Choreography order) =>
        order.SecondSector?.Result is { } second && order.Outcome.Result != second
            ? ChoreographyResult.Partial : order.Outcome.Result;

    private string SectorPrintLabel(SecondSectorPrint print) =>
        $"{_simulator.GetStandDesign(print.Assignment.DesignId).Name} · r{print.Assignment.Revision} × {print.Assignment.Copies}";

    private void SectorTicket(Container ticket, Choreography order)
    {
        if (order.Partner != null || order.Design == null || StandSurface.Other(order.Design.SectorId) == null) return;
        var side = order.SecondSector;
        if (side == null && (order.Cancellation != null || order.Outcome != null)) return;
        if (side != null)
        {
            bool ready = _world.CurrentDate >= side.ReadyOn;
            string state = order.Cancellation != null
                ? ready ? BiographyText("Held after withdrawal", "На хранении после отмены")
                    : BiographyText($"Withdrawn · printing until {MatchDate(side.ReadyOn)}",
                        $"Показ отменён · печать до {MatchDate(side.ReadyOn)}")
                : side.Deployment != null ? BiographyText($"Raised {side.Issued}/{side.ItemIds.Count} · kept {side.ItemIds.Count-side.Issued}",
                    $"Подняли {side.Issued}/{side.ItemIds.Count} · осталось {side.ItemIds.Count-side.Issued}")
                : _world.CurrentDate >= side.ReadyOn ? BiographyText("Ready", "Готово")
                : BiographyText($"Printing until {OverviewDate(side.ReadyOn)}", $"Печать до {OverviewDate(side.ReadyOn)}");
            var point = OverviewLabel(ticket, SectorPrintLabel(side) + "   /   " + state, 18, Ink);
            point.Name = "pair-ticket";
            point.SetMeta("issued", side.Issued);
            point.SetMeta("ready", ready);
            point.SetMeta("revision", side.Assignment.Revision);
        }
        var link = RoomLink(ticket, side == null ? BiographyText("Add a second sector", "Добавить второй сектор")
            : BiographyText("View both sectors", "Оба сектора"), () => { });
        link.Name = "matchday-pair";
        link.Pressed += () => OpenSectorSheet(link, order, side?.Assignment.DesignId ?? order.Design.DesignId);
    }

    private void OpenSectorSheet(Button source, Choreography order, StandDesignId initial)
    {
        string T(string en, string ru) => BiographyText(en, ru);
        var group = GetSelectedOrganization();
        var fixture = _world.Fixtures.Single(f => f.Id == order.FixtureId);
        if (group.Id != order.OrganizationId || order.Design is not { } main ||
            StandSurface.Other(main.SectorId) is not { } target ||
            _simulator.ChoreographyFor(group.Id, fixture.Id)?.Id != order.Id) return;
        var paid = order.SecondSector;
        bool played = order.Outcome != null, withdrawn = order.Cancellation != null;
        var primary = _simulator.GetStandDesign(main.DesignId);
        var print = primary.Revisions.Single(r => r.Number == main.Revision);
        var versions = _simulator.StandDesignsOf(group.Id)
            .SelectMany(d => d.Revisions.Reverse().Select(r => (Design:d, Revision:r))).ToList();
        var window = new Window { Name = "pair-desk", Title = source.Text, Theme = _campaignFrame,
            Transient = true, Exclusive = true, Borderless = true, Visible = false };
        AddChild(window);
        void Close()
        {
            window.Hide();
            window.Name = "closing-pair-" + window.GetInstanceId();
            window.QueueFree();
            if (IsInstanceValid(source) && source.IsVisibleInTree()) source.GrabFocus();
        }
        window.CloseRequested += Close;
        var paper = new PanelContainer();
        window.AddChild(paper);
        paper.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        TerracePresentation.UseStyle(paper, "panel", TerraceDesign.FlatStyle(TerraceDesign.Panel, TerraceDesign.Rule, 18, 14));
        var page = ColumnBody(paper);
        page.AddThemeConstantOverride("separation", 10);
        Button Key(Container owner, string id, string label, Action action)
        {
            var b = AddButton(owner, label, action);
            b.Name = "pair-" + id;
            b.CustomMinimumSize = new Vector2(0, 44);
            b.AddThemeFontSizeOverride("font_size", 18);
            return b;
        }
        var heading = Columns(page);
        var phase = withdrawn ? T("WITHDRAWN", "ПОКАЗ ОТМЕНЁН") :
            played ? T("MATCH REPORT", "ИТОГ МАТЧА") : T("FORECAST", "ПРОГНОЗ");
        var title = BoldLabel(heading, phase + "   /   " + MatchDate(fixture.Date) + "   /   " +
            _world.VenueOf(fixture).Ground, 26, TerraceDesign.Text);
        title.AddThemeFontOverride("font", _displayFont);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.VerticalAlignment = VerticalAlignment.Center;
        var sequence = _simulator.StandSequence(group.Id, fixture.Id);
        var light = StandLighting(heading, "pair-light", sequence.Conditions);
        var close = Key(heading, "close", T("Close", "Закрыть"), Close);
        var deck = Columns(page);
        deck.SizeFlagsVertical = SizeFlags.ExpandFill;
        var left = PairView(deck, group, fixture, main.SectorId, "priority", played, sequence);
        var right = PairView(deck, group, fixture, target.Id, "extra", played, sequence);
        var showPlan = SectorMap(right.Stage, target);
        void Relight(long index)
        {
            left.Stage.ApplyLight((int)index, sequence.Conditions, StandMoment.Display);
            right.Stage.ApplyLight((int)index, sequence.Conditions, StandMoment.Display);
        }
        light.ItemSelected += Relight;
        var settings = Columns(page, 8);
        var artwork = StudyOptions(settings, "pair-art", T("Saved artwork", "Сохранённый эскиз"),
            versions.Select(x => x.Design.Name + " · r" + x.Revision.Number).ToArray());
        artwork.ClipText = true;
        artwork.SizeFlagsStretchRatio = 2.4f;
        // The second sector starts from the actual print on the first, even if the
        // workshop has a newer version. A different artwork remains a deliberate choice.
        var startDesign = paid?.Assignment.DesignId ?? initial;
        int? startRevision = paid?.Assignment.Revision ?? (startDesign == main.DesignId ? main.Revision : null);
        artwork.Select(versions.FindIndex(x => x.Design.Id == startDesign &&
            (startRevision == null || x.Revision.Number == startRevision)));
        OptionButton Numbers(string id, string label, int count) =>
            StudyOptions(settings, "pair-" + id, label, Enumerable.Range(1,count).Select(i => label + " " + i).ToArray());
        var quantity = Numbers("quantity", T("Copies", "Тираж"), SectorAssignment.CopyLimit);
        var row = Numbers("row", T("Row", "Ряд"), target.Rows);
        var column = Numbers("column", T("Column", "Место"), target.Columns);
        var turn = StudyOptions(settings, "pair-turn", T("Orientation", "Поворот"), "0°", "90°", "180°", "270°");
        var selectors = new[] {artwork, quantity, row, column, turn};
        if (paid != null)
        {
            quantity.Select(paid.Assignment.Copies - 1);
            row.Select(paid.Assignment.Row);
            column.Select(paid.Assignment.Column);
            turn.Select(paid.Assignment.QuarterTurns);
        }
        var rule = OverviewLabel(page, "", 18, TerraceDesign.Text);
        rule.Name = "pair-rule";
        var desk = Columns(page);
        var summary = BoldLabel(desk, "", 20, TerraceDesign.Focus);
        summary.Name = "pair-total";
        summary.VerticalAlignment = VerticalAlignment.Center;
        summary.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SectorQuote reviewed = null;
        var review = Key(desk, "review", T("Review order", "Проверить заказ"), () => { });
        var back = Key(desk, "back", T("Edit", "Изменить"), () => { });
        var charge = Key(desk, "pay", "", () => { });
        StylePrimaryAdvance(charge);
        if (paid != null)
        {
            Key(desk, "receipt", T("Receipt", "Чек"), () => { Close(); OpenArchiveRecord(paid.Receipt); });
            if (paid.Deployment != null)
            {
                Key(desk, "report", T("Report", "Отчёт"), () => { Close(); OpenArchiveRecord(paid.Deployment.HistoryId); });
                var replay = Key(desk, "play", T("Replay both", "Повтор показа"), () =>
                {
                    left.Stage.ReplayDeployment();
                    right.Stage.ReplayDeployment();
                });
                SetReplayAccess(replay);
            }
        }

        void Draw(bool confirm)
        {
            var (design, revision) = versions[artwork.Selected];
            var cut = paid?.Assignment ?? new SectorAssignment(design.Id, revision.Number, target.Id,
                row.Selected, column.Selected, turn.Selected, quantity.Selected + 1);
            var offer = paid == null ? _simulator.QuoteSecondSector(group.Id, fixture.Id, cut) : null;
            var valid = paid != null || offer.Limit == SectorLimit.None;
            var extra = paid != null ? _simulator.PlannedSecondSectorCopies(order) : offer.ExpectedCopies;
            var each = paid?.HandsPerCopy ?? offer.HandsPerCopy;
            int extraHands = extra * each;
            int hands = withdrawn ? 0 : order.Outcome?.Participants ??
                Math.Clamp(_simulator.ProjectedMatchdayMembers(group.Id, fixture.Id).Count - extraHands, 0, main.Capacity);
            var extent = Math.Clamp(hands / (float)order.MinimumParticipants, 0, 1);
            PaintPair(left.Stage, primary.Id, print.Number, print.Rows, print.Columns, print.Layers, hands, extent);
            var second = cut.Place(revision, extra) ?? Array.Empty<DesignElement>();
            PaintPair(right.Stage, design.Id, revision.Number, target.Rows, target.Columns, second, extraHands, extra > 0 ? 1f : 0f);
            var all = cut.Place(revision);
            int edges = showPlan(all, second);
            right.Stage.SetMeta("copies",extra);
            right.Stage.SetMeta("requested",cut.Copies);
            if (paid != null)
            {
                right.Stage.SetMeta("payment",paid.Payment.ToString());
                right.Stage.SetMeta("items",paid.ItemIds.Select(g => g.ToString()).ToArray());
            }
            Relight(light.Selected);
            left.Caption.Text = $"{primary.Name} · r{main.Revision}   /   " +
                T($"{hands}/{order.MinimumParticipants} holders · paid {Money(order.Cost)}",
                  $"Держатели {hands}/{order.MinimumParticipants} · оплачено {Money(order.Cost)}");
            right.Caption.Text = $"{design.Name} · r{revision.Number}   /   " +
                T($"{extra}/{cut.Copies} copies · holders {extraHands}/{each * cut.Copies}",
                  $"Экземпляры {extra}/{cut.Copies} · держатели {extraHands}/{each * cut.Copies}");
            if (all == null)
                right.Caption.Text = $"{design.Name} · r{revision.Number}   /   " +
                    T($"Row {cut.Row+1} · place {cut.Column+1} · outside {target.Columns}×{target.Rows}",
                      $"Ряд {cut.Row+1} · место {cut.Column+1} · за границей {target.Columns}×{target.Rows}");
            else if (edges > 0) right.Caption.Text += T($" · edge cells {edges}", $" · у края {edges} яч.");
            foreach (var picker in selectors) picker.Disabled = paid != null || confirm;
            back.Visible = charge.Visible = confirm;
            review.Visible = paid == null && !confirm;
            review.Disabled = !valid;
            if (paid != null)
            {
                var ready = MatchDate(paid.ReadyOn);
                bool printing = _world.CurrentDate < paid.ReadyOn;
                rule.Text = printing && withdrawn
                    ? T($"Withdrawn. Printing until {ready}. The copies will go into storage.",
                        $"Показ отменён. Печать до {ready}. Затем экземпляры поступят на хранение.")
                    : T($"Ready {ready}. × marks unused prints. They stay with this order.",
                    $"Срок печати — {ready}. Крестики на схеме — экземпляры в запасе. Они остаются за этим заказом.");
                summary.Text = T($"Second sector paid {Money(paid.Cost)}", $"Второй сектор оплачен · {Money(paid.Cost)}")
                    + (withdrawn && printing ? T($" · in production {cut.Copies}", $" · в печати {cut.Copies}")
                        : played || withdrawn ? T($" · kept {cut.Copies-extra}", $" · осталось {cut.Copies-extra}")
                        : T($" · forecast reserve {cut.Copies-extra}", $" · останется по прогнозу {cut.Copies-extra}"));
                return;
            }
            if (!valid)
            {
                rule.Text = SectorReason(offer.Limit);
                summary.Text = T("Order unavailable · nothing charged", "Заказ недоступен · списания нет");
                return;
            }
            reviewed = confirm ? offer : null;
            var price = Money(offer.Cost);
            var balance = Money(offer.CashAfter);
            var due = OverviewDate(offer.ReadyOn);
            charge.Text = T($"Pay {price}", $"Оплатить {price}");
            var details = T($"Order {cut.Copies} · {offer.MaterialCells} cells · ready {due} · cost {price} · leaves {balance}",
                $"Тираж {cut.Copies} · ячеек {offer.MaterialCells} · готово {due} · цена {price} · останется {balance}");
            summary.Text = details;
            rule.Text = confirm
                ? T($"No refund. Expected reserve at today's turnout · {cut.Copies-extra}. Attendance can change.",
                    $"Без возврата. При текущей явке в запасе останется {cut.Copies-extra} экз. Состав в день матча может измениться.")
                : T($"The first sector takes priority. Holders per copy · {each}. × marks what stays in stock.",
                    $"У первого сектора приоритет. На экземпляр нужно держателей — {each}. Крестики на схеме — то, что останется в запасе.");
        }
        foreach (var picker in selectors) picker.ItemSelected += _ => Draw(false);
        review.Pressed += () => { Draw(true); back.GrabFocus(); };
        back.Pressed += () => { Draw(false); review.GrabFocus(); };
        charge.Pressed += () =>
        {
            if (reviewed == null) return;
            SecondSectorPrint purchased;
            try { purchased = _simulator.OrderSecondSector(group.Id, fixture.Id, reviewed); }
            catch (InvalidOperationException)
            {
                Draw(false);
                rule.Text = T("The quote changed. Review it again.", "Условия изменились. Проверьте заказ ещё раз.");
                return;
            }
            Close();
            RefreshAll();
            OpenMatchday(fixture.Id);
            _statusLabel.Text = T($"Second sector paid · {Money(purchased.Cost)}", $"Второй сектор оплачен · {Money(purchased.Cost)}");
        };
        window.WindowInput += e =>
        {
            if (e is not InputEventKey { Pressed: true, Echo: false, Keycode: Godot.Key.Escape }) return;
            window.SetInputAsHandled();
            if (reviewed == null) Close();
            else { Draw(false); review.GrabFocus(); }
        };
        Draw(false);
        window.PopupCentered(new Vector2I(1500, 820));
        close.GrabFocus();
    }

    private string SectorReason(SectorLimit limit) => limit switch
    {
        SectorLimit.Outside => BiographyText("The full cut would cross the edge. Move it, turn it or order fewer copies.",
            "Раскрой выходит за край. Сдвиньте его, поверните или уменьшите тираж."),
        SectorLimit.Venue => MotifReason(YardAllocation.Section),
        SectorLimit.Gallery => MotifReason(WharfHearing.Row),
        SectorLimit.Ramp => MotifReason(WharfHearing.Edge),
        SectorLimit.Motif => BiographyText("Check the signed design vote, host and programme deadline before the main order.",
            "До основного заказа проверьте голосование по эскизу, стадион и срок печати программки."),
        SectorLimit.Capacity => BiographyText("The sector cannot hold the full crew.", "В секторе не хватит мест для держателей."),
        SectorLimit.Funds => BiographyText("Insufficient funds for this quantity.", "На такой тираж не хватает денег."),
        SectorLimit.TooLate => BiographyText("Printing would finish after the match.", "Печать закончится после матча."),
        _ => BiographyText("Check the paid solo print and the saved revision.", "Проверьте оплаченный заказ группы и сохранённую версию.")
    };

    private (StandSectionProof Stage, Label Caption) PairView(Container parent, Organization group, Fixture fixture,
        string sector, string id, bool played, MatchdaySequence sequence)
    {
        var column = ColumnBody(parent);
        column.AddThemeConstantOverride("separation", 9);
        var bar = Columns(column, 6);
        var area = StandDesignCatalog.FindSector(sector);
        var title = BoldLabel(bar, SectorShortName(area) + $"   /   {area.Columns} × {area.Rows}" +
            BiographyText($"   /   {area.Capacity} places", $"   /   мест {area.Capacity}"), 20, TerraceDesign.Text);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.VerticalAlignment = VerticalAlignment.Center;
        var theme = TerraceDesign.ResolveClubTheme(_world.Clubs[group.ClubId]);
        var stage = new StandSectionProof { Name = "pair-" + id, Palette = CultureCellColour, PrintFont = _displayFont,
            ClubInk = theme.Palette.Accent, ClubTrim = theme.TextOnAccent, ClubMark = ClubBadge(group.ClubId),
            EndName = SectorShortName(area), IsResult = played, MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(0, 386), SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill };
        AddStandCamera(bar, stage);
        var frame = new MarginContainer { ClipContents = true, SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore };
        column.AddChild(frame);
        frame.AddChild(stage);
        RailEnvironment(stage,fixture,area,id=="priority",played,sequence);
        var summary = OverviewLabel(column, "", 20, TerraceDesign.Focus);
        summary.Name = "pair-" + id + "-facts";
        stage.SetMeta("sector", sector);
        stage.SetMeta("sector_capacity",area.Capacity);
        stage.SetMeta("sector_bounds",new Rect2I(0,0,area.Columns,area.Rows));
        return (stage, summary);
    }

    private void RailEnvironment(StandSectionProof stage,Fixture fixture,StandSector area,bool priority,
        bool played,MatchdaySequence sequence)
    {
        var venue = _world.GroundIdOf(fixture)?.Value;
        stage.PreviewGround(venue,_world.VenueOf(fixture).Ground);
        if (played && fixture.Result is { } score)
            stage.RecordResult(score.HomeGoals - score.AwayGoals);
        // Preserve the match density while sampling different illustrative seats
        // in the neighbouring bank. Neither view contributes to attendance.
        var house = EndAtmosphere.ForFixture(fixture.Id, null, null, false);
        var bank = priority ? house : house with { Seed = (int)(house.Site(area.Rows, area.Columns) & int.MaxValue) };
        stage.MatchEnvironment(bank, sequence.Conditions.WardrobeMonth, BiographyText("Illustrative crowd", "Зрители показаны условно"));
        stage.SetPublicOccupancy(sequence.PublicStudy, false);
        stage.SetMeta("pair_fixture", fixture.Id.Value.ToString("N"));
    }

    // The true stadium view has only deployable copies. The key compares the full
    // cut to that exact visible pattern, including holes and rotated artwork.
    private static Func<IReadOnlyList<DesignElement>, IReadOnlyList<DesignElement>, int> SectorMap(
        StandSectionProof stage, StandSurface surface)
    {
        const int pitch = 12, margin = 8;
        var map = new Control { Name = "pair-omissions", MouseFilter = MouseFilterEnum.Ignore };
        stage.AddChild(map);
        map.SetMeta("sector",surface.Id);
        map.SetMeta("sector_capacity",surface.Capacity);
        map.SetMeta("sector_bounds",new Rect2I(0,0,surface.Columns,surface.Rows));
        map.SetAnchorsPreset(LayoutPreset.BottomLeft);
        map.OffsetLeft = 12;
        map.OffsetTop = -12 - pitch * surface.Rows - margin * 2;
        map.OffsetRight = 12 + pitch * surface.Columns + margin * 2;
        map.OffsetBottom = -12;
        IReadOnlyList<string> planned = null, raised = null;
        map.Draw += () =>
        {
            map.DrawRect(new Rect2(Vector2.Zero, map.Size), new Color("101516ee"));
            var frame = new Rect2(margin-2,margin-2,pitch*surface.Columns+2,pitch*surface.Rows+2);
            map.DrawRect(frame, planned == null ? TerraceDesign.Warning : TerraceDesign.Muted, false, 2f);
            for (int r = 0; r < surface.Rows; r++)
            for (int c = 0; c < surface.Columns; c++)
            {
                var cell = new Vector2(margin + c * pitch, margin + r * pitch);
                if (planned == null)
                {
                    map.DrawRect(new Rect2(cell + new Vector2(4,4), new Vector2(2,2)), TerraceDesign.Muted);
                    continue;
                }
                var ink = raised[r][c];
                if (ink != StandDesignGeometry.EmptyCell)
                    map.DrawRect(new Rect2(cell, new Vector2(10,10)), CultureCellColour(ink));
                else if (planned[r][c] != StandDesignGeometry.EmptyCell)
                {
                    map.DrawLine(cell, cell + new Vector2(9,9), TerraceDesign.Focus, 2);
                    map.DrawLine(cell + new Vector2(0,9), cell + new Vector2(9,0), TerraceDesign.Focus, 2);
                }
                else map.DrawRect(new Rect2(cell + new Vector2(4,4), new Vector2(2,2)), TerraceDesign.Muted);
            }
        };
        return (all, shown) =>
        {
            // Empty projected slots and a placement outside the hard limits are
            // different outcomes. Never leave the previous valid plan on rejection.
            planned = all == null ? null : StandDesignGeometry.Pattern(surface.Rows, surface.Columns, all);
            raised = all == null ? null : StandDesignGeometry.Pattern(surface.Rows, surface.Columns, shown);
            int Filled(IReadOnlyList<string> marks) => marks.Sum(line => line.Count(c => c != StandDesignGeometry.EmptyCell));
            int edges = all == null ? 0 : StandDesignCanvas.EdgeCells(planned);
            map.SetMeta("outside",all==null);
            map.SetMeta("edge_count",edges);
            map.SetMeta("missing",all == null ? 0 : Filled(planned)-Filled(raised));
            map.QueueRedraw();
            return edges;
        };
    }

    private static void PaintPair(StandSectionProof stage, StandDesignId designId, int revision,
        int rows, int columns, IReadOnlyList<DesignElement> layers, int hands, float fraction)
    {
        var top = StandDesignGeometry.Compose(rows, columns, layers);
        var pattern = StandDesignGeometry.Pattern(rows, columns, layers);
        stage.ShowPattern(pattern, (r,c) => top[r,c] < 0 ? null : StandLetter.At(layers[top[r,c]], r, c),
            (r,c) => top[r,c] < 0 ? null : layers[top[r,c]].Material,
            (r,c) => top[r,c] < 0 ? null : layers[top[r,c]].Kind);
        stage.SetMeta("design", designId.Value.ToString());
        stage.SetMeta("revision", revision);
        stage.SetMeta("print_rows", pattern.ToArray());
        stage.Stage(hands, fraction, holders:hands);
    }
}
