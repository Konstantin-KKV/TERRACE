using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private OptionButton _designPicker = null!;
    private OptionButton _designAuthor = null!;

    private CharacterId? DraftAuthor() => _editedDesign == null &&
        Guid.TryParse(DraftField(_designAuthor),out var author) ? new CharacterId(author) : null;

    private void FillDraftAuthors(Organization owner, Guid? selected)
    {
        var list = owner.Members.Where(p=>WorldState.IsCurrentMember(p.Value))
            .OrderBy(p=>CharacterName(p.Key),StringComparer.Ordinal)
            .Select(p=>(CharacterName(p.Key),p.Key.Value.ToString())).ToList();
        list.Insert(0,(BiographyText("Group credit","От группы"),string.Empty));
        if (selected is { } id && list.All(p=>p.Item2!=id.ToString()))
            list.Add((BiographyText("Choose a new artist","Выберите автора"),id.ToString()));
        Fill(_designAuthor,list,selected?.ToString() ?? string.Empty);
    }
    private OptionButton _designSector = null!;
    private LineEdit _designName = null!;
    private Label _workshopTreasury;
    private ItemList _designLayerList = null!;
    private OptionButton _elementKind = null!;
    private OptionButton _elementMaterial = null!;
    private OptionButton _elementColour = null!;
    private OptionButton _elementAccent = null!;
    private OptionButton _elementShape = null!;
    private LineEdit _elementLetters = null!;
    private Label _letteringLimit = null!;
    private SpinBox _elementRow = null!;
    private SpinBox _elementColumn = null!;
    private SpinBox _elementWidth = null!;
    private SpinBox _elementHeight = null!;
    private HBoxContainer _workshopHeading = null!;
    private Button _designBoardSector = null!;
    private Label _designQuote = null!;
    private Label _designRecord = null!;
    private Button _addLayer = null!;
    private Button _replaceLayer = null!;
    private Button _lowerLayer = null!;
    private Button _raiseLayer = null!;
    private Button _removeLayer = null!;
    private Button _saveDesign = null!;
    private Button _undoLayer = null!;
    private Button _redoLayer = null!;
    private readonly List<DesignElement> _draftLayers = new();
    private StandDesignId? _editedDesign;
    private int _selectedLayer = -1;

    // Layer history for the uncommitted draft only. Each step keeps the layers and selection on the other side of one edit, plus
    // which edit it was so the buttons can name it. Saved revisions are never touched: a load, organization switch or successful
    // save starts a fresh history. Undo and redo move steps between the lists, so together they never exceed the limit.
    private const int LayerHistoryLimit = 50;
    private sealed record LayerDraftStep(DesignElement[] Layers, int Selected, string Action);
    private readonly List<LayerDraftStep> _layerUndo = new();
    private readonly List<LayerDraftStep> _layerRedo = new();

    private LineEdit _bannerName = null!;
    private LineEdit _bannerSlogan = null!;
    private OptionButton _bannerMaker = null!;
    private OptionButton _bannerMaterial = null!;
    private OptionButton _bannerFormat = null!;
    // Starting cuts only. Inventory and mounting still follow the actual dimensions and stock.
    private static readonly (string En, string Ru, int Width, int Height)[] BannerFormats =
    [
        ("Custom size", "Свой размер", 0, 0),
        ("Rail", "На перила", 6, 1),
        ("Vertical", "Вертикальный", 2, 3),
        ("Hand flag", "Ручной флаг", 2, 1)
    ];
    private OptionButton _bannerColour = null!;
    private OptionButton _bannerTextColour = null!;
    private TabContainer _workshopTabs = null!;
    private SpinBox _bannerWidth = null!;
    private SpinBox _bannerHeight = null!;
    private Label _bannerQuote = null!;
    private ColorRect _bannerCloth = null!;
    private Label _bannerClothText = null!;
    private Label _bannerClothSize = null!;
    private HFlowContainer _bannerActions = null!;
    private Label _bannerBookingReason = null!;
    private Button _bannerMatchdayLink = null!;
    private BannerId? _justMadeBanner;
    private BannerId? _bannerBasedOn;
    private Button _copyBanner = null!;
    private Button _unlinkBanner = null!;
    private Button _makeBanner = null!;
    private OptionButton _bannerPicker = null!;
    private OptionButton _bannerFixture = null!;
    private Label _bannerRecord = null!;
    private Button _bookBanner = null!;
    private Button _bookFlag = null!;
    private Button _retireBanner = null!;
    private Button _restoreBanner = null!;
    private OptionButton _passportHolder = null!;
    private Label _passportSummary = null!;
    private ItemList _passportEntries = null!;
    private HFlowContainer _workshopStamps;
    private Label _passportBlank;
    private VBoxContainer _passportPlans;
    private Label _cultureError = null!;

    private void BuildTerraceCulture(VBoxContainer right)
    {
        var heading = _workshopHeading = new HBoxContainer { Name = "workshop-header", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        heading.AddThemeConstantOverride("separation", 16);
        right.AddChild(heading);
        var title = EditorialLabel(heading, BiographyText("WORKSHOP", "МАСТЕРСКАЯ"), 28, TerraceDesign.Text);
        title.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        var tabs = _workshopTabs = new TabContainer { Name = "workshop-tabs" };
        right.AddChild(tabs);
        var editor = WorkshopTab(tabs, "Stand designs", "tab-designs");
        BuildStandEditor(editor);
        title.AutowrapMode = TextServer.AutowrapMode.Off;
        title.VerticalAlignment = VerticalAlignment.Center;
        var bar = tabs.GetTabBar();
        bar.AddThemeFontOverride("font", _labelFont);
        bar.AddThemeFontSizeOverride("font_size", 17);
        foreach (var (slot, suffix) in new[] { ("tab_selected", "pressed"), ("tab_unselected", "normal"),
            ("tab_hovered", "hover"), ("tab_disabled", "disabled") })
        {
            StyleBox tabStyle = TerraceKitArt.Skin("tab_" + suffix, 5);
            tabStyle ??= TerraceDesign.WayfindingStyle(slot == "tab_selected" ? TerraceDesign.PanelPressed : TerraceDesign.Panel,
                TerraceDesign.Focus, 0, slot == "tab_selected" ? 3 : 0, 16, 5);
            tabStyle.ContentMarginLeft = tabStyle.ContentMarginRight = 16;
            bar.AddThemeStyleboxOverride(slot, tabStyle);
            TerracePresentation.UseStyle(tabs, slot, tabStyle);
        }
        foreach (var key in new[] { "font_selected_color", "font_unselected_color", "font_hovered_color" })
        {
            var ink = key == "font_selected_color" ? TerraceDesign.Focus : TerraceDesign.Text;
            bar.AddThemeColorOverride(key, ink);
            tabs.AddThemeColorOverride(key, ink);
        }
        void SetBench(long index)
        {
            TerracePresentation.UseStyle(tabs, "panel", PaperStyle(index == 0 ? TerraceDesign.Base : Sheet, TerraceDesign.Rule, 7, 7));
            // The galley already has its own masthead. A second department
            // title was pushing the price button off the 125% editing page.
            heading.Visible = index is not (0 or 3);
            if (index == 2 && _passportEntries != null && _world != null) ShowPassport();
            title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            title.AddThemeColorOverride("font_color", index == 0 ? TerraceDesign.Muted : Ink);
            if (_workspaces.GetValueOrDefault(Workspace.Culture)?.Visible == true) ApplyWorkspaceSurface(index != 0);
        }
        tabs.TabChanged += SetBench;
        SetBench(0);
        BuildBannerArchive(WorkshopTab(tabs, "Banners", "tab-banners"));
        var passports = WorkshopTab(tabs, "Passports", "tab-passports");
        _passportHolder = CultureSelect(passports, WorkshopUi("passport-holder"));
        _passportHolder.ItemSelected += _ => ShowPassport();
        var folio = new HBoxContainer { Name = "passport-spread" };
        passports.AddChild(folio);
        var file = DocumentSurface(folio, "document", Sheet, 1, 21, 17);
        var passportHead = Columns(file, 8);
        var stamp = new TextureRect { Name = "passport-club", CustomMinimumSize = new Vector2(56, 56),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
        passportHead.AddChild(stamp);
        _passportClub = stamp;
        var attendance = BoldLabel(passportHead, BiographyText("ATTENDANCE RECORD", "ПАСПОРТ ПОСЕЩЕНИЙ"), 24, Burgundy);
        attendance.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        attendance.VerticalAlignment = VerticalAlignment.Center;
        attendance.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Rule(file, Ink, 2);
        _passportSummary = EditorialLabel(file, "", 25, Ink);
        var visas = DocumentSurface(folio, "ticket", new Color("dbccb0"), 1.65f, 19, 16);
        BoldLabel(visas, BiographyText("RECENT MATCH STAMPS", "ПОСЛЕДНИЕ МАТЧИ"), 18, Burgundy);
        _workshopStamps = new HFlowContainer { Name = "passport-recent-stamps" };
        visas.AddChild(_workshopStamps);
        _passportBlank = OverviewLabel(visas, BiographyText("A stamp is added after recorded attendance. Buying a ticket reserves a place.",
            "Штамп появится после посещения матча. Покупка билета только бронирует место."), 19, Ink);
        _passportEntries = NewList(142);
        _passportEntries.Name = "passport-journeys";
        passports.AddChild(_passportEntries);
        _passportPlans = ColumnBody(passports);
        _passportPlans.Name = "workshop-upcoming";
        BuildFanzineTab(tabs);
        var chants = AddDetailTab(tabs, "Atmosphere");
        tabs.SetTabTitle(tabs.GetTabIdxFromControl(chants), ChantUi("heading"));
        BuildChantSection(chants);
        _cultureError = NewErrorLabel(right);
    }

    private Label _printPitch;
    private Action<bool> _expandDraft;
    private static VBoxContainer DraftWell(VBoxContainer parent, string name, int minHeight)
    {
        var scroll = new ScrollContainer
        {
            Name = name, FollowFocus = true, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, minHeight),
            MouseForcePassScrollEvents = false
        };
        parent.AddChild(scroll);
        return ColumnBody(scroll);
    }

    // Godot follows a focus target in every ancestor scroll before the innermost
    // drawer can reveal it. While editing, follow the drawer as a unit on the page.
    private void RouteWorkbenchFocus(Control bench, Control strip, params VBoxContainer[] drawers)
    {
        var viewport = GetViewport();
        var following = false;
        var canvas = _designCanvas;
        async void RevealBench()
        {
            // The first stroke changes the order strip's minimum height on the next layout.
            var tree = GetTree();
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (!following || !IsInstanceValid(canvas) || !canvas.HasFocus() || canvas.InGesture
                || !bench.IsVisibleInTree()) return;
            _campaignScroll.EnsureControlVisible(bench.Size.Y + strip.Size.Y <= _campaignScroll.Size.Y
                ? bench : canvas);
        }
        canvas.PointerReleased += RevealBench;
        void Follow(Control field)
        {
            if (!following || field is null || !_campaignScroll.IsAncestorOf(field)) return;
            if (field == canvas)
            {
                RevealBench();
                return;
            }
            foreach (var drawer in drawers)
            {
                if (!drawer.IsAncestorOf(field)) continue;
                field = drawer.GetParent<ScrollContainer>();
                break;
            }
            _campaignScroll.EnsureControlVisible(field);
            if (!bench.GetParent().IsAncestorOf(field) || strip.IsAncestorOf(field)) return;
            var covered = _campaignScroll.GlobalPosition.Y + strip.Size.Y + 4 - field.GlobalPosition.Y;
            if (covered > 0) _campaignScroll.ScrollVertical -= Mathf.CeilToInt(covered);
        }
        var onFocus = Callable.From<Control>(Follow);
        void Sync()
        {
            if (following == bench.IsVisibleInTree()) return;
            if (!following && !_campaignScroll.FollowFocus) return;
            following = !following;
            _campaignScroll.FollowFocus = !following;
        }
        void Attach()
        {
            if (!viewport.IsConnected(Viewport.SignalName.GuiFocusChanged, onFocus))
                viewport.Connect(Viewport.SignalName.GuiFocusChanged, onFocus);
            Sync();
        }
        // The reading desk temporarily reparents the editor when changing pages.
        bench.TreeEntered += Attach;
        bench.VisibilityChanged += Sync;
        bench.TreeExiting += () =>
        {
            if (viewport.IsConnected(Viewport.SignalName.GuiFocusChanged, onFocus))
                viewport.Disconnect(Viewport.SignalName.GuiFocusChanged, onFocus);
            if (following) _campaignScroll.FollowFocus = true;
            following = false;
        };
        if (bench.IsInsideTree()) Attach();
    }

    private void BuildStandEditor(VBoxContainer section)
    {
        // A print shop has one job strip shared between the drawing and its stage.
        // Expanding the sector changes the view only. Both surfaces stay bound to the same draft.
        section.AddThemeConstantOverride("separation", 6);
        var binding = new Control { Name = "design-order-space", MouseFilter = MouseFilterEnum.Ignore };
        section.AddChild(binding);
        var order = new HBoxContainer { Name = "design-order-line", Theme = _campaignFrame };
        order.AddThemeConstantOverride("separation", 6);
        var modes = new ButtonGroup();
        Button Mode(string name, string label)
        {
            var key = new Button { Name = name, Text = label, ToggleMode = true, ButtonGroup = modes,
                MouseDefaultCursorShape = CursorShape.PointingHand, CustomMinimumSize = new Vector2(106, 44) };
            StyleIndexEntry(key);
            order.AddChild(key);
            return key;
        }
        var sketch = Mode("design-view-sketch", BiographyText("Sketch", "Эскиз"));
        var live = Mode("design-view-stage", BiographyText("On the stand", "На секторе"));
        var estimate = Mode("design-view-estimate", BiographyText("Quote", "Смета"));
        var versions = _revisionJump = Mode("design-view-revisions", BiographyText("Revisions", "Версии"));
        versions.Hide();
        estimate.TooltipText = BiographyText("Holders, materials, budget and alignment", "Держатели, материалы, бюджет и выравнивание");
        versions.TooltipText = BiographyText("Compare saved revisions", "Сравнить сохранённые версии");
        sketch.SetPressedNoSignal(true);
        var bench = new HBoxContainer { Name = "design-bench", SizeFlagsHorizontal = SizeFlags.ExpandFill, Theme = _campaignFrame };
        bench.AddThemeConstantOverride("separation", 6);
        section.AddChild(bench);
        var stack = DocumentSurface(bench, "panel_dark", TerraceDesign.Panel, .57f, 7, 8);
        var board = DocumentSurface(bench, "panel_raised", TerraceDesign.Panel, 3.25f, 8, 7);
        board.GetParent<Control>().Name = "design-drawing-area";
        var projection = DocumentSurface(bench, "panel_dark", TerraceDesign.Panel, .89f, 6, 7);
        stack.GetParent<Control>().CustomMinimumSize = new Vector2(298, 0);
        projection.GetParent<Control>().CustomMinimumSize = new Vector2(339, 0);
        foreach (var panel in new[] { board, projection })
            panel.AddThemeConstantOverride("separation", 4);
        var production = new HBoxContainer { Name = "design-production", SizeFlagsHorizontal = SizeFlags.ExpandFill, Theme = _campaignFrame };
        production.AddThemeConstantOverride("separation", 6);
        BenchHeading(stack, "01", WorkshopUi("layers"));
        var starter = Columns(stack, 5);
        _stencilLanguage = new OptionButton { Name = "print-language", AccessibilityName = BiographyText("Print language", "Язык надписи") };
        _stencilLanguage.AddItem("RU");
        _stencilLanguage.AddItem("EN");
        _stencilLanguage.Select(_russian ? 0 : 1);
        starter.AddChild(_stencilLanguage);
        _printStarter = AddButton(starter, BiographyText("One city · stencil", "«Один город»"), InsertClubPrint);
        _printStarter.TooltipText = BiographyText("Insert four editable stencil layers", "Положить четыре редактируемых слоя трафарета");
        _printStarter.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _printStarter.Name = "design-club-print";
        _printStarter.AddThemeFontOverride("font", _labelFont);
        _printStarter.AddThemeFontSizeOverride("font_size", 18);
        _draftSummary = BoldLabel(order, string.Empty, 18, TerraceDesign.Text);
        _draftSummary.VerticalAlignment = VerticalAlignment.Center;
        _draftSummary.AddThemeFontOverride("font", _figureFont);
        _draftSummary.AddThemeFontSizeOverride("font_size", 17);
        _draftSummary.Name = "design-order-summary";
        _draftSummary.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _draftSummary.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _draftSummary.MouseFilter = MouseFilterEnum.Pass;
        var tools = new HFlowContainer { Name = "design-tools" };
        tools.AddThemeConstantOverride("h_separation", 3);
        var extras = new FoldableContainer { Name = "design-technical-drawer", Folded = true,
            Title = BiographyText("Registration and print size", "Оси и размеры печати") };
        var registration = ColumnBody(extras);
        var job = DocumentSurface(production, "panel_dark", TerraceDesign.Panel, 1, 12, 9);
        var files = DocumentSurface(production, "panel_raised", TerraceDesign.Panel, 1, 12, 9);
        var groupTools = DocumentSurface(production, "panel_dark", TerraceDesign.Panel, 1.15f, 12, 9);
        var header = new HFlowContainer { Name = "design-drawing-tools" };
        board.AddChild(header);
        _designSector = CultureSelect(header, WorkshopUi("sector"));
        _designSector.Name = "design-sector";
        _designSector.ClipText = true;
        _designSector.FitToLongestItem = false;
        _designSector.CustomMinimumSize = new Vector2(248, 44);
        _designSector.AddThemeFontSizeOverride("font_size", 18);
        _designSector.AccessibilityName = WorkshopUi("sector");
        ((HBoxContainer)_designSector.GetParent()).GetChild<Label>(0).AddThemeColorOverride("font_color", TerracePlanView.Stock);
        Fill(_designSector, StandDesignCatalog.PilotSectors.Select(sector => (SectorShortName(sector), sector.Id)), StandDesignCatalog.LowerBlock);
        foreach (var sector in StandDesignCatalog.PilotSectors.Select((value, index) => (value, index)))
            _designSector.GetPopup().SetItemTooltip(sector.index, WorkshopSector(sector.value));
        _designSector.ItemSelected += _ => ShowDesign();
        _designBoardSector = AddButton(header, string.Empty, () => { });
        _designBoardSector.Name = "design-surface-view";
        _designBoardSector.ToggleMode = true;
        _designBoardSector.AddThemeFontSizeOverride("font_size", 17);
        var format = StandPrintFormat.Workshop;
        var measurements = OverviewLabel(registration, BiographyText(
            string.Create(UiCulture, $"CANVAS  {format.CanvasWidthM:0.0} × {format.CanvasHeightM:0.0} m     /     PRINT  {format.WidthMm / 1000} × {format.HeightMm / 1000} m     /     BLEED  {format.BleedMm / 10} cm"),
            string.Create(UiCulture, $"ХОЛСТ  {format.CanvasWidthM:0.0} × {format.CanvasHeightM:0.0} м     /     ПЕЧАТЬ  {format.WidthMm / 1000} × {format.HeightMm / 1000} м     /     ВЫЛЕТ  {format.BleedMm / 10} см")), 18, TerraceDesign.Text);
        measurements.Name = "design-physical-size";
        measurements.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _printPitch = OverviewLabel(registration, "", 18, TerracePlanView.Stock);
        _printPitch.Name = "design-print-pitch";
        measurements.AddThemeFontOverride("font", _figureFont);
        measurements.AddThemeFontSizeOverride("font_size", 16);
        BuildDesignCanvas(board);
        var worktop = new HBoxContainer { Name = "design-worktop" };
        board.AddChild(worktop);
        board.MoveChild(worktop, _designCanvas.GetIndex());
        _designCanvas.Reparent(worktop, false);
        _designCanvas.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var grid = AddButton(header, BiographyText("Grid", "Сетка"), () => { });
        grid.Name = "design-grid";
        grid.ToggleMode = true;
        grid.Toggled += value => _designCanvas.SetGrid(value);
        _designBoardSector.Toggled += enabled =>
        {
            _designCanvas.ViewSeats(enabled);
            grid.Disabled = enabled;
            DescribeSurface(DesignSector());
            ShowCanvasStatus(DesignSector());
        };
        var zoom = new OptionButton { Name = "design-zoom", AccessibilityName = BiographyText("Canvas zoom", "Масштаб холста") };
        var zoomStops = new[] { 100, 80, 60, 125, 150, 200, 300 };
        foreach (var percent in zoomStops) zoom.AddItem($"{percent}%", percent);
        zoom.TooltipText = BiographyText(
            "Zoom with + and − or Ctrl / Cmd + wheel. Pan with the middle button or Alt + arrows. 0 fits the sheet.",
            "Масштаб — клавиши + и − или Ctrl / Cmd и колесо. Сдвиг — средняя кнопка или Alt и стрелки. 0 — весь лист.");
        _designCanvas.TooltipText = zoom.TooltipText;
        _designCanvas.Metres = BiographyText("m","м");
        _designCanvas.ZoomStep = step =>
        {
            var current = zoom.GetSelectedId();
            var value = step == 0 ? 100 : step > 0 ? zoomStops.Where(z => z > current).DefaultIfEmpty(current).Min()
                : zoomStops.Where(z => z < current).DefaultIfEmpty(current).Max();
            zoom.Select(zoom.GetItemIndex(value));
            _designCanvas.SetZoom(value / 100f);
        };
        zoom.ItemSelected += index => _designCanvas.SetZoom(zoom.GetItemId((int)index) / 100f);
        header.AddChild(zoom);
        BuildSketchEntrance(header);
        var guides = new HFlowContainer();
        registration.AddChild(guides);
        var marks = new CheckButton { Text = BiographyText("Guides", "Оси"), Name = "design-guides" };
        guides.AddChild(marks);
        marks.TooltipText = BiographyText("Centre and thirds · excluded from the print", "Центр и трети · не печатаются");
        marks.Toggled += value => _designCanvas.SetRegistration(value);
        AddPlacementControls(guides);
        var proofExtras = BuildOppositeTerrace(projection);
        var supplies = DraftWell(projection, "design-supply-scroll", 130);
        supplies.AddThemeConstantOverride("separation", 5);
        var materialHead = Columns(supplies);
        var swatchTitle = BoldLabel(materialHead, BiographyText("MATERIAL", "МАТЕРИАЛ"), 21, TerraceDesign.Text);
        swatchTitle.AddThemeFontOverride("font", _displayFont);
        // Keep the label intact. At large type the flow must wrap the control
        // as a whole instead of stretching every tool to a column of letters.
        swatchTitle.AutowrapMode = TextServer.AutowrapMode.Off;
        swatchTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        swatchTitle.VerticalAlignment = VerticalAlignment.Center;
        BuildSwatches(supplies);
        BuildLetteringProof(supplies);
        int SupplyHeight(bool opened) => opened || GetViewportRect().Size.Y < 900 ? 116 : 130;
        int PreviewHeight(bool opened) => opened ? 385 : GetViewportRect().Size.Y < 900 ? 252 : 340;
        void FitSupplyDrawer(bool opened)
        {
            // At large UI scale the inspector can push this column below the fold.
            // Keep the cloth samples scrollable while reserving the study controls.
            var well = supplies.GetParent<ScrollContainer>();
            well.CustomMinimumSize = new Vector2(0, SupplyHeight(opened));
            well.SizeFlagsVertical = !opened && GetViewportRect().Size.Y < 900
                ? SizeFlags.Fill : SizeFlags.ExpandFill;
        }
        // The large workbench borrows the same material selector and full-screen
        // inspection button. Returning to the stand restores both to the proof rack.
        var enlarged = false;
        var inspect = (Button)projection.FindChild("design-inspect", true, false);
        var cameraBar = inspect.GetParent<Control>();
        var paper = projection.GetParent<Control>();
        var originalPosition = materialHead.GetIndex();
        void ArrangeSheet(bool stage)
        {
            var wide = enlarged && !stage;
            if (wide != (materialHead.GetParent() == header))
            {
                if (wide)
                {
                    materialHead.Reparent(header, false);
                    inspect.Reparent(header, false);
                }
                else
                {
                    inspect.Reparent(cameraBar, false);
                    materialHead.Reparent(supplies, false);
                    supplies.MoveChild(materialHead, stage ? originalPosition + 1 : originalPosition);
                }
            }
            paper.Visible = !wide;
        }
        void SetStage(bool opened)
        {
            _campaignScroll.ScrollVertical = 0;
            if (board.GetParent<Control>().Visible == !opened) return;
            var well = supplies.GetParent<ScrollContainer>();
            FitSupplyDrawer(opened);
            supplies.MoveChild(proofExtras, opened ? 0 : supplies.GetChildCount() - 1);
            well.ScrollVertical = 0;
            board.GetParent<Control>().Visible = !opened;
            ArrangeSheet(opened);
            FitWorkbench();
            stack.GetParent<Control>().SizeFlagsHorizontal = opened ? SizeFlags.Fill : SizeFlags.ExpandFill;
            _sectionProof.CustomMinimumSize = new Vector2(0, PreviewHeight(opened));
            proofExtras.Folded = !opened;
        }
        live.Pressed += () => SetStage(true);
        sketch.Pressed += () => SetStage(false);
        BenchHeading(job, "03", BiographyText("Holders","Держатели"));
        _workshopTreasury = OverviewLabel(job, string.Empty, 18, TerraceDesign.Text);
        _workshopTreasury.Name = "design-treasury";
        _workshopCutPrice = BoldLabel(job, string.Empty, 26, TerraceDesign.Focus);
        _workshopCutPrice.Name = "workshop-cut-price";
        _workshopHolders = OverviewLabel(job, string.Empty, 19, TerraceDesign.Text);
        _workshopHolders.Name = "workshop-holder-roll";
        _crewFaces = new HFlowContainer { Name = "workshop-crew-faces" };
        _crewFaces.AddThemeConstantOverride("h_separation", 6);
        job.AddChild(_crewFaces);
        _workshopHolderNames = OverviewLabel(job, string.Empty, 17, TerraceDesign.Muted);
        _workshopHolderNames.Name = "workshop-holder-names";
        _workshopStocks = OverviewLabel(files, string.Empty, 18, TerraceDesign.Text);
        _workshopStocks.Name = "workshop-materials";
        BuildMaterialComparison(supplies);
        supplies.AddChild(proofExtras);
        BenchHeading(files, "04", BiographyText("Project funds","Смета проекта"));
        files.MoveChild(_workshopStocks, files.GetChildCount() - 1);
        _workshopCutPrice.Reparent(files, false);
        _cutStrip = new Control { Name = "workshop-stock-lengths", CustomMinimumSize = new Vector2(0, 29),
            MouseFilter = MouseFilterEnum.Pass };
        files.AddChild(_cutStrip);
        _cutStrip.Draw += DrawCutStrip;
        _workshopTreasury.Reparent(files, false);
        _workshopTreasury.AddThemeFontOverride("font", _figureFont);
        _workshopTreasury.AddThemeFontSizeOverride("font_size", 17);
        _workshopCutPrice.AddThemeFontOverride("font", _displayFont);
        _workshopMeter = new ProgressBar
        {
            Name = "design-crew-meter", ShowPercentage = false, CustomMinimumSize = new Vector2(0, 10),
            MouseFilter = MouseFilterEnum.Ignore
        };
        job.AddChild(_workshopMeter);
        job.MoveChild(_workshopMeter, _workshopHolders.GetIndex() + 1);
        _workshopHolders.AddThemeFontOverride("font", _labelFont);
        _crewWarning = OverviewLabel(job, string.Empty, 17, TerraceDesign.Warning);
        _prepWindow = OverviewLabel(job, string.Empty, 18, TerraceDesign.Text);
        _prepWindow.Name = "workshop-order-window";
        BuildRunStudy(projection);
        BuildSectorStudy(job);
        var projects = Columns(job,6);
        BuildProjectEntry(projects);
        BuildGoodsEntry(projects);
        _designName = DraftText(order, WorkshopUi("design-name"), StandDesignCatalog.MaximumNameLength, ShowDesign);
        _designName.Name = "design-name-input";
        _designName.CustomMinimumSize = new Vector2(208, 44);
        _designName.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _designName.SizeFlagsStretchRatio = .42f;
        order.MoveChild(_designName, 4);
        _designAuthor = new OptionButton { Name="design-author", ClipText=true, FitToLongestItem=false,
            CustomMinimumSize=new Vector2(192,44), AccessibilityName=BiographyText("Original artist","Автор оригинала"),
            TooltipText=BiographyText("Credit the group or a current member on the first edition. Later revisions keep this credit.",
                "Укажите группу или участника как автора оригинала. Подпись сохранится при следующих правках.") };
        _designAuthor.AddThemeFontSizeOverride("font_size",18);
        order.AddChild(_designAuthor);
        order.MoveChild(_designAuthor,5);
        _designAuthor.ItemSelected += _ => ShowDesign();
        _designName.AddThemeColorOverride("font_color", TerraceDesign.Text);
        _designName.AddThemeColorOverride("font_uneditable_color", TerraceDesign.Muted);
        _designName.AddThemeColorOverride("font_placeholder_color", TerraceDesign.Muted);
        foreach (var style in new[] { "normal", "read_only" })
            TerracePresentation.UseStyle(_designName, style, TerraceDesign.FlatStyle(TerraceDesign.Base, TerraceDesign.Rule, 9, 6));
        _designName.AccessibilityName = WorkshopUi("design-name");
        _saveDesign = AddButton(order, WorkshopUi("save-design"), SaveDesign);
        _saveDesign.Name = "design-save";
        StylePrimaryAdvance(_saveDesign);
        _designReview = AddButton(order, string.Empty, ReviewSavedStand);
        _designReview.Name = "workshop-review-saved-design";
        _designReview.CustomMinimumSize = new Vector2(236, 44);
        StylePrimaryAdvance(_designReview);
        _designReview.AddThemeFontSizeOverride("font_size", 18);
        _saveDesign.AddThemeFontSizeOverride("font_size", 18);
        _saveDesign.SizeFlagsHorizontal = _designReview.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        _designReview.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var calculation = new FoldableContainer { Title = BiographyText("Calculation and timing", "Расчёт и сроки"), Folded = true };
        job.AddChild(calculation);
        var calculationBody = DocumentSurface(calculation, "receipt", Sheet, 1, 9, 8);
        _designQuote = CultureLabel(calculationBody);
        _designRecord = CultureLabel(job);
        _designRecord.AddThemeColorOverride("font_color", TerraceDesign.Muted);
        _designQuote.AddThemeColorOverride("font_color", Ink);
        Rule(job, RuleInk, 1);
        _designPicker = CultureSelect(stack, WorkshopUi("saved-design"), stacked: true);
        _designPicker.ClipText = true;
        _designPicker.FitToLongestItem = false;
        _designPicker.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _designPicker.ItemSelected += _ => LoadDesign(DraftField(_designPicker));
        _designPicker.GetParent<Control>().GetChild<Label>(0).Hide();
        _designPicker.TooltipText = WorkshopUi("saved-design");
        BuildDraftRecovery(stack);
        _designLayerList = NewList(162);
        _designLayerList.FixedIconSize = new Vector2I(74, 32);
        _designLayerList.Name = "design-layers";
        TerracePresentation.UseStyle(_designLayerList, "panel", TerraceDesign.FlatStyle(TerraceDesign.Base, TerraceDesign.Rule, 5, 4));
        _designLayerList.AddThemeColorOverride("font_color", TerraceDesign.Text);
        _designLayerList.AddThemeColorOverride("font_selected_color", TerraceDesign.Base);
        _designLayerList.AddThemeConstantOverride("v_separation", 7);
        foreach (var state in new[] { "selected", "selected_focus" })
            TerracePresentation.UseStyle(_designLayerList, state, TerraceDesign.FlatStyle(TerraceDesign.Focus, TerraceDesign.Focus, 2, 2));
        stack.AddChild(_designLayerList);
        stack.AddChild(tools);
        var actions = new HBoxContainer { Name = "design-transforms" };
        actions.AddThemeConstantOverride("separation", 3);
        stack.AddChild(actions);
        var rack = DraftWell(stack, "design-rack-scroll", 104);
        BenchHeading(rack, "02", BiographyText("Stencils", "Трафареты"));
        BuildStencilRack(rack);
        BuildMotifRack(rack);
        BenchHeading(groupTools, "05", BiographyText("Arrange a set", "Набор и выравнивание"));
        BuildLayerAlignment(groupTools);
        BuildLinkedCuts(groupTools);
        _designLayerList.ItemSelected += index => SelectLayer((int)index);
        BindLayerDrag(_designLayerList);
        _revisionComparisonHost = new VBoxContainer { Name = "workshop-print-comparison" };
        section.AddChild(_revisionComparisonHost);
        section.AddChild(production);
        var detail = DraftWell(board, "design-detail-scroll", 124);
        detail.Theme = _campaignFrame;
        var settings = Columns(board, 8);
        board.MoveChild(settings, detail.GetParent().GetIndex());
        _designInspectorTitle = EditorialLabel(settings, WorkshopUi("inspector-new"), 25, TerraceDesign.Focus);
        _designInspectorTitle.Name = "design-inspector-title";
        _designInspectorTitle.AddThemeFontOverride("font", _displayFont);
        _designInspectorTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        BuildLayerName(settings);

        var element = new HFlowContainer();
        element.AddThemeConstantOverride("h_separation", 12);
        element.AddThemeConstantOverride("v_separation", 7);
        detail.AddChild(element);
        _elementKind = CultureEnum<DesignElementKind>(element, WorkshopUi("element"), WorkshopKind);
        _elementKind.Name = "design-element-kind";
        _elementKind.ItemSelected += _ =>
        {
            SelectMaterials(DraftField(_elementMaterial));
            ApplyLayerForm("kind");
        };
        _elementMaterial = CultureSelect(materialHead, WorkshopUi("material"));
        _elementMaterial.Name = "design-material-choice";
        _elementMaterial.GetParent<Control>().GetChild<Label>(0).Hide();
        _elementColour = CultureEnum<DesignColour>(element, WorkshopUi("colour"), WorkshopColour);
        _elementColour.Name = "design-ink";
        _elementAccent = CultureSelect(element, WorkshopUi("second-colour"));
        Fill(_elementAccent, new[] { (WorkshopUi("none"), string.Empty) }.Concat(Enum.GetValues<DesignColour>().Select(colour => (WorkshopColour(colour), colour.ToString()))), string.Empty);
        foreach (var picker in new[] { _elementColour, _elementAccent })
            for (int i = 0; i < picker.ItemCount; ++i)
            {
                if (!Enum.TryParse<DesignColour>(picker.GetItemMetadata(i).AsString(), out var dye)) continue;
                using var stamp = Image.CreateEmpty(20, 18, false, Image.Format.Rgba8);
                var ink = CultureCellColour(StandDesignGeometry.Code(dye));
                stamp.Fill(new Color("989383"));
                stamp.FillRect(new Rect2I(1, 1, 18, 16), ink);
                stamp.FillRect(new Rect2I(2, 1, 3, 16), ink.Lightened(.11f));
                stamp.FillRect(new Rect2I(9, 1, 1, 16), ink.Darkened(.22f));
                picker.SetItemIcon(i, ImageTexture.CreateFromImage(stamp));
            }
        _elementShape = CultureEnum<DesignShape>(element, WorkshopUi("shape"), WorkshopShape);
        _elementLetters = DraftText(element, WorkshopUi("element-text"), StandDesignGeometry.MaximumTextLength);
        _elementLetters.Name = "design-lettering";
        _elementLetters.CustomMinimumSize = new Vector2(182, 44);
        _elementLetters.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        BuildLetterFaces(element);
        var limit=_letteringLimit=OverviewLabel(detail,"",18,TerraceDesign.Focus);
        limit.Name="design-text-limit";
        limit.Hide();
        var lettering=_elementLetters;
        void ShowLimit(bool rejected)
        {
            limit.Visible=lettering.Visible && (rejected || lettering.Text.Length>StandDesignGeometry.MaximumTextLength);
            if (!limit.Visible) return;
            limit.Text=rejected
                ? BiographyText("Only 48 characters fit. Check the end of the line.",
                    "В поле помещается 48 знаков. Проверьте конец строки.")
                : BiographyText($"Print cells needed · {lettering.Text.Length} of 48. Shorten this line.",
                    $"Нужно ячеек · {lettering.Text.Length} из 48. Сократите строку.");
        }
        ulong? rejectedAt=null;
        lettering.TextChangeRejected += _ => { rejectedAt=Engine.GetProcessFrames(); ShowLimit(true); };
        lettering.TextChanged += _ => ShowLimit(rejectedAt==Engine.GetProcessFrames());
        lettering.VisibilityChanged += () => ShowLimit(false);
        var coordinates = new HFlowContainer();
        coordinates.AddThemeConstantOverride("h_separation", 6);
        var geometry = new FoldableContainer { Name = "design-cut-measures", Folded = true, Title = BiographyText("Exact position and size", "Точное положение и размер") };
        geometry.AddChild(coordinates);
        detail.AddChild(geometry);
        _elementRow = CultureNumber(coordinates, WorkshopUi("row"), 1, 6, 1);
        _elementColumn = CultureNumber(coordinates, WorkshopUi("column"), 1, 16, 1);
        _elementWidth = CultureNumber(coordinates, WorkshopUi("width"), 1, 16, 3);
        _elementHeight = CultureNumber(coordinates, WorkshopUi("height"), 1, 6, 1);
        foreach (var measure in new[] { _elementRow, _elementColumn, _elementWidth, _elementHeight })
        {
            measure.GetLineEdit().AddThemeConstantOverride("minimum_character_width", 2);
            measure.GetParent().GetChild<Label>(0).AddThemeFontSizeOverride("font_size", 18);
        }

        foreach (var field in new[] { _elementMaterial, _elementColour, _elementAccent, _elementShape })
            field.ItemSelected += _ => ApplyLayerForm(field.Name.ToString());
        foreach (var field in new[] { _elementRow, _elementColumn, _elementWidth, _elementHeight })
            field.ValueChanged += _ => ApplyLayerForm(field.Name.ToString());
        _elementLetters.TextChanged += _ => ApplyLayerForm("text");
        BuildStandTransforms(actions);
        _turnStandLayer.Text = "90°";
        _turnStandLayer.AccessibilityName = BiographyText("Turn 90°", "Повернуть на 90°");
        _standLayerOpacity.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _standLayerOpacity.CustomMinimumSize = new Vector2(108, 40);
        _standLayerOpacity.FitToLongestItem = false;
        _standLayerOpacity.ClipText = true;
        _layerVisibility.CustomMinimumSize = new Vector2(44, 40);
        StyleWorkshopTool(_layerVisibility);
        _visibleCut = WorkshopGlyph("M2 12Q12 -3 22 12Q12 27 2 12ZM9 12A3 3 0 1 1 15 12A3 3 0 1 1 9 12");
        _hiddenCut = WorkshopGlyph("M3 3L21 21M3 10L2 12Q8 21 15 18M9 5Q17 4 22 12L19 15");
        _addLayer = AddButton(settings, WorkshopUi("add-layer"), () => EditLayer(add: true));
        _addLayer.Name = "design-layer-add";
        PrimaryStyle(_addLayer);
        _replaceLayer = AddButton(coordinates, WorkshopUi("replace-layer"), () => EditLayer(add: false));
        detail.AddChild(extras);
        var palettes = BuildInkPresets(detail);
        _lowerLayer = AddButton(actions, WorkshopUi("layer-down"), () => MoveLayer(-1));
        _raiseLayer = AddButton(actions, WorkshopUi("layer-up"), () => MoveLayer(1));
        _removeLayer = AddButton(actions, WorkshopUi("remove-layer"), RemoveLayer);
        _lowerLayer.Name = "design-layer-lower";
        _raiseLayer.Name = "design-layer-raise";
        _removeLayer.Name = "design-layer-remove";
        _removeLayer.ThemeTypeVariation = "TerraceDestructive";
        _duplicateLayer = AddButton(actions, WorkshopUi("duplicate"), DuplicateLayer);
        _duplicateLayer.Name = "design-layer-duplicate";
        _undoLayer = AddButton(actions, WorkshopUi("undo"), () => StepLayerHistory(_layerUndo, _layerRedo));
        _undoLayer.Name = "design-layer-undo";
        _redoLayer = AddButton(actions, WorkshopUi("redo"), () => StepLayerHistory(_layerRedo, _layerUndo));
        _redoLayer.Name = "design-layer-redo";
        // The toolbar owns the original commands so state and accessibility stay in sync.
        void Mount(Button button, string path)
        {
            button.Reparent(tools, false);
            button.AccessibilityName = button.Text;
            button.TooltipText = button.Text;
            button.Text = string.Empty;
            button.ThemeTypeVariation = "";
            button.CustomMinimumSize = new Vector2(44, 44);
            StyleWorkshopTool(button);
            button.Icon = WorkshopGlyph(path);
        }
        Mount(_undoLayer, "M9 5L3 11 9 17M3 11H15Q21 11 21 19");
        Mount(_redoLayer, "M15 5L21 11 15 17M21 11H9Q3 11 3 19");
        Mount(_duplicateLayer, "M9 9H21V21H9ZM5 15H3V3H15V5");
        Mount(_raiseLayer, "M5 10L12 3 19 10M12 3V20");
        Mount(_lowerLayer, "M5 14L12 21 19 14M12 21V4");
        Mount(_removeLayer, "M4 6H20M9 6V3H15V6M6 6L7 21H17L18 6M10 10V17M14 10V17");
        _turnStandLayer.TooltipText = _turnStandLayer.AccessibilityName;
        foreach (var command in new Button[] { _undoLayer,_redoLayer,_duplicateLayer,_raiseLayer,_lowerLayer,
            _removeLayer,_layerVisibility,_turnStandLayer,_standLayerOpacity }) BindLayerHelp(command);
        void FitWorkbench()
        {
            // One local selector shares the department rail. The paper keeps its
            // physical aspect and a usable inspector below the artwork.
            // Every drawer scrolls independently without changing the printable area.
            var space = Mathf.Clamp(GetViewportRect().Size.Y - 282f, 541f, 940f);
            var reviewing = !board.GetParent<Control>().Visible;
            // Keep the inspection window independent when it temporarily borrows the projection.
            if (_sectionProof.GetParent() == projection)
                _sectionProof.CustomMinimumSize = new Vector2(0, PreviewHeight(reviewing));
            var sheetHeight = enlarged && !reviewing
                ? Mathf.Round(space * .76f)
                : Mathf.Min(Mathf.Round(space * .60f), space - 256f);
            FitSupplyDrawer(reviewing);
            bench.CustomMinimumSize = new Vector2(0, space);
            worktop.CustomMinimumSize = new Vector2(0, sheetHeight);
            _designCanvas.SizeFlagsVertical = SizeFlags.Fill;
            _designLayerList.CustomMinimumSize = new Vector2(0, Mathf.Round(space * .30f));
            if (!_designLayerList.Visible && stack.GetNodeOrNull<Control>("design-template-rack") is { } sheets)
                sheets.CustomMinimumSize = _designLayerList.CustomMinimumSize;
        }
        _expandDraft = value =>
        {
            enlarged = value;
            ArrangeSheet(!board.GetParent<Control>().Visible);
            FitWorkbench();
        };
        FitWorkbench();
        section.Resized += FitWorkbench;
        var strip = PinWorkOrder(section, binding, order, production, sketch, live, estimate, versions);
        RouteWorkbenchFocus(bench, strip, rack, detail, supplies);
        foreach (var drawer in new[] { geometry, extras, palettes, proofExtras })
            TerracePresentation.UseStyle(drawer, "panel", TerraceDesign.FlatStyle(TerraceDesign.Panel, TerraceDesign.Rule, 9, 6, 0));
        RevealWorkshopTools(detail, geometry, extras, palettes);
        RevealWorkshopTools(supplies, _materialComparison, proofExtras);
        SelectMaterials(string.Empty);
    }

    private Texture2D _visibleCut, _hiddenCut;

    private static Texture2D WorkshopGlyph(string path)
    {
        using var image = new Image();
        var svg = $"<svg xmlns='http://www.w3.org/2000/svg' width='26' height='26' viewBox='0 0 24 24'><path fill='none' stroke='#eeeae2' stroke-width='1.8' stroke-linejoin='round' stroke-linecap='round' d='{path}'/></svg>";
        return image.LoadSvgFromString(svg) == Error.Ok ? ImageTexture.CreateFromImage(image) : null;
    }

    private static void StyleWorkshopTool(Button button)
    {
        button.IconAlignment = HorizontalAlignment.Center;
        button.MouseDefaultCursorShape = CursorShape.PointingHand;
        foreach (var slot in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
        {
            if (TerraceKitArt.Skin("icon_" + (slot == "hover_pressed" ? "pressed" : slot), 4) is not { } style) continue;
            TerracePresentation.UseStyle(button, slot, style);
        }
        button.AddThemeColorOverride("icon_disabled_color", new Color(.86f,.86f,.82f,.62f));
        button.AddThemeColorOverride("icon_pressed_color", TerraceDesign.Focus);
    }

    private Button _printStarter;
    private OptionButton _stencilLanguage;

    // The sample is a set of ordinary editable cuts. It never replaces existing work
    // and goes through the same quote, persistence and order paths as hand-drawn art.
    private void InsertClubPrint()
    {
        if (_draftLayers.Count != 0 || DesignSector() is not { Columns: >= 12, Rows: >= 4 } sector) return;
        var ink = WorkshopClubInk();
        var first = _stencilLanguage.Selected == 0 ? "ОДИН ГОРОД" : "ONE CITY";
        var second = _stencilLanguage.Selected == 0 ? "ОДНА ТРИБУНА" : "ONE STAND";
        int top = (sector.Rows - 4) / 2;
        int width = sector.Columns;
        DesignElement Line(string text, int row, DesignColour colour) =>
            new(DesignElementKind.Text, row, (width - text.Length) / 2, 1, text.Length, colour, DesignMaterial.Cloth)
                { Text = text, LayerId = Guid.NewGuid() };
        RecordLayerEdit("add");
        _draftLayers.AddRange(new DesignElement[]
        {
            new(DesignElementKind.FabricBanner, top, 0, 2, width, DesignColour.White, DesignMaterial.Cloth) { LayerId = Guid.NewGuid() },
            new(DesignElementKind.FabricBanner, top + 2, 0, 2, width, ink, DesignMaterial.Cloth) { LayerId = Guid.NewGuid() },
            Line(first, top + 1, DesignColour.White), Line(second, top + 2, ink)
        });
        ReadLayer(_draftLayers.Count - 1);
        ShowDesign();
        _designCanvas.GrabFocus();
    }

    private ProgressBar _workshopMeter;
    private Label _crewWarning;

    private void BenchHeading(VBoxContainer board, string number, string title)
    {
        board.AddThemeConstantOverride("separation", 5);
        var bar = new HBoxContainer();
        board.AddChild(bar);
        PressBand(bar, number, true);
        var caption = OverviewLabel(bar, title.ToUpper(UiCulture), 23, TerraceDesign.Text);
        caption.AddThemeFontOverride("font", _displayFont);
        caption.VerticalAlignment = VerticalAlignment.Center;
        caption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Rule(board, TerraceDesign.Rule, 1);
    }

    private void BuildBannerArchive(VBoxContainer section)
    {
        var bench = new HBoxContainer { Name = "design-bench", SizeFlagsHorizontal = SizeFlags.ExpandFill, Theme = _campaignFrame };
        bench.AddThemeConstantOverride("separation", 20);
        section.AddChild(bench);
        var clothBoard = DocumentSurface(bench, "panel_dark", Ink, 1.2f, 18, 14);
        PrintPhoto(clothBoard.GetParent<Control>(), PhaseSixArt.Environment("workshop-threshold")
            ?? TerraceKitArt.Photo("material_wood"), .39f, .52f);
        var clothTitle = EditorialLabel(clothBoard, WorkshopUi("cloth").ToUpper(UiCulture), 29, Sheet);
        clothTitle.AddThemeFontOverride("font", _displayFont);
        clothBoard.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        _bannerCloth = new ColorRect { SizeFlagsHorizontal = SizeFlags.ShrinkCenter, ClipContents = true };
        _bannerCloth.Name = "banner-fabric";
        clothBoard.AddChild(_bannerCloth);
        var linen = TerraceKitArt.Photo("material_cloth");
        _bannerCloth.Draw += () =>
        {
            var fabric = _bannerCloth;
            var bounds = new Rect2(Vector2.Zero, fabric.Size);
            if (linen != null) fabric.DrawTextureRect(linen, bounds, false, new Color(1,1,1,.22f));
            var stitch = new Color("f5ead68c");
            for (float x = 5; x < bounds.Size.X - 5; x += 7)
                foreach (var y in new[] { 4f, bounds.Size.Y - 4f })
                    fabric.DrawLine(new Vector2(x,y), new Vector2(x+4,y), stitch);
            foreach (var x in new[] { 8f, bounds.Size.X - 8f })
                foreach (var y in new[] { 9f, bounds.Size.Y - 9f })
                {
                    fabric.DrawCircle(new Vector2(x,y), 3.8f, Sheet);
                    fabric.DrawCircle(new Vector2(x,y), 2f, Ink);
                }
        };
        _bannerCloth.Resized += _bannerCloth.QueueRedraw;
        _bannerClothText = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _bannerClothText.AddThemeFontOverride("font", _displayFont);
        _bannerClothText.AddThemeFontSizeOverride("font_size", 25);
        _bannerCloth.AddChild(_bannerClothText);
        _bannerClothText.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        clothBoard.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        _bannerClothSize = OverviewLabel(clothBoard, string.Empty, 20, Sheet);
        _bannerClothSize.Name = "banner-fit";
        _bannerClothSize.AddThemeFontOverride("font", _figureFont);

        var form = DocumentSurface(bench, "receipt", Sheet, 1.3f, 20, 13);
        var heading = new HBoxContainer();
        form.AddChild(heading);
        PressBand(heading, BiographyText("CUTTING ORDER", "ЗАКАЗ НА РАСКРОЙ"));
        _bannerFormat = new OptionButton
        {
            Name = "banner-format", AccessibilityName = BiographyText("Cloth format", "Формат полотна"),
            SizeFlagsHorizontal = SizeFlags.ExpandFill, FitToLongestItem = false, ClipText = true,
            CustomMinimumSize = new Vector2(192, 36)
        };
        heading.AddChild(_bannerFormat);
        foreach (var cut in BannerFormats)
            _bannerFormat.AddItem(BiographyText(cut.En, cut.Ru) +
                (cut.Width == 0 ? "" : $" · {cut.Width} × {cut.Height}" + BiographyText(" m", " м")));
        _bannerFormat.TooltipText = _bannerFormat.AccessibilityDescription = BiographyText(
            "Edit either dimension to cut a custom size. Hand flags use painted or sewn cloth. The flag preset replaces vinyl with painted cloth.",
            "Задайте свои размеры в полях ниже. Для флага нужна расписанная или шитая ткань. При выборе флага винил сменится на расписанную ткань.");
        _bannerFormat.ItemSelected += ChooseBannerFormat;
        var text = new HFlowContainer();
        form.AddChild(text);
        _bannerName = DraftText(text, WorkshopUi("banner-name"), BannerCatalog.MaximumNameLength, ShowBannerQuote);
        _bannerName.Name = "banner-name-input";
        _bannerName.CustomMinimumSize = new Vector2(252, 0);
        _bannerName.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _bannerSlogan = DraftText(text, WorkshopUi("banner-lettering"), BannerCatalog.MaximumSloganLength, ShowBannerQuote);
        _bannerSlogan.Name = "banner-lettering-input";
        _bannerSlogan.CustomMinimumSize = new Vector2(255, 0);
        _bannerSlogan.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var options = new HFlowContainer();
        options.AddThemeConstantOverride("h_separation", 11);
        options.AddThemeConstantOverride("v_separation", 6);
        form.AddChild(options);
        _bannerMaker = CultureSelect(options, WorkshopUi("maker"));
        _bannerMaterial = CultureEnum<BannerMaterial>(options, WorkshopUi("material"), WorkshopBannerMaterial);
        _bannerMaterial.Name = "banner-material";
        _bannerColour = CultureEnum<DesignColour>(options, WorkshopUi("fabric-colour"), WorkshopColour);
        _bannerTextColour = CultureEnum<DesignColour>(options, WorkshopUi("letter-colour"), WorkshopColour, DesignColour.White);
        foreach (var picker in new[] { _bannerMaker, _bannerMaterial, _bannerColour, _bannerTextColour })
            picker.ItemSelected += _ => ShowBannerQuote();
        _bannerWidth = CultureNumber(options, WorkshopUi("width-metres"), BannerCatalog.MinimumWidth, BannerCatalog.MaximumWidth, 3, ShowBannerQuote);
        _bannerWidth.Name="banner-width-metres";
        _bannerHeight = CultureNumber(options, WorkshopUi("height-metres"), BannerCatalog.MinimumHeight, BannerCatalog.MaximumHeight, 1, ShowBannerQuote);
        foreach (var group in options.GetChildren().OfType<HBoxContainer>())
            group.GetChild<Label>(0).AddThemeColorOverride("font_color", Ink);
        Rule(form, Burgundy, 1);
        _bannerQuote = OverviewLabel(form, "", 18, Ink);
        _bannerHeight.Name="banner-height-metres";
        _bannerQuote.Name = "banner-cut-order";
        var printActions = new HFlowContainer();
        form.AddChild(printActions);
        _makeBanner = AddButton(printActions, WorkshopUi("make-banner"), MakeBanner);
        _unlinkBanner = AddButton(printActions, BiographyText("Use as new design", "Отдельный рисунок"), () =>
        {
            _bannerBasedOn = null;
            ShowBannerQuote();
        });
        _unlinkBanner.Name = "banner-unlink";
        _unlinkBanner.Hide();
        _makeBanner.Name = "banner-make";
        _makeBanner.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        PrimaryStyle(_makeBanner);

        var register = DocumentSurface(section, "archive_folder", Sheet, 1, 18, 14);
        var registerHead = EditorialLabel(register, WorkshopUi("register").ToUpper(UiCulture), 28, Ink);
        registerHead.AddThemeFontOverride("font", _displayFont);
        Rule(register, Ink, 2);
        var archive = _bannerActions = new HFlowContainer { Visible = false };
        register.AddChild(archive);
        _bannerPicker = CultureSelect(archive, WorkshopUi("banner"));
        _bannerPicker.Name = "banner-picker";
        _bannerFixture = CultureSelect(archive, WorkshopUi("fixture"));
        _bannerPicker.ItemSelected += _ => ShowBanner();
        _bannerFixture.ItemSelected += _ => ShowBanner();
        _bookBanner = AddButton(archive, WorkshopUi("book-banner"), () => BookBanner(false));
        _bookFlag = AddButton(archive, BiographyText("Wave as flag", "Взять как флаг"), () => BookBanner(true));
        _bookFlag.Name = "banner-hand-flag";
        _retireBanner = AddButton(archive, WorkshopUi("retire-banner"), RetireBanner);
        _restoreBanner = AddButton(archive, WorkshopUi("restore-banner-label"), RestoreBanner);
        _retireBanner.Name="banner-retire";
        _restoreBanner.Name = "banner-restore";
        _bookBanner.Name="banner-book";
        _copyBanner = AddButton(archive, BiographyText("Copy to bench", "Повторить раскрой"), CopyBanner);
        _copyBanner.Name = "banner-copy";
        _bannerBookingReason = OverviewLabel(register, string.Empty, 19, MutedInk);
        _bannerBookingReason.Name="banner-crew-advice";
        register.AddChild(_standRota=new VBoxContainer {Visible=false});
        _bannerMatchdayLink = RoomLink(register, WorkshopUi("open-booking"), () =>
        {
            if (Guid.TryParse(DraftField(_bannerFixture), out var fixtureId)) OpenMatchday(new FixtureId(fixtureId), legacy: true);
        });
        _bannerMatchdayLink.Name = "banner-open-booking";
        _bannerRecord = CultureLabel(register);
        _bannerRecord.Name = "banner-original";
    }

    private void RefreshTerraceCulture()
    {
        var organization = GetSelectedOrganization();
        var designs = _simulator.StandDesignsOf(organization.Id);
        _updateInkSources?.Invoke(designs);
        designs = designs.Where(d => !_world.FiledProject(d.Id.Value)).ToList();
        if (_editedDesign is { } design && designs.All(item => item.Id != design))
            ResetCultureDraft();
        Fill(_designPicker, new[] { (WorkshopUi("new-design"), string.Empty) }.Concat(designs.Select(item => (item.Name, item.Id.Value.ToString()))),
            _editedDesign?.Value.ToString() ?? string.Empty);
        var upcoming = _simulator.UpcomingMatchdays(organization.Id);
        FillDraftAuthors(organization,DraftAuthor()?.Value);
        RefreshDesignFor(upcoming);

        var maker = DraftField(_bannerMaker);
        var members = organization.Members.Where(entry => WorldState.IsCurrentMember(entry.Value)).Select(entry => entry.Key)
            .OrderBy(id => CharacterName(id), StringComparer.Ordinal).ToList();
        Fill(_bannerMaker, members.Select(id => (CharacterName(id), id.Value.ToString())), maker);
        EnsureDraftSelection(_bannerMaker);
        if (_bannerBasedOn is { } source && !_world.Banners.Any(b => b.Id == source && b.OwnerId == organization.Id))
        {
            _bannerBasedOn = null;
            _bannerName.Text = _bannerSlogan.Text = string.Empty;
        }
        ShowBannerQuote();
        var banners = _simulator.BannersOf(organization.Id);
        Fill(_bannerPicker, banners.Select(item => (item.Name, item.Id.Value.ToString())),
            _justMadeBanner?.Value.ToString() ?? DraftField(_bannerPicker));
        _justMadeBanner = null;
        EnsureDraftSelection(_bannerPicker);
        Fill(_bannerFixture, upcoming.Select(item => ($"{MatchDate(item.Date)} · {FixtureLabel(item)}", item.Id.Value.ToString())), DraftField(_bannerFixture));
        EnsureDraftSelection(_bannerFixture);
        ShowBanner();

        Fill(_passportHolder, new[] { (WorkshopUi("organization-passport"), string.Empty) }.Concat(organization.Members.Keys
            .OrderBy(id => CharacterName(id), StringComparer.Ordinal).Select(id => (WorkshopUi("person-passport", CharacterName(id)), id.Value.ToString()))),
            DraftField(_passportHolder));
        EnsureDraftSelection(_passportHolder);
        if (_workshopTabs.CurrentTab == 2) ShowPassport();
    }

    private void ResetCultureDraft()
    {
        _linkedCuts.Clear();
        _lockedCuts.Clear();
        _editedDesign = null;
        if (_designAuthor.ItemCount>0) _designAuthor.Select(0);
        _selectedLayer = -1;
        _draftLayers.Clear();
        ClearLayerHistory();
        _designName.Text = string.Empty;
        _designName.Editable = true;
        SetDraftField(_designSector, StandDesignCatalog.LowerBlock);
    }

    private void LoadDesign(string value)
    {
        ResetCultureDraft();
        if (Guid.TryParse(value, out var guid))
        {
            var design = _simulator.GetStandDesign(new StandDesignId(guid));
            _editedDesign = design.Id;
            _designName.Text = design.Name;
            _designName.Editable = false;
            SetDraftField(_designSector, design.Latest.SectorId);
            _draftLayers.AddRange(design.Latest.Layers.Select(layer => layer.LayerId.HasValue ? layer : layer with { LayerId = Guid.NewGuid() }));
            if (_draftLayers.Count > 0) ReadLayer(0);
        }
        ShowDesign();
    }

    private void EditLayer(bool add)
    {
        if (add && _draftLayers.Count >= StandDesignCatalog.MaximumLayers) return;
        if (!add && (_selectedLayer < 0 || CutLocked(_selectedLayer))) return;
        var element = LayerFromForm();
        if (!add && _draftLayers[_selectedLayer] == element) return;
        RecordLayerEdit(add ? "add" : "replace");
        if (add)
        {
            _selectedLayer = _draftLayers.Count;
            _draftLayers.Add(element with { LayerId = Guid.NewGuid(), Hidden = false, StencilId = null, LayerName = null, LocalMosaic = null });
        }
        else
            _draftLayers[_selectedLayer] = element;
        ShowDesign();
    }

    private void ReadLayer(int index)
    {
        if (index < 0 || index >= _draftLayers.Count) return;
        _selectedLayer = index;
        var element = _draftLayers[index];
        _syncingLayerForm = true;
        SetDraftField(_elementKind, element.Kind.ToString());
        SelectMaterials(element.Material.ToString());
        SetDraftField(_elementColour, element.Colour.ToString());
        SetDraftField(_elementAccent, element.SecondaryColour?.ToString() ?? string.Empty);
        SetDraftField(_elementShape, (element.Shape ?? DesignShape.Rectangle).ToString());
        _elementLetters.Text = element.Text ?? string.Empty;
        _letteringLimit.Hide();
        SetLetterFace(element.Typeface);
        _elementRow.Value = element.Row + 1;
        _elementColumn.Value = element.Column + 1;
        _elementHeight.Value = element.Height;
        _elementWidth.Value = element.Width;
        _syncingLayerForm = false;
        UpdateLayerControls();
    }

    private void SelectMaterials(string current)
    {
        var kind = DraftEnum<DesignElementKind>(_elementKind);
        Fill(_elementMaterial, StandDesignCatalog.MaterialsFor(kind).Select(material => (WorkshopDesignMaterial(material), material.ToString())), current);
        EnsureDraftSelection(_elementMaterial);
        _elementLetters.Visible = kind == DesignElementKind.Text;
        _faceButton.Visible = _elementLetters.Visible;
        _elementShape.GetParent<Control>().Visible = kind == DesignElementKind.Shape;
        _elementAccent.GetParent<Control>().Visible = UsesSecondColour(kind);
    }

    private void MoveLayer(int direction) => ReorderCut(_selectedLayer,_selectedLayer + direction);

    private void RemoveLayer()
    {
        if (_selectedLayer < 0) return;
        if (CutLocked(_selectedLayer)) return;
        RecordLayerEdit("remove");
        _draftLayers.RemoveAt(_selectedLayer);
        _selectedLayer = -1;
        ShowDesign();
    }

    /// <summary>Call just before a layer edit: remembers the draft as it was and forgets anything that could be redone.</summary>
    private void RecordLayerEdit(string action)
    {
        PushLayerStep(new LayerDraftStep(_draftLayers.ToArray(), _selectedLayer, action));
    }

    /// <summary>Undo (undo → redo) or redo (redo → undo): restores the latest step and keeps the current draft on the other list.</summary>
    private void StepLayerHistory(List<LayerDraftStep> from, List<LayerDraftStep> to)
    {
        AbandonLayerGesture();
        if (from.Count == 0) return;
        var step = from[^1];
        if (ChangesLockedCut(step)) return;
        from.RemoveAt(from.Count - 1);
        to.Add(step with { Layers = _draftLayers.ToArray(), Selected = _selectedLayer });
        _draftLayers.Clear();
        _draftLayers.AddRange(step.Layers);
        _selectedLayer = step.Selected < _draftLayers.Count ? step.Selected : -1;
        if (_selectedLayer >= 0) ReadLayer(_selectedLayer);
        ShowDesign();
    }

    private void ClearLayerHistory()
    {
        AbandonLayerGesture();
        _layerUndo.Clear();
        _layerRedo.Clear();
    }

    private void DescribeSurface(StandSector sector)
    {
        if (sector == null) return;
        var format = StandPrintFormat.Workshop;
        var w = format.WidthMm / 1000m / sector.Columns;
        var h = format.HeightMm / 1000m / sector.Rows;
        _printPitch.Text = _designCanvas.SeatView
            ? BiographyText($"Sector plan · places 1–{sector.Columns} · rows 1–{sector.Rows} · print size unchanged",
                $"Схема сектора · места 1–{sector.Columns} · ряды 1–{sector.Rows} · размер печати сохранён")
            : BiographyText(
            string.Create(UiCulture, $"Print grid {sector.Columns} × {sector.Rows} · each cell {w:0.##} × {h:0.##} m · rulers in metres"),
            string.Create(UiCulture, $"Сетка оттиска {sector.Columns} × {sector.Rows} · ячейка {w:0.##} × {h:0.##} м · линейки в метрах"));
        _designBoardSector.TooltipText = _designBoardSector.AccessibilityDescription = BiographyText(
            "Switch between the metric print and numbered seat blocks. The solid boundary limits placement. The dashed inset is optional.",
            "Переключить печатный лист и схему мест. Сплошная линия ограничивает сектор. Пунктирное поле можно отключить.") +
            "\n" + _printPitch.Text;
    }

    private void ShowDesign()
    {
        RefreshDesignFor(null);
        if (_designQuote != null) CheckpointDraft();
    }

    private void RefreshDesignFor(IReadOnlyList<Fixture> upcoming)
    {
        if (_designQuote is null) return;
        var organization = GetSelectedOrganization();
        var sectorId = DraftField(_designSector);
        var quote = _simulator.EstimateStandDesign(organization.Id, sectorId, _draftLayers);
        _stencilLanguage.Visible = _printStarter.Visible = _draftLayers.Count == 0;
        var sector = StandDesignCatalog.FindSector(sectorId);
        _designBoardSector.Text = sector is null ? string.Empty : BiographyText(
            $"Sector {sector.Columns}×{sector.Rows} · up to {sector.Capacity}",
            $"Сектор {sector.Columns}×{sector.Rows} · до {sector.Capacity}");
        if (sector != null)
        {
            _designCanvas.UseSurface(StandSurface.Find(sector.Id),quote.VisibleCells>0 ? quote.MinimumParticipants : 0);
            DescribeSurface(sector);
        }
        upcoming ??= _simulator.UpcomingMatchdays(organization.Id);
        var fixture = WorkshopEstimateFixture(organization, upcoming);
        var roster = fixture == null ? null : _simulator.ProjectedMatchdayMembers(organization.Id, fixture.Id);
        RefreshCutOrder(organization, quote, fixture, roster);
        RefreshPrintDate(quote, organization, fixture, upcoming, roster?.Count);
        var lines = WorkOrderLines(organization, sectorId, quote, fixture, roster?.Count ?? 0);
        lines.AddRange(quote.Problems.Select(WorkshopDesignReason));
        _designAuthor.Visible = !_editedDesign.HasValue;
        var author = DraftAuthor();
        var saveReason = author is { } artist && (!organization.Members.TryGetValue(artist,out var member) ||
            !WorldState.IsCurrentMember(member)) ? BiographyText("Choose a current member to sign the drawing.",
                "Выберите действующего участника для подписи.") :
            WorkshopDesignReason(_simulator.StandDesignUnavailableReason(organization.Id, _editedDesign, _designName.Text, sectorId, _draftLayers, author));
        if (saveReason is not null && !lines.Contains(saveReason)
            && (_editedDesign is not { } savedDesign || !SavedStandMatchesDraft(_simulator.GetStandDesign(savedDesign))))
            lines.Add(saveReason);
        _designQuote.Text = string.Join("\n", lines);
        SyncLayerList(sector);
        UpdateLayerControls();
        _refreshInkPresets?.Invoke();
        if (sector is not null) PresentDesignCanvas(sector);
        ShowCanvasStatus(sector);
        SetAvailability(_saveDesign, saveReason);
        PresentDraftRecovery();
        RefreshReviewSavedStand(organization, fixture);
        RefreshSectorStudy(organization);
        RefreshGoodsEntry(organization);
        _designRecord.Text = _editedDesign is { } id
            ? WorkshopUi("design-revision", _simulator.GetStandDesign(id).Latest.Number) + "\n" + string.Join("\n",
                _simulator.StandDesignUses(id).Select(use => WorkshopUi("design-use", FormatDate(use.FixtureDate), WorkshopMatch(use.FixtureId, use.Match), use.Revision)
                    + (use.Cancellation is { } stopped ? " · " + DisplayCalledOff(stopped) : string.Empty)))
            : string.Empty;
    }

    private void SaveDesign() => RunCultureAction(() =>
    {
        var organization = GetSelectedOrganization();
        var origin = DraftOwner();
        _simulator.Execute(new SaveStandDesignCommand(organization.Id, _editedDesign, _designName.Text, DraftField(_designSector), _draftLayers.ToArray(), DraftAuthor()));
        RetireCheckpoint(origin);
        ClearLayerHistory();
        _editedDesign ??= _simulator.StandDesignsOf(organization.Id).Last().Id;
        _designName.Editable = false;
        return WorkshopUi("design-saved", _designName.Text, _simulator.GetStandDesign(_editedDesign.Value).Latest.Number);
    });

    private void UpdateLayerControls()
    {
        UpdateEditingControls();
        RefreshStandTransforms();
        _layerVisibility.Icon = HasSelectedLayer && _draftLayers[_selectedLayer].Hidden ? _hiddenCut : _visibleCut;
        _layerVisibility.AccessibilityName = _layerVisibility.TooltipText = _layerVisibility.Text;
        if (_layerVisibility.Icon is not null) _layerVisibility.Text = "";
        for (var i = 0; i < _standLayerOpacity.ItemCount; i++)
            _standLayerOpacity.SetItemText(i, _standLayerOpacity.GetItemId(i) + " %");
        _replaceLayer.Disabled = _removeLayer.Disabled = _selectedLayer < 0 || CutLocked(_selectedLayer);
        _lowerLayer.Disabled = _selectedLayer <= 0 || CutLocked(_selectedLayer) || CutLocked(_selectedLayer - 1);
        _raiseLayer.Disabled = CutLocked(_selectedLayer) || CutLocked(_selectedLayer + 1) || _selectedLayer < 0 || _selectedLayer == _draftLayers.Count - 1;
        ShowLayerHistory(_undoLayer, _layerUndo, "undo");
        ShowLayerHistory(_redoLayer, _layerRedo, "redo");
        foreach (var button in new[]{ _removeLayer, _lowerLayer, _raiseLayer })
            button.TooltipText = button.Disabled ? LayerObstacle(button) : button.AccessibilityName;
    }

    /// <summary>Names the edit the button would reverse or reapply; with nothing to do it stays disabled and says why.</summary>
    private void ShowLayerHistory(Button button, List<LayerDraftStep> steps, string verb)
    {
        button.AccessibilityName = steps.Count == 0 ? WorkshopUi(verb) : WorkshopUi($"{verb}-step", WorkshopUi($"step-{steps[^1].Action}"));
        SetAvailability(button, steps.Count == 0 ? WorkshopUi($"{verb}-empty") : ChangesLockedCut(steps[^1]) ? LockedReason : null);
        if (!button.Disabled) button.TooltipText = button.AccessibilityName;
    }

    private void CopyBanner()
    {
        if (!Guid.TryParse(DraftField(_bannerPicker), out var id)) return;
        var cloth = _simulator.GetBanner(new BannerId(id));
        if (cloth.Cut == null || cloth.OwnerId != GetSelectedOrganization().Id) return;
        _bannerBasedOn = cloth.Id;
        _bannerName.Text = string.Empty;
        _bannerSlogan.Text = cloth.Slogan;
        SetDraftField(_bannerMaterial, cloth.Material.ToString());
        SetDraftField(_bannerColour, cloth.Colour.ToString());
        SetDraftField(_bannerTextColour, cloth.TextColour.ToString());
        _bannerWidth.Value = cloth.WidthMetres;
        _bannerHeight.Value = cloth.HeightMetres;
        ShowBannerQuote();
        _bannerName.GrabFocus();
    }

    private string ClothEdition(BannerArtifact cloth)
    {
        if (cloth.Cut is not { } cut) return string.Empty;
        var number = cut.Design.ToString("N")[..8];
        var line = BiographyText($"Drawing {number} · edition {cut.Revision}", $"Рисунок {number} · версия {cut.Revision}");
        if (cut.Parent is { } parent)
        {
            var origin = _simulator.GetBanner(parent);
            line += BiographyText($" · from {origin.Name}", $" · по образцу «{origin.Name}»");
        }
        return line + "\n";
    }

    private BannerSpecification BannerDraft() => new(_bannerName.Text, _bannerSlogan.Text, DraftEnum<BannerMaterial>(_bannerMaterial),
        DraftEnum<DesignColour>(_bannerColour), DraftEnum<DesignColour>(_bannerTextColour), (int)_bannerWidth.Value, (int)_bannerHeight.Value,
        Guid.TryParse(DraftField(_bannerMaker), out var maker) ? new CharacterId(maker) : default, _bannerBasedOn);

    private void ChooseBannerFormat(long index)
    {
        if (index < 0 || index >= BannerFormats.Length) return;
        if (index == 0)
        {
            _bannerWidth.GetLineEdit().GrabFocus();
            ShowBannerQuote();
            return;
        }
        var cut = BannerFormats[index];
        if (index == 3 && DraftEnum<BannerMaterial>(_bannerMaterial) == BannerMaterial.Vinyl)
            SetDraftField(_bannerMaterial, BannerMaterial.PaintedCloth.ToString());
        _bannerWidth.Value = cut.Width;
        _bannerHeight.Value = cut.Height;
        // A partial width or height change switches back to custom until both values have landed.
        _bannerFormat.Select((int)index);
        ShowBannerQuote();
    }

    private void ShowBannerQuote()
    {
        if (_bannerQuote is null) return;
        var draft = BannerDraft();
        var selected = _bannerFormat.Selected;
        if (selected > 0 && (BannerFormats[selected].Width != draft.WidthMetres || BannerFormats[selected].Height != draft.HeightMetres ||
            selected == 3 && !BannerArtifact.FitsHandFlag(draft.WidthMetres, draft.HeightMetres, draft.Material)))
            _bannerFormat.Select(0);
        var quote = _simulator.QuoteBanner(GetSelectedOrganization().Id, draft);
        DrawBannerCloth(draft.Colour, draft.TextColour, draft.WidthMetres, draft.HeightMetres, draft.Slogan, quote.Carriers, draft.Material);
        var shelf=_simulator.BannerStorage(GetSelectedOrganization().Id);
        int room=shelf.Capacity-shelf.Used-draft.WidthMetres*draft.HeightMetres;
        var stock=BiographyText($"Active cloth · {shelf.Used}/{shelf.Capacity} m²",
            $"Баннеры в работе · {shelf.Used}/{shelf.Capacity} м²");
        if (room<0)
            stock+=BiographyText($" · short by {-room} m²",$" · не хватает {-room} м²");
        else
            stock+=BiographyText($" · {room} m² left after printing",$" · после изготовления останется {room} м²");
        var blocked = !_russian ? quote.UnavailableReason : quote.UnavailableReason switch
        {
            "A banner needs a name." => "Укажите название баннера.",
            "The banner must be made by a current member of the organization." => "Выберите мастера из действующего состава.",
            { } why when why.Contains(" already has a banner named '",StringComparison.Ordinal) => "Такое название уже есть в реестре группы.",
            { } why when why.Contains(" cannot afford this banner:",StringComparison.Ordinal) =>
                $"В кассе не хватает {Money(-quote.BalanceAfter)} на изготовление.",
            BannerCut.Missing => "Выберите баннер группы с сохранённым рисунком.",
            BannerCut.Stale => "Изменять можно только последнюю версию. Этот вариант можно повторить без изменений.",
            BannerStorageQuote.Full => "Уменьшите размер, сдайте старый баннер в архив или расширьте помещение.",
            _=>quote.UnavailableReason
        };
        _unlinkBanner.Visible = draft.BasedOn != null;
        var edition = string.Empty;
        if (draft.BasedOn is { } parent && draft.Resolve(_world.Banners,GetSelectedOrganization().Id,default,out _) is { } next)
        {
            var original = _simulator.GetBanner(parent);
            edition = next.Revision == original.Cut!.Revision
                ? BiographyText($"Reprint · {original.Name} · edition {next.Revision}", $"Повтор · «{original.Name}» · версия {next.Revision}")
                : BiographyText($"After {original.Name} · new edition {next.Revision}", $"По образцу «{original.Name}» · новая версия {next.Revision}");
            edition += "\n";
        }
        _bannerQuote.Text = edition + $"{draft.WidthMetres} × {draft.HeightMetres}   /   {draft.WidthMetres * draft.HeightMetres} " + BiographyText("m²", "м²")
            + "   ·   " + WorkshopBannerMaterial(draft.Material) + "\n" + WorkshopUi("banner-quote", quote.Cost, quote.BalanceAfter, quote.HomeWear, quote.AwayWear)
            + "\n" + stock
            + (blocked is { } reason ? $"\n{reason}" : string.Empty);
        SetAvailability(_makeBanner, blocked);
    }

    private void ShowBanner()
    {
        var organization = GetSelectedOrganization();
        _bannerActions.Visible = _bannerBookingReason.Visible = _bannerPicker.ItemCount > 0;
        _standRota.Hide();
        ClearChildren(_standRota);
        _bannerBookingReason.Text = string.Empty;
        _bannerMatchdayLink.Hide();
        if (!Guid.TryParse(DraftField(_bannerPicker), out var id))
        {
            _bannerRecord.Text = WorkshopUi("no-banners");
            SetAvailability(_bookBanner, WorkshopUi("make-first"));
            SetAvailability(_retireBanner, WorkshopUi("make-first"));
            _restoreBanner.Hide();
            return;
        }
        var bannerId = new BannerId(id);
        var banner = _simulator.GetBanner(bannerId);
        if (string.IsNullOrWhiteSpace(_bannerName.Text) && string.IsNullOrWhiteSpace(_bannerSlogan.Text))
            DrawBannerCloth(banner.Colour, banner.TextColour, banner.WidthMetres, banner.HeightMetres, banner.Slogan,
                BannerCatalog.CarriersFor(banner.WidthMetres), banner.Material, banner);
        _copyBanner.Visible = banner.Cut != null;
        _bannerRecord.Text = ClothEdition(banner) + WorkshopUi("banner-record", banner.Name, WorkshopBannerStatus(banner.Status), banner.Condition) + "\n"
            + string.Join("\n", banner.Trail.Select(entry =>
            {
                var repaired = banner.Restorations.FirstOrDefault(item => item.HistoryId == entry.HistoryId);
                var note = repaired is null ? WorkshopTrail(banner,entry) : WorkshopUi("banner-repair-record", repaired.PreviousCondition,
                    repaired.RestoredCondition, Money(repaired.Cost));
                if (repaired?.Lining!=null) note += BiographyText(" · exhibition lining"," · подкладка с выставки");
                return $"{MatchDate(entry.On)} · {note}";
            }));
        var restoration = _simulator.PreviewBannerRestoration(organization.Id, bannerId);
        if (restoration.Lining!=null)
        {
            var price = Money(RepairLining.Price(banner.Cost,banner.Condition))+" → "+Money(restoration.Cost);
            _bannerRecord.Text = BiographyText($"Exhibition lining · repair before the next display {price}",
                $"Подкладка с выставки · ремонт до следующего показа {price}")+"\n"+_bannerRecord.Text;
        }
        _restoreBanner.Visible = restoration.Block != BannerRestorationBlock.Intact && banner.Status == BannerStatus.Active;
        _restoreBanner.Text = restoration.Cost > 0 ? WorkshopUi("restore-banner", Money(restoration.Cost)) : WorkshopUi("restore-banner-label");
        SetAvailability(_restoreBanner, restoration.Block is { } block ? WorkshopUi($"banner-restore-block-{block}") : null);
        if (restoration.Block==null)
        {
            var left=Money(organization.Cash-restoration.Cost);
            _restoreBanner.TooltipText=BiographyText(
                $"Condition {banner.Condition} → 100. Cash after repair {left}. All earlier displays and credits stay on this cloth.",
                $"Состояние {banner.Condition} → 100. В кассе останется {left}. История показов и авторство сохранятся.");
        }
        var retirement=_simulator.BannerRetirementUnavailableReason(organization.Id,bannerId);
        if (_russian && retirement!=null)
            retirement=banner.Status==BannerStatus.Retired ? "Баннер уже в архиве." :
                banner.Bookings.Count>0 ? "Передать в архив можно после последнего назначенного матча." :
                "Баннером распоряжается его группа.";
        SetAvailability(_retireBanner,retirement);
        var fixtureId = Guid.TryParse(DraftField(_bannerFixture), out var fixture) ? new FixtureId(fixture) : (FixtureId?)null;
        var reason = fixtureId is { } upcoming
            ? _simulator.BannerBookingUnavailableReason(organization.Id, bannerId, upcoming)
            : WorkshopUi("no-fixture");
        if (_world.StandBreaks.LastOrDefault(b=>b.Group==organization.Id && b.Cloth==bannerId) is { } duty &&
            (duty.Closed==null || duty.Move!=null && banner.Bookings.Any(b=>b.HistoryId==duty.Move.Booking)))
        {
            _standRota.Show();
            DutyCard(_standRota,duty,"bench-duty");
            if (fixtureId==duty.First && duty.Move!=null)
                reason=DutyText(duty,StandRelief.Deferred);
            else if (fixtureId!=null && banner.Bookings.Any(b=>b.FixtureId==fixtureId))
                reason=BiographyText("This match already has the banner.","Баннер назначен на этот матч.");
        }
        if (_russian && reason!=null && fixtureId!=null)
            reason=reason switch
            {
                CampaignSimulator.ClothOnShow => "Сначала закройте выставку в музее. Это полотно сейчас в зале.",
                "A banner travels with a confirmed matchday plan. Confirm a plan for this fixture first." =>
                    "Сначала подтвердите план группы на этот матч.",
                "A banner must be booked before matchday." => "Заявить баннер нужно до дня матча.",
                "The carrying team has already moved this banner to another fixture." => "Баннер перенесли на другой матч.",
                _ when banner.Status==BannerStatus.Retired => "Баннер в архиве. Его можно посмотреть в музее.",
                _ when banner.Bookings.Any(q=>q.FixtureId==fixtureId) => "Баннер уже заявлен на этот матч.",
                _=>reason
            };
        _bookFlag.Visible = banner.FlagSize && banner.Status == BannerStatus.Active;
        _bookBanner.Text = _bookFlag.Visible ? BiographyText("Hang on rail", "На перила") :
            banner.HeightMetres > banner.WidthMetres ? BiographyText("Hang vertically", "Вертикально на перила") : WorkshopUi("book-banner");
        SetAvailability(_bookFlag, reason ?? (banner.Condition < BannerBooking.FlagMinimum
            ? BiographyText(BannerBooking.Unsuitable,"Для флага нужно состояние от 40 из 100. Сначала восстановите полотно.") : null));
        SetAvailability(_bookBanner, reason);
        _bannerBookingReason.Text = reason ?? string.Empty;
        if (fixtureId is { } game && (reason==null || banner.Bookings.Any(b=>b.FixtureId==game)))
        {
            int need=BannerCatalog.CarriersFor(banner.WidthMetres);
            int ready=Math.Min(need,_simulator.AvailableCarriers(organization.Id,game,bannerId));
            var order=banner.Bookings.SingleOrDefault(b=>b.FixtureId==game);
            var mounting=order?.HandFlag==true ? BiographyText("Hand flag · ","Ручной флаг · ") :
                order!=null ? BiographyText("Booked · ","Заявлен · ") :
                banner.FlagSize ? BiographyText("Flag or rail · ","Флаг или перила · ") : "";
            if (banner.FlagSize && banner.Condition<BannerBooking.FlagMinimum)
                mounting=BiographyText("Repair before waving · ","Для флага нужен ремонт · ");
            _bannerBookingReason.Text=mounting+
                BiographyText($"Carriers {ready}/{need} · earlier bookings take priority.",
                    $"Свободно {ready}/{need} чел. · приоритет у ранних заявок.")+
                (ready==need ? "" : BiographyText(" If nobody joins, it stays rolled.",
                    " Без пополнения баннер останется свёрнутым."));
        }
        _bannerMatchdayLink.Visible = banner.Status == BannerStatus.Active && fixtureId is { } pending
            && _simulator.MatchdayPlanFor(organization.Id, pending) is null;
    }

    private void DrawBannerCloth(DesignColour fabric, DesignColour ink, int width, int height, string lettering,
        int carriers, BannerMaterial material, BannerArtifact stored = null)
    {
        var scale = _readingKey == "bench"
            ? Math.Min(Math.Min(165, 570 / Math.Max(1, width)), 395 / Math.Max(1, height))
            : Math.Min(96, 352 / Math.Max(1, width));
        _bannerCloth.Color = CultureCellColour(StandDesignGeometry.Code(fabric));
        _bannerCloth.CustomMinimumSize = new Vector2(width * scale, height * scale);
        _bannerCloth.TooltipText = lettering;
        _bannerClothText.Text = lettering;
        var fontSize = Math.Min(46, scale * height / 2);
        while (fontSize > 15 && _displayFont.GetStringSize(lettering, fontSize: fontSize).X > width*scale - 30) fontSize--;
        _bannerClothText.AddThemeFontSizeOverride("font_size", fontSize);
        _bannerClothText.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _bannerClothText.ClipText = true;
        _bannerClothText.AddThemeColorOverride("font_color", CultureCellColour(StandDesignGeometry.Code(ink)));
        var flag = BannerArtifact.FitsHandFlag(width, height, material);
        var mount = stored?.Status == BannerStatus.Retired ? "archive" :
            flag && stored is { Condition: < BannerBooking.FlagMinimum } ? "repair" :
            flag ? "flag" : height > width ? "drop" : "rail";
        var guidance = mount switch
        {
            "archive" => BiographyText("Archived", "В архиве"),
            "repair" => BiographyText("Rail · mend to wave", "На перила · для флага нужен ремонт"),
            "flag" => BiographyText("Flag or rail", "Флаг или перила"),
            "drop" => BiographyText("Vertical on rail", "Вертикально на перилах"),
            _ => BiographyText("Rail", "На перила")
        };
        _bannerClothSize.SetMeta("mount", mount);
        _bannerClothSize.SetMeta("carriers", carriers);
        _bannerClothSize.Text = guidance + "   /   " +
            WorkshopUi(carriers == 1 ? "cloth-size-one" : "cloth-size-many", width, height, carriers);
    }

    private void MakeBanner() => RunCultureAction(() =>
    {
        var draft = BannerDraft();
        var group = GetSelectedOrganization().Id;
        _simulator.Execute(new CreateBannerCommand(group, draft));
        _justMadeBanner = _simulator.BannersOf(group).Last().Id;
        _bannerBasedOn = null;
        _bannerName.Text = string.Empty;
        _bannerSlogan.Text = string.Empty;
        return WorkshopUi("banner-made", draft.Name.Trim());
    });

    private void BookBanner(bool handFlag) => RunCultureAction(() =>
    {
        _simulator.Execute(new BookBannerCommand(GetSelectedOrganization().Id, new BannerId(Guid.Parse(DraftField(_bannerPicker))),
            new FixtureId(Guid.Parse(DraftField(_bannerFixture))), handFlag));
        return handFlag ? BiographyText("Hand flag booked.", "Флаг заявлен на матч.") : WorkshopUi("banner-booked");
    });

    private void RestoreBanner() => RunCultureAction(() =>
    {
        _simulator.Execute(new RestoreBannerCommand(GetSelectedOrganization().Id, new BannerId(Guid.Parse(DraftField(_bannerPicker)))));
        return WorkshopUi("banner-restored");
    });

    private void RetireBanner() => RunCultureAction(() =>
    {
        _simulator.Execute(new RetireBannerCommand(GetSelectedOrganization().Id, new BannerId(Guid.Parse(DraftField(_bannerPicker)))));
        return WorkshopUi("banner-retired");
    });

    private TextureRect _passportClub;

    private void ShowPassport()
    {
        _passportClub.Texture = ClubBadge(GetSelectedOrganization().ClubId);
        var organizationId = GetSelectedOrganization().Id;
        var supporter = Guid.TryParse(DraftField(_passportHolder), out var person) ? new CharacterId(person) : (CharacterId?)null;
        var passport = supporter is { } id ? _simulator.IndividualPassport(id) : _simulator.OrganizationPassport(organizationId);
        _passportSummary.Text = WorkshopUi("passport-summary", passport.Holder, passport.HomeMatches, passport.AwayMatches,
            passport.Grounds.Count, passport.Cities.Count, passport.Countries.Count);
        ClearChildren(_workshopStamps);
        _passportBlank.Visible = passport.Entries.Count == 0;
        int stampIndex = 0;
        foreach (var stamp in passport.Entries.OrderByDescending(x => x.Date).Take(2))
            PassportStamp(_workshopStamps, stamp, stampIndex++, "workshop");
        _passportEntries.Clear();
        var fixtures = _russian && passport.Entries.Count > 10 ? _world.Fixtures.ToDictionary(f => f.Id) : null;
        string Match(PassportEntry entry) => fixtures != null && fixtures.TryGetValue(entry.FixtureId, out var item)
            ? FixtureLabel(item) : WorkshopMatch(entry.FixtureId, entry.Match);
        foreach (var entry in passport.Entries)
            _passportEntries.AddItem($"{FormatDate(entry.Date)} | {WorkshopVenue(entry.Venue)} | {Match(entry)} | {entry.Ground}, {entry.City}"
                + (entry.Country is null ? string.Empty : $", {entry.Country}"));
        foreach (var visit in _simulator.CommunityVisits(organizationId, supporter))
            _passportEntries.AddItem($"{FormatDate(visit.Date)} | {WorkshopUi("passport-event")} | {visit.Name} | {visit.Venue}, {visit.Locality}");
        _passportEntries.Visible = _passportEntries.ItemCount > 0;
        ClearChildren(_passportPlans);
        _passportPlans.Visible = !_passportEntries.Visible;
        if (_passportPlans.Visible)
            FixtureSlips(_passportPlans, _simulator.UpcomingMatchdays(organizationId), "group-plan-", id => OpenMatchday(id));
    }

    private void RunCultureAction(Func<string> action)
    {
        try
        {
            var message = action();
            RefreshAll();
            ShowError(_cultureError, string.Empty);
            _statusLabel.Text = message;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            ShowError(_cultureError, exception.Message);
            _statusLabel.Text = exception.Message;
        }
    }

    private static void DrawCultureGrid(GridContainer grid, IReadOnlyList<string> pattern, Func<int, int, StandLetter?> letter = null, int cellSize = 16)
    {
        ClearChildren(grid);
        grid.Columns = Math.Max(1, pattern.Count == 0 ? 1 : pattern.Max(row => row.Length));
        for (var row = 0; row < pattern.Count; row++)
        {
            var cells = pattern[row].PadRight(grid.Columns, '.');
            for (var column = 0; column < grid.Columns; column++)
            {
                var cell = new ColorRect
                {
                    CustomMinimumSize = new Vector2(cellSize, cellSize - 1),
                    Color = CultureCellColour(cells[column]),
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                if (letter?.Invoke(row, column) is { } glyph)
                {
                    var mark = glyph.Resolve(grid.GetThemeDefaultFont());
                    var text = new Label { Text = mark.Text, HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
                    text.AddThemeFontOverride("font", mark.Font);
                    text.AddThemeFontSizeOverride("font_size", Math.Max(6, cellSize - 5));
                    text.AddThemeColorOverride("font_color", cells[column] is 'W' or 'Y' ? Colors.Black : Colors.White);
                    cell.AddChild(text);
                    text.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                }
                grid.AddChild(cell);
            }
        }
    }

    internal static Color CultureCellColour(char cell) => cell switch
    {
        'R' => Colors.Firebrick, 'W' => Colors.WhiteSmoke, 'K' => Colors.Black, 'B' => Colors.RoyalBlue,
        'Y' => Colors.Gold, 'G' => Colors.SeaGreen, 'O' => Colors.DarkOrange, 'P' => Colors.MediumPurple,
        _ => new Color(0.2f, 0.2f, 0.22f)
    };

    private static Label CultureLabel(Container parent)
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        parent.AddChild(label);
        return label;
    }

    private static OptionButton CultureSelect(Container parent, string label, bool stacked = false)
    {
        BoxContainer group = stacked ? new VBoxContainer() : new HBoxContainer();
        parent.AddChild(group);
        group.AddChild(new Label { Text = label });
        var field = new OptionButton { AccessibilityName = label };
        group.AddChild(field);
        return field;
    }

    private static OptionButton CultureEnum<T>(Container parent, string label, Func<T, string> format = null, T selected = default) where T : struct, Enum
    {
        var field = CultureSelect(parent, label);
        Fill(field, Enum.GetValues<T>().Select(value => (format?.Invoke(value) ?? value.ToString(), value.ToString())), selected.ToString());
        EnsureDraftSelection(field);
        return field;
    }

    private static SpinBox CultureNumber(Container parent, string label, int minimum, int maximum, int value, Action changed = null)
    {
        var group = new HBoxContainer();
        parent.AddChild(group);
        group.AddChild(new Label { Text = label });
        var field = new SpinBox { AccessibilityName = label, MinValue = minimum, MaxValue = maximum, Step = 1, Value = value };
        group.AddChild(field);
        if (changed is not null) field.ValueChanged += _ => changed();
        return field;
    }

    private static LineEdit DraftText(Container parent, string placeholder, int maximum, Action changed = null)
    {
        var field = new LineEdit { AccessibilityName = placeholder, PlaceholderText = placeholder, MaxLength = maximum, CustomMinimumSize = new Vector2(140, 0) };
        parent.AddChild(field);
        if (changed is not null) field.TextChanged += _ => changed();
        return field;
    }

    private static string DraftField(OptionButton field) => field.Selected < 0 ? string.Empty : field.GetItemMetadata(field.Selected).AsString();
    private static T DraftEnum<T>(OptionButton field) where T : struct, Enum => Enum.Parse<T>(DraftField(field));
    private static void EnsureDraftSelection(OptionButton field)
    {
        if (field.Selected < 0 && field.ItemCount > 0) field.Select(0);
    }

    private static void SetDraftField(OptionButton field, string value)
    {
        for (var index = 0; index < field.ItemCount; index++)
            if (field.GetItemMetadata(index).AsString() == value)
            {
                field.Select(index);
                return;
            }
    }

    /// <summary>
    /// Shell wording for the Terrace Workshop. Only interface text lives here: design, banner and holder names, ground and city
    /// names, banner records and simulator reasons are player or campaign records and are shown as recorded. The English column
    /// reproduces the earlier literals exactly.
    /// </summary>
    private string WorkshopDesignReason(string message) => message switch
    {
        { } reason when _russian && reason.StartsWith("Nothing has changed since revision ", StringComparison.Ordinal)
            && _editedDesign is { } id => $"Сохранена версия {_simulator.GetStandDesign(id).Latest.Number}.",
        "A design needs a name." => WorkshopUi("design-needs-name"),
        { } reason when _russian && reason.Contains("a local motif requires two different card colours.") =>
            "Для местного мотива выберите карточки двух разных цветов.",
        "This motif is unavailable in this workshop on this date." when _russian => "Сейчас этот мотив недоступен в вашей мастерской.",
        "A design needs at least one element." => WorkshopUi("design-needs-element"),
        _ => message
    };

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> WorkshopText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            // ---- tabs ----
            ["tab-designs"] = ("Stand designs", "Эскизы трибуны"),
            ["tab-banners"] = ("Banners", "Баннеры"),
            ["tab-passports"] = ("Passports", "Паспорта посещений"),

            // ---- stand design editor ----
            ["saved-design"] = ("Saved design", "Сохранённый эскиз"),
            ["new-design"] = ("New design", "Новый эскиз"),
            ["design-needs-name"] = ("Name the design to save it.", "Дайте эскизу название, чтобы сохранить его."),
            ["design-needs-element"] = ("Add at least one element to the stand.", "Добавьте хотя бы один элемент на схему трибуны."),
            ["sector"] = ("Sector", "Сектор"),
            ["design-name"] = ("Design name", "Название эскиза"),
            ["new-stand-design"] = ("New stand design", "Новый эскиз трибуны"),
            ["sector-size"] = ("{0} · {1} places across × {2} rows", "{0} · мест в ряду: {1} · рядов: {2}"),
            ["work-order"] = ("Work order", "Смета"),
            ["save-design"] = ("Save stand design", "Сохранить эскиз трибуны"),
            ["layers"] = ("Layers", "Слои"),
            ["element"] = ("Element", "Элемент"),
            ["material"] = ("Material", "Материал"),
            ["colour"] = ("Colour", "Цвет"),
            ["second-colour"] = ("Second colour", "Второй цвет"),
            ["none"] = ("None", "Нет"),
            ["shape"] = ("Shape", "Форма"),
            ["element-text"] = ("Element text", "Текст надписи"),
            ["row"] = ("Row", "Ряд"),
            ["column"] = ("Column", "Место"),
            ["width"] = ("Width", "Ширина"),
            ["height"] = ("Height", "Высота"),
            ["add-layer"] = ("Add layer", "Добавить слой"),
            ["replace-layer"] = ("Replace selected layer", "Заменить выбранный слой"),
            ["layer-down"] = ("Move layer down", "Опустить слой"),
            ["layer-up"] = ("Move layer up", "Поднять слой"),
            ["remove-layer"] = ("Remove selected layer", "Удалить выбранный слой"),
            ["undo"] = ("Undo", "Отменить"),
            ["redo"] = ("Redo", "Повторить"),
            ["undo-step"] = ("Undo {0}", "Отменить: {0}"),
            ["redo-step"] = ("Redo {0}", "Повторить: {0}"),
            ["undo-empty"] = ("No layer edit to undo in this draft.", "В этом черновике нет правок слоёв для отмены."),
            ["redo-empty"] = ("No undone layer edit to redo.", "Нет отменённых правок слоёв для повтора."),
            ["duplicate"] = ("Duplicate", "Дублировать"),
            ["duplicate-tip"] = ("Copy this layer beside the original", "Скопировать выделенный слой"),
            ["align"] = ("Align to sector", "По краям сектора"),
            ["align-already"] = ("Already aligned", "Слой уже выровнен"),
            ["align-no-room"] = ("The layer does not fit here", "Слой здесь не помещается"),
            ["align-half"] = ("The centre falls between two seats.", "Середина проходит между местами."),
            ["inspector-new"] = ("New layer", "Новый слой"),
            ["inspector-selected"] = ("Properties · layer {0}", "Свойства слоя {0}"),
            ["layer-unsound"] = (" · outside specification", " · требуется исправление"),
            ["canvas-selected"] = ("Layer {0}/{1} · {2} · {3} × {4} · row {5}, column {6}", "Слой {0}/{1} · {2} · {3} × {4} · ряд {5}, место {6}"),
            ["canvas-full"] = ("All {0} layers are in use. Select one to edit or remove it.", "Заняты все слои ({0}). Выберите слой для правки или удаления."),
            ["canvas-empty"] = ("Drag to place {0} or pick a stencil. Saving a sketch is free.", "Очертите область для «{0}» или выберите трафарет. Сохранение бесплатно."),
            ["canvas-idle"] = ("Select a layer or draw another area for {0}.", "Выберите слой или очертите область для {0}."),
            ["canvas-keys"] = ("Arrows move · Shift + arrows resize · {0} + D duplicates", "Стрелки — перемещение · Shift + стрелки — размер · {0} + D — копия"),
            ["problem-material"] = ("{0} cannot use {1}.", "Для слоя «{0}» материал «{1}» недоступен."),
            ["problem-fit"] = ("Keep the layer inside {0} rows and {1} columns.", "Разместите слой в пределах {0} рядов и {1} мест."),
            ["problem-no-text"] = ("Enter the lettering.", "Введите надпись."),
            ["problem-long-text"] = ("The text needs {0} cells. The frame holds {1}.", "Надпись занимает {0} ячеек. В рамке {1}."),
            ["problem-other"] = ("{0}", "{0}"),
            ["select-layer-first"] = ("Select a layer", "Выберите слой"),
            ["layers-full"] = ("The sector already has {0} layers.", "У сектора уже {0} слоёв."),
            ["order-people"] = ("{0}: {1} available", "На {0} готовы: {1}"),
            ["order-people-short"] = ("{0}: {1} available, {2} more needed", "На {0} готовы: {1}, не хватает: {2}"),
            ["order-cash"] = ("Treasury {0} · after payment {1}", "В кассе {0} · после оплаты {1}"),
            ["order-cash-short"] = ("Treasury {0} · short by {1}", "В кассе {0} · не хватает {1}"),
            ["order-joint"] = ("Joint display: organiser {0} / partner {1}", "Совместный показ: группа {0} / партнёр {1}"),
            ["order-places"] = ("Holders {0} / {1} · occupied places {2} / {3}", "Держателей {0} / {1} · занято мест {2} / {3}"),
            ["order-time"] = ("Days until fixture {0} · preparation {1}", "До матча, дн.: {0} · на подготовку: {1}"),
            ["order-time-late"] = ("Preparation needs {1} days. Only {0} remain.", "Нужно дней на подготовку: {1}. До матча осталось: {0}."),
            ["order-layer"] = ("Layer {0}: budget {1} · crew {2} · days {3} · quality {4}", "Вклад слоя {0}: бюджет {1} · люди {2} · дни {3} · качество {4}"),
            ["order-materials"] = ("Materials · {0}", "Материалы · {0}"),
            ["align-left"] = ("Left", "Слева"),
            ["align-tip-left"] = ("Place the layer in the sector: left", "Расположение слоя в секторе: слева"),
            ["align-centre"] = ("Centre", "По центру"),
            ["align-tip-centre"] = ("Place the layer in the sector: centre", "Расположение слоя в секторе: по центру"),
            ["align-right"] = ("Right", "Справа"),
            ["align-tip-right"] = ("Place the layer in the sector: right", "Расположение слоя в секторе: справа"),
            ["align-top"] = ("Top", "Сверху"),
            ["align-tip-top"] = ("Place the layer in the sector: top", "Расположение слоя в секторе: сверху"),
            ["align-middle"] = ("Middle", "По середине"),
            ["align-tip-middle"] = ("Place the layer in the sector: middle", "Расположение слоя в секторе: по середине"),
            ["align-bottom"] = ("Bottom", "Снизу"),
            ["align-tip-bottom"] = ("Place the layer in the sector: bottom", "Расположение слоя в секторе: снизу"),
            ["step-edit"] = ("change properties", "изменение свойств"),
            ["step-duplicate"] = ("duplicate layer", "копирование слоя"),
            ["step-align"] = ("align layer", "выравнивание"),
            ["step-move"] = ("move layer", "перемещение"),
            ["step-resize"] = ("resize layer", "изменение размера"),
            ["step-draw"] = ("draw layer", "новый слой"),
            ["step-rotate"] = ("turn layer", "поворот слоя"),
            ["step-visibility"] = ("layer visibility", "видимость слоя"),
            ["step-coverage"] = ("change coverage", "изменение заполнения"),
            ["cut-stripe"] = ("Card stripes", "Полосы из карточек"),
            ["cut-flags"] = ("Two-colour flags", "Двухцветные флаги"),
            ["cut-diamond"] = ("Paper diamond", "Бумажный ромб"),
            ["cut-tip"] = ("Add a new layer: {0}", "Добавить слой: {0}"),
            ["step-add"] = ("add layer", "добавление слоя"),
            ["step-replace"] = ("replace layer", "замена слоя"),
            ["step-order"] = ("layer order", "порядок слоёв"),
            ["step-remove"] = ("remove layer", "удаление слоя"),
            ["design-quote"] = ("{0} · {1} participants\n{2} days to prepare · quality estimate {3}/100",
                "Бюджет: {0} · нужно участников: {1}\nДней на подготовку: {2} · ожидаемое качество: {3}/100"),
            ["design-next-home"] = ("{0} · {1} own members projected for the ground", "{0} · по текущему составу ожидается участников группы: {1}"),
            ["layer-line"] = ("{0}. {1} | {2} × {3} | row {4}, column {5}", "{0}. {1} | {2} × {3} | ряд {4}, место {5}"),
            ["design-revision"] = ("Saved revision {0}", "Сохранена версия {0}"),
            ["design-use"] = ("{0} {1} | revision {2}", "{0} {1} | версия {2}"),
            ["design-saved"] = ("Saved {0}, revision {1}.", "Эскиз «{0}» сохранён, версия {1}."),

            // ---- banner workshop ----
            ["cloth"] = ("Cloth and lettering", "Полотно и надпись"),
            ["banner-name"] = ("Banner name", "Название баннера"),
            ["banner-lettering"] = ("Banner lettering", "Надпись на баннере"),
            ["maker"] = ("Maker", "Мастер"),
            ["fabric-colour"] = ("Fabric colour", "Цвет полотна"),
            ["letter-colour"] = ("Letter colour", "Цвет надписи"),
            ["width-metres"] = ("Width (m)", "Ширина (м)"),
            ["height-metres"] = ("Height (m)", "Высота (м)"),
            ["banner-quote"] = ("{0:0.##} units · {1:0.##} left after making it\nWear per use · home {2}, away {3}",
                "Стоимость: {0:0.##} · после изготовления останется {1:0.##}\nИзнос за выход · дома {2}, в гостях {3}"),
            ["make-banner"] = ("Make banner", "Изготовить баннер"),
            ["cloth-size-one"] = ("{0} × {1} m · {2} carrier", "{0} × {1} м · нужен {2} человек"),
            ["cloth-size-many"] = ("{0} × {1} m · {2} carriers", "{0} × {1} м · несут {2} чел."),
            ["banner-made"] = ("Made {0} and recorded its cost.", "Баннер «{0}» изготовлен. Расход внесён в кассовую книгу."),

            // ---- banner register ----
            ["register"] = ("Banner register", "Реестр баннеров"),
            ["banner"] = ("Banner", "Баннер"),
            ["fixture"] = ("Fixture", "Матч"),
            ["book-banner"] = ("Book banner for fixture", "Назначить баннер на матч"),
            ["restore-banner-label"] = ("Restore banner", "Восстановить баннер"),
            ["restore-banner"] = ("Restore for {0}", "Восстановить за {0}"),
            ["banner-repair-record"] = ("Restored from {0}/100 to {1}/100. Paid {2}.", "Восстановлен с {0}/100 до {1}/100. Оплачено {2}."),
            ["banner-restored"] = ("Restoration paid and filed in the banner record.", "Реставрация оплачена и записана в историю баннера."),
            ["banner-restore-block-ForeignOwner"] = ("Only the owner can restore this banner.", "Баннер может восстановить только владелец."),
            ["banner-restore-block-Retired"] = ("This banner has been retired.", "Баннер передан в архив."),
            ["banner-restore-block-Booked"] = ("Wait until its booked fixture has been played.", "Баннер уже забронирован. Дождитесь матча."),
            ["banner-restore-block-Intact"] = ("The banner is in full condition.", "Баннер в полном порядке."),
            ["banner-restore-block-Exhibition"] = (CampaignSimulator.ClothOnShow, "Полотно в зале. Перед реставрацией закройте выставку."),
            ["banner-restore-block-Cash"] = ("The group cannot afford restoration.", "В кассе группы не хватает на реставрацию."),
            ["retire-banner"] = ("Retire banner", "Передать баннер в архив"),
            ["open-booking"] = ("Open matchday booking", "Открыть бронь на день матча"),
            ["no-banners"] = ("No banners in the archive.", "В архиве пока нет баннеров."),
            ["make-first"] = ("Make a banner first.", "Сначала изготовьте баннер."),
            ["no-fixture"] = ("No upcoming fixture.", "Ближайших матчей нет."),
            ["banner-record"] = ("{0} | {1} | Condition {2}/100", "{0} | {1} | Состояние: {2}/100"),
            ["status-active"] = ("Active", "Действующий"),
            ["status-retired"] = ("Retired", "В архиве"),
            ["banner-booked"] = ("Banner booked.", "Баннер назначен на матч."),
            ["banner-retired"] = ("Banner moved to the permanent archive.", "Баннер передан в постоянный архив."),

            // ---- passports ----
            ["passport-holder"] = ("Passport holder", "Чей паспорт"),
            ["organization-passport"] = ("Organization passport", "Паспорт группы"),
            ["person-passport"] = ("{0} passport", "Паспорт: {0}"),
            ["passport-summary"] = ("{0} | {1} home, {2} away | {3} grounds, {4} cities, {5} countries",
                "{0} | дома: {1}, в гостях: {2} | стадионов: {3}, городов: {4}, стран: {5}"),
            ["passport-event"] = ("Event", "Мероприятие"),
            ["venue-home"] = ("Home", "Дома"),
            ["venue-away"] = ("Away", "В гостях")
        };

    private string WorkshopUi(string key, params object[] args) => LocalText(WorkshopText, key, args);

    /// <summary>A workshop tab whose node keeps its stable English name while the visible title follows the interface language.</summary>
    private VBoxContainer WorkshopTab(TabContainer tabs, string name, string titleKey)
    {
        var body = AddDetailTab(tabs, name);
        tabs.SetTabTitle(tabs.GetTabIdxFromControl(body), WorkshopUi(titleKey));
        return body;
    }

    // Fixed option captions. English returns the existing catalog label or enum name unchanged; the option metadata is always the
    // enum name or sector ID, so selections, drafts and commands never depend on the language.
    private string WorkshopSector(StandSector sector) => !_russian ? sector.Label : sector.Id switch
    {
        StandDesignCatalog.LowerBlock => "Домашняя трибуна, нижний ярус",
        StandDesignCatalog.CentreSection => "Домашняя трибуна, центральная часть",
        _ => sector.Label
    };

    private string WorkshopKind(DesignElementKind kind) => !_russian ? StandDesignCatalog.KindLabel(kind) : kind switch
    {
        DesignElementKind.Text => "надпись",
        DesignElementKind.Flags => "флаги",
        DesignElementKind.Cards => "карточки",
        DesignElementKind.FabricBanner => "тканевое полотно",
        DesignElementKind.Shape => "фигура",
        _ => StandDesignCatalog.KindLabel(kind)
    };

    private string WorkshopDesignMaterial(DesignMaterial material) => !_russian ? StandDesignCatalog.MaterialLabel(material) : material switch
    {
        DesignMaterial.Paper => "бумага",
        DesignMaterial.Card => "картон",
        DesignMaterial.Foil => "фольга",
        DesignMaterial.Cloth => "ткань",
        DesignMaterial.HeavyFabric => "плотная ткань",
        _ => StandDesignCatalog.MaterialLabel(material)
    };

    private string WorkshopBannerMaterial(BannerMaterial material) => !_russian ? BannerCatalog.MaterialLabel(material) : material switch
    {
        BannerMaterial.PaintedCloth => "ткань с росписью",
        BannerMaterial.SewnFabric => "шитое полотно",
        BannerMaterial.Vinyl => "винил",
        _ => BannerCatalog.MaterialLabel(material)
    };

    private string WorkshopColour(DesignColour colour) => !_russian ? colour.ToString() : colour switch
    {
        DesignColour.Red => "Красный",
        DesignColour.White => "Белый",
        DesignColour.Black => "Чёрный",
        DesignColour.Blue => "Синий",
        DesignColour.Yellow => "Жёлтый",
        DesignColour.Green => "Зелёный",
        DesignColour.Orange => "Оранжевый",
        DesignColour.Purple => "Фиолетовый",
        _ => colour.ToString()
    };

    private string WorkshopShape(DesignShape shape) => !_russian ? shape.ToString() : shape switch
    {
        DesignShape.Rectangle => "Прямоугольник",
        DesignShape.Diamond => "Ромб",
        DesignShape.Ellipse => "Овал",
        DesignShape.Triangle => "Треугольник",
        _ => shape.ToString()
    };

    private string WorkshopBannerStatus(BannerStatus status) => status switch
    {
        BannerStatus.Active => WorkshopUi("status-active"),
        BannerStatus.Retired => WorkshopUi("status-retired"),
        _ => status.ToString()
    };

    private string WorkshopVenue(MatchdayVenue venue) => venue switch
    {
        MatchdayVenue.Home => WorkshopUi("venue-home"),
        MatchdayVenue.Away => WorkshopUi("venue-away"),
        _ => venue.ToString()
    };

    /// <summary>The fixture as the interface writes it in Russian; English keeps the simulator's recorded label unchanged.</summary>
    private string WorkshopMatch(FixtureId fixtureId, string recorded) =>
        _russian && _world.Fixtures.Find(item => item.Id == fixtureId) is { } fixture ? FixtureLabel(fixture) : recorded;
}
