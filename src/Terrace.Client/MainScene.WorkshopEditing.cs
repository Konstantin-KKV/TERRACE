using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Application;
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

    // Keep the actual job controls in front of the work, including for mouse hit testing.
    // The spacer measures their true height (including a wrapped quote at larger UI scales).
    // Nothing is duplicated, so a save or a hand-off always belongs to the current draft.
    private PanelContainer PinWorkOrder(VBoxContainer section, Control binding, HBoxContainer order,
        Control production, Button sketch, Button live, Button estimate, Button versions)
    {
        var viewport = _campaignScroll;
        var comparison = _revisionComparisonHost;
        var anchor = new Control { MouseFilter = MouseFilterEnum.Ignore };
        section.AddChild(anchor);
        var strip = new PanelContainer { Name = "design-job-strip", MouseFilter = MouseFilterEnum.Stop };
        TerracePresentation.UseStyle(strip, "panel", TerraceDesign.FlatStyle(TerraceDesign.Base, TerraceDesign.Base, 0, 2, 0));
        anchor.AddChild(strip);
        strip.AddChild(order);
        var tabs = new[] { sketch, live, estimate, versions };
        void SelectTab(Button active)
        {
            foreach (var tab in tabs)
                if (tab.ButtonPressed != (tab == active)) tab.SetPressedNoSignal(tab == active);
        }
        var stage = false;
        void Place()
        {
            if (!section.IsVisibleInTree()) return;
            var size = strip.GetCombinedMinimumSize();
            binding.CustomMinimumSize = size;
            strip.Size = new Vector2(binding.Size.X, size.Y);
            var top = Mathf.Max(binding.GlobalPosition.Y, viewport.GlobalPosition.Y);
            strip.Position = new Vector2(0, Mathf.Min(0, top - anchor.GlobalPosition.Y));
            var edge = viewport.GlobalPosition.Y + strip.Size.Y;
            var middle = viewport.GlobalPosition.Y + viewport.Size.Y * .62f;
            var active = versions.Visible && comparison.GlobalPosition.Y < middle
                && comparison.GetGlobalRect().End.Y > edge && (!estimate.ButtonPressed || production.GlobalPosition.Y > middle)
                ? versions : production.GlobalPosition.Y < middle ? estimate : stage ? live : sketch;
            SelectTab(active);
        }
        void Jump(Control page, Button active)
        {
            viewport.ScrollVertical += Mathf.RoundToInt(page.GlobalPosition.Y - viewport.GlobalPosition.Y - strip.Size.Y - 6);
            SelectTab(active);
        }
        estimate.Pressed += () => Jump(production, estimate);
        versions.Pressed += () => Jump(comparison, versions);
        sketch.Pressed += () => { stage = false; Place(); };
        live.Pressed += () => { stage = true; Place(); };
        binding.ItemRectChanged += Place;
        anchor.ItemRectChanged += Place;
        strip.MinimumSizeChanged += Place;
        section.VisibilityChanged += Place;
        var bar = viewport.GetVScrollBar();
        var afterScroll = Callable.From<double>(_ => { if (IsInstanceValid(section)) Place(); });
        // ReadingDesk reparents this page both on entry and on return from a sibling tab.
        void Attach()
        {
            if (!bar.IsConnected(Godot.Range.SignalName.ValueChanged, afterScroll))
                bar.Connect(Godot.Range.SignalName.ValueChanged, afterScroll, (uint)ConnectFlags.Deferred);
        }
        section.TreeEntered += Attach;
        if (section.IsInsideTree()) Attach();
        section.TreeExiting += () =>
        {
            if (IsInstanceValid(bar) && bar.IsConnected(Godot.Range.SignalName.ValueChanged, afterScroll))
                bar.Disconnect(Godot.Range.SignalName.ValueChanged, afterScroll);
        };
        Place();
        return strip;
    }

    // A disclosure near the bottom of a narrow well should reveal its first controls.
    // Never scroll the entire page or move the canvas when an inspector opens.
    private static void RevealWorkshopTools(VBoxContainer body, params FoldableContainer[] drawers)
    {
        var well = body.GetParent<ScrollContainer>();
        foreach (var drawer in drawers)
            drawer.FoldingChanged += async folded =>
            {
                if (folded || !drawer.IsVisibleInTree()) return;
                // The fold changes its minimum before the scroll bar has its new range.
                var tree = drawer.GetTree();
                for (var pass = 0; pass < 2; pass++)
                {
                    if (!IsInstanceValid(drawer)) return;
                    await drawer.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                }
                if (!IsInstanceValid(drawer) || drawer.Folded || !drawer.IsVisibleInTree()) return;
                var top = drawer.GlobalPosition.Y - well.GlobalPosition.Y;
                well.ScrollVertical += Mathf.RoundToInt(top + Mathf.Min(0, drawer.Size.Y - well.Size.Y));
            };
    }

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

    private Action<bool> _syncRehearsalAudience;
    private Action<Fixture, StandSector, int?, int, string> _syncRehearsalGround;
    private FoldableContainer BuildOppositeTerrace(VBoxContainer board)
    {
        var cameraRow = new HBoxContainer();
        board.AddChild(cameraRow);
        var proofHeader = BoldLabel(cameraRow, BiographyText("VIEW", "ВИД"), 21, TerraceDesign.Text);
        proofHeader.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        proofHeader.VerticalAlignment = VerticalAlignment.Center;
        proofHeader.Name = "design-sector-proof-title";
        void FitCaption() => proofHeader.Visible = cameraRow.Size.X >= 379;
        cameraRow.Resized += FitCaption;
        FitCaption();
        proofHeader.AddThemeFontOverride("font", _displayFont);
        Rule(board, TerraceDesign.Focus, 2);
        _sectionProof = new StandSectionProof
        {
            Name = "design-sector-proof", PrintFont = _displayFont, CustomMinimumSize = new Vector2(0, 340), SizeFlagsVertical = SizeFlags.Fill, Palette = CultureCellColour, AccessibilityName = proofHeader.Text,
            MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        board.AddChild(_sectionProof);
        _sectionProof.Stage(-1, 1);
        AddStandCamera(cameraRow, _sectionProof);
        AddProofInspection(board, cameraRow, _sectionProof);
        var proof = _sectionProof;
        var captionBar = new PanelContainer
        {
            AnchorTop = 1, AnchorRight = 1, AnchorBottom = 1, GrowVertical = GrowDirection.Begin,
            MouseFilter = MouseFilterEnum.Ignore
        };
        TerracePresentation.UseStyle(captionBar, "panel", TerraceDesign.FlatStyle(new Color("101414db"), TerraceDesign.Base, 7, 3));
        proof.AddChild(captionBar);
        var caption = OverviewLabel(captionBar, "", 17, TerraceDesign.Text);
        caption.MouseFilter = MouseFilterEnum.Ignore;
        caption.Name = "design-preview-fill";
        var drawer = new FoldableContainer { Name = "preview-drawer", Title = BiographyText("Light, crowd and venue", "Свет, трибуна и арена"), Folded = true };
        var setup = ColumnBody(drawer);
        var studies = new HBoxContainer { Name = "design-rehearsal" };
        setup.AddChild(studies);
        var fill = StudyOptions(studies, "preview-crowd", BiographyText("Illustrative occupancy", "Условная заполняемость"),
            BiographyText("Empty", "Пусто"), "25 %", "50 %", "80 %", "100 %");
        fill.Select(0);
        var lightStudy = StudyOptions(studies, "preview-weather", BiographyText("Light study", "Проба освещения"),
            BiographyText("Day", "День"), BiographyText("Sunset", "Закат"), BiographyText("Rain", "Дождь"),
            BiographyText("Overcast", "Пасмурно"), BiographyText("Night", "Ночь"));
        Action<int> occupancy = null;
        void UpdateStudy(long _)
        {
            int density = new[] { 0, 25, 50, 80, 100 }[fill.Selected];
            proof.Rehearse(density, lightStudy.Selected);
            occupancy?.Invoke(density);
        }
        // Start on bare steps. Once the artist chooses an audience, respect that
        // setting even when undo or clearing the last layer empties the easel.
        bool customAudience = false;
        _syncRehearsalAudience = painted =>
        {
            int target = painted ? 3 : 0;
            if (customAudience || fill.Selected == target) return;
            fill.Select(target);
            UpdateStudy(target);
        };
        fill.ItemSelected += index => { customAudience = true; UpdateStudy(index); };
        lightStudy.ItemSelected += UpdateStudy;
        UpdateStudy(0);
        var light = new Button { Name = "preview-night", Text = BiographyText("Floodlights", "Прожекторы"), ToggleMode = true };
        studies.AddChild(light);
        light.Toggled += active => proof.Stage(-1, 1, active);
        var drill = new HBoxContainer { Name = "design-rehearsal" };
        setup.AddChild(drill);
        var chant = StudyOptions(drill, "preview-chant", BiographyText("Supporter rehearsal", "Репетиция поддержки"),
            BiographyText("Mixed", "Вразнобой"), BiographyText("Scarves up", "Шарфы вверх"), BiographyText("Flags up", "Флаги вверх"));
        var spread = StudyOptions(drill, "preview-unroll", BiographyText("Rehearse the rollout", "Примерка раскрытия"),
            BiographyText("Folded", "Свёрнуто"), "25 %", "50 %", "75 %", BiographyText("Full cloth", "Всё полотно"));
        spread.Select(4);
        void Rehearse(long _) => proof.SetRehearsal(chant.Selected, spread.Selected / 4f);
        chant.ItemSelected += Rehearse;
        spread.ItemSelected += Rehearse;
        Rehearse(0);
        ProgrammeRehearsal(drill,proof);
        occupancy = BindRehearsalGround(setup, proof, caption);
        return drawer;
    }

    // One projection serves the editor and its full-screen inspection. A change
    // of fixture invalidates even a manually selected plate. Edits to the same
    // sheet leave the camera, reference ground and crowd controls alone.
    private Action<int> BindRehearsalGround(Container setup, StandSectionProof proof, Label caption)
    {
        OptionButton selector = null;
        Button back = null;
        FixtureId? date = null;
        VenueId? site = null;
        string ground = null, crew = "", constraint = "";
        bool reference = false, illustrative = false;
        int density = 0, current = -1;
        string L(string english, string russian) => BiographyText(english, russian);

        void Legend()
        {
            var title = reference ? L("Other ground", "Другая арена") :
                proof.Diagram ? L("Diagram", "Схема") :
                illustrative ? L("Illustration", "Условный вид") : "";
            var address = reference ? selector.GetItemText(current) : ground;
            var top = string.IsNullOrEmpty(title) ? address : title + " · " + address;
            caption.Text = top + "\n" + L($"Trial crowd {density}%", $"Проба · зрители {density}%") + crew;
            if (constraint.Length > 0) caption.Text += "\n" + constraint;
            caption.AddThemeColorOverride("font_color", constraint.Length > 0 ? new Color("ffcb83") : TerraceDesign.Text);
            proof.SetMeta("other_ground", reference);
            proof.SetMeta("illustrative", reference || illustrative);
            if (back != null) back.Disabled = !reference;
        }

        void Follow()
        {
            reference = false;
            illustrative = proof.PreviewGround(site?.Value, ground) == null;
            current = Array.FindIndex(StandSectionProof.Venues, p => p == proof.CurrentPlate);
            selector?.Select(current);
            Legend();
        }

        if (TerraceKitArt.Active)
        {
            var controls = new HBoxContainer();
            setup.AddChild(controls);
            selector = new OptionButton
            {
                Name = "design-venue-preview", SizeFlagsHorizontal = SizeFlags.ExpandFill,
                AccessibilityName = L("Compare another stand", "Сравнить с другой трибуной"),
                TooltipText = L("Compare a different ground without changing the order, match or turnout.",
                    "Сравнить с другой ареной. Заказ, матч и явка не изменятся."),
                FitToLongestItem = false, ClipText = true
            };
            controls.AddChild(selector);
            foreach (var venue in StandSectionProof.Venues) selector.AddItem(L(venue.English, venue.Russian));
            selector.ItemSelected += index =>
            {
                var choice = StandSectionProof.Venues[(int)index];
                if (!proof.Preview(choice))
                {
                    selector.SetItemDisabled((int)index, true);
                    selector.Select(current);
                    return;
                }
                current = (int)index;
                reference = choice != (StandSectionProof.ForFixture(site?.Value)
                    ?? StandSectionProof.IllustrativeView(site?.Value, ground));
                Legend();
            };
            back = AddButton(controls, L("Match ground", "Арена матча"), () =>
            {
                Follow();
                selector.GrabFocus();
            });
            back.Name = "design-venue-reset";
        }
        var scale = OverviewLabel(setup, "", 17, BoardNote);
        scale.Name = "design-rehearsal-scale";
        _syncRehearsalGround = (match, sector, forecast, required, problem) =>
        {
            var venue = match == null ? null : _world.GroundIdOf(match);
            string address = match == null ? L("No home date", "Нет домашней даты") : GroundName(match);
            var sheet = StandSurface.Find(sector?.Id);
            var plan = StadiumPlan.At(_world, venue);
            var bank = sheet == null ? null : sheet.Id == StandSurface.CentreId ? plan?.Centre : plan?.Lower;
            var shortage = forecast.HasValue && forecast.Value < required;
            constraint = problem ?? (shortage ? L($"Short by {required - forecast.Value}", $"Не хватает держателей · {required - forecast.Value}") : "");
            if (bank != null && !bank.Fits(sheet)) constraint = L("Sheet exceeds the block", "Полотно больше сектора");
            crew = forecast == null || required == 0 ? "" : L($" · Holders {forecast}/{required}", $" · Держатели {forecast}/{required}");
            var grid = sheet == null ? "" : L($"Print grid {sheet.Columns}×{sheet.Rows}", $"Сетка {sheet.Columns}×{sheet.Rows}");
            var rows = bank == null ? L("No seating plan", "Нет плана мест") :
                L($"Block rows {bank.FirstRow+1}–{bank.FirstRow+bank.Rows} · {bank.Seats} places",
                  $"Ряды блока {bank.FirstRow+1}–{bank.FirstRow+bank.Rows} · мест {bank.Seats}");
            var format = StandPrintFormat.Workshop;
            var metres = string.Create(UiCulture, $"{format.WidthMm / 1000m:0.##}×{format.HeightMm / 1000m:0.##}") + L(" m", " м");
            scale.Text = address + " · " + grid + " · " + metres + "\n" + rows;
            scale.AccessibilityDescription = scale.Text;
            proof.SetMeta("fixture_id", match?.Id.Value.ToString("N") ?? "");
            proof.SetMeta("missing_holders", Math.Max(0, required - (forecast ?? required)));
            proof.SetMeta("site_warning", problem ?? "");
            if (match?.Id != date || venue != site || address != ground)
            {
                (date, site, ground) = (match?.Id, venue, address);
                Follow();
            }
            else Legend();
            if (back != null) back.TooltipText = scale.Text;
        };
        return value => { density = value; Legend(); };
    }

    // The full-window view borrows the same proof (including the current venue,
    // draft, camera and rollout). No saved or speculative second copy is needed.
    private void AddProofInspection(VBoxContainer board, HBoxContainer commands, StandSectionProof proof)
    {
        var title = BiographyText("Inspect full screen", "Примерка во весь экран");
        var inspect = new Button { Name = "design-inspect", Text = "⤢", TooltipText = title, AccessibilityName = title,
            CustomMinimumSize = new Vector2(43, 42), MouseDefaultCursorShape = CursorShape.PointingHand };
        using var icon = new Image();
        if (icon.LoadSvgFromString("<svg xmlns='http://www.w3.org/2000/svg' width='22' height='22'><path stroke='#f3dfb2' stroke-width='2' fill='none' d='M2 9V2H9M13 2H20V9M20 13V20H13M9 20H2V13'/></svg>") == Error.Ok)
        {
            inspect.Text = "";
            inspect.Icon = ImageTexture.CreateFromImage(icon);
        }
        commands.AddChild(inspect);
        var index = proof.GetIndex();
        inspect.Pressed += () =>
        {
            var window = new Window { Name = "design-inspection", Title = title, Transient = true, Exclusive = true,
                Borderless = true, Visible = false, Theme = _campaignFrame };
            // The inspection tool can live on the enlarged sheet while its
            // usual camera rack is hidden. Always open under the active control.
            inspect.GetParent().AddChild(window);
            var sheet = new PanelContainer();
            window.AddChild(sheet);
            sheet.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            TerracePresentation.UseStyle(sheet, "panel", TerraceDesign.FlatStyle(TerraceDesign.Base, TerraceDesign.Rule, 9, 8));
            var body = ColumnBody(sheet);
            var row = Columns(body, 9);
            var legend = BoldLabel(row, title + "   /   " + proof.EndName, 20, TerraceDesign.Text);
            legend.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            legend.VerticalAlignment = VerticalAlignment.Center;
            proof.Reparent(body, false);
            proof.SizeFlagsVertical = SizeFlags.ExpandFill;
            void Back()
            {
                if (window.IsQueuedForDeletion()) return;
                proof.Reparent(board, false);
                board.MoveChild(proof, index);
                proof.SizeFlagsVertical = SizeFlags.Fill;
                window.Hide();
                window.QueueFree();
                inspect.GrabFocus();
            }
            var back = AddButton(row, BiographyText("Return to bench", "К эскизу") + "   Esc", Back);
            back.Name = "design-inspect-back";
            window.CloseRequested += Back;
            window.WindowInput += e =>
            {
                if (e is InputEventKey { Keycode: Key.Escape, Pressed: true })
                {
                    window.SetInputAsHandled();
                    Back();
                }
            };
            // The embedded window uses logical canvas coordinates. DisplayServer's
            // usable monitor area can be unrelated to the game, including 1×1 in
            // off-screen renders. Keep the proof flush with the live viewport.
            var viewport = board.GetViewport();
            window.PopupCenteredRatio(1f);
            if (window.IsEmbedded())
            {
                void FitProof()
                {
                    if (!window.Visible) return;
                    var bounds = (Rect2I)viewport.GetVisibleRect();
                    window.Position = bounds.Position;
                    window.Size = bounds.Size;
                }
                var resized = Callable.From(FitProof);
                viewport.Connect(Viewport.SignalName.SizeChanged, resized);
                window.TreeExiting += () =>
                {
                    if (viewport.IsConnected(Viewport.SignalName.SizeChanged, resized))
                        viewport.Disconnect(Viewport.SignalName.SizeChanged, resized);
                };
                FitProof();
            }
            back.GrabFocus();
        };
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
        var sheet = DocumentSurface(_materialComparison, "document", Sheet, 1, 5, 3);
        sheet.AddThemeConstantOverride("separation", 2);
        OverviewLabel(sheet, BiographyText("Quote · cost / holders / time / quality",
            "Смета · цена / держатели / срок / качество"), 16, Ink);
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
            choice.AddThemeFontSizeOverride("font_size", 17);
            choice.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            choice.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            choice.Alignment = HorizontalAlignment.Left;
            _alternativeCuts.Add(material, choice);
        }
        _materialComparison.FoldingChanged += folded => { if (!folded) RefreshMaterialComparison(); };
    }

    // The F1 example and the inspector use precisely the same temporary edits.
    private IEnumerable<(DesignMaterial Material, StandDesignEstimate Quote)> OtherCutQuotes(Organization group)
    {
        if (!HasSelectedLayer || CutLocked(_selectedLayer) || _draftLayers[_selectedLayer].Hidden) yield break;
        var current = _draftLayers[_selectedLayer];
        var trial = _draftLayers.ToArray();
        var sector = DraftField(_designSector);
        foreach (var material in StandDesignCatalog.MaterialsFor(current.Kind))
        {
            if (material == current.Material) continue;
            trial[_selectedLayer] = current with { Material = material };
            yield return (material, _simulator.EstimateStandDesign(group.Id, sector, trial));
        }
    }

    private void RefreshMaterialComparison()
    {
        if (!_materialComparison.Visible || _materialComparison.Folded || !HasSelectedLayer) return;
        var group = GetSelectedOrganization();
        var alternatives = OtherCutQuotes(group).ToDictionary(p => p.Material, p => p.Quote);
        foreach (var (material, choice) in _alternativeCuts)
        {
            choice.Visible = alternatives.TryGetValue(material, out var quote);
            if (!choice.Visible) continue;
            choice.Text = WorkshopDesignMaterial(material) + " → " + Money(quote.Budget) + $"  /  {quote.MinimumParticipants}  /  "
                + PreparationTime(quote.PreparationDays) + $"  /  {quote.EstimatedQuality}/100";
            var issue = quote.Problems.FirstOrDefault();
            choice.TooltipText = issue == null ? BiographyText("Full quote. Changes this layer only.",
                "Смета всего эскиза. Меняется только этот слой.") + "\n" + ProductionBalance(group.Cash - quote.Budget) : WorkshopDesignReason(issue);
            choice.Disabled = issue != null;
        }
    }

    private string PreparationTime(int days) =>
        BiographyText(days == 1 ? "1 day" : $"{days} days", $"{days} дн.");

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
        RefreshRunStudy(quote,organization,fixture);
        _prepWindow.Visible = fixture != null;
        if (fixture != null)
        {
            var days = fixture.Date.DayNumber - _world.CurrentDate.DayNumber;
            var valid = _draftLayers.Count > 0 && quote.IsValid;
            var slack = days - quote.PreparationDays;
            var restriction = valid && YardAllocation.For(_world,fixture) is {} yard && DesignSector() is {} sector &&
                _simulator.ChoreographyFor(organization.Id,fixture.Id)==null
                    ? yard.Refusal(_draftLayers,sector.Rows,sector.Columns,quote.MinimumParticipants) : null;
            if (valid && DesignSector() is {} area && _simulator.ChoreographyFor(organization.Id,fixture.Id)==null)
                restriction??=WharfHearing.For(_world,fixture)?.Refusal(_draftLayers,area.Rows,area.Columns);
            _prepWindow.Text = BiographyText("Home match · ", "Дома · ") + MatchDate(fixture.Date);
            _prepWindow.Text += restriction is WharfHearing.Row or WharfHearing.Edge ? "\n"+MotifReason(restriction)
                : restriction != null ? "\n"+BiographyText("Mill Yard · revise before ordering", "Mill Yard · измените эскиз до заказа")
                : !valid ? BiographyText($" · {PreparationTime(days)} left", $" · до матча {days} дн.")
                : "\n" + BiographyText("Preparation · ", "Подготовка · ") + PreparationTime(quote.PreparationDays)
                    + (slack < 0 ? BiographyText($" · short by {-slack}", $" · не хватает {-slack}")
                        : BiographyText($" · spare {slack}", $" · запас {slack}"))
                    + "\n" + BiographyText("Start by ", "Начать до ") + MatchDate(fixture.Date.AddDays(-quote.PreparationDays));
            _prepWindow.AddThemeColorOverride("font_color", restriction != null ? TerraceDesign.StatusInk(TerraceDesign.Signal.Error)
                : !valid ? TerraceDesign.Text :
                TerraceDesign.StatusInk(slack < 0 ? TerraceDesign.Signal.Error :
                    slack == 0 ? TerraceDesign.Signal.Warning : TerraceDesign.Signal.Pending));
        }
        var empty = quote.VisibleCells == 0;
        _workshopHolders.Text = empty
            ? roster == null ? BiographyText("No visible artwork", "Нет видимых слоёв")
                : BiographyText($"Available holders: {roster.Count}", $"Свободных держателей: {roster.Count}")
            : roster is null
            ? BiographyText($"Holders required: {quote.MinimumParticipants}", $"Нужно держателей: {quote.MinimumParticipants}")
            : BiographyText($"Holders: {roster.Count} available / {quote.MinimumParticipants} needed",
                $"Держатели: есть {roster.Count} / нужно {quote.MinimumParticipants}");
        _workshopMeter.Visible = !empty && roster is not null && quote.MinimumParticipants > 0;
        _workshopMeter.MaxValue = Math.Max(1, quote.MinimumParticipants);
        _workshopMeter.Value = roster?.Count ?? 0;
        var missing = empty || roster is null ? 0 : Math.Max(0, quote.MinimumParticipants - roster.Count);
        _crewWarning.Visible = missing > 0;
        _crewWarning.Text = BiographyText($"Short by {missing}. The display may be partial.",
            $"Не хватает {missing}. Полотно могут развернуть частично.");
        _workshopMeter.AddThemeStyleboxOverride("background", TerraceDesign.FlatStyle(TerraceDesign.Base, TerraceDesign.Rule, 0, 0));
        _workshopMeter.AddThemeStyleboxOverride("fill", TerraceDesign.FlatStyle(missing > 0 ? TerraceDesign.Focus :
            TerraceDesign.Success, TerraceDesign.Rule, 0, 0, 0));
        var names = roster?.Select(id => CharacterName(id)).ToArray() ?? Array.Empty<string>();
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
        _workshopStocks.Text = BiographyText("Cut places: ", "Мест в раскрое: ") + string.Join("  ·  ", materials)
            + "\n" + BiographyText("Materials are included in the quote. No separate stock is tracked.",
                "Материалы входят в смету. Отдельный склад не ведётся.");
        _workshopStocks.Visible = quote.MaterialCells.Count > 0;
        _cutRolls = quote.MaterialCells.OrderBy(m => m.Key).Select(m => (m.Key, m.Value)).ToArray();
        _cutStrip.Visible = _cutRolls.Length > 0;
        _cutStrip.TooltipText = _cutStrip.AccessibilityName = _workshopStocks.Text;
        _cutStrip.QueueRedraw();
        var available = roster?.Count.ToString() ?? "—";
        var debt = Math.Max(0, quote.Budget - organization.Cash);
        var balance = debt > 0 ? BiographyText($"SHORT {Money(debt)}", $"НЕ ХВАТАЕТ {Money(debt)}")
            : BiographyText($"LEFT {Money(organization.Cash - quote.Budget)}", $"ОСТАТОК {Money(organization.Cash - quote.Budget)}");
        var holders = BiographyText($"NEED {quote.MinimumParticipants} · HAVE {available}", $"НУЖНО {quote.MinimumParticipants} · ЕСТЬ {available}");
        holders += " · " + PreparationTime(quote.PreparationDays).ToUpper(UiCulture);
        _draftSummary.Text = _draftLayers.Count == 0
            ? BiographyText("Draw a layer or choose a stencil", "Нарисуйте слой или возьмите трафарет")
            : quote.Problems.Count > 0 ? BiographyText("Check the layers before ordering", "Проверьте слои перед заказом")
            : holders + "\n" + BiographyText("COST ", "ЦЕНА ") + Money(quote.Budget) + "  /  " + balance;
        _draftSummary.TooltipText = _workshopHolders.Text + "\n" + (_prepWindow.Visible ? _prepWindow.Text + "\n" : "")
            + _workshopTreasury.Text + "\n" + _workshopTreasury.TooltipText;
        _draftSummary.AddThemeColorOverride("font_color", _draftLayers.Count > 0 && (debt > 0 || missing > 0 || quote.Problems.Count > 0)
            ? new Color("ffa28b") : TerraceDesign.Text);
    }

    private readonly Dictionary<DesignMaterial, Button> _swatches = new();

    private void BuildSwatches(VBoxContainer board)
    {
        _swatches.Clear();
        var row = new HBoxContainer();
        board.AddChild(row);
        foreach (var material in Enum.GetValues<DesignMaterial>())
        {
            // Small cut samples stay readable with or without the local photo kit.
            // Their silhouettes match the material, independent of the selected dye.
            var art = material switch
            {
                DesignMaterial.Paper => """
                    <path fill='#b9aa8b' d='M4 10h34v26H4z'/>
                    <path fill='#eee5cd' d='M6 4h24l10 9v20H6z'/>
                    <path fill='#ae9771' d='M30 4l10 9H30z'/>
                    <path stroke='#c4b995' d='M10 15h15m-15 4h23m-23 4h18m-18 4h12'/>
                    """,
                DesignMaterial.Card => """
                    <path fill='#90613e' d='M2 17l26-10 14 9v10L16 36 2 27z'/>
                    <path fill='#463327' d='M2 17l14 9v10L2 27z'/>
                    <path stroke='#d7a862' stroke-width='2' d='M2 22l14 9 26-10' fill='none'/>
                    <path fill='#efc083' d='M2 17l26-10 14 9-26 10z'/>
                    <path stroke='#ce9955' d='M7 16l13 8m-8-10 13 8m-8-10 13 8m-8-10 13 8'/>
                    """,
                DesignMaterial.Foil => """
                    <path fill='#8eafbe' d='M2 6h40v28H2z'/>
                    <path fill='#3c657c' d='M2 9l8-3h6L2 29zm19 25L37 6h5v9L30 34z'/>
                    <path fill='#fff' d='M5 34L21 6h6L11 34zm10 0L31 6h3L18 34zm17 0L42 18v6l-6 10z'/>
                    <path stroke='#658da1' d='M2 30h40'/>
                    """,
                DesignMaterial.Cloth => """
                    <path fill='#397bb0' d='M2 8q10 6 20 0t20 0v24q-10-6-20 0T2 32z'/>
                    <path fill='#21466a' d='M14 11q5-1 8-3v24q-3 2-8 3zM37 6l5 2v24l-5-2z'/>
                    <path fill='#86bed6' d='M6 10l5 1v24l-5-1zM25 7l4-1v24l-4 1z'/>
                    <path stroke='#ecddba' stroke-dasharray='3 2' fill='none' d='M3 28q9 6 19 0t19 0'/>
                    """,
                _ => """
                    <path fill='#a2382a' d='M7 6h36l-6 27H1z'/>
                    <path fill='#651f20' d='M7 6h9l-6 27H1zm18 0h8l-6 27h-8z'/>
                    <path stroke='#d9885c' stroke-width='2' d='M10 6L4 33M19 6l-6 27M28 6l-6 27M37 6l-6 27'/>
                    <path stroke='#f6d19f' stroke-dasharray='2 2' d='M8 9h33M3 29h34'/>
                    """
            };
            using var image = new Image();
            if (image.LoadSvgFromString($"<svg xmlns='http://www.w3.org/2000/svg' width='44' height='40'>{art}</svg>") != Error.Ok)
                throw new InvalidOperationException(material.ToString());
            var button = new Button {
                Name = "design-material-" + material.ToString().ToLowerInvariant(),
                AccessibilityName = WorkshopDesignMaterial(material), ToggleMode = true,
                Icon = ImageTexture.CreateFromImage(image), CustomMinimumSize = new Vector2(55, 48), SizeFlagsHorizontal = SizeFlags.ExpandFill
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

    private Action _refreshStencils;

    private DesignColour WorkshopClubInk() =>
        TerracePresentation.FieldInkFor(GetSelectedOrganization().ClubId) switch
        {
            "red" or "burgundy" => DesignColour.Red,
            "blue" => DesignColour.Blue,
            "green" => DesignColour.Green,
            "yellow" => DesignColour.Yellow,
            _ => DesignColour.Black
        };

    private void BuildStencilRack(VBoxContainer board)
    {
        var search = new LineEdit
        {
            Name = "design-find-stencil", MaxLength = 72, ClearButtonEnabled = true,
            PlaceholderText = BiographyText("Find a stencil", "Поиск трафарета"),
            TooltipText = BiographyText("Name, motif, club, colour, material or availability",
                "Название, мотив, клуб, цвет, материал или доступность"),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        search.AccessibilityName = search.PlaceholderText;
        var find = Columns(board,4);
        find.AddChild(search);
        BuildPngEntry(find);
        TerracePresentation.UseStyle(search,"normal",TerraceDesign.FlatStyle(TerraceDesign.Base,TerraceDesign.Rule,9,6));
        search.AddThemeColorOverride("font_color",TerraceDesign.Text);
        search.AddThemeColorOverride("font_placeholder_color",TerraceDesign.Muted);
        var filters = new HBoxContainer();
        board.AddChild(filters);
        OptionButton Filter(string name,string title)
        {
            var choice = new OptionButton { Name = name, FitToLongestItem = false, ClipText = true,
                AccessibilityName = title, TooltipText = title, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            filters.AddChild(choice);
            return choice;
        }
        var shape = Filter("design-stencil-family",BiographyText("Motif", "Мотив"));
        shape.AddItem(BiographyText("All", "Все"));
        foreach (var kind in new[] { DesignElementKind.Shape, DesignElementKind.Cards, DesignElementKind.Flags })
            shape.AddItem(WorkshopKind(kind));
        shape.AddItem(BiographyText("Templates", "Шаблоны"));
        var colours = Filter("design-stencil-palette",BiographyText("Stencil palette","Палитра трафарета"));
        colours.AddItem(BiographyText("Original","Оригинал"));
        colours.AddItem(BiographyText("Club","Клуб"));
        var row = new GridContainer { Name = "design-stencil-rack", Columns = 4 };
        row.AddThemeConstantOverride("h_separation", 3);
        row.AddThemeConstantOverride("v_separation", 3);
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
        var variants = new List<Action<string[],int,string,DesignColour,bool>>();
        foreach (var (title, original) in samples)
        {
            var cut = original;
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
            choose.AccessibilityName = title;
            choose.Text = string.Empty;
            choose.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            choose.CustomMinimumSize = new Vector2(57, 48);
            StyleWorkshopTool(choose);
            choose.ClipText = true;
            // Each thumbnail is drawn from the same editable cut that the button
            // inserts. A hidden variant never allocates a preview texture.
            DesignElement thumb = null;
            variants.Add((words, family, club, ink, full) =>
            {
                cut = club.Length == 0 ? original : original with
                {
                    Colour = original.Colour == DesignColour.White ? DesignColour.White : ink,
                    SecondaryColour = original.SecondaryColour switch
                    {
                        null => null, DesignColour.White => DesignColour.White, _ => ink
                    }
                };
                var type = cut.Kind switch { DesignElementKind.Shape => 1, DesignElementKind.Cards => 2, _ => 3 };
                var aliases = choose.Name.ToString() switch
                {
                    "design-cut-pickets" => "vertical columns pickets столбцы вертикальные полосы",
                    "design-cut-cards" => "horizontal stripes полосы горизонтальные",
                    "design-cut-flags" => "checker flags шашки флаги клетка",
                    "design-cut-rake" => "rake teeth зубцы",
                    "design-cut-shape" => "diamond ромб",
                    "design-cut-pennant" => "pennant triangle флажок вымпел треугольник",
                    "design-cut-disc" => "disc circle oval круг овал",
                    _ => "bar rectangle полоса прямоугольник"
                };
                var status = full ? "full заполнено" : "available доступно";
                var terms = $"{title} {aliases} {WorkshopKind(cut.Kind)} {WorkshopDesignMaterial(cut.Material)} "
                    + $"{WorkshopColour(cut.Colour)} {cut.Colour} {cut.Kind} {cut.Material} {club} {status} TERRACE v1";
                if (cut.SecondaryColour is { } accent) terms += $" {WorkshopColour(accent)} {accent}";
                choose.Visible = (family == 0 || family == type) &&
                    words.All(w => terms.Contains(w,StringComparison.OrdinalIgnoreCase));
                if (!choose.Visible) return;
                if (thumb != cut)
                {
                    choose.Icon = StencilSwatch(cut,Math.Min(45 / cut.Width,36 / cut.Height));
                    choose.Text = choose.Icon == null ? title : string.Empty;
                    thumb = cut;
                }
                choose.Disabled = full;
                var details = full ? WorkshopUi("layers-full",StandDesignCatalog.MaximumLayers) : WorkshopUi("cut-tip", title);
                choose.TooltipText = choose.AccessibilityDescription = details + "\n"
                    + $"{WorkshopDesignMaterial(cut.Material)} · {WorkshopColour(cut.Colour)} · {cut.Width}×{cut.Height}"
                    + (club.Length == 0 ? "" : " · " + club) + "\nTERRACE · " + cut.StencilId;
            });
        }
        // Use the same buttons, swatches and validation for the empty layer
        // stack and for searches. A second template model would drift on club changes.
        var sheets = ColumnBody(board);
        sheets.AddThemeConstantOverride("separation", 5);
        sheets.Name = "design-template-rack";
        var layersView = _designLayerList;
        // Visibility can change while Godot is attaching the workshop. Coalesce
        // changes until the parent is free, and ignore an obsolete scene.
        bool pinSheets = false;
        bool pending = false;
        void PlaceSheets()
        {
            pending = false;
            if (!IsInstanceValid(sheets) || !sheets.IsInsideTree() || !IsInstanceValid(layersView)
                || layersView != _designLayerList || !layersView.IsInsideTree()) return;
            var target = pinSheets ? layersView.GetParent<Control>() : board;
            if (sheets.GetParent() != target)
            {
                sheets.Reparent(target, false);
                target.MoveChild(sheets, pinSheets ? layersView.GetIndex() : row.GetIndex() + 1);
            }
            layersView.Visible = !pinSheets;
            sheets.CustomMinimumSize = pinSheets ? layersView.CustomMinimumSize : Vector2.Zero;
        }
        // The third slot follows the current club in a linked career. A saved
        // drawing continues to display its own source after a change of desk.
        string LocalSheet() => RegionalCutSheets.Installed.ForCircuit(
            _world.RegisterFor(GetSelectedOrganization().ClubId)?.Key);
        foreach (var source in new[] { StandPrintTemplates.Station, StandPrintTemplates.Floodlights, string.Empty })
        {
            bool regional = source.Length == 0;
            bool railway = source == StandPrintTemplates.Station;
            var id = source;
            var original = railway ? DesignColour.Blue : DesignColour.Green;
            var button = AddButton(sheets, "", () =>
            {
                if (regional && (string.IsNullOrEmpty(id) || id != LocalSheet())) return;
                if (_draftLayers.Count != 0 || DesignSector() is not { } target ||
                    !StandPrintTemplates.Fits(target.Rows, target.Columns)) return;
                var layers = StandPrintTemplates.Create(id, target.Rows, target.Columns,
                    colours.Selected == 1 ? WorkshopClubInk() : original, _stencilLanguage.Selected == 0);
                RecordLayerEdit("add");
                _draftLayers.AddRange(layers);
                ReadLayer(_draftLayers.Count - 1);
                ShowDesign();
                _designCanvas.GrabFocus();
            });
            button.Name = regional ? "design-template-local" : railway ? "design-template-station" : "design-template-floodlights";
            button.Hide();
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.CustomMinimumSize = new Vector2(105, 58);
            StyleWorkshopTool(button);
            button.IconAlignment = HorizontalAlignment.Left;
            button.Alignment = HorizontalAlignment.Left;
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            button.AddThemeFontOverride("font", _labelFont);
            button.AddThemeFontSizeOverride("font_size", 18);
            (int, int, DesignColour, bool, string)? rendered = null;
            variants.Add((words, family, club, clubInk, full) =>
            {
                if (regional)
                {
                    id = LocalSheet();
                    if (id == null)
                    {
                        button.Hide();
                        if (button.HasMeta("stencil_id")) button.RemoveMeta("stencil_id");
                        return;
                    }
                    original = RegionalCutSheets.Installed.Ink(id);
                }
                string title = StandPrintTemplates.Title(id, _russian);
                button.AccessibilityName = title;
                button.SetMeta("stencil_id", id);
                bool blank = _draftLayers.Count == 0;
                var sector = DesignSector();
                bool fits = sector != null && StandPrintTemplates.Fits(sector.Rows, sector.Columns);
                var ink = club.Length == 0 ? original : clubInk;
                string motif = regional
                    ? RegionalCutSheets.Installed.Search(id) + " " + StandPrintTemplates.Title(id,!_russian)
                    : (railway ? "station train railway away cab станция поезд выезд вокзал"
                        : "floodlights lamps lights home towers прожекторы свет дом мачты")
                        + " text cloth cards foil flags текст ткань фольга карточки флаги";
                var terms = $"{title} {motif} {club} {WorkshopColour(ink)} {ink} TERRACE {id} templates шаблоны "
                    + (blank && fits ? "available доступно" : "busy занято");
                button.Visible = (family == 4 || family == 0 && (blank || words.Length > 0)) &&
                    words.All(w => terms.Contains(w, StringComparison.OrdinalIgnoreCase));
                if (!button.Visible) return;
                string reason = !blank ? BiographyText("Open a new drawing to keep your current layers.",
                    "Откройте новый эскиз, чтобы сохранить текущие слои.") : !fits
                    ? BiographyText("Requires a 12 × 4 sector or larger.", "Нужен сектор от 12 × 4.") : null;
                SetAvailability(button, reason);
                int count = regional ? RegionalCutSheets.Installed.Count(id) : railway ? 8 : 7;
                button.TooltipText = button.AccessibilityDescription = $"{title} · TERRACE · {id}\n"
                    + (reason ?? BiographyText($"Insert {count} editable layers", $"Добавить слои для правки · {count}"))
                    + (club.Length == 0 ? "" : "\n" + club);
                if (!fits) { button.Icon = null; button.Text = title; rendered = null; return; }
                bool ru = _stencilLanguage.Selected == 0;
                var key = (sector.Rows, sector.Columns, ink, ru, id);
                if (rendered == key) return;
                var cuts = StandPrintTemplates.Create(id, sector.Rows, sector.Columns, ink, ru);
                button.Icon = PrintSwatch(sector, cuts);
                button.Text = title + "\n" + BiographyText($"Layers · {cuts.Length}", $"Слоёв · {cuts.Length}");
                rendered = key;
            });
        }
        var empty = OverviewLabel(board,BiographyText("No matches", "Нет совпадений"),17,TerraceDesign.Muted);
        empty.Name = "design-stencils-empty";
        // Finding a club should offer its palette without silently recolouring a cut.
        var offer=AddButton(board,"",() =>
        {
            colours.Select(1);
            colours.EmitSignal(OptionButton.SignalName.ItemSelected,1);
            search.GrabFocus();
        });
        offer.Name="design-stencil-apply-club";
        offer.Hide();
        offer.ClipText=true;
        StyleWorkshopTool(offer);
        empty.Hide();
        (string,int,string,DesignColour,int,string,int,ClubId)? shown = null;
        // A query for one stand's local sheet would otherwise hide the next
        // stand's only new design. These filters are for this workshop session.
        var queries = new Dictionary<OrganizationId,string>();
        OrganizationId? desk = null;
        void Refresh()
        {
            if (!IsInstanceValid(row) || !row.IsVisibleInTree() || _designQuote == null) return;
            var group = GetSelectedOrganization();
            if (desk != group.Id)
            {
                if (desk is { } previous) queries[previous] = search.Text;
                desk = group.Id;
                search.Text = queries.GetValueOrDefault(group.Id, string.Empty);
                shown = null;
            }
            var club = _world.Clubs[group.ClubId];
            if (colours.GetItemText(1) != club.Name) colours.SetItemText(1,club.Name);
            var active = colours.Selected == 1 ? club.Name : string.Empty;
            var ink = WorkshopClubInk();
            var full = _draftLayers.Count >= StandDesignCatalog.MaximumLayers;
            var key = (search.Text, shape.Selected, active.Length==0 ? "0"+club.Name : "1"+club.Name, ink, _draftLayers.Count, DraftField(_designSector), _stencilLanguage.Selected, club.Id);
            if (shown == key) return;
            shown = key;
            var words = search.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
            foreach (var show in variants) show(words,shape.Selected,active,ink,full);
            sheets.Visible = sheets.GetChildren().OfType<Button>().Any(b => b.Visible);
            // The empty stack offers the templates. Explicit filters stay inside
            // the scrolling stencil drawer, including unavailable templates.
            pinSheets = _draftLayers.Count == 0 && words.Length == 0 && shape.Selected == 0 && sheets.Visible;
            if (!pending && (layersView.Visible == pinSheets || (sheets.GetParent() == board) == pinSheets))
            {
                pending = true;
                Callable.From(PlaceSheets).CallDeferred();
            }
            bool none=!sheets.Visible && !row.GetChildren().OfType<Button>().Any(b => b.Visible);
            offer.Visible=none && active.Length==0 && !string.IsNullOrWhiteSpace(club.Name) &&
                search.Text.Contains(club.Name,StringComparison.OrdinalIgnoreCase);
            if (offer.Visible)
                offer.Text=offer.TooltipText=offer.AccessibilityName=BiographyText(
                    $"Use {club.Name} colours",$"Взять цвета {club.Name}");
            empty.Visible=none && !offer.Visible;
        }
        _refreshStencils = Refresh;
        search.TextChanged += _ => Refresh();
        _stencilLanguage.ItemSelected += _ => Refresh();
        search.TextSubmitted += _ => row.GetChildren().Concat(sheets.GetChildren()).OfType<Button>().FirstOrDefault(b => b.Visible && !b.Disabled)?.GrabFocus();
        shape.ItemSelected += _ => Refresh();
        colours.ItemSelected += _ => Refresh();
        row.VisibilityChanged += Refresh;
    }

    private static Texture2D PrintSwatch(StandSector sector, DesignElement[] cuts)
    {
        int pitch = Math.Min(90 / sector.Columns, 41 / sector.Rows);
        if (pitch < 2) return null;
        var pattern = StandDesignGeometry.Pattern(sector.Rows, sector.Columns, cuts);
        using var sample = Image.CreateEmpty(sector.Columns * pitch, sector.Rows * pitch, false, Image.Format.Rgba8);
        for (int row = 0; row < sector.Rows; row++)
        for (int col = 0; col < sector.Columns; col++)
        {
            var code = pattern[row][col];
            if (code != StandDesignGeometry.EmptyCell)
                sample.FillRect(new Rect2I(col * pitch, row * pitch, pitch - 1, pitch - 1), CultureCellColour(code));
        }
        return ImageTexture.CreateFromImage(sample);
    }

    private static Texture2D StencilSwatch(DesignElement cut,int pitch = 5)
    {
        if (pitch < 2) return null;
        using var sample = Image.CreateEmpty(cut.Width * pitch, cut.Height * pitch, false, Image.Format.Rgba8);
        for (var row = 0; row < cut.Height; row++)
        for (var col = 0; col < cut.Width; col++)
        {
            if (StandDesignGeometry.CellColour(cut, row, col) is not { } ink) continue;
            sample.FillRect(new Rect2I(col * pitch, row * pitch, pitch - 1, pitch - 1), CultureCellColour(StandDesignGeometry.Code(ink)));
        }
        return ImageTexture.CreateFromImage(sample);
    }

    private CheckButton _snapToGuide, _marginGuide;
    private Label _alignmentCaption;
    private int SafeInset => _marginGuide.ButtonPressed ? 1 : 0;

    private void AddPlacementControls(Container guides)
    {
        _snapToGuide = new CheckButton { Text = BiographyText("Snap moves","Привязка"), Name = "design-snap" };
        guides.AddChild(_snapToGuide);
        _snapToGuide.TooltipText = _snapToGuide.AccessibilityDescription = BiographyText(
            "Drag or nudge to within one seat of the centre or an edge to snap. Turn off to place by hand.",
            "При сдвиге мышью или стрелками слой притягивается к центру или краю за одну ячейку. Отключите для ручной расстановки.");
        _marginGuide = new CheckButton { Text = BiographyText("One-cell margin","Поле в одну ячейку"), Name = "design-safe-area" };
        guides.AddChild(_marginGuide);
        _marginGuide.TooltipText = _marginGuide.AccessibilityDescription = BiographyText(
            "Inset alignment, spacing and snapping by a seat. The guide stays off the print.",
            "Сдвигает линии выравнивания, распределения и привязки внутрь на одну ячейку. На печать линия не попадает.");
        _marginGuide.Toggled += enabled =>
        {
            _alignmentCaption.Text = enabled ? BiographyText("Inside margin","Внутри поля") : WorkshopUi("align");
            _designCanvas.ShowSafeArea(enabled);
            ShowCanvasStatus(DesignSector());
            UpdateEditingControls();
            RefreshLinkedCuts();
        };
    }

    private DesignElement SnapMove(DesignElement before, DesignElement moved, StandSector sector)
    {
        if (!_snapToGuide.ButtonPressed || before.Width != moved.Width || before.Height != moved.Height) return moved;
        return moved with
        {
            Column = CutSpacing.Snap(before.Column,moved.Column,moved.Width,sector.Columns,SafeInset),
            Row = CutSpacing.Snap(before.Row,moved.Row,moved.Height,sector.Rows,SafeInset)
        };
    }

    private void BuildLayerAlignment(VBoxContainer board)
    {
        var row = new HFlowContainer();
        board.AddChild(row);
        var caption = _alignmentCaption = new Label { Text = WorkshopUi("align") };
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
                // Focus enters the property drawer without moving the sheet.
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
            LayerName = HasSelectedLayer ? _draftLayers[_selectedLayer].LayerName : null,
            StencilId = kept?.StencilId,
            LocalMosaic = kept?.LocalMosaic,
            Hidden = HasSelectedLayer && _draftLayers[_selectedLayer].Hidden,
            Mirrored = kept?.Mirrored ?? false,
            QuarterTurns = kept?.QuarterTurns ?? 0,
            TransparencyPercent = kept?.TransparencyPercent ?? 0,
            SecondaryColour = !UsesSecondColour(kind) ? kept?.SecondaryColour
                : Enum.TryParse<DesignColour>(DraftField(_elementAccent), out var accent) ? accent : null,
            Typeface = kind == DesignElementKind.Text ? _selectedTypeface : StandTypeface.Campaign,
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
        if (_designCanvas.MovingCut && TryMoveLinked(box.Position, sector, pointer: true)) return;
        var current = _draftLayers[index];
        var candidate = current with { Row = box.Position.Y, Column = box.Position.X, Height = box.Size.Y, Width = box.Size.X };
        candidate = SnapMove(_gestureBefore?.Layers[index] ?? current,candidate,sector);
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
        CheckpointDraft();
    }

    /// <summary>A box was dragged out over the stand: a new layer of the form's kind, colour and material fills it.</summary>
    private void DrawLayerBox(Rect2I box)
    {
        if (_draftLayers.Count >= StandDesignCatalog.MaximumLayers) return;
        var element = LayerFromForm() with { Row = box.Position.Y, Column = box.Position.X, Height = box.Size.Y, Width = box.Size.X };
        RecordLayerEdit("draw");
        _selectedLayer = _draftLayers.Count;
        _draftLayers.Add(element with { LayerId = Guid.NewGuid(), Hidden = false, StencilId = null, LayerName = null, LocalMosaic = null });
        ReadLayer(_selectedLayer);
        ShowDesign();
        // A text box is empty until it has letters; the field is the next thing to type into.
        if (element.Kind == DesignElementKind.Text) _elementLetters.GrabFocus();
    }

    private void NudgeLayer(Vector2I delta, bool resize)
    {
        if (!HasSelectedLayer || DesignSector() is not { } sector) return;
        var current = _draftLayers[_selectedLayer];
        if (!resize && TryMoveLinked(new Vector2I(current.Column, current.Row) + delta, sector, pointer: false)) return;
        TransformLayer(resize
            ? current with { Width = current.Width + delta.X, Height = current.Height + delta.Y }
            : SnapMove(current,current with { Row = current.Row + delta.Y, Column = current.Column + delta.X },sector),
            resize ? "resize" : "move", coalesce: true);
    }

    // ---- duplicate, alignment ----

    private DesignElement AdjacentCopy(StandSector sector)
    {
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
        return copy;
    }

    private void DuplicateLayer()
    {
        if (!HasSelectedLayer || _draftLayers.Count >= StandDesignCatalog.MaximumLayers || DesignSector() is not { } sector) return;
        var copy = AdjacentCopy(sector);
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

    private DesignElement Aligned(DesignElement element, StandSector sector, string edge) => edge switch
    {
        "left" => element with { Column = SafeInset },
        "centre" => element with { Column = (sector.Columns - element.Width) / 2 },
        "right" => element with { Column = sector.Columns - element.Width - SafeInset },
        "top" => element with { Row = SafeInset },
        "middle" => element with { Row = (sector.Rows - element.Height) / 2 },
        "bottom" => element with { Row = sector.Rows - element.Height - SafeInset },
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

    private void BuildLetteringProof(Container supplies)
    {
        var canvas = _designCanvas;
        var check = AddButton(supplies,"",() => { });
        check.Name = "design-letter-check";
        check.ToggleMode = true;
        check.Visible = false;
        check.Alignment = HorizontalAlignment.Left;
        check.CustomMinimumSize = new Vector2(0,44);
        check.AddThemeFontSizeOverride("font_size",19);
        var advice = OverviewLabel(supplies,"",18,TerraceDesign.Text);
        advice.Name = "design-letter-advice";
        advice.Visible = false;
        check.Toggled += opened => advice.Visible = opened && check.Visible;
        string T(string en, string ru) => BiographyText(en,ru);
        canvas.LetteringChanged += () =>
        {
            if (!canvas.IsInsideTree() || !IsInstanceValid(check) || DesignSector() is not { } target) return;
            var face = canvas.PrintFont ?? canvas.GetThemeDefaultFont();
            // The campaign uses logical canvas units. Compare the projected
            // lettering with the output window height at the current UI scale.
            var viewportHeight = Mathf.Max(1f,canvas.GetViewport().GetVisibleRect().Size.Y);
            var pixelScale = canvas.GetWindow().Size.Y * canvas.GetGlobalTransform().Y.Length() / viewportHeight;
            var size = Mathf.RoundToInt(canvas.GlyphSize * pixelScale);
            bool substituted = false;
            var proof = LetteringProof.Inspect(target,_draftLayers,dye =>
            {
                var cell = StandDesignGeometry.Code(dye);
                return TerraceDesign.ContrastRatio(StandDesignCanvas.LetterInk(cell),CultureCellColour(cell));
            }, (style, c) =>
            {
                var mark = new StandLetter(c, style).Resolve(face);
                substituted |= mark.Substituted;
                return mark.Supported;
            },size);
            var lines = new List<string>();
            if (substituted) lines.Add(T("Some letters use a substitute font. Original text kept.",
                "Часть букв набрана запасным шрифтом. Исходный текст сохранён."));
            if (proof.Covered > 0) lines.Add(T($"Covered letters: {proof.Covered}. Raise the text layer.",
                $"Перекрыто букв: {proof.Covered}. Поднимите слой надписи."));
            if (proof.Gaps > 0) lines.Add(T($"Missing letters: {proof.Gaps}. Increase the layer coverage.",
                $"Пропущено букв: {proof.Gaps}. Увеличьте плотность слоя."));
            if (proof.LowContrast > 0) lines.Add(T("Low contrast. Try a darker backing or white.",
                "Слабый контраст. Попробуйте тёмный или белый фон под буквами."));
            if (proof.MissingGlyphs > 0) lines.Add(T("Some characters do not fit the print alphabet. Printed as “?”. Original text kept.",
                "Не все знаки доступны для печати. Вместо них виден «?». Исходный текст сохранён."));
            if (proof.OnEdge > 0) lines.Add(T($"Letters on the edge: {proof.OnEdge}. Leave one clear cell if possible.",
                $"Букв у края: {proof.OnEdge}. По возможности оставьте одну ячейку поля."));
            if (proof.Small) lines.Add(T($"Letters are {size} px in this view. Zoom in to inspect them.",
                $"На экране буквы высотой {size} пкс. Увеличьте масштаб для проверки."));
            check.SetMeta("letter_pixels",size);
            check.Visible = lines.Count > 0;
            advice.Visible = check.ButtonPressed && check.Visible;
            check.Text = T("Check lettering","Проверить надпись") + "   ·   " + lines.Count;
            check.AccessibilityDescription = check.TooltipText = advice.Text = string.Join("\n",lines);
        };
    }

    // ---- presenting ----

    private void PresentDesignCanvas(StandSector sector)
    {
        var ids = ActiveLinkedCuts();
        bool blocked = ids.Length > 0 && BatchProblem(ids, "move") != null;
        var bounds = ids.Length == 0 || ids.Any(i => _draftLayers[i].Hidden)
            ? default : LinkedBounds(_draftLayers, ids);
        _designCanvas.ShowLinkedBounds(ids.Length, bounds, blocked);
        PaintStandArtwork(sector, _draftLayers, HasSelectedLayer ? _selectedLayer : -1, _designCanvas, _sectionProof,
            _syncRehearsalAudience, _draftLayers.Count < StandDesignCatalog.MaximumLayers);
    }

    private void PaintStandArtwork(StandSector sector, IReadOnlyList<DesignElement> layers, int selected,
        StandDesignCanvas canvas, StandSectionProof stage, Action<bool> syncAudience, bool canAdd)
    {
        var indices = Enumerable.Range(0, layers.Count).Where(index => LayerSound(layers[index], sector)).ToArray();
        var sound = indices.Select(index => layers[index]).ToArray();
        var composed = StandDesignGeometry.Compose(sector.Rows, sector.Columns, sound);
        var top = new int[sector.Rows, sector.Columns];
        for (var row = 0; row < sector.Rows; row++)
            for (var column = 0; column < sector.Columns; column++)
                top[row, column] = composed[row, column] < 0 ? -1 : indices[composed[row, column]];
        var boxes = layers
            .Select(layer => new StandDesignCanvas.LayerBox(new Rect2I(layer.Column, layer.Row, layer.Width, layer.Height), LayerSound(layer, sector), layer.Material, layer.Hidden))
            .ToArray();
        var pattern = StandDesignGeometry.Pattern(sector.Rows, sector.Columns, sound);
        StandLetter? Letter(int row, int column) => composed[row, column] < 0 ? null : StandLetter.At(sound[composed[row, column]], row, column);
        var club = _world.Clubs[GetSelectedOrganization().ClubId];
        var livery = TerraceDesign.ResolveClubTheme(club);
        stage.ClubInk = livery.Palette.Accent;
        if (!_launchResume) StandSectionProof.PrepareWorkshopPrint(stage.ClubInk);
        stage.ClubTrim = livery.TextOnAccent;
        stage.ClubMark = ClubBadge(club.Id);
        stage.EndName = SectorShortName(sector).ToUpper(UiCulture);
        syncAudience?.Invoke(sound.Length > 0);
        stage.ShowPattern(pattern, Letter, (r, c) =>
            composed[r,c] < 0 ? null : sound[composed[r,c]].Material, (r, c) =>
            composed[r,c] < 0 ? null : sound[composed[r,c]].Kind);
        canvas.Present(sector.Rows, sector.Columns, pattern,
            Letter,
            top, boxes, selected, canAdd);
    }

    /// <summary>Keeps the layer list in step with the draft without emptying it, so its keyboard position survives every edit.</summary>
    private readonly DesignElement[] _swatchLayers = new DesignElement[StandDesignCatalog.MaximumLayers];

    private string _swatchSector;

    // Show each cut at its location on the whole print. A layer of flags must
    // have a different proof from a solid red sheet over the same cells.
    private Texture2D LayerImpression(DesignElement source, StandSector sector)
    {
        const int width = 148, height = 64;
        using var sample = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        var cut = source with { Hidden = false };
        sample.Fill(new Color("626564"));
        sample.FillRect(new Rect2I(2, 2, width - 4, height - 4), new Color("292f33"));
        int X(int col) => 4 + col * (width - 8) / sector.Columns;
        int Y(int row) => 6 + row * (height - 12) / sector.Rows;
        for (int r = cut.Row; r < cut.Row + cut.Height; r++)
        for (int c = cut.Column; c < cut.Column + cut.Width; c++)
        {
            if (StandDesignGeometry.CellColour(cut, r, c) is not { } dye) continue;
            int x = X(c), y = Y(r), w = X(c + 1) - x, h = Y(r + 1) - y;
            var ink = CultureCellColour(StandDesignGeometry.Code(dye));
            var light = ink.Lightened(.3f);
            switch (cut.Kind)
            {
                case DesignElementKind.Flags:
                    sample.FillRect(new Rect2I(x, y, 2, h), TerraceDesign.Muted);
                    sample.FillRect(new Rect2I(x + 2, y, w - 3, h * 2 / 3), ink);
                    break;
                case DesignElementKind.Text:
                    sample.FillRect(new Rect2I(x, y, w, h), ink);
                    if (w > 2 && h > 2 && StandLetter.At(cut, r, c) is { } letter && !char.IsWhiteSpace(letter.Value)
                        && DesignKitPreview.WorkshopMask(letter, _displayFont) is { } mask)
                    {
                        using var print = mask.GetRegion(new Rect2I(Vector2I.Zero, mask.GetSize()));
                        print.Resize(w - 2, h - 2, Image.Interpolation.Lanczos);
                        var mark = TerraceDesign.ReadableTextOn(ink);
                        for (int j = 0; j < h - 2; j++)
                        for (int i = 0; i < w - 2; i++)
                            sample.SetPixel(x + i + 1, y + j + 1, ink.Lerp(mark, print.GetPixel(i, j).A));
                    }
                    break;
                case DesignElementKind.Cards:
                    sample.FillRect(new Rect2I(x, y, w - 2, h - 2), ink);
                    sample.FillRect(new Rect2I(x, y, w - 2, 1), light);
                    break;
                default:
                    sample.FillRect(new Rect2I(x, y, w, h), ink);
                    if (cut.Kind == DesignElementKind.FabricBanner)
                        sample.FillRect(new Rect2I(x, y, 2, h), ink.Darkened(.13f));
                    break;
            }
        }
        return ImageTexture.CreateFromImage(sample);
    }

    private void SyncLayerList(StandSector sector)
    {
        bool sectorChanged = _swatchSector != sector?.Id;
        _swatchSector = sector?.Id;
        while (_designLayerList.ItemCount > _draftLayers.Count) _designLayerList.RemoveItem(_designLayerList.ItemCount - 1);
        for (var index = 0; index < _draftLayers.Count; index++)
        {
            var element = _draftLayers[index];
            var line = (CutLocked(index) ? BiographyText("[Fixed] ", "[Замок] ") : "")
                + (element.LayerId is Guid id && _linkedCuts.Contains(id) ? "[+] " : "")
                + (element.Mirrored ? "[R] " : "") + (element.Hidden ? (_russian ? "[Скрыт] " : "[Hidden] ") : "") + WorkshopUi("layer-line", index + 1, WorkshopKind(element.Kind), element.Width, element.Height, element.Row + 1, element.Column + 1)
                + (sector is not null && !LayerSound(element, sector) ? WorkshopUi("layer-unsound") : string.Empty);
            var tip = line + " · " + WorkshopDesignMaterial(element.Material);
            var shortName = element.Kind == DesignElementKind.FabricBanner
                ? BiographyText("Cloth", "Полотно") : WorkshopKind(element.Kind);
            if (element.Kind == DesignElementKind.Text && !string.IsNullOrEmpty(element.Text))
            {
                tip += " · " + element.Text;
                // Keep a surrogate pair together in the list even though the
                // historical print grid reserves two cells for it.
                var letters=new System.Globalization.StringInfo(element.Text);
                shortName = "“" + (letters.LengthInTextElements<=9 ? element.Text :
                    letters.SubstringByTextElements(0,8)+"…") + "”";
            }
            if (element.LayerName is { } name)
            {
                shortName = name;
                tip = name + "   /   " + tip;
            }
            if (element.LocalMosaic is { } trace)
            {
                tip += "\n" + BiographyText("Private PNG · rights unverified","Личный PNG · права не проверены")
                    + $" · {trace.SourceWidth}×{trace.SourceHeight}\nSHA-256 {trace.SourceSha256}";
                shortName = "PNG · " + (element.LayerName ?? WorkshopColour(element.Colour));
            }
            line = (CutLocked(index) ? BiographyText("Fix ", "Фикс ") : "") + (element.LayerId is Guid marker && _linkedCuts.Contains(marker) ? "[+] " : "")
                + (element.Mirrored ? "[R] " : "") + (element.Hidden ? (_russian ? "Скрыт " : "Hidden ") : "") +
                $"{index + 1}. {shortName}  {element.Width}×{element.Height}";
            if (index >= _designLayerList.ItemCount) _designLayerList.AddItem(line);
            else if (_designLayerList.GetItemText(index) != line) _designLayerList.SetItemText(index, line);
            if (StandPrintTemplates.IsTemplate(element.StencilId))
                tip += $"\nTERRACE · {StandPrintTemplates.Title(element.StencilId, _russian)} · {element.StencilId}";
            _designLayerList.SetItemTooltip(index, tip);
            if (index < _swatchLayers.Length && (sectorChanged || _swatchLayers[index] != element || _designLayerList.GetItemIcon(index) is null))
            {
                _swatchLayers[index] = element;
                _designLayerList.SetItemIcon(index, sector is not null && LayerSound(element, sector)
                    ? LayerImpression(element, sector) : null);
                _designLayerList.SetItemIconModulate(index, element.Hidden ? new Color(1, 1, 1, .35f) : Colors.White);
            }
        }
        if (!HasSelectedLayer) _designLayerList.DeselectAll();
        else if (!_designLayerList.IsSelected(_selectedLayer))
        {
            _designLayerList.Select(_selectedLayer);
            _designLayerList.EnsureCurrentIsVisible();
        }
    }

    private Button _layerHover;
    private Button _layerFocus;
    private string _canvasRest = "";
    private string _canvasGuide = "";

    private string LayerObstacle(Button command)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if (!HasSelectedLayer) return _draftLayers.Count == 0
            ? T("Draw a layer or pick a stencil first.","Нарисуйте слой или выберите трафарет.")
            : T("Select a layer on the canvas or in the list.","Выберите слой на схеме или в списке.");
        if (CutLocked(_selectedLayer))
            return T("Unpin the selected layer first.","Сначала открепите выбранный слой.");
        int other = _selectedLayer + (command == _raiseLayer ? 1 : -1);
        if (other < 0) return T("Already at the bottom.","Это нижний слой.");
        if (other >= _draftLayers.Count) return T("Already at the top.","Это верхний слой.");
        if (CutLocked(other)) return T($"Unpin layer {other+1} first.",$"Сначала открепите слой {other+1}.");
        return command.AccessibilityName;
    }

    private void BindLayerHelp(Button command)
    {
        command.MouseEntered += () => { _layerHover = command; DescribeLayerTool(); };
        command.MouseExited += () => { if (_layerHover==command) _layerHover=null; DescribeLayerTool(); };
        // Whichever input moved last owns the hint. Tabbing past a stationary
        // pointer must not keep showing the quote for a different operation.
        command.FocusEntered += () => { _layerHover = null; _layerFocus = command; DescribeLayerTool(); };
        command.GuiInput += input =>
        {
            if (input is InputEventMouseMotion && _layerHover != command)
            {
                _layerHover = command;
                DescribeLayerTool();
            }
        };
        command.FocusExited += () => { if (_layerFocus==command) _layerFocus=null; DescribeLayerTool(); };
    }

    private void DescribeLayerTool()
    {
        if (_designCanvasStatus == null) return;
        var action = _layerHover ?? _layerFocus;
        if (action == null || !action.IsVisibleInTree())
        {
            _designCanvasStatus.Text = _canvasRest;
            return;
        }
        string T(string en,string ru)=>BiographyText(en,ru);
        var name = action.AccessibilityName;
        var position = HasSelectedLayer ? T($"Layer {_selectedLayer+1}   /   ", $"Слой {_selectedLayer+1}   /   ") : "";
        var text = position + name;
        if (action.Disabled)
        {
            var reason = action == _lowerLayer || action == _raiseLayer || action == _removeLayer
                ? LayerObstacle(action) : action.TooltipText;
            if (string.IsNullOrWhiteSpace(reason) || reason == name)
                reason = HasSelectedLayer ? T("Unavailable for this layer.","Недоступно для этого слоя.") :
                    T("Choose a layer first.","Выберите слой.");
            text += "   ·   " + reason;
        }
        else if (HasSelectedLayer && (action == _duplicateLayer || action == _removeLayer) && DesignSector() is { } sector)
        {
            var next = _draftLayers.ToList();
            if (action == _duplicateLayer) next.Insert(_selectedLayer+1,AdjacentCopy(sector) with {LayerId=Guid.NewGuid()});
            else next.RemoveAt(_selectedLayer);
            text += T("   ·   No charge now","   ·   Без списания");
            if (next.Count == 0) text += T("   ·   Clears the canvas","   ·   Очистит холст");
            else
            {
                var group = GetSelectedOrganization().Id;
                var area = DraftField(_designSector);
                var estimate = _simulator.EstimateStandDesign(group,area,next);
                var before = _simulator.EstimateStandDesign(group,area,_draftLayers);
                text += "\n" + (estimate.Problems.FirstOrDefault() is { } problem ? WorkshopDesignReason(problem) :
                    T($"Material estimate {Money(before.Budget)} → {Money(estimate.Budget)}   ·   People needed {estimate.MinimumParticipants}",
                      $"Смета материалов {Money(before.Budget)} → {Money(estimate.Budget)}   ·   Нужно человек {estimate.MinimumParticipants}"));
            }
        }
        else if (action == _standLayerOpacity || action == _turnStandLayer || action == _layerVisibility)
            text += T("   ·   Preview only. No charge.","   ·   Примерка без списания.");
        // Tool focus must not hide an overhang, a margin or the current holder count.
        _designCanvasStatus.Text = _canvasGuide + text;
    }

    private void ShowCanvasStatus(StandSector sector)
    {
        if (sector is null)
        {
            _designCanvasStatus.Text = _canvasRest = _canvasGuide = string.Empty;
            return;
        }
        string status;
        if (HasSelectedLayer)
        {
            var element = _draftLayers[_selectedLayer];
            status = WorkshopUi("canvas-selected", _selectedLayer + 1, _draftLayers.Count, WorkshopKind(element.Kind),
                element.Width, element.Height, element.Row + 1, element.Column + 1);
            if (CutLocked(_selectedLayer)) status += BiographyText("  ·  Locked", "  ·  Закреплён");
            if (element.Hidden) status += BiographyText("  ·  Hidden", "  ·  Скрыт");
            if (WorkshopLayerProblem(element, sector) is { } problem) status += "\n" + problem;
            else if (LayerSound(element, sector))
            {
                var size = StandPrintFormat.Workshop.SizeOf(element, sector.Columns, sector.Rows);
                status += string.Create(UiCulture, $"  ·  {size.WidthM:0.##} × {size.HeightM:0.##} ") + (_russian ? "м" : "m");
            }
        }
        else if (_draftLayers.Count >= StandDesignCatalog.MaximumLayers)
            status = WorkshopUi("canvas-full", StandDesignCatalog.MaximumLayers);
        else
            status = WorkshopUi(_draftLayers.Count == 0 ? "canvas-empty" : "canvas-idle", WorkshopKind(DraftEnum<DesignElementKind>(_elementKind)));
        string T(string en, string ru) => BiographyText(en,ru);
        var format = StandPrintFormat.Workshop;
        var edge = _designCanvas.EdgeCount;
        var outside = _designCanvas.OutsideCount;
        var guide = new List<string>();
        if (_designCanvas.SeatView || SafeInset>0)
        {
            var size = string.Create(UiCulture,$"{format.WidthMm/1000m:0.##} × {format.HeightMm/1000m:0.##}");
            var hands = _designCanvas.RequiredHolders;
            guide.Add(T($"Print {size} m · holders {hands}/{sector.Capacity}", $"Печать {size} м · держатели {hands}/{sector.Capacity}"));
        }
        if (SafeInset>0) guide.Add(T($"Inset {sector.Columns-2}×{sector.Rows-2}", $"Внутри поля {sector.Columns-2}×{sector.Rows-2}"));
        if (outside>0)
            guide.Add(T($"Outside sector · {outside} layers. Move or resize.",
                $"За границей сектора · слоёв {outside}. Сдвиньте или уменьшите."));
        else if (edge>0 && (_designCanvas.SeatView || SafeInset>0))
            guide.Add(T($"Edge cells {edge} · leave a row or column clear if possible",
                $"Ячеек у края {edge} · по возможности отступите на одну"));
        _canvasGuide = guide.Count > 0 ? string.Join(" · ",guide) + "\n" : string.Empty;
        _canvasRest = _canvasGuide + status;
        DescribeLayerTool();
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
        if (problem.StartsWith("its text is longer", StringComparison.Ordinal))
            return BiographyText($"This layer needs {element.Text.Length} print cells. Limit 48.",
                $"Для слоя нужно ячеек · {element.Text.Length}. Предел 48.");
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
        _refreshStencils?.Invoke();
        SetAvailability(_duplicateLayer, none ?? full);
        if (!_duplicateLayer.Disabled) _duplicateLayer.TooltipText = WorkshopUi("duplicate-tip");
        foreach (var (edge, button) in _alignButtons)
        {
            var reason = none;
            if (element is not null && sector is not null)
            {
                var target = Aligned(element, sector, edge);
                bool horizontal = edge is "left" or "right" or "centre";
                var room = horizontal ? sector.Columns - element.Width : sector.Rows - element.Height;
                reason = room < SafeInset * 2 ? WorkshopUi("align-no-room")
                    : target == element ? WorkshopUi("align-already")
                    : CanPlace(element, target, sector) ? null : WorkshopUi("align-no-room");
            }
            if (CutLocked(_selectedLayer)) reason = LockedReason;
            SetAvailability(button, reason);
            if (reason is null && element is not null && sector is not null)
                button.TooltipText = SafeInset > 0 && edge is not ("centre" or "middle")
                    ? BiographyText("Align to the one-cell margin.","Выровнять по полю в одну ячейку.")
                    : WorkshopUi($"align-tip-{edge}") + (CentreIsUneven(element, sector, edge) ? " " + WorkshopUi("align-half") : string.Empty);
        }
        // With no selection the same fields define the next cut, if there is room.
        bool atLimit = element is null && full != null;
        bool readOnly = atLimit || CutLocked(_selectedLayer);
        _elementKind.Disabled = readOnly || element?.LocalMosaic != null;
        _elementMaterial.Disabled = _elementColour.Disabled = _elementAccent.Disabled = _elementShape.Disabled = readOnly;
        _elementRow.Editable = _elementColumn.Editable = _elementWidth.Editable = _elementHeight.Editable = !readOnly;
        _elementLetters.Editable = !readOnly;
        _faceButton.Disabled = readOnly;
        _elementKind.TooltipText = atLimit ? full : readOnly ? LockedReason : element?.LocalMosaic != null
            ? BiographyText("PNG masks remain editable card layers.","Маска PNG сохраняется в слое карточек.") : "";
        SyncLayerName(element);
        _designInspectorTitle.Text = element is not null ? WorkshopUi("inspector-selected", _selectedLayer + 1)
            : WorkshopUi(atLimit ? "select-layer-first" : "inspector-new");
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
            WorkshopUi("design-quote", Money(quote.Budget), quote.MinimumParticipants, quote.PreparationDays, quote.EstimatedQuality)
        };
        if (_draftLayers.Count == 0)
        {
            if (fixture is not null) lines.Add(WorkshopUi("order-people", OverviewDate(fixture.Date), projected));
            return lines;
        }

        if (quote.VisibleCells > 0) lines.Add(DrawingBreakdown(quote.QualityParts));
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
                CountDelta(quote.MinimumParticipants - rest.MinimumParticipants), CountDelta(quote.PreparationDays - rest.PreparationDays),
                CountDelta(quote.EstimatedQuality - rest.EstimatedQuality)));
        }
        var materials = quote.MaterialCells.OrderBy(m => m.Key).Select(m => $"{WorkshopDesignMaterial(m.Key)} × {m.Value}");
        lines.Add(WorkshopUi("order-materials", string.Join(", ", materials)));
        return lines;
    }

    private string CountDelta(int value) => value.ToString("+0;−0;0", UiCulture);

    private string Signed(decimal value) => value == 0m ? Money(0m) : (value > 0m ? "+" : "−") + Money(Math.Abs(value));
}
