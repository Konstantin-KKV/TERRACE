using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private Button _runStudy;

    private void BuildRunStudy(Container job)
    {
        _runStudy = AddButton(job,BiographyText("Rehearse with this crew","Репетиция с этим составом"),OpenRunStudy);
        _runStudy.Name = "design-run-study";
        _runStudy.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _runStudy.CustomMinimumSize = new Vector2(0,44);
    }

    private void RefreshRunStudy(StandDesignEstimate quote,Organization group,Fixture fixture)
    {
        if (_runStudy == null) return;
        var reason = !quote.IsValid ? WorkshopDesignReason(quote.Problems.First())
            : fixture == null || fixture.Kind != FootballFixtureKind.Club || fixture.Date<=_world.CurrentDate
                ? BiographyText("A future home fixture is needed.","Нужен предстоящий домашний матч.")
            : _simulator.ChoreographyFor(group.Id,fixture.Id) != null
                ? BiographyText("See the paid order on Matchday.","Оплаченный заказ доступен в дне матча.") : null;
        SetAvailability(_runStudy,reason);
        if (reason == null) _runStudy.TooltipText = BiographyText(
            "Forecast openings and compare reversible material or layer changes.",
            "Посмотреть прогноз раскрытия, сравнить материалы и состав слоёв.");
    }

    private void OpenRunStudy()
    {
        var group = GetSelectedOrganization();
        var fixture = WorkshopEstimateFixture(group);
        var sector = DesignSector();
        if (_runStudy.Disabled || fixture == null || sector == null) return;
        var original = _draftLayers.ToArray();
        var locks = _lockedCuts.ToHashSet();
        var design = _editedDesign;
        var today = _world.CurrentDate;
        var crew = _simulator.ProjectedMatchdayMembers(group.Id,fixture.Id);
        var runs = WorkshopRun.Compare(_simulator,group,sector,original,locks,crew.Count,fixture.Date.DayNumber-today.DayNumber);
        if (runs.Count == 0) return;
        bool Apply(WorkshopRun choice)
        {
            if (_world.CurrentDate!=today || GetSelectedOrganization().Id!=group.Id || GetSelectedOrganization().Cash!=group.Cash ||
                design!=_editedDesign || !original.SequenceEqual(_draftLayers) || !_lockedCuts.SetEquals(locks) ||
                WorkshopEstimateFixture(group)?.Id!=fixture.Id || DesignSector()!=sector ||
                _simulator.ChoreographyFor(group.Id,fixture.Id) != null ||
                _simulator.ProjectedMatchdayMembers(group.Id,fixture.Id).Count!=crew.Count ||
                !runs.Contains(choice) || choice.Option is not (RunOption.Economy or RunOption.Reduced)) return false;
            for (int i=0;i<original.Length;i++)
                if ((CutLocked(i) || original[i].Hidden) && original[i]!=choice.Layers[i]) return false;
            RecordLayerEdit("edit");
            for (int i=0;i<original.Length;i++) _draftLayers[i] = choice.Layers[i];
            if (HasSelectedLayer) ReadLayer(_selectedLayer);
            ShowDesign();
            return true;
        }
        ShowRunStudy(_runStudy,group,fixture,sector.Id,runs,Apply);
    }

    private void ReservedStudy(Container ticket,Organization group,Fixture fixture,PrintMaterialLot lot)
    {
        if (lot.Custody!=PrintCustody.Reserved) return;
        var button = RoomLink(ticket,BiographyText("Forecast this print →","Прогноз показа →"),() => { });
        button.Name = "matchday-run-study";
        button.Pressed += () =>
        {
            var run = WorkshopRun.Reserved(_simulator,group.Id,fixture.Id);
            var order = _simulator.ChoreographyFor(group.Id,fixture.Id);
            if (run?.OrderId!=lot.OrderId || order?.Design == null)
            {
                _statusLabel.Text = BiographyText("A current crew forecast is unavailable.","Нет данных для прогноза состава.");
                return;
            }
            ShowRunStudy(button,group,fixture,order.Design.SectorId,new[]{run},null);
        };
    }

    private void ShowRunStudy(Button source,Organization group,Fixture fixture,string sectorId,IReadOnlyList<WorkshopRun> runs,
        Func<WorkshopRun,bool> apply)
    {
        string T(string en,string ru) => BiographyText(en,ru);
        var record = runs[0];
        bool paid = record.Option==RunOption.Reserved;
        var window = new Window { Name = "run-desk", Title = source.Text, Transient = true, Exclusive = true,
            Theme = _campaignFrame, Borderless = true, Visible = false };
        AddChild(window);
        var panel = new PanelContainer();
        window.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        TerracePresentation.UseStyle(panel,"panel",TerraceDesign.FlatStyle(TerraceDesign.Panel,TerraceDesign.Rule,16,14));
        var sheet = ColumnBody(panel);
        sheet.AddThemeConstantOverride("separation",10);
        var head = Columns(sheet,12);
        var venue = _world.GroundIdOf(fixture)?.Value;
        var ground = _world.VenueOf(fixture).Ground;
        var title = BoldLabel(head,T("CREW FORECAST","ПРОГНОЗ ПОКАЗА") + "   /   " + MatchDate(fixture.Date)
            + "   /   " + ground,26,TerraceDesign.Text);
        title.AddThemeFontOverride("font",_displayFont);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.VerticalAlignment = VerticalAlignment.Center;
        Button Key(Container owner,string id,string label)
        {
            var button = AddButton(owner,label,() => { });
            button.Name = "run-" + id;
            button.CustomMinimumSize = new Vector2(0,44);
            button.AddThemeFontSizeOverride("font_size",19);
            return button;
        }
        void Close()
        {
            window.Hide();
            window.QueueFree();
            if (IsInstanceValid(source) && source.IsVisibleInTree()) source.GrabFocus();
        }
        var close = Key(head,"close",T("Close","Закрыть"));
        close.Pressed += Close;
        var strip = Columns(sheet,8);
        var choices = new Dictionary<RunOption,Button>();
        if (!paid)
        {
            foreach (var mode in new[]{RunOption.Original,RunOption.Economy,RunOption.Reduced})
            {
                var option = Key(strip,mode.ToString().ToLowerInvariant(),mode switch
                {
                    RunOption.Original => T("As drawn","Как в эскизе"),
                    RunOption.Economy => T("Lower material cost","Дешевле по материалам"),
                    _ => T("Fit the crew","По силам группы")
                });
                var offer = runs.FirstOrDefault(r=>r.Option==mode);
                option.ToggleMode = true;
                StyleIndexEntry(option);
                option.Disabled = offer == null;
                if (offer == null) option.TooltipText = mode == RunOption.Economy
                    ? T("No cheaper stock on unlocked layers.","Для свободных слоёв нет более дешёвых материалов.")
                    : runs.Any(r=>r.Complete) ? T("One option already fits.","Один из вариантов уже подходит.")
                    : T("No suitable subset. Check locks, funds and time.","Нет подходящего набора. Проверьте замки, кассу и сроки.");
                choices[mode] = option;
            }
        }
        var meta = OverviewLabel(strip,"",19,TerraceDesign.Focus);
        meta.Name = "run-source";
        meta.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        meta.VerticalAlignment = VerticalAlignment.Center;
        if (paid)
        {
            var sourceDesign = _simulator.GetStandDesign(record.DesignId.Value);
            meta.Text = T($"Reserved · {sourceDesign.Name} · revision {record.Revision}",
                $"В резерве · {sourceDesign.Name} · версия {record.Revision}");
            meta.TooltipText = $"{sourceDesign.Id.Value} / {record.OrderId.Value.Value}";
            meta.SetMeta("revision",record.Revision.Value);
            meta.SetMeta("design",sourceDesign.Id.Value.ToString());
            meta.SetMeta("order",record.OrderId.Value.Value.ToString());
        }
        else
        {
            int days = fixture.Date.DayNumber-_world.CurrentDate.DayNumber;
            meta.Text = T($"Solo · Cash {Money(group.Cash)} · Days left {days}",
                $"Без партнёра · Касса {Money(group.Cash)} · До матча {days} дн.");
        }
        var body = Columns(sheet,12);
        body.SizeFlagsVertical = SizeFlags.ExpandFill;
        var left = ColumnBody(body);
        left.SizeFlagsStretchRatio = 1.65f;
        var bar = Columns(left,8);
        var sector = StandDesignCatalog.FindSector(sectorId);
        var end = BoldLabel(bar,sector == null ? sectorId : SectorShortName(sector),20,TerraceDesign.Text);
        end.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        end.VerticalAlignment = VerticalAlignment.Center;
        var stage = new StandSectionProof { Name = "run-stage", Palette = CultureCellColour, PrintFont = _displayFont,
            MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0,440) };
        AddStandCamera(bar,stage);
        var frame = new MarginContainer { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ExpandFill };
        left.AddChild(frame);
        frame.AddChild(stage);
        var theme = TerraceDesign.ResolveClubTheme(_world.Clubs[group.ClubId]);
        stage.ClubInk = theme.Palette.Accent;
        stage.ClubTrim = theme.TextOnAccent;
        stage.ClubMark = ClubBadge(group.ClubId);
        stage.EndName = end.Text;
        var profile = StandSectionProof.ForFixture(venue);
        if (profile == null || !stage.Preview(profile))
        {
            stage.Preview(StandSectionProof.IllustrativeView(venue,ground));
            end.Text += T(" · illustrative"," · условный вид");
        }
        stage.MatchEnvironment(EndAtmosphere.ForFixture(fixture.Id,null,null,false),fixture.Date.Month,
            T("Illustrative crowd","Зрители показаны условно"),false);
        var outcome = BoldLabel(left,"",21,TerraceDesign.Focus);
        outcome.Name = "run-extent";
        var side = DocumentSurface(body,"document",Sheet,1,14,12);
        var summary = BoldLabel(side,"",22,Ink);
        summary.Name = "run-stats";
        var details = OverviewLabel(side,"",18,Ink);
        details.Name = "run-details";
        Rule(side,Ink,2);
        var current = record;
        var grid = new Control { Name = "run-grid", CustomMinimumSize = new Vector2(0,177),
            SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        side.AddChild(grid);
        grid.Draw += () => DrawRunGrid(grid,current);
        OverviewLabel(side,T("Crosses mark projected gaps. A part-filled cell is a cloth edge.",
            "Крестики отмечают пропуски. Неполная ячейка показывает край полотна."),17,MutedInk);
        Rule(side,Ink,1);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0,100) };
        side.AddChild(scroll);
        var list = ColumnBody(scroll);
        var lines = new Label[record.Layers.Count];
        for (int i=0;i<lines.Length;i++)
        {
            lines[i] = OverviewLabel(list,"",18,Ink);
            lines[i].Name = "run-layer-" + i;
        }
        var note = OverviewLabel(sheet,"",19,TerraceDesign.Text);
        note.Name = "run-note";
        var actions = Columns(sheet,8);
        var caution = OverviewLabel(actions,T("Forecast only. The final roster and display can change.",
            "Это прогноз. Состав и результат в день матча могут измениться."),18,TerraceDesign.Muted);
        caution.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        caution.VerticalAlignment = VerticalAlignment.Center;
        var back = Key(actions,"back",T("Back","Назад"));
        var review = Key(actions,"review",T("Review changes →","Проверить изменения →"));
        var accept = Key(actions,"apply",T("Apply to draft","Применить к эскизу"));
        PrimaryStyle(accept);
        bool reviewing = false;
        void Draw(WorkshopRun run,bool confirm)
        {
            current = run;
            reviewing = confirm;
            foreach (var (mode,button) in choices)
            {
                button.SetPressedNoSignal(mode==run.Option);
                button.Disabled = confirm || runs.All(r=>r.Option!=mode);
            }
            back.Visible = accept.Visible = confirm;
            review.Visible = !paid && !confirm && run.Option!=RunOption.Original;
            var top = StandDesignGeometry.Compose(run.Rows,run.Columns,run.Layers);
            stage.ShowPattern(run.Pattern,(r,c)=>top[r,c]<0 ? null : StandDesignGeometry.Letter(run.Layers[top[r,c]],r,c),
                (r,c)=>top[r,c]<0 ? null : run.Layers[top[r,c]].Material,(r,c)=>top[r,c]<0 ? null : run.Layers[top[r,c]].Kind);
            stage.Stage(run.Hands,run.Extent,holders:run.Hands);
            var pct = Math.Round(100*run.Extent);
            outcome.Text = T($"Lift {pct}% · Open {run.Full} · Partial {run.Partial} · Missing {run.Missing}",
                $"Раскрытие {pct}% · Полностью {run.Full} · Частично {run.Partial} · Пропуски {run.Missing}");
            grid.QueueRedraw();
            grid.AccessibilityName = stage.AccessibilityName = outcome.Text;
            var price = paid ? T("Paid","Оплачено") : T("Cost","Смета");
            summary.Text = T($"Holders {run.Hands} / {run.Minimum}   ·   {price} {Money(run.Cost)}",
                $"Держатели {run.Hands} / {run.Minimum}   ·   {price} {Money(run.Cost)}");
            details.Text = T($"Preparation {PreparationTime(run.PreparationDays)}\nExpected quality {run.ProjectedQuality}/100 · Full crew {run.Quality}/100",
                $"Подготовка {PreparationTime(run.PreparationDays)}\nКачество по прогнозу {run.ProjectedQuality}/100 · Полный состав {run.Quality}/100");
            if (!run.Affordable) details.Text += "\n" + T("Insufficient funds.","Не хватает денег.");
            if (!run.InTime) details.Text += "\n" + T("Too late to prepare.","Не успеваем подготовить.");
            for (int i=0;i<lines.Length;i++)
            {
                var layer = run.Layers[i];
                var before = record.Layers[i];
                var lift = run.Lift[i];
                var tag = layer.LayerName ?? WorkshopKind(layer.Kind);
                var ink = WorkshopDesignMaterial(layer.Material);
                if (before.Material != layer.Material) ink = WorkshopDesignMaterial(before.Material) + " → " + ink;
                var state = layer.Hidden ? before.Hidden ? T("hidden","скрыт") : T("hide this layer","скрыть слой")
                    : lift.Visible == 0 ? T("no exposed cells","нет открытых мест")
                    : T($"lift {lift.Full}/{lift.Visible}",$"открыто {lift.Full}/{lift.Visible}");
                if (lift.Partial>0) state += T($" · partial {lift.Partial}",$" · частично {lift.Partial}");
                lines[i].Text = $"{i+1}  {tag} · {ink} · {state}";
                if (!paid && CutLocked(i)) lines[i].Text += T(" · locked"," · замок");
                lines[i].AddThemeColorOverride("font_color",before!=layer ? Burgundy : Ink);
            }
            note.Text = confirm ? T($"Cost {Money(record.Cost)} → {Money(run.Cost)}. Review the marked rows. One undo restores every layer. No payment.",
                $"Смета {Money(record.Cost)} → {Money(run.Cost)}. Проверьте отмеченные строки. Отмена вернёт все слои. Деньги не списываются.")
                : run.Option switch
                {
                    RunOption.Economy => T("Lowest compatible price on unlocked layers. Lighter materials can change movement and quality.",
                        "Самые дешёвые подходящие материалы для свободных слоёв. Движение и качество могут измениться."),
                    RunOption.Reduced => T("Hide selected cuts to fit the crew, time and cash. Prioritise lettering, then the original visible positions.",
                        "Чтобы уложиться в состав, сроки и бюджет, часть слоёв скроется. В приоритете надписи, затем видимые места."),
                    RunOption.Reserved => T("This projection uses the reserved print and expected holders. The paid order stays unchanged.",
                        "Прогноз по оплаченному раскрою и ожидаемому составу. Заказ останется без изменений."),
                    _ => T("Estimate for this draft. Materials are included in the quote and remain unreserved until payment.",
                        "Расчёт по текущему эскизу. Материалы входят в смету и резервируются при оплате.")
                };
        }
        foreach (var (mode,button) in choices)
            button.Pressed += () => Draw(runs.Single(r=>r.Option==mode),false);
        review.Pressed += () => { Draw(current,true); back.GrabFocus(); };
        back.Pressed += () => { Draw(current,false); review.GrabFocus(); };
        accept.Pressed += () =>
        {
            if (!reviewing || paid) return;
            if (apply(current)) Close();
            else note.Text = T("The draft or fixture changed. Close and reopen the forecast.",
                "Эскиз или матч изменился. Откройте прогноз заново.");
        };
        window.CloseRequested += Close;
        window.WindowInput += e =>
        {
            if (e is not InputEventKey { Pressed: true, Echo: false, Keycode: Godot.Key.Escape }) return;
            window.SetInputAsHandled();
            if (reviewing) { Draw(current,false); review.GrabFocus(); }
            else Close();
        };
        Draw(current,false);
        window.PopupCentered(new Vector2I(1420,810));
        close.GrabFocus();
    }

    private static void DrawRunGrid(Control grid,WorkshopRun run)
    {
        float step = Mathf.Floor(Mathf.Min(grid.Size.X/run.Columns,grid.Size.Y/run.Rows));
        if (step < 4) return;
        var corner = (grid.Size-new Vector2(step*run.Columns,step*run.Rows))*.5f;
        for (int r=0;r<run.Rows;r++)
        for (int c=0;c<run.Columns;c++)
        {
            var cell = new Rect2(corner + new Vector2(c*step,r*step),new Vector2(step-2,step-2));
            var fraction = run.Fractions[r*run.Columns+c];
            var mark = run.Pattern[r][c];
            grid.DrawRect(cell,new Color(Ink,.08f));
            if (mark == StandDesignGeometry.EmptyCell) continue;
            grid.DrawRect(cell,new Color(Ink,.5f),false,1);
            if (fraction>.0001f)
            {
                grid.DrawRect(new Rect2(cell.Position,new Vector2(cell.Size.X*fraction,cell.Size.Y)),CultureCellColour(mark));
                continue;
            }
            var cross = cell.Grow(-step*.2f);
            grid.DrawLine(cross.Position,cross.End,Burgundy,2,true);
            grid.DrawLine(cross.Position+new Vector2(cross.Size.X,0),cross.Position+new Vector2(0,cross.Size.Y),Burgundy,2,true);
        }
    }
}
