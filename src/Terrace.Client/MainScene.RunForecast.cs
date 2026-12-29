using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private Button _runStudy, _awayStudy;
    private Label _printDeadline;
    private OptionButton _printFixture;

    // The chosen match already drives the revision review and the booked order.
    // Keep the same identity while the player edits, even when two dates share an opponent.
    private void PickPrintFixture(long index)
    {
        if (index < 0 || index >= _printFixture.ItemCount) return;
        var id = _printFixture.GetItemMetadata((int)index).AsString();
        var group = GetSelectedOrganization();
        var match = _simulator.UpcomingMatchdays(group.Id).FirstOrDefault(f => f.HomeClubId == group.ClubId &&
            f.Kind == FootballFixtureKind.Club && f.Id.Value.ToString("N") == id);
        if (match == null) { ShowDesign(); return; }
        _workshopFixture = match.Id;
        RefreshWorkshopReturn();
        ShowDesign();
        _printFixture.GrabFocus();
    }

    private void RefreshPrintDate(StandDesignEstimate quote, Organization group, Fixture fixture,
        IReadOnlyList<Fixture> upcoming, int? crew)
    {
        var schedule = upcoming.Where(f => f.HomeClubId == group.ClubId && f.Kind == FootballFixtureKind.Club).ToArray();
        if (_printFixture.ItemCount != schedule.Length || schedule.Where((f, index) =>
            _printFixture.GetItemMetadata(index).AsString() != f.Id.Value.ToString("N")).Any())
        {
            _printFixture.Clear();
            foreach (var f in schedule)
            {
                _printFixture.AddItem($"{MatchDate(f.Date)}  /  {_world.Clubs[f.AwayClubId].Name}");
                _printFixture.SetItemMetadata(_printFixture.ItemCount - 1, f.Id.Value.ToString("N"));
            }
        }
        int selected = Array.FindIndex(schedule, f => f.Id == fixture?.Id);
        _printFixture.Visible = schedule.Length > 0;
        _printFixture.Disabled = schedule.Length < 2;
        if (_printFixture.Selected != selected) _printFixture.Select(selected);
        _printFixture.TooltipText = selected < 0 ? _printFixture.AccessibilityName :
            _printFixture.GetItemText(selected) + "\n" + BiographyText("Choose a home match. No booking or payment.",
                "Выберите домашний матч. Без брони и оплаты.");
        bool valid = selected >= 0 && quote.IsValid && _draftLayers.Count > 0;
        var order = selected < 0 ? null : _simulator.ChoreographyFor(group.Id, fixture.Id);
        int slack = valid ? fixture.Date.DayNumber - _world.CurrentDate.DayNumber - quote.PreparationDays : 0;
        int missing = valid ? Math.Max(0, quote.MinimumParticipants - (crew ?? 0)) : 0;
        decimal balance = group.Cash - quote.Budget;
        _printDeadline.SetMeta("missing", missing);
        _printDeadline.SetMeta("slack", slack);
        _printDeadline.Text = selected < 0 ? BiographyText("No home match selected", "Домашний матч не выбран")
            : order?.Cancellation != null ? BiographyText("Display withdrawn · materials paid", "Показ отменён · материалы оплачены")
            : order != null ? BiographyText("Display already booked", "Постановка уже заказана")
            : _draftLayers.Count == 0 ? BiographyText("Choose a match for the estimate", "Выберите матч для расчёта")
            : !valid ? BiographyText("Check the draft", "Проверьте эскиз")
            : slack < 0 ? BiographyText(
                slack == -1 ? "One day short · choose a later game" : $"{-slack} days short · choose a later game",
                $"Не хватает {-slack} дн. · выберите матч позже")
            : balance < 0 ? BiographyText($"Solo order short by {Money(-balance)}", $"Без партнёра не хватает {Money(-balance)}")
            : BiographyText("Start by ", "Начать до ") + MatchDate(fixture.Date.AddDays(-quote.PreparationDays))
                + "  /  " + (missing > 0 ? BiographyText(
                    missing == 1 ? "One holder short" : $"{missing} holders short", $"Не хватает рук · {missing}")
                : slack == 0 ? BiographyText("Today", "Сегодня") : BiographyText($"Spare {slack} d", $"Запас {slack} дн."));
        bool risk = order == null && valid && (missing > 0 || slack < 0 || balance < 0);
        string siteWarning = null;
        if (order == null && selected >= 0 && YardAllocation.For(_world,fixture) is {} yard && DesignSector() is {} sector)
        {
            var refusal = valid ? yard.Refusal(_draftLayers,sector.Rows,sector.Columns,quote.MinimumParticipants) : null;
            var cap = BiographyText($"Mill Yard · {yard.Places} places", $"Mill Yard · мест {yard.Places}");
            _printDeadline.Text = cap + "\n" + (refusal == null ? _printDeadline.Text : MotifReason(refusal));
            _printDeadline.SetMeta("yard_refusal",refusal!=null);
            if (refusal != null) siteWarning = MotifReason(refusal);
            risk |= refusal != null;
        }
        else if (_printDeadline.HasMeta("yard_refusal")) _printDeadline.RemoveMeta("yard_refusal");
        if (order==null && valid && DesignSector() is {} homeEnd &&
            WharfHearing.For(_world,fixture)?.Refusal(_draftLayers,homeEnd.Rows,homeEnd.Columns) is {} passage)
        {
            _printDeadline.Text = siteWarning = MotifReason(passage);
            risk=true;
        }
        _syncRehearsalGround?.Invoke(fixture, DesignSector(), crew, quote.VisibleCells > 0 ? quote.MinimumParticipants : 0, siteWarning);
        _printDeadline.AddThemeColorOverride("font_color", risk ? new Color("ffa28b") : TerraceDesign.Text);
        _printDeadline.TooltipText = _printDeadline.AccessibilityDescription =
            (_printDeadline.HasMeta("yard_refusal") ? _printDeadline.Text+"\n" : "")+_draftSummary.TooltipText;
    }

    private void BuildRunStudy(Container job)
    {
        _printFixture = new OptionButton
        {
            Name = "design-print-match", FitToLongestItem = false, ClipText = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AccessibilityName = BiographyText("Home match for this print", "Домашний матч для эскиза")
        };
        job.AddChild(_printFixture);
        _printFixture.ItemSelected += PickPrintFixture;
        _printDeadline = OverviewLabel(job, "", 19, TerraceDesign.Text);
        _printDeadline.AddThemeFontOverride("font", _labelFont);
        _printDeadline.Name = "design-print-deadline";
        _printDeadline.MouseFilter = MouseFilterEnum.Pass;
        _printDeadline.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var row = Columns(job,6);
        _runStudy = AddButton(row,BiographyText("Home rehearsal","Примерка дома"),() => OpenRunStudy());
        _awayStudy = AddButton(row,BiographyText("Away rehearsal","На выезде"),() => OpenRunStudy(AwayFixtures(GetSelectedOrganization()).FirstOrDefault()));
        _awayStudy.Name = "design-away-study";
        _awayStudy.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _awayStudy.CustomMinimumSize = new Vector2(0,44);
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
                ? BiographyText("See the order on Matchday.","Заказ можно открыть в дне матча.") : null;
        SetAvailability(_runStudy,reason);
        SetAvailability(_awayStudy,!quote.IsValid ? WorkshopDesignReason(quote.Problems.First()) :
            !AwayFixtures(group).Any() ? BiographyText("No future away fixture.","Нет предстоящих выездов.") : null);
        if (reason == null) _runStudy.TooltipText = BiographyText(
            "Forecast openings and compare reversible material or layer changes.",
            "Посмотреть прогноз раскрытия, сравнить материалы и состав слоёв.");
    }

    private IEnumerable<Fixture> AwayFixtures(Organization group) =>
        _simulator.UpcomingMatchdays(group.Id).Where(f=>f.Kind==FootballFixtureKind.Club && f.AwayClubId==group.ClubId);

    private void OpenRunStudy(Fixture away = null, int fareIndex = 0, bool sparse = false, bool preferFit = false)
    {
        var group = GetSelectedOrganization();
        var fixture = away ?? WorkshopEstimateFixture(group);
        var sector = DesignSector();
        if ((away==null ? _runStudy : _awayStudy).Disabled || fixture == null || sector == null) return;
        var original = _draftLayers.ToArray();
        var locks = _lockedCuts.ToHashSet();
        var design = _editedDesign;
        var today = _world.CurrentDate;
        var crew = _simulator.ProjectedMatchdayMembers(group.Id,fixture.Id);
        int days = fixture.Date.DayNumber-today.DayNumber;
        var fares = away==null ? Array.Empty<AwayRun>() : AwayRun.Options(_simulator,group,fixture);
        var trip = fares.ElementAtOrDefault(fareIndex);
        if (away!=null && trip==null) return;
        var rehearsal = sparse && trip!=null ? trip with { Hands=Math.Max(0,trip.Hands-1) } : trip;
        var runs = rehearsal?.Rehearse(_simulator,group,sector,original,locks,days)
            ?? WorkshopRun.Compare(_simulator,group,sector,original,locks,crew.Count,days);
        if (runs.Count == 0) return;
        bool Current(WorkshopRun choice)
        {
            if (_world.CurrentDate!=today || GetSelectedOrganization().Id!=group.Id || GetSelectedOrganization().Cash!=group.Cash ||
                design!=_editedDesign || !original.SequenceEqual(_draftLayers) || !_lockedCuts.SetEquals(locks) ||
                (away==null ? WorkshopEstimateFixture(group)?.Id!=fixture.Id :
                    !AwayFixtures(group).Contains(away) || !AwayRun.Options(_simulator,group,fixture).Contains(trip)) ||
                DesignSector()!=sector ||
                _simulator.ChoreographyFor(group.Id,fixture.Id) != null ||
                _simulator.ProjectedMatchdayMembers(group.Id,fixture.Id).Count!=crew.Count ||
                !runs.Contains(choice) || choice.Option==RunOption.Reserved) return false;
            for (int i=0;i<original.Length;i++)
                if ((CutLocked(i) || original[i].Hidden) && original[i]!=choice.Layers[i]) return false;
            return true;
        }
        bool Apply(WorkshopRun choice)
        {
            if (choice.Option==RunOption.Original || !Current(choice)) return false;
            RecordLayerEdit("edit");
            for (int i=0;i<original.Length;i++) _draftLayers[i] = choice.Layers[i];
            if (HasSelectedLayer) ReadLayer(_selectedLayer);
            ShowDesign();
            return true;
        }
        Func<WorkshopRun,string,bool> adapt = null;
        if (away!=null && design is { } id && _world.GroundIdOf(fixture) is { } site &&
            VenueAdaptation.Destination(_world,group.Id,fixture,site,today,_world.OldEnd!=null) &&
            _simulator.GetStandDesign(id) is { } parent && !_world.FiledProject(id.Value) &&
            SavedStandMatchesDraft(parent) && parent.Latest.Layers.SequenceEqual(original) &&
            VenueAdaptation.Fits(parent.Latest,original))
        {
            int revision = parent.Latest.Number;
            adapt = (choice,name) =>
            {
                if (!Current(choice) || !SavedStandMatchesDraft(parent) || !WorkshopEntry.ValidName(name) ||
                    _simulator.StandDesignUnavailableReason(group.Id,null,name,sector.Id,choice.Layers)!=null)
                    return false;
                try
                {
                    _simulator.AdaptDrawing(group.Id,name,id,revision,fixture.Id,site,today,choice.Layers);
                }
                catch (InvalidOperationException) { return false; }
                RefreshAll();
                _statusLabel.Text = BiographyText($"Saved {name} r1 in Projects. No order placed.",
                    $"В проектах сохранена копия «{name}» r1. Заказ не оформлен.");
                return true;
            };
        }
        ShowRunStudy(away==null ? _runStudy : _awayStudy,group,fixture,sector.Id,runs,Apply,fares,fareIndex,sparse,adapt,preferFit);
    }

    private Button _quoteStudy;

    private void OpenQuotedRun()
    {
        var group = GetSelectedOrganization();
        var fixture = SelectedMatchdayFixture();
        if (fixture == null || fixture.Id != _homeOrderFixtureId || _quoteStudy.Disabled ||
            _homeOrderSheet.GetMeta("layout_id", "").AsString() != _choreoLayoutId) return;
        var quote = WorkshopRun.Quoted(_simulator, group.Id, fixture.Id, _choreoLayoutId, _choreoPartnerId);
        if (quote?.DesignId is not { } design)
        {
            ShowChoreography(fixture);
            _statusLabel.Text = BiographyText("The terms changed. Check the order again.",
                "Условия изменились. Проверьте заказ ещё раз.");
            return;
        }
        var revision = _simulator.GetStandDesign(design).Revisions.Single(r => r.Number == quote.Revision);
        ShowRunStudy(_quoteStudy,group,fixture,revision.SectorId,new[]{quote},null);
    }

    private void ReservedStudy(Container ticket,Organization group,Fixture fixture,PrintMaterialLot lot)
    {
        if (lot.Custody!=PrintCustody.Reserved) return;
        var button = RoomLink(ticket,BiographyText("Forecast this print","Прогноз показа"),() => { });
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
        Func<WorkshopRun,bool> apply, IReadOnlyList<AwayRun> fares = null, int fareIndex = 0, bool sparse = false,
        Func<WorkshopRun,string,bool> adapt = null, bool preferFit = false)
    {
        string T(string en,string ru) => BiographyText(en,ru);
        var record = runs[0];
        var trip = fares?.ElementAtOrDefault(fareIndex);
        bool paid = record.Option==RunOption.Reserved;
        bool quoted = record.Option==RunOption.Quoted;
        bool readOnly = paid || quoted;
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
            window.Name = "run-closing-" + window.GetInstanceId();
            window.QueueFree();
            if (IsInstanceValid(source) && source.IsVisibleInTree()) source.GrabFocus();
        }
        var travelButtons = new List<Button>();
        if (trip != null)
        {
            var games = AwayFixtures(group).ToArray();
            int game = Array.FindIndex(games,f=>f.Id==fixture.Id);
            void Swap(string name,string label,Fixture next,int fare,bool thin)
            {
                var button = Key(head,name,label);
                travelButtons.Add(button);
                button.Pressed += () =>
                {
                    Close();
                    Callable.From(()=>OpenRunStudy(next,fare,thin)).CallDeferred();
                };
            }
            if (games.Length>1) Swap("ground",T($"Away {game+1}/{games.Length} →",$"Выезд {game+1}/{games.Length} →"),
                games[(game+1)%games.Length],0,false);
            if (fares.Count>1) Swap("transport",T($"Fare {fareIndex+1}/{fares.Count} →",$"Тариф {fareIndex+1}/{fares.Count} →"),
                fixture,(fareIndex+1)%fares.Count,sparse);
            if (trip.Hands>0) Swap("sparse",sparse ? T("Bring one back","Вернуть одного") : T("Try one fewer","Убрать одного"),
                fixture,fareIndex,!sparse);
            title.Text = MatchDate(fixture.Date)+"  /  "+ground;
            title.Name = "run-venue";
            title.TooltipText = title.Text;
        }
        var close = Key(head,"close",T("Close","Закрыть"));
        close.Pressed += Close;
        var strip = Columns(sheet,8);
        var choices = new Dictionary<RunOption,Button>();
        if (!readOnly)
        {
            foreach (var mode in new[]{RunOption.Original,RunOption.Economy,RunOption.Reduced,RunOption.Centred})
            {
                if (mode==RunOption.Centred && runs.All(r=>r.Option!=mode)) continue;
                var option = Key(strip,mode.ToString().ToLowerInvariant(),mode switch
                {
                    RunOption.Original => T("As drawn","Как в эскизе"),
                    RunOption.Centred => T("Centre print","В центр"),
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
        if (readOnly)
        {
            var sourceDesign = _simulator.GetStandDesign(record.DesignId.Value);
            meta.Text = T($"Reserved · {sourceDesign.Name} · revision {record.Revision}",
                $"В резерве · {sourceDesign.Name} · версия {record.Revision}");
            if (quoted)
                meta.Text = T($"Before payment · {sourceDesign.Name} · revision {record.Revision}",
                    $"До оплаты · {sourceDesign.Name} · версия {record.Revision}");
            meta.TooltipText = meta.Text;
            meta.SetMeta("revision",record.Revision.Value);
            meta.SetMeta("design",sourceDesign.Id.Value.ToString());
            if (paid)
            {
                meta.TooltipText = $"{sourceDesign.Id.Value} / {record.OrderId.Value.Value}";
                meta.SetMeta("order",record.OrderId.Value.Value.ToString());
            }
            else meta.SetMeta("quoted",true);
        }
        else
        {
            int days = fixture.Date.DayNumber-_world.CurrentDate.DayNumber;
            meta.Text = T($"Solo · Cash {Money(group.Cash)} · Days left {days}",
                $"Без партнёра · Касса {Money(group.Cash)} · До матча {days} дн.");
        }
        if (trip!=null)
        {
            var booking = trip.Status switch
            {
                AwayRunStatus.Booked => T("Travel paid","Проезд оплачен"),
                AwayRunStatus.Quote => T("Travel quote","Проезд по тарифу"),
                AwayRunStatus.Cancelled => T("Trip cancelled","Поездка отменена"),
                _ => T("No bookable travel","Нет доступных поездок")
            };
            var fare = trip.Option==null ? "" : $" · {TravelContract(trip.Option,trip.Seats)} · {Money(trip.Travel)}";
            var gate = trip.Gate==null ? T("Admission quota unknown","Нет данных о квоте") :
                trip.Status==AwayRunStatus.Booked
                    ? T($"Held {trip.Gate.Allocated} · waiting {trip.Gate.Waiting}",$"Выдано {trip.Gate.Allocated} · в очереди {trip.Gate.Waiting}")
                    : T($"Open to groups {trip.Gate.ForGroups} of {trip.Gate.Capacity}",
                        $"Доступно группам {trip.Gate.ForGroups} из {trip.Gate.Capacity}");
            var seats = trip.Seats is int n ? T($" · {n} seats",$" · мест {n}") : "";
            var tripLabel = OverviewLabel(sheet,$"{booking}{fare}{seats}   /   {gate}",18,TerraceDesign.Text);
            tripLabel.Name = "run-trip";
            tripLabel.SetMeta("transport",trip.Option ?? "");
            tripLabel.SetMeta("seats",trip.Admission ?? -1);
            tripLabel.SetMeta("crew",trip.Hands);
            tripLabel.SetMeta("sparse",sparse);
            tripLabel.SetMeta("booking",trip.Booking?.Value.ToString() ?? "");
            meta.Text = (sparse ? T($"Crew {trip.Hands-1} of {trip.Hands} · ",$"Состав {trip.Hands-1} из {trip.Hands} · ") : "")+
                T($"Print budget {Money(trip.PrintBudget)}",$"На печать {Money(trip.PrintBudget)}");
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
            SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0,trip==null ? 420 : 340) };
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
        if(stage.PreviewGround(venue,ground)==null)
            end.Text+=stage.Diagram ? T(" · diagram"," · схема") : T(" · illustrative"," · условный вид");
        stage.MatchEnvironment(EndAtmosphere.ForFixture(fixture.Id,null,null,false),fixture.Date.Month,
            sparse ? T("Sparse crowd study · 22%","Разреженные трибуны · 22%") :
                T("Illustrative crowd","Зрители показаны условно"),trip!=null);
        if (sparse) stage.SetPublicOccupancy(.22f,false);
        var outcome = BoldLabel(left,"",21,TerraceDesign.Focus);
        outcome.Name = "run-extent";
        var sight = OverviewLabel(left,"",17,TerraceDesign.Text);
        sight.Name = "run-sight";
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
        if (trip!=null) caution.Text = T("Away rehearsal. No charges or changes to travel. Save a revision separately.",
            "Примерка на выезд. Без списаний и изменений брони. Версию сохраните отдельно.");
        caution.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        caution.VerticalAlignment = VerticalAlignment.Center;
        var copyName = new LineEdit { Name = "run-copy-name", SizeFlagsHorizontal=SizeFlags.ExpandFill,
            PlaceholderText=T("New project name","Название нового проекта"),
            MaxLength=Math.Min(StandDesignCatalog.MaximumNameLength,WorkshopEntry.TitleLimit) };
        actions.AddChild(copyName);
        if (adapt!=null)
        {
            var label = $"{ground} · {fixture.Date:dd.MM.yy}";
            copyName.Text = label.Length<=copyName.MaxLength ? label :
                T($"Away · {fixture.Date:dd.MM.yy}",$"Выезд · {fixture.Date:dd.MM.yy}");
        }
        var back = Key(actions,"back",T("Back","Назад"));
        var review = Key(actions,"review",T("Review changes →","Проверить изменения →"));
        var accept = Key(actions,"apply",T("Apply to draft","Применить к эскизу"));
        var file = Key(actions,"adapt",T("Save venue copy","Копия для арены"));
        PrimaryStyle(accept);
        bool reviewing = false;
        void Draw(WorkshopRun run,bool confirm)
        {
            current = run;
            foreach (var button in travelButtons) button.Disabled = confirm;
            reviewing = confirm;
            foreach (var (mode,button) in choices)
            {
                button.SetPressedNoSignal(mode==run.Option);
                button.Disabled = confirm || runs.All(r=>r.Option!=mode);
            }
            back.Visible = confirm;
            accept.Visible = !readOnly && confirm && run.Option!=RunOption.Original;
            copyName.Visible = file.Visible = confirm && adapt!=null;
            caution.Visible = !copyName.Visible;
            review.Visible = !readOnly && !confirm && (adapt!=null || run.Option!=RunOption.Original);
            review.Text = run.Option==RunOption.Original ? T("Review venue copy →","Проверить копию →") :
                T("Review changes →","Проверить изменения →");
            var top = StandDesignGeometry.Compose(run.Rows,run.Columns,run.Layers);
            stage.ShowPattern(run.Pattern,(r,c)=>top[r,c]<0 ? null : StandLetter.At(run.Layers[top[r,c]],r,c),
                (r,c)=>top[r,c]<0 ? null : run.Layers[top[r,c]].Material,(r,c)=>top[r,c]<0 ? null : run.Layers[top[r,c]].Kind);
            stage.Stage(run.Hands,run.Extent,holders:run.Hands);
            var pct = Math.Round(100*run.Extent);
            outcome.Text = T($"Lift {pct}% · Open {run.Full} · Partial {run.Partial} · Missing {run.Missing}",
                $"Раскрытие {pct}% · Полностью {run.Full} · Частично {run.Partial} · Пропуски {run.Missing}");
            var hold = paid || group.ClubId!=fixture.HomeClubId ? null :
                WharfHearing.For(_world,fixture)?.Refusal(run.Layers,run.Rows,run.Columns) ??
                YardAllocation.For(_world,fixture)?.Refusal(run.Layers,run.Rows,run.Columns,run.Minimum);
            if (hold != null) outcome.Text = MotifReason(hold);
            grid.QueueRedraw();
            grid.AccessibilityName = stage.AccessibilityName = outcome.Text;
            var price = paid ? T("Paid","Оплачено") : quoted ? T("Total","Всего") : T("Cost","Смета");
            summary.Text = T($"Holders {run.Hands} / {run.Minimum}   ·   {price} {Money(run.Cost)}",
                $"Держатели {run.Hands} / {run.Minimum}   ·   {price} {Money(run.Cost)}");
            details.Text = T($"Preparation {PreparationTime(run.PreparationDays)}\nExpected quality {run.ProjectedQuality}/100 · Full crew {run.Quality}/100",
                $"Подготовка {PreparationTime(run.PreparationDays)}\nКачество по прогнозу {run.ProjectedQuality}/100 · Полный состав {run.Quality}/100");
            if (hold != null) details.Text = T("Rehearsal only · change the drawing before ordering.",
                "Только репетиция · перед заказом измените эскиз.");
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
                if (before.Column!=layer.Column || before.Row!=layer.Row)
                    state += $" · ({before.Column+1},{before.Row+1}) → ({layer.Column+1},{layer.Row+1})";
                if (lift.Partial>0) state += T($" · partial {lift.Partial}",$" · частично {lift.Partial}");
                lines[i].Text = $"{i+1}  {tag} · {ink} · {state}";
                if (!readOnly && CutLocked(i)) lines[i].Text += T(" · locked"," · замок");
                lines[i].AddThemeColorOverride("font_color",before!=layer ? Burgundy : Ink);
            }
            ObservePrintFit(stage,sight,run,top,lines);
            note.Text = confirm ? T($"Cost {Money(record.Cost)} → {Money(run.Cost)}. Review the marked rows. One undo restores every layer. No payment.",
                $"Смета {Money(record.Cost)} → {Money(run.Cost)}. Проверьте отмеченные строки. Отмена вернёт все слои. Деньги не списываются.")
                : run.Option switch
                {
                    RunOption.Economy => T("Lowest compatible price on unlocked layers. Lighter materials can change movement and quality.",
                        "Самые дешёвые подходящие материалы для свободных слоёв. Движение и качество могут измениться."),
                    RunOption.Reduced => T("Hide selected cuts to fit the crew, time and cash. Prioritise lettering, then the original visible positions.",
                        "Чтобы уложиться в состав, сроки и бюджет, часть слоёв скроется. В приоритете надписи, затем видимые места."),
                    RunOption.Centred => T("Move the feasible print as one piece. Cut dimensions stay fixed. Check changes to materials or visibility.",
                        "Сдвиг всех открытых слоёв без изменения размера. Проверьте замену материалов и скрытые слои."),
                    RunOption.Quoted => T("Estimated total for this revision. Attendance may change. No materials reserved or money spent.",
                        "Общая смета этой версии. Явка ещё может измениться. Материалы не забронированы, деньги не списаны."),
                    RunOption.Reserved => T("This projection uses the reserved print and expected holders. The paid order stays unchanged.",
                        "Прогноз по оплаченному раскрою и ожидаемому составу. Заказ останется без изменений."),
                    _ when trip!=null => T("Compare the guest end before travel. A seat in the vehicle does not guarantee entry.",
                        "Сравните гостевой сектор до поездки. Место в транспорте не гарантирует вход."),
                    _ => T("Estimate for this draft. Materials are included in the quote and remain unreserved until payment.",
                        "Расчёт по текущему эскизу. Материалы входят в смету и резервируются при оплате.")
                };
            if (confirm && adapt!=null)
                note.Text = T($"Estimate {Money(run.Cost)}. A venue copy starts at r1, keeps the original and places no order.",
                    $"Смета {Money(run.Cost)}. Копия для арены начнётся с r1. Исходник останется без изменений. Без заказа и оплаты.");
        }
        file.Pressed += () =>
        {
            if (!reviewing || readOnly || adapt==null || !file.Visible) return;
            if (adapt(current,copyName.Text.Trim())) Close();
            else
            {
                note.Text=T("Choose a unique project name. If the match or design changed, reopen the rehearsal.",
                    "Укажите новое название. Если матч или эскиз изменился, откройте примерку заново.");
                copyName.GrabFocus();
            }
        };
        foreach (var (mode,button) in choices)
            button.Pressed += () => Draw(runs.Single(r=>r.Option==mode),false);
        review.Pressed += () => { if (readOnly) return; Draw(current,true); back.GrabFocus(); };
        back.Pressed += () => { Draw(current,false); review.GrabFocus(); };
        accept.Pressed += () =>
        {
            if (!reviewing || readOnly || apply==null) return;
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
        var fit = preferFit ? runs.FirstOrDefault(r => r.Complete && r.Option != RunOption.Original) : null;
        Draw(fit ?? current,false);
        if (preferFit && fit == null && !current.Complete)
            note.Text = T("No complete version available. Check locked layers, holders, funds and printing time.",
                "Полного варианта нет. Проверьте замки слоёв, состав, кассу и срок печати.");
        window.PopupCentered(new Vector2I(1420,810));
        if (quoted && _studyHint is { } hint && hint.IsVisibleInTree() && window.IsEmbedded())
        {
            int top = Mathf.CeilToInt(hint.GetGlobalRect().End.Y) + 4;
            if (window.Position.Y < top && top + window.Size.Y <= GetViewport().GetVisibleRect().End.Y)
                window.Position = new Vector2I(window.Position.X,top);
        }
        close.GrabFocus();
    }

    private void ObservePrintFit(StandSectionProof stage,Label label,WorkshopRun run,int[,] top, Label[] lines)
    {
        // The visible marks depend on the composed layer stack. A covered word
        // is not a camera fault. Only ask the renderer about exposed letters.
        var marks = new List<(int Row,int Column,int Layer)>();
        for(int r=0;r<run.Rows;r++)
        for(int c=0;c<run.Columns;c++)
            if (top[r,c]>=0 && StandDesignGeometry.Letter(run.Layers[top[r,c]],r,c) is char mark && !char.IsWhiteSpace(mark))
                marks.Add((r,c,top[r,c]));
        int letters = marks.Count;
        var descriptions = lines.Select(line => line.Text).ToArray();
        const int stride = (int)StandSectionProof.GlyphState.Rendered + 1;
        var counts = new int[stride * lines.Length];
        var previous = new int[counts.Length];
        foreach (var line in lines)
            foreach (var field in new[] { "printed", "cut_off", "folded", "too_small", "unsupported" })
                if (line.HasMeta(field)) line.RemoveMeta(field);
        var cuts = run.Layers.Where(c=>!c.Hidden).ToArray();
        int left=cuts.Min(c=>c.Column), right=run.Columns-cuts.Max(c=>c.Column+c.Width);
        int above=cuts.Min(c=>c.Row), below=run.Rows-cuts.Max(c=>c.Row+c.Height);
        var margin = BiographyText($"Free cells L/R {left}/{right} · T/B {above}/{below}",$"Поля в ячейках ←/→ {left}/{right} · ↑/↓ {above}/{below}");
        (int,int,int,int)? last = null;
        stage.ObservePrint = (pieces,cropped,read,pitch) =>
        {
            Array.Clear(counts);
            foreach (var (row,col,layer) in marks)
                counts[layer * stride + (int)stage.GlyphAt(row,col)]++;
            bool changed = !counts.AsSpan().SequenceEqual(previous);
            if (!changed && last == (pieces,cropped,read,pitch)) return;
            if (changed) Array.Copy(counts, previous, counts.Length);
            int unraised = 0, cutOff = 0, tiny = 0, unsupported = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                if (run.Layers[i].Kind != DesignElementKind.Text) continue;
                int Count(StandSectionProof.GlyphState state) => counts[i * stride + (int)state];
                int folded = Count(StandSectionProof.GlyphState.NotLifted) + Count(StandSectionProof.GlyphState.Incomplete);
                int cropCount = Count(StandSectionProof.GlyphState.Cropped);
                int small = Count(StandSectionProof.GlyphState.TooSmall);
                int missing = Count(StandSectionProof.GlyphState.Unsupported);
                int printed = Count(StandSectionProof.GlyphState.Rendered);
                int total = printed + folded + cropCount + small + missing;
                if (total == 0) continue;
                unraised += folded;
                cutOff += cropCount;
                tiny += small;
                unsupported += missing;
                if (!changed) continue;
                var text = run.Layers[i].Text;
                var result = BiographyText($"Letters {printed}/{total}", $"Буквы {printed}/{total}");
                if (folded > 0) result += BiographyText($" · not raised {folded}", $" · не раскрыто {folded}");
                if (cropCount > 0) result += BiographyText($" · cropped {cropCount}", $" · вне кадра {cropCount}");
                if (small > 0) result += BiographyText($" · too small {small}", $" · мелкие {small}");
                if (missing > 0) result += BiographyText($" · missing glyphs {missing}", $" · нет знаков {missing}");
                var line = lines[i];
                line.SetDeferred("text", descriptions[i] + "\n«" + text + "»   " + result);
                line.SetMeta("printed", printed);
                line.SetMeta("cut_off", cropCount);
                line.SetMeta("folded", folded);
                line.SetMeta("too_small", small);
                line.SetMeta("unsupported", missing);
            }
            last = (pieces,cropped,read,pitch);
            var crop = BiographyText($"Cropped {cropped}/{pieces}",$"За кадром {cropped}/{pieces}");
            var type = letters>0 ? BiographyText($" · Letters in full {read}/{letters}",$" · Буквы целиком {read}/{letters}") : "";
            var action = unsupported>0 ? BiographyText(" · Check typeface", " · Проверьте шрифт") :
                cutOff>0 ? BiographyText(" · Try wide view", " · Включите общий план") :
                unraised>0 ? BiographyText(" · Check crew or simplify", " · Проверьте состав или упростите") :
                tiny>0 ? BiographyText(" · Enlarge lettering", " · Увеличьте надпись") :
                cropped>0 ? BiographyText(" · Try wide view"," · Включите общий план") :
                pieces==0 ? BiographyText(" · Check crew and cost"," · Проверьте состав и смету") :
                read<letters ? BiographyText(" · Check missing letters"," · Проверьте пропуски букв") :
                BiographyText(" · Zoom for detail"," · Приблизьте для деталей");
            var scale = pitch>0 ? BiographyText($" · Min. cell height {pitch} px",$" · Мин. высота ячейки {pitch} пкс") : "";
            var message = $"{margin}{scale}\n{crop}{type}{action}";
            label.SetDeferred("text",message);
            label.SetMeta("crop",cropped);
            label.SetMeta("pieces",pieces);
            label.SetMeta("letters",read);
            label.SetMeta("pitch",pitch);
        };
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
