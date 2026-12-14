using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>Editing commands and presentation for the workshop's saved, costed layer model.</summary>
public partial class MainScene
{
    private static readonly string[] AlignEdges = { "left", "centre", "right", "top", "middle", "bottom" };
    private static readonly Color BoardNote = new("dfd8ca");

    private StandDesignCanvas _designCanvas = null!;
    private StandSectionProof _sectionProof = null!;
    private Label _draftSummary, _workshopCutPrice, _workshopHolders, _workshopHolderNames, _workshopStocks;
    private Label _designCanvasStatus = null!;
    private Label _designInspectorTitle = null!;
    private Button _duplicateLayer = null!;
    private readonly Dictionary<string, Button> _alignButtons = new();

    // True while a layer is being read into the form, so the number fields do not write it straight back.
    private bool _syncingLayerForm;
    // The draft as it was when the pointer gesture in progress first changed it; null when no gesture has changed anything.
    private LayerDraftStep _gestureBefore;
    // Names the run of small edits (typing, arrow keys, one number field) that share the newest undo step.
    private string _coalescedEdit;

    private bool HasSelectedLayer => _selectedLayer >= 0 && _selectedLayer < _draftLayers.Count;

    private StandSector DesignSector() => StandDesignCatalog.FindSector(DraftField(_designSector));

    // ---- building ----

    private void BuildDesignCanvas(VBoxContainer board)
    {
        _designCanvas = new StandDesignCanvas
        {
            Name = "design-canvas", Palette = CultureCellColour, PrintFont = _displayFont,
            EmptyGuide = BiographyText("DRAG TO DRAW YOUR FIRST LAYER", "ОЧЕРТИТЕ ПЕРВЫЙ СЛОЙ МЫШЬЮ"),
            AccessibilityName = WorkshopUi("sector"),
            AccessibilityDescription = WorkshopUi("canvas-keys", OS.GetName() == "macOS" ? "Cmd" : "Ctrl")
        };
        board.AddChild(_designCanvas);
        _designCanvas.LayerChosen += SelectLayer;
        _designCanvas.BoxProposed += ProposeLayerBox;
        _designCanvas.GestureFinished += FinishLayerGesture;
        _designCanvas.BoxDrawn += DrawLayerBox;
        _designCanvas.Nudged += NudgeLayer;
        _designCanvas.CommandRequested += RunCanvasCommand;
        _designCanvasStatus = OverviewLabel(board, string.Empty, 18, BoardNote);
        _designCanvasStatus.Name = "design-canvas-status";
        _designCanvasStatus.AddThemeFontOverride("font", _figureFont);
        _designCanvasStatus.AddThemeFontSizeOverride("font_size", 16);
    }

    private void BuildOppositeTerrace(VBoxContainer board)
    {
        var cameraRow = new HBoxContainer();
        board.AddChild(cameraRow);
        var proofHeader = BoldLabel(cameraRow, BiographyText("SECTOR PROJECTION", "ПРОЕКЦИЯ НА СЕКТОР"), 23, TerraceDesign.Text);
        proofHeader.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        proofHeader.VerticalAlignment = VerticalAlignment.Center;
        proofHeader.Name = "design-sector-proof-title";
        proofHeader.AddThemeFontOverride("font", _displayFont);
        Rule(board, TerraceDesign.Focus, 2);
        _sectionProof = new StandSectionProof
        {
            Name = "design-sector-proof", PrintFont = _displayFont, CustomMinimumSize = new Vector2(0, 348), SizeFlagsVertical = SizeFlags.ExpandFill, Palette = CultureCellColour, AccessibilityName = proofHeader.Text,
            MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        board.AddChild(_sectionProof);
        _sectionProof.Stage(-1, 1);
        AddStandCamera(cameraRow, _sectionProof);
        var proof = _sectionProof;
        var studies = new HBoxContainer { Name = "design-rehearsal" };
        board.AddChild(studies);
        var fill = StudyOptions(studies, "preview-crowd", BiographyText("Illustrative occupancy", "Условная заполняемость"),
            BiographyText("Empty", "Пусто"), "25 %", "50 %", "80 %", "100 %");
        fill.Select(3);
        var lightStudy = StudyOptions(studies, "preview-weather", BiographyText("Light study", "Проба освещения"),
            BiographyText("Day", "День"), BiographyText("Sunset", "Закат"), BiographyText("Rain", "Дождь"));
        void UpdateStudy(long _) => proof.Rehearse(new[] { 0, 25, 50, 80, 100 }[fill.Selected], lightStudy.Selected);
        fill.ItemSelected += UpdateStudy;
        lightStudy.ItemSelected += UpdateStudy;
        UpdateStudy(0);
        var light = new Button { Name = "preview-night", Text = BiographyText("Floodlights", "Прожекторы"), ToggleMode = true };
        studies.AddChild(light);
        light.Toggled += active => proof.Stage(-1, 1, active);
        var drill = new HBoxContainer { Name = "design-rehearsal" };
        board.AddChild(drill);
        var chant = StudyOptions(drill, "preview-chant", BiographyText("Supporter rehearsal", "Репетиция поддержки"),
            BiographyText("Mixed", "Вразнобой"), BiographyText("Scarves up", "Шарфы вверх"), BiographyText("Flags up", "Флаги вверх"));
        var spread = StudyOptions(drill, "preview-unroll", BiographyText("Rehearse the rollout", "Примерка раскрытия"),
            BiographyText("Folded", "Свёрнуто"), "25 %", "50 %", "75 %", BiographyText("Full cloth", "Всё полотно"));
        spread.Select(4);
        void Rehearse(long _) => proof.SetRehearsal(chant.Selected, spread.Selected / 4f);
        chant.ItemSelected += Rehearse;
        spread.ItemSelected += Rehearse;
        Rehearse(0);
        if (!TerraceKitArt.Active || !proof.Preview(StandSectionProof.Venues[0])) return;
        var selector = new OptionButton
        {
            Name = "design-venue-preview",
            AccessibilityName = BiographyText("Illustrative venue", "Стадион для примерки"),
            TooltipText = BiographyText("Development preview only. Does not change the fixture or turnout.",
                "Примерка для разработки. Не меняет стадион матча и посещаемость."),
            FitToLongestItem = false
        };
        foreach (var venue in StandSectionProof.Venues)
            selector.AddItem(BiographyText("Preview · " + venue.English, "Примерка · " + venue.Russian));
        var current = 0;
        selector.ItemSelected += index =>
        {
            if (proof.Preview(StandSectionProof.Venues[(int)index])) current = (int)index;
            else
            {
                selector.SetItemDisabled((int)index, true);
                selector.Select(current);
            }
        };
        var controls = new HBoxContainer();
        board.AddChild(controls);
        selector.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        controls.AddChild(selector);
    }

    private static OptionButton StudyOptions(Container parent, string name, string label, params string[] entries)
    {
        var menu = new OptionButton { Name = name, FitToLongestItem = false, TooltipText = label,
            AccessibilityName = label, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(112, 44) };
        menu.AddThemeFontSizeOverride("font_size", 17);
        foreach (var entry in entries) menu.AddItem(entry);
        parent.AddChild(menu);
        return menu;
    }

    private void AddStandCamera(Container parent, StandSectionProof proof)
    {
        var camera = new Button
        {
            ToggleMode = true, Name = proof.Name + "-wide", Text = BiographyText("Wide view", "Общий план"),
            CustomMinimumSize = new Vector2(0, 44),
            TooltipText = BiographyText("Show the full ground or focus on this end", "Показать всю арену или приблизить сектор")
        };
        camera.AddThemeFontOverride("font", _labelFont);
        camera.AddThemeFontSizeOverride("font_size", 17);
        var lens = StudyOptions(parent, proof.Name + "-lens", BiographyText("Inspect section", "Рассмотреть сектор"),
            BiographyText("End", "Сектор"), BiographyText("Left", "Слева"), BiographyText("Centre", "Центр"), BiographyText("Right", "Справа"));
        lens.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        lens.CustomMinimumSize = new Vector2(131, 44);
        parent.AddChild(camera);
        camera.Toggled += wide =>
        {
            proof.SetWide(wide);
            lens.Disabled = wide;
        };
        lens.ItemSelected += index => proof.SetLens((int)index);
    }

    private Control _cutStrip;
    private (DesignMaterial Material, int Cells)[] _cutRolls = [];

    private void DrawCutStrip()
    {
        int total = _cutRolls.Sum(r => r.Cells);
        if (total <= 0) return;
        float at = 0;
        foreach (var (material, cells) in _cutRolls)
        {
            float width = _cutStrip.Size.X * cells / total;
            var (surface, tint) = material switch
            {
                DesignMaterial.Cloth => ("material_cloth", new Color("b0c2d0")),
                DesignMaterial.HeavyFabric => ("material_cloth", new Color("b85746")),
                DesignMaterial.Foil => ("material_metal", new Color("a6c5a6")),
                DesignMaterial.Card => ("material_paper", new Color("d69958")),
                _ => ("material_paper", new Color("e9dbc1"))
            };
            var box = new Rect2(at, 0, width, _cutStrip.Size.Y);
            _cutStrip.DrawRect(box, tint);
            if (TerraceKitArt.Photo(surface) is { } grain)
                _cutStrip.DrawTextureRect(grain, box, false, new Color(1,1,1,.26f));
            _cutStrip.DrawLine(box.Position, box.Position + Vector2.Down * box.Size.Y, Ink, 2);
            if (width > 54)
                _cutStrip.DrawString(_figureFont, new Vector2(at, 21), cells.ToString(UiCulture),
                    HorizontalAlignment.Center, width, 16, new Color("101316"));
            at += width;
        }
    }

    private HFlowContainer _crewFaces;

    private Label _prepWindow;
    private FoldableContainer _materialComparison;
    private readonly Dictionary<DesignMaterial, Button> _alternativeCuts = new();

    private void BuildMaterialComparison(VBoxContainer supplies)
    {
        _alternativeCuts.Clear();
        _materialComparison = new FoldableContainer { Name = "workshop-alternatives", Folded = true,
            Title = BiographyText("Compare materials", "Сравнить материалы") };
        supplies.AddChild(_materialComparison);
        var sheet = DocumentSurface(_materialComparison, "document", Sheet, 1, 10, 8);
        OverviewLabel(sheet, BiographyText("Whole design · choose to change this layer only",
            "Смета всего эскиза. Выбор меняет материал этого слоя."), 17, Ink);
        foreach (var material in Enum.GetValues<DesignMaterial>())
        {
            var choice = RoomLink(sheet, "", () =>
            {
                if (!HasSelectedLayer || CutLocked(_selectedLayer)
                    || !StandDesignCatalog.MaterialsFor(_draftLayers[_selectedLayer].Kind).Contains(material)) return;
                SetDraftField(_elementMaterial, material.ToString());
                ApplyLayerForm("material");
            });
            choice.Name = "workshop-compare-" + material.ToString().ToLowerInvariant();
            choice.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            choice.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            choice.Alignment = HorizontalAlignment.Left;
            _alternativeCuts.Add(material, choice);
        }
        _materialComparison.FoldingChanged += folded => { if (!folded) RefreshMaterialComparison(); };
    }

    private void RefreshMaterialComparison()
    {
        if (!_materialComparison.Visible || _materialComparison.Folded || !HasSelectedLayer) return;
        var current = _draftLayers[_selectedLayer];
        var allowed = StandDesignCatalog.MaterialsFor(current.Kind);
        var trial = _draftLayers.ToArray();
        var group = GetSelectedOrganization();
        var sector = DraftField(_designSector);
        foreach (var (material, choice) in _alternativeCuts)
        {
            choice.Visible = allowed.Contains(material) && material != current.Material;
            if (!choice.Visible) continue;
            trial[_selectedLayer] = current with { Material = material };
            var quote = _simulator.EstimateStandDesign(group.Id, sector, trial);
            choice.Text = WorkshopDesignMaterial(material) + "   →   " + Money(quote.Budget) + "\n"
                + BiographyText($"Holders: {quote.MinimumParticipants} · {quote.PreparationDays} days · quality {quote.EstimatedQuality}/100",
                    $"Держателей: {quote.MinimumParticipants} · {quote.PreparationDays} дн. · качество {quote.EstimatedQuality}/100");
            var issue = quote.Problems.FirstOrDefault();
            choice.TooltipText = issue == null ? ProductionBalance(group.Cash - quote.Budget) : WorkshopDesignReason(issue);
            choice.Disabled = issue != null;
        }
    }

    private void RefreshCutOrder(Organization organization, StandDesignEstimate quote, Fixture fixture, IReadOnlyList<CharacterId> roster)
    {
        var allowed = HasSelectedLayer ? StandDesignCatalog.MaterialsFor(_draftLayers[_selectedLayer].Kind) : Array.Empty<DesignMaterial>();
        _materialComparison.Visible = HasSelectedLayer && !CutLocked(_selectedLayer) && !_draftLayers[_selectedLayer].Hidden;
        RefreshMaterialComparison();
        foreach (var (material, swatch) in _swatches)
        {
            swatch.Disabled = !allowed.Contains(material) || CutLocked(_selectedLayer);
            swatch.SetPressedNoSignal(HasSelectedLayer && _draftLayers[_selectedLayer].Material == material);
            swatch.TooltipText = WorkshopDesignMaterial(material) + (swatch.Disabled ? BiographyText(" · unavailable for selection", " · недоступно для выбора") : "");
        }
        _workshopTreasury.Text = BiographyText($"Treasury  ·  {Money(organization.Cash)}", $"Касса  ·  {Money(organization.Cash)}");
        _workshopCutPrice.Text = _draftLayers.Count == 0 ? BiographyText("No materials cut", "Материал не раскроен")
            : BiographyText($"Materials · {Money(quote.Budget)}", $"На материалы · {Money(quote.Budget)}");
        if (_draftLayers.Count > 0 && quote.Problems.Count == 0)
        {
            // A draft has no payer agreement. Show the full solo estimate without reserving funds.
            var after = organization.Cash - quote.Budget;
            var lease = _simulator.PreviewHeadquarters(organization.Id);
            _workshopTreasury.Text += "\n" + BiographyText("Solo estimate · ", "Без партнёра · ") + ProductionBalance(after);
            if (after >= 0 && lease.Premises == HeadquartersPremisesKind.RentedRoom && lease.NextRentDueOn is { } due)
                _workshopTreasury.Text += "\n" + BiographyText("After rent ", "После аренды ") + MatchDate(due)
                    + " · " + ProductionBalance(after - lease.WeeklyRent);
            _workshopTreasury.TooltipText = BiographyText(
                $"No debit. Joint estimate if accepted · group {Money(quote.JointOrganizerCost)} / partner {Money(quote.JointPartnerCost)}",
                $"Без списания. При согласии на общий заказ · группа {Money(quote.JointOrganizerCost)} / партнёр {Money(quote.JointPartnerCost)}");
        }
        else _workshopTreasury.TooltipText = string.Empty;
        _prepWindow.Visible = fixture != null;
        if (fixture != null)
        {
            var days = fixture.Date.DayNumber - _world.CurrentDate.DayNumber;
            var valid = _draftLayers.Count > 0 && quote.IsValid;
            var slack = days - quote.PreparationDays;
            _prepWindow.Text = BiographyText("Home match · ", "Дома · ") + MatchDate(fixture.Date);
            _prepWindow.Text += !valid ? BiographyText($" · {days} days left", $" · до матча {days} дн.")
                : "\n" + BiographyText($"Make: {quote.PreparationDays} days", $"Подготовка: {quote.PreparationDays} дн.")
                    + (slack < 0 ? BiographyText($" · short by {-slack}", $" · не хватает {-slack}")
                        : BiographyText($" · spare {slack}", $" · запас {slack}"))
                    + "\n" + BiographyText("Start by ", "Начать до ") + MatchDate(fixture.Date.AddDays(-quote.PreparationDays));
            _prepWindow.AddThemeColorOverride("font_color", valid && slack < 0 ? TerraceDesign.Warning : TerraceDesign.Text);
        }
        _workshopHolders.Text = roster is null
            ? BiographyText($"Holders required: {quote.MinimumParticipants}", $"Нужно держателей: {quote.MinimumParticipants}")
            : BiographyText($"Holders: {roster.Count} available / {quote.MinimumParticipants} needed",
                $"Держатели: есть {roster.Count} / нужно {quote.MinimumParticipants}");
        _workshopMeter.Visible = roster is not null && quote.MinimumParticipants > 0;
        _workshopMeter.MaxValue = Math.Max(1, quote.MinimumParticipants);
        _workshopMeter.Value = roster?.Count ?? 0;
        var missing = roster is null ? 0 : Math.Max(0, quote.MinimumParticipants - roster.Count);
        _crewWarning.Visible = missing > 0;
        _crewWarning.Text = BiographyText($"Short by {missing}. The display may be partial.",
            $"Не хватает {missing}. Полотно могут развернуть частично.");
        _workshopMeter.AddThemeStyleboxOverride("background", TerraceDesign.FlatStyle(TerraceDesign.Base, TerraceDesign.Rule, 0, 0));
        _workshopMeter.AddThemeStyleboxOverride("fill", TerraceDesign.FlatStyle(missing > 0 ? TerraceDesign.Focus :
            TerraceDesign.Success, TerraceDesign.Rule, 0, 0, 0));
        var names = roster?.Select(id => _world.Characters[id].Name).ToArray() ?? Array.Empty<string>();
        _workshopHolderNames.Text = string.Join(", ", names.Take(2)) + (names.Length > 2 ? $" (+{names.Length - 2})" : string.Empty);
        _workshopHolderNames.Visible = names.Length > 0;
        // The quote refreshes on every drag. Reuse the four proof portraits
        // until the projected roster changes.
        var preview = roster?.Take(4).ToArray() ?? Array.Empty<CharacterId>();
        if (preview.Length != _crewFaces.GetChildCount() || preview.Where((id, i) =>
                _crewFaces.GetChild(i).GetMeta("member").AsString() != id.Value.ToString()).Any())
        {
            ClearChildren(_crewFaces);
            foreach (var id in preview) AddHolderPrint(_crewFaces, id);
        }
        _crewFaces.Visible = preview.Length > 0;
        _workshopHolderNames.TooltipText = string.Join(", ", names);
        var materials = quote.MaterialCells.OrderBy(m => m.Key).Select(m => $"{WorkshopDesignMaterial(m.Key)} × {m.Value}");
        _workshopStocks.Text = BiographyText("Cut places: ", "Мест в раскрое: ") + string.Join("  ·  ", materials);
        _workshopStocks.Visible = quote.MaterialCells.Count > 0;
        _cutRolls = quote.MaterialCells.OrderBy(m => m.Key).Select(m => (m.Key, m.Value)).ToArray();
        _cutStrip.Visible = _cutRolls.Length > 0;
        _cutStrip.TooltipText = _cutStrip.AccessibilityName = _workshopStocks.Text;
        _cutStrip.QueueRedraw();
        var cut = HasSelectedLayer ? WorkshopDesignMaterial(_draftLayers[_selectedLayer].Material) : "—";
        var sheet = HasSelectedLayer ? $"{_selectedLayer + 1}/{_draftLayers.Count}  {cut}" : "—";
        var available = roster?.Count.ToString() ?? "—";
        _draftSummary.Text = _draftLayers.Count == 0
            ? BiographyText("Choose a material or draw your first layer", "Выберите материал или нарисуйте первый слой")
            : quote.Problems.Count > 0 ? BiographyText("Check the layers before ordering", "Проверьте слои перед заказом")
            : BiographyText(
                $"LAYER {sheet}     /     HOLDERS {available} of {quote.MinimumParticipants}     /     COST {Money(quote.Budget)}     /     LEFT {Money(organization.Cash - quote.Budget)}",
                $"СЛОЙ {sheet}     /     ДЕРЖАТЕЛИ {available} из {quote.MinimumParticipants}     /     ЦЕНА {Money(quote.Budget)}     /     ОСТАТОК {Money(organization.Cash - quote.Budget)}");
        _draftSummary.TooltipText = _workshopTreasury.Text + "\n" + _workshopTreasury.TooltipText;
        _draftSummary.AddThemeColorOverride("font_color", quote.Budget > organization.Cash || quote.Problems.Count > 0 && _draftLayers.Count > 0
            ? new Color("ffa28b") : TerraceDesign.Text);
    }

    private readonly Dictionary<DesignMaterial, Button> _swatches = new();

    private void BuildSwatches(VBoxContainer board)
    {
        _swatches.Clear();
        var row = new HFlowContainer();
        board.AddChild(row);
        foreach (var material in Enum.GetValues<DesignMaterial>())
        {
            var art = material switch
            {
                DesignMaterial.Paper => "<path fill='#ddd9c7' d='M4 9h25l9 8v17H4z'/><path fill='#939898' d='M29 9v9h9z'/>",
                DesignMaterial.Card => "<path fill='#b08b58' d='M2 19l24-9 15 10v7l-24 9L2 26z'/><path fill='#efcf92' d='M2 19l24-9 15 10-24 9z'/>",
                DesignMaterial.Foil => "<path fill='#9cbbcb' d='M4 9h36v25H4z'/><path fill='#fff' d='M5 34L19 9h9L14 34zm14 0L33 9h3L22 34z'/>",
                DesignMaterial.Cloth => "<path fill='#458bd5' d='M2 9q10 6 19 0t19 0v23q-10-6-19 0T2 32z'/><path stroke='#b3daff' stroke-dasharray='3 2' fill='none' d='M3 28q9 6 18 0t18 0'/>",
                _ => "<path fill='#ad513f' d='M3 9h36l-5 24H1z'/><path stroke='#e2ad89' stroke-width='3' d='M10 9L6 33M19 9l-4 24M28 9l-4 24M37 9l-4 24'/>"
            };
            using var image = new Image();
            if (image.LoadSvgFromString($"<svg xmlns='http://www.w3.org/2000/svg' width='44' height='40'>{art}</svg>") != Error.Ok)
                throw new InvalidOperationException(material.ToString());
            var button = new Button {
                Name = "design-material-" + material.ToString().ToLowerInvariant(),
                AccessibilityName = WorkshopDesignMaterial(material), ToggleMode = true,
                Icon = ImageTexture.CreateFromImage(image), CustomMinimumSize = new Vector2(54, 46)
            };
            StyleWorkshopTool(button);
            row.AddChild(button);
            _swatches.Add(material, button);
            button.Pressed += () =>
            {
                if (!HasSelectedLayer) return;
                button.SetPressedNoSignal(true);
                if (_draftLayers[_selectedLayer].Material == material) return;
                SetDraftField(_elementMaterial, material.ToString());
                ApplyLayerForm("material");
            };
        }
    }

    private void BuildStencilRack(VBoxContainer board)
    {
        var row = new HFlowContainer { Name = "design-stencil-rack" };
        board.AddChild(row);
        var samples = new[]
        {
            (WorkshopUi("cut-stripe"), new DesignElement(DesignElementKind.Cards, 0, 0, 2, 5, DesignColour.White, DesignMaterial.Card)
                { SecondaryColour = DesignColour.Red, StencilId = "stripes-v1" }),
            (WorkshopUi("cut-flags"), new DesignElement(DesignElementKind.Flags, 0, 0, 3, 5, DesignColour.Red, DesignMaterial.Cloth)
                { SecondaryColour = DesignColour.White, StencilId = "flags-v1" }),
            (WorkshopUi("cut-diamond"), new DesignElement(DesignElementKind.Shape, 0, 0, 3, 5, DesignColour.Yellow, DesignMaterial.Paper)
                { Shape = DesignShape.Diamond, StencilId = "diamond-v1" }),
            (BiographyText("Disc", "Круг"), new DesignElement(DesignElementKind.Shape, 0, 0, 4, 4, DesignColour.Blue, DesignMaterial.Cloth)
                { Shape = DesignShape.Ellipse, StencilId = "disc-v1" }),
            (BiographyText("Pennant", "Вымпел"), new DesignElement(DesignElementKind.Shape, 0, 0, 4, 5, DesignColour.Green, DesignMaterial.Card)
                { Shape = DesignShape.Triangle, StencilId = "pennant-v1" }),
            (BiographyText("Bar", "Полоса"), new DesignElement(DesignElementKind.Shape, 0, 0, 1, 7, DesignColour.Red, DesignMaterial.Paper)
                { Shape = DesignShape.Rectangle, StencilId = "bar-v1" }),
            (BiographyText("Rake", "Зубцы"), new DesignElement(DesignElementKind.Flags, 0, 0, 1, 9, DesignColour.Yellow, DesignMaterial.Cloth)
                { StencilId = "flags-v1" }),
            (BiographyText("Pickets", "Столбцы"), new DesignElement(DesignElementKind.Cards, 0, 0, 3, 6, DesignColour.Blue, DesignMaterial.Card)
                { QuarterTurns = 1, SecondaryColour = DesignColour.White, StencilId = "stripes-v1" })
        };
        foreach (var (title, cut) in samples)
        {
            var choose = AddButton(row, title, () =>
            {
                if (_draftLayers.Count >= StandDesignCatalog.MaximumLayers || DesignSector() is not { } sector) return;
                var layer = cut with { Width = Math.Min(cut.Width, sector.Columns), Height = Math.Min(cut.Height, sector.Rows) };
                RecordLayerEdit("add");
                _selectedLayer = _draftLayers.Count;
                _draftLayers.Add(layer with { LayerId = Guid.NewGuid() });
                ReadLayer(_selectedLayer);
                ShowDesign();
                _designCanvas.GrabFocus();
            });
            choose.Name = cut.QuarterTurns == 1 ? "design-cut-pickets" : cut.Kind == DesignElementKind.Flags && cut.Height == 1
                ? "design-cut-rake" : "design-cut-" + (cut.StencilId switch
            {
                "disc-v1" => "disc", "pennant-v1" => "pennant", "bar-v1" => "bar",
                _ => cut.Kind.ToString().ToLowerInvariant()
            });
            choose.SetMeta("stencil_id", cut.StencilId);
            choose.CustomMinimumSize = new Vector2(0, 44);
            choose.TooltipText = WorkshopUi("cut-tip", title);
            choose.Icon = StencilSwatch(cut);
        }
    }

    private static Texture2D StencilSwatch(DesignElement cut)
    {
        using var sample = Image.CreateEmpty(cut.Width * 5, cut.Height * 5, false, Image.Format.Rgba8);
        for (var row = 0; row < cut.Height; row++)
        for (var col = 0; col < cut.Width; col++)
        {
            if (StandDesignGeometry.CellColour(cut, row, col) is not { } ink) continue;
            sample.FillRect(new Rect2I(col * 5, row * 5, 4, 4), CultureCellColour(StandDesignGeometry.Code(ink)));
        }
        return ImageTexture.CreateFromImage(sample);
    }

    private void BuildLayerAlignment(VBoxContainer board)
    {
        var row = new HFlowContainer();
        board.AddChild(row);
        var caption = new Label { Text = WorkshopUi("align") };
        caption.AddThemeColorOverride("font_color", BoardNote);
        row.AddChild(caption);
        foreach (var edge in AlignEdges)
        {
            var button = AddButton(row, WorkshopUi($"align-{edge}"), () => AlignLayer(edge));
            button.Name = $"design-align-{edge}";
            _alignButtons[edge] = button;
        }
    }

    // ---- selection ----

    /// <summary>Selects a layer of the draft, or none with -1, and shows it in the form, the list and on the canvas.</summary>
    private void SelectLayer(int index)
    {
        _coalescedEdit = null;
        if (index < 0 || index >= _draftLayers.Count) _selectedLayer = -1;
        else ReadLayer(index);
        ShowDesign();
    }

    private void RunCanvasCommand(StandDesignCanvas.Command command)
    {
        switch (command)
        {
            case StandDesignCanvas.Command.Duplicate: DuplicateLayer(); break;
            case StandDesignCanvas.Command.Remove: RemoveLayer(); break;
            case StandDesignCanvas.Command.Undo: StepLayerHistory(_layerUndo, _layerRedo); break;
            case StandDesignCanvas.Command.Redo: StepLayerHistory(_layerRedo, _layerUndo); break;
            case StandDesignCanvas.Command.Raise: MoveLayer(1); break;
            case StandDesignCanvas.Command.Lower: MoveLayer(-1); break;
            case StandDesignCanvas.Command.SelectAbove:
                if (_draftLayers.Count > 0) SelectLayer(HasSelectedLayer ? Math.Min(_draftLayers.Count - 1, _selectedLayer + 1) : 0);
                break;
            case StandDesignCanvas.Command.SelectBelow:
                if (_draftLayers.Count > 0) SelectLayer(HasSelectedLayer ? Math.Max(0, _selectedLayer - 1) : _draftLayers.Count - 1);
                break;
            case StandDesignCanvas.Command.Deselect: SelectLayer(-1); break;
            case StandDesignCanvas.Command.EditProperties:
                if (!HasSelectedLayer) break;
                Control field = _draftLayers[_selectedLayer].Kind == DesignElementKind.Text ? _elementLetters : _elementKind;
                field.GrabFocus();
                if (field == _elementLetters) _elementLetters.CaretColumn = _elementLetters.Text.Length;
                _campaignScroll.EnsureControlVisible(field);
                break;
        }
    }

    // ---- the form as inspector ----

    /// <summary>
    /// The layer the form describes. Fields the form does not offer for the kind (a second colour on a shape, lettering stored on a
    /// fabric banner) are taken from the selected layer of the same kind, so editing one property never drops another.
    /// </summary>
    private DesignElement LayerFromForm()
    {
        var kind = DraftEnum<DesignElementKind>(_elementKind);
        var kept = HasSelectedLayer && _draftLayers[_selectedLayer].Kind == kind ? _draftLayers[_selectedLayer] : null;
        return new DesignElement(kind, (int)_elementRow.Value - 1, (int)_elementColumn.Value - 1,
            (int)_elementHeight.Value, (int)_elementWidth.Value, DraftEnum<DesignColour>(_elementColour), DraftEnum<DesignMaterial>(_elementMaterial))
        {
            LayerId = HasSelectedLayer ? _draftLayers[_selectedLayer].LayerId : null,
            StencilId = kept?.StencilId,
            Hidden = HasSelectedLayer && _draftLayers[_selectedLayer].Hidden,
            Mirrored = kept?.Mirrored ?? false,
            QuarterTurns = kept?.QuarterTurns ?? 0,
            TransparencyPercent = kept?.TransparencyPercent ?? 0,
            SecondaryColour = !UsesSecondColour(kind) ? kept?.SecondaryColour
                : Enum.TryParse<DesignColour>(DraftField(_elementAccent), out var accent) ? accent : null,
            Text = kind == DesignElementKind.Text ? _elementLetters.Text : kept?.Text,
            Shape = kind == DesignElementKind.Shape ? DraftEnum<DesignShape>(_elementShape) : kept?.Shape
        };
    }

    /// <summary>The kinds whose cells <see cref="StandDesignGeometry.CellColour"/> fills from the second colour.</summary>
    private static bool UsesSecondColour(DesignElementKind kind) => kind is DesignElementKind.Flags or DesignElementKind.Cards;

    /// <summary>A form field changed. With a layer selected the change is that layer's; with none it only sets up the next one.</summary>
    private void ApplyLayerForm(string field)
    {
        if (_syncingLayerForm || _designCanvasStatus is null) return;
        if (!HasSelectedLayer)
        {
            ShowCanvasStatus(DesignSector());
            return;
        }
        if (CutLocked(_selectedLayer)) { ReadLayer(_selectedLayer); return; }
        var element = LayerFromForm();
        if (_draftLayers[_selectedLayer] == element) return;
        RecordCoalescedEdit(field, "edit");
        _draftLayers[_selectedLayer] = element;
        DropEmptyStep();
        ShowDesign();
    }

    // ---- canvas gestures ----

    /// <summary>The canvas proposes a box for the selected layer while it is dragged or resized. The draft follows it at once.</summary>
    private void ProposeLayerBox(int index, Rect2I box)
    {
        if (CutLocked(index) || index != _selectedLayer || !HasSelectedLayer || DesignSector() is not { } sector) return;
        var current = _draftLayers[index];
        var candidate = current with { Row = box.Position.Y, Column = box.Position.X, Height = box.Size.Y, Width = box.Size.X };
        if (candidate == current || !CanPlace(current, candidate, sector)) return;
        _gestureBefore ??= new LayerDraftStep(_draftLayers.ToArray(), _selectedLayer, "move");
        _draftLayers[index] = candidate;
        ReadLayer(index);
        ShowDesign();
    }

    /// <summary>The gesture ended: released (one undo step for the whole drag) or abandoned (the draft goes back as it was).</summary>
    private void FinishLayerGesture(bool commit)
    {
        if (_gestureBefore is not { } before) return;
        _gestureBefore = null;
        if (!commit)
        {
            _draftLayers.Clear();
            _draftLayers.AddRange(before.Layers);
            _selectedLayer = before.Selected < _draftLayers.Count ? before.Selected : -1;
            if (HasSelectedLayer) ReadLayer(_selectedLayer);
            ShowDesign();
            return;
        }
        if (!HasSelectedLayer || before.Selected != _selectedLayer || before.Layers.SequenceEqual(_draftLayers)) return;
        var was = before.Layers[before.Selected];
        var now = _draftLayers[_selectedLayer];
        PushLayerStep(before with { Action = was.Width != now.Width || was.Height != now.Height ? "resize" : "move" });
        UpdateLayerControls();
    }

    /// <summary>A box was dragged out over the stand: a new layer of the form's kind, colour and material fills it.</summary>
    private void DrawLayerBox(Rect2I box)
    {
        if (_draftLayers.Count >= StandDesignCatalog.MaximumLayers) return;
        var element = LayerFromForm() with { Row = box.Position.Y, Column = box.Position.X, Height = box.Size.Y, Width = box.Size.X };
        RecordLayerEdit("draw");
        _selectedLayer = _draftLayers.Count;
        _draftLayers.Add(element with { LayerId = Guid.NewGuid(), Hidden = false, StencilId = null });
        ReadLayer(_selectedLayer);
        ShowDesign();
        // A text box is empty until it has letters; the field is the next thing to type into.
        if (element.Kind == DesignElementKind.Text) _elementLetters.GrabFocus();
    }

    private void NudgeLayer(Vector2I delta, bool resize)
    {
        if (!HasSelectedLayer) return;
        var current = _draftLayers[_selectedLayer];
        TransformLayer(resize
            ? current with { Width = current.Width + delta.X, Height = current.Height + delta.Y }
            : current with { Row = current.Row + delta.Y, Column = current.Column + delta.X }, resize ? "resize" : "move", coalesce: true);
    }

    // ---- duplicate, alignment ----

    private void DuplicateLayer()
    {
        if (!HasSelectedLayer || _draftLayers.Count >= StandDesignCatalog.MaximumLayers || DesignSector() is not { } sector) return;
        var source = _draftLayers[_selectedLayer];
        var copy = source;
        // One cell down and right where that fits the sector, otherwise the nearest neighbouring cell, otherwise exactly on top.
        foreach (var (rows, columns) in new[] { (1, 1), (0, 1), (1, 0), (-1, -1), (0, -1), (-1, 0) })
        {
            var shifted = source with { Row = source.Row + rows, Column = source.Column + columns };
            if (!CanPlace(source, shifted, sector) || !LayerSound(shifted, sector)) continue;
            copy = shifted;
            break;
        }
        RecordLayerEdit("duplicate");
        _selectedLayer++;
        _draftLayers.Insert(_selectedLayer, copy with { LayerId = Guid.NewGuid() });
        ReadLayer(_selectedLayer);
        ShowDesign();
    }

    private void AlignLayer(string edge)
    {
        if (HasSelectedLayer && DesignSector() is { } sector)
            TransformLayer(Aligned(_draftLayers[_selectedLayer], sector, edge), "align");
    }

    private static DesignElement Aligned(DesignElement element, StandSector sector, string edge) => edge switch
    {
        "left" => element with { Column = 0 },
        "centre" => element with { Column = (sector.Columns - element.Width) / 2 },
        "right" => element with { Column = sector.Columns - element.Width },
        "top" => element with { Row = 0 },
        "middle" => element with { Row = (sector.Rows - element.Height) / 2 },
        "bottom" => element with { Row = sector.Rows - element.Height },
        _ => element
    };

    /// <summary>True when the free space on the edge's axis is odd, so the exact centre would fall on half a cell.</summary>
    private static bool CentreIsUneven(DesignElement element, StandSector sector, string edge) => edge switch
    {
        "centre" => (sector.Columns - element.Width) % 2 != 0,
        "middle" => (sector.Rows - element.Height) % 2 != 0,
        _ => false
    };

    // ---- shared rules ----

    /// <summary>The estimator's own test for a layer it will draw and price: well formed, inside the sector, in an allowed material.</summary>
    private static bool LayerSound(DesignElement element, StandSector sector) =>
        StandDesignGeometry.ElementProblem(element, sector.Rows, sector.Columns) is null
        && StandDesignCatalog.MaterialsFor(element.Kind).Contains(element.Material);

    /// <summary>
    /// A move or resize never turns a sound layer into one the estimator rejects (off the sector, a text box too small for its
    /// letters). A layer that is already rejected may still be moved and resized freely, which is how it is put right.
    /// </summary>
    private static bool CanPlace(DesignElement before, DesignElement after, StandSector sector) =>
        after.Width >= 1 && after.Height >= 1 && after.Row >= 0 && after.Column >= 0
        && (LayerSound(after, sector) || !LayerSound(before, sector));

    private bool TransformLayer(DesignElement candidate, string action, bool coalesce = false)
    {
        if (CutLocked(_selectedLayer) || !HasSelectedLayer || DesignSector() is not { } sector) return false;
        var current = _draftLayers[_selectedLayer];
        if (candidate == current || !CanPlace(current, candidate, sector)) return false;
        if (coalesce) RecordCoalescedEdit(action, action);
        else RecordLayerEdit(action);
        _draftLayers[_selectedLayer] = candidate;
        if (coalesce) DropEmptyStep();
        ReadLayer(_selectedLayer);
        ShowDesign();
        return true;
    }

    /// <summary>Like <see cref="RecordLayerEdit"/>, but a run of the same small edit to the same layer shares one undo step.</summary>
    private void RecordCoalescedEdit(string field, string action)
    {
        var key = $"{_selectedLayer}:{field}";
        if (_coalescedEdit != key || _layerUndo.Count == 0) RecordLayerEdit(action);
        _coalescedEdit = key;
    }

    /// <summary>A run of small edits that ended where it began leaves nothing to undo.</summary>
    private void DropEmptyStep()
    {
        if (_layerUndo.Count == 0 || !_layerUndo[^1].Layers.SequenceEqual(_draftLayers)) return;
        _layerUndo.RemoveAt(_layerUndo.Count - 1);
        _coalescedEdit = null;
    }

    private void PushLayerStep(LayerDraftStep step)
    {
        _layerUndo.Add(step);
        if (_layerUndo.Count > LayerHistoryLimit) _layerUndo.RemoveAt(0);
        _layerRedo.Clear();
        _coalescedEdit = null;
    }

    /// <summary>Forgets an unfinished pointer gesture when the draft is replaced under it (load, reset, undo).</summary>
    private void AbandonLayerGesture()
    {
        _gestureBefore = null;
        _coalescedEdit = null;
        _designCanvas?.CancelGesture();
    }

    // ---- presenting ----

    private void PresentDesignCanvas(StandSector sector)
    {
        var indices = Enumerable.Range(0, _draftLayers.Count).Where(index => LayerSound(_draftLayers[index], sector)).ToArray();
        var sound = indices.Select(index => _draftLayers[index]).ToArray();
        var composed = StandDesignGeometry.Compose(sector.Rows, sector.Columns, sound);
        var top = new int[sector.Rows, sector.Columns];
        for (var row = 0; row < sector.Rows; row++)
            for (var column = 0; column < sector.Columns; column++)
                top[row, column] = composed[row, column] < 0 ? -1 : indices[composed[row, column]];
        var boxes = _draftLayers
            .Select(layer => new StandDesignCanvas.LayerBox(new Rect2I(layer.Column, layer.Row, layer.Width, layer.Height), LayerSound(layer, sector), layer.Material, layer.Hidden))
            .ToArray();
        var pattern = StandDesignGeometry.Pattern(sector.Rows, sector.Columns, sound);
        char? Letter(int row, int column) => composed[row, column] < 0 ? null : StandDesignGeometry.Letter(sound[composed[row, column]], row, column);
        var club = _world.Clubs[GetSelectedOrganization().ClubId];
        var livery = TerraceDesign.ResolveClubTheme(club);
        _sectionProof.ClubInk = livery.Palette.Accent;
        _sectionProof.ClubTrim = livery.TextOnAccent;
        _sectionProof.ClubMark = ClubBadge(club.Id);
        _sectionProof.EndName = SectorShortName(sector).ToUpper(UiCulture);
        _sectionProof.ShowPattern(pattern, Letter, (r, c) =>
            composed[r,c] < 0 ? null : sound[composed[r,c]].Material);
        _designCanvas.Present(sector.Rows, sector.Columns, pattern,
            Letter,
            top, boxes, HasSelectedLayer ? _selectedLayer : -1, _draftLayers.Count < StandDesignCatalog.MaximumLayers);
    }

    /// <summary>Keeps the layer list in step with the draft without emptying it, so its keyboard position survives every edit.</summary>
    private readonly DesignElement[] _swatchLayers = new DesignElement[StandDesignCatalog.MaximumLayers];

    private void SyncLayerList(StandSector sector)
    {
        while (_designLayerList.ItemCount > _draftLayers.Count) _designLayerList.RemoveItem(_designLayerList.ItemCount - 1);
        for (var index = 0; index < _draftLayers.Count; index++)
        {
            var element = _draftLayers[index];
            var line = (CutLocked(index) ? BiographyText("[Fixed] ", "[Замок] ") : "")
                + (element.LayerId is Guid id && _linkedCuts.Contains(id) ? "[+] " : "")
                + (element.Mirrored ? "[R] " : "") + (element.Hidden ? (_russian ? "[Скрыт] " : "[Hidden] ") : "") + WorkshopUi("layer-line", index + 1, WorkshopKind(element.Kind), element.Width, element.Height, element.Row + 1, element.Column + 1)
                + (sector is not null && !LayerSound(element, sector) ? WorkshopUi("layer-unsound") : string.Empty);
            if (index >= _designLayerList.ItemCount) _designLayerList.AddItem(line);
            else if (_designLayerList.GetItemText(index) != line) _designLayerList.SetItemText(index, line);
            if (index < _swatchLayers.Length && (_swatchLayers[index] != element || _designLayerList.GetItemIcon(index) is null))
            {
                _swatchLayers[index] = element;
                _designLayerList.SetItemIcon(index, sector is not null && LayerSound(element, sector)
                    ? StencilSwatch(element with { Row = 0, Column = 0, Hidden = false }) : null);
                _designLayerList.SetItemIconModulate(index, element.Hidden ? new Color(1, 1, 1, .35f) : Colors.White);
            }
        }
        if (!HasSelectedLayer) _designLayerList.DeselectAll();
        else if (!_designLayerList.IsSelected(_selectedLayer)) _designLayerList.Select(_selectedLayer);
    }

    private void ShowCanvasStatus(StandSector sector)
    {
        if (sector is null)
        {
            _designCanvasStatus.Text = string.Empty;
            return;
        }
        string status;
        if (HasSelectedLayer)
        {
            var element = _draftLayers[_selectedLayer];
            status = WorkshopUi("canvas-selected", _selectedLayer + 1, _draftLayers.Count, WorkshopKind(element.Kind),
                element.Width, element.Height, element.Row + 1, element.Column + 1);
            if (WorkshopLayerProblem(element, sector) is { } problem) status += "\n" + problem;
            else if (LayerSound(element, sector))
            {
                var size = StandPrintFormat.Workshop.SizeOf(element, sector.Columns, sector.Rows);
                status += $"  ·  {size.WidthM:0.##} × {size.HeightM:0.##} " + (_russian ? "м" : "m");
            }
        }
        else if (_draftLayers.Count >= StandDesignCatalog.MaximumLayers)
            status = WorkshopUi("canvas-full", StandDesignCatalog.MaximumLayers);
        else
            status = WorkshopUi(_draftLayers.Count == 0 ? "canvas-empty" : "canvas-idle", WorkshopKind(DraftEnum<DesignElementKind>(_elementKind)));
        _designCanvasStatus.Text = status;
        _designCanvasStatus.TooltipText = WorkshopUi("canvas-keys", OS.GetName() == "macOS" ? "Cmd" : "Ctrl");
        _designCanvasStatus.MouseFilter = MouseFilterEnum.Pass;
    }

    /// <summary>Why the estimator leaves the layer out, in the interface language; an unrecognised reason is shown as the domain words it.</summary>
    private string WorkshopLayerProblem(DesignElement element, StandSector sector)
    {
        var problem = StandDesignGeometry.ElementProblem(element, sector.Rows, sector.Columns);
        if (problem is null)
            return StandDesignCatalog.MaterialsFor(element.Kind).Contains(element.Material) ? null
                : WorkshopUi("problem-material", WorkshopKind(element.Kind), WorkshopDesignMaterial(element.Material));
        if (problem.StartsWith("it does not fit", StringComparison.Ordinal)) return WorkshopUi("problem-fit", sector.Rows, sector.Columns);
        if (problem.StartsWith("a text element needs", StringComparison.Ordinal)) return WorkshopUi("problem-no-text");
        if (problem.StartsWith("its text has", StringComparison.Ordinal))
            return WorkshopUi("problem-long-text", element.Text?.Length ?? 0, element.Width * element.Height);
        return WorkshopUi("problem-other", problem);
    }

    private void UpdateEditingControls()
    {
        var sector = DesignSector();
        var element = HasSelectedLayer ? _draftLayers[_selectedLayer] : null;
        var none = element is null ? WorkshopUi("select-layer-first") : null;
        var full = _draftLayers.Count >= StandDesignCatalog.MaximumLayers ? WorkshopUi("layers-full", StandDesignCatalog.MaximumLayers) : null;
        SetAvailability(_addLayer, full);
        SetAvailability(_duplicateLayer, none ?? full);
        if (!_duplicateLayer.Disabled) _duplicateLayer.TooltipText = WorkshopUi("duplicate-tip");
        foreach (var (edge, button) in _alignButtons)
        {
            var reason = none;
            if (element is not null && sector is not null)
            {
                var target = Aligned(element, sector, edge);
                reason = target == element ? WorkshopUi("align-already")
                    : CanPlace(element, target, sector) ? null : WorkshopUi("align-no-room");
            }
            if (CutLocked(_selectedLayer)) reason = LockedReason;
            SetAvailability(button, reason);
            if (reason is null && element is not null && sector is not null)
                button.TooltipText = WorkshopUi($"align-tip-{edge}") + (CentreIsUneven(element, sector, edge) ? " " + WorkshopUi("align-half") : string.Empty);
        }
        _designInspectorTitle.Text = element is null ? WorkshopUi("inspector-new") : WorkshopUi("inspector-selected", _selectedLayer + 1);
    }

    // ---- work order ----

    /// <summary>
    /// The work order under the canvas. Every figure is the simulator's: the estimate of the draft, the group's cash, the projected
    /// roster and the date of the fixture the design is being drawn for. The comparisons are the ones confirmation applies (cost
    /// against cash, preparation days against days left). The selected layer's share is the estimate with it minus the estimate without.
    /// </summary>
    private List<string> WorkOrderLines(Organization organization, string sectorId, StandDesignEstimate quote, Fixture fixture, int projected)
    {
        var lines = new List<string>
        {
            WorkshopUi("design-quote", quote.Budget, quote.MinimumParticipants, quote.PreparationDays, quote.EstimatedQuality)
        };
        if (_draftLayers.Count == 0)
        {
            if (fixture is not null) lines.Add(WorkshopUi("order-people", OverviewDate(fixture.Date), projected));
            return lines;
        }

        var left = organization.Cash - quote.Budget;
        lines.Add(left >= 0m
            ? WorkshopUi("order-cash", Money(organization.Cash), Money(left))
            : WorkshopUi("order-cash-short", Money(organization.Cash), Money(-left)));
        lines.Add(WorkshopUi("order-joint", Money(quote.JointOrganizerCost), Money(quote.JointPartnerCost)));
        lines.Add(WorkshopUi("order-places", quote.MinimumParticipants, quote.Capacity, quote.VisibleCells, quote.SectorCells));
        if (fixture is not null)
        {
            lines.Add(projected >= quote.MinimumParticipants
                ? WorkshopUi("order-people", OverviewDate(fixture.Date), projected)
                : WorkshopUi("order-people-short", OverviewDate(fixture.Date), projected, quote.MinimumParticipants - projected));
            var daysLeft = fixture.Date.DayNumber - _world.CurrentDate.DayNumber;
            lines.Add(WorkshopUi(daysLeft >= quote.PreparationDays ? "order-time" : "order-time-late", daysLeft, quote.PreparationDays));
        }
        if (HasSelectedLayer && _draftLayers.Count > 1)
        {
            var rest = _simulator.EstimateStandDesign(organization.Id, sectorId, _draftLayers.Where((_, index) => index != _selectedLayer).ToList());
            lines.Add(WorkshopUi("order-layer", _selectedLayer + 1, Signed(quote.Budget - rest.Budget),
                Signed(quote.MinimumParticipants - rest.MinimumParticipants), Signed(quote.PreparationDays - rest.PreparationDays),
                Signed(quote.EstimatedQuality - rest.EstimatedQuality)));
        }
        var materials = quote.MaterialCells.OrderBy(m => m.Key).Select(m => $"{WorkshopDesignMaterial(m.Key)} × {m.Value}");
        lines.Add(WorkshopUi("order-materials", string.Join(", ", materials)));
        return lines;
    }

    private string Signed(decimal value) => value == 0m ? "0" : (value > 0m ? "+" : "−") + Money(Math.Abs(value));
}
