using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private FoldableContainer _networkPanel = null!;
    private RelationshipNetworkView _networkChart = null!;
    private LineEdit _networkSearch = null!;
    private OptionButton _networkTier = null!;
    private OptionButton _networkDepth = null!;
    private ItemList _networkList = null!;
    private Label _networkEmpty = null!;
    private VBoxContainer _networkInspector = null!;
    private OrganizationId? _networkObserver;
    private OrganizationId? _disclosedNetworkSubject;
    private Control _networkDetailMount;
    private VBoxContainer _networkIndex;
    private Label _networkSheetNumber;
    private Label _networkSummary;
    private readonly Dictionary<RelationshipTier, Button> _tierKeys = new();
    private HBoxContainer _networkSheetTools;
    private Button _networkPrevious, _networkNext;
    private Button _returnToIceberg;
    private ItemList _relationshipTimeline = null!;
    private Label _timelineDetail = null!;
    private IReadOnlyList<RelationshipNetworkView.Node> _networkNodes = Array.Empty<RelationshipNetworkView.Node>();
    private string[] _networkDepthLabels = Array.Empty<string>();

    private void BuildRelationshipNetwork(VBoxContainer workspace)
    {
        _networkPanel = new FoldableContainer
        {
            Name = "relationship-network", Title = BiographyText("Relationship iceberg", "Айсберг отношений"), Folded = false
        };
        StyleRegisterCover(_networkPanel);
        workspace.AddChild(_networkPanel);
        _networkPanel.AddThemeFontSizeOverride("font_size", 28);
        _networkPanel.AddThemeFontOverride("font", _displayFont);
        var page = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        page.AddThemeConstantOverride("separation", 6);
        _networkPanel.AddChild(page);
        // The rail counts groups once, even when the same contact has evidence at several depths.
        var tiers = Panel(page, PaperStyle(new Color("131a1c"), RuleInk, 12, 6), 1f);
        PrintPhoto(tiers.GetParent<Control>(), TerraceKitArt.Photo("material_graphite"), .52f, .4f);
        var key = new HBoxContainer { Name = "iceberg-tier-rail" };
        key.AddThemeConstantOverride("separation", 6);
        tiers.AddChild(key);
        _networkSummary = EditorialLabel(key, "", 26, Sheet);
        _networkSummary.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _networkSummary.VerticalAlignment = VerticalAlignment.Center;
        if (_displayFont != null) _networkSummary.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        _tierKeys.Clear();
        foreach (var tier in Enum.GetValues<RelationshipTier>())
        {
            var id = (int)tier + 1;
            var button = AddButton(key, TierMark(tier), () =>
            {
                _networkTier.Select(_networkTier.GetSelectedId() == id ? 0 : _networkTier.GetItemIndex(id));
                ApplyNetworkFilters();
            });
            button.Name = "iceberg-tier-" + tier;
            button.TooltipText = TierName(tier);
            button.AddThemeFontOverride("font", _figureFont);
            button.AddThemeFontSizeOverride("font_size", 19);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.SizeFlagsStretchRatio = .32f;
            _tierKeys.Add(tier, button);
        }
        var filters = new HFlowContainer { Name = "iceberg-toolbar", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        page.AddChild(filters);
        var spread = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 13);
        page.AddChild(spread);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 2.8f };
        spread.AddChild(body);
        var dock = Panel(spread, PaperStyle(new Color("242625"), RuleInk, 12, 12), 1f);
        var backingPanel = (PanelContainer)dock.GetParent();
        if (TerraceKitArt.Skin("panel_dark", 12) is { } backing)
            backingPanel.AddThemeStyleboxOverride("panel", backing);
        backingPanel.CustomMinimumSize = new Vector2(280, 0);
        _networkSheetTools = new HBoxContainer { Name = "relationship-network-sheet-tools" };
        dock.AddChild(_networkSheetTools);
        _networkPrevious = AddButton(_networkSheetTools, "‹", () => _networkChart.TurnSheet(-1));
        _networkPrevious.Name = "relationship-sheet-previous";
        _networkPrevious.TooltipText = BiographyText("Previous map sheet (Page Up)", "Предыдущий лист (Page Up)");
        _networkSheetNumber = BoldLabel(_networkSheetTools, "", 18, Sheet);
        _networkSheetNumber.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _networkSheetNumber.HorizontalAlignment = HorizontalAlignment.Center;
        _networkNext = AddButton(_networkSheetTools, "›", () => _networkChart.TurnSheet(1));
        _networkNext.Name = "relationship-sheet-next";
        _networkNext.TooltipText = BiographyText("Next map sheet (Page Down)", "Следующий лист (Page Down)");
        _networkSheetTools.Hide();
        _networkIndex = new VBoxContainer { Name = "relationship-network-field-index" };
        _networkIndex.AddThemeConstantOverride("separation", 9);
        dock.AddChild(_networkIndex);
        _networkInspector = new VBoxContainer { Name = "relationship-network-inspector" };
        dock.AddChild(_networkInspector);
        _networkDetailMount = _networkInspector;
        _networkDetailMount.Hide();
        _networkSearch = new LineEdit
        {
            Name = "relationship-network-search", PlaceholderText = RelationshipUi("network.search"),
            ClearButtonEnabled = true, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(220, 0)
        };
        filters.AddChild(_networkSearch);
        _networkTier = new OptionButton { Name = "relationship-network-tier" };
        _networkTier.AddItem(RelationshipUi("network.all-tiers"), 0);
        foreach (var tier in Enum.GetValues<RelationshipTier>())
            _networkTier.AddItem(TierName(tier), (int)tier + 1);
        filters.AddChild(_networkTier);
        _networkDepthLabels =
        [
            RelationshipUi("network.public"), RelationshipUi("network.confirmed"), RelationshipUi("network.unverified")
        ];
        _networkDepth = new OptionButton { Name = "relationship-network-depth" };
        _networkDepth.AddItem(RelationshipUi("network.all-depths"), 0);
        for (var i = 0; i < _networkDepthLabels.Length; i++)
            _networkDepth.AddItem(_networkDepthLabels[i], i + 1);
        filters.AddChild(_networkDepth);

        var tools = filters;
        var toggle = new CheckButton { Text = BiographyText("List", "Список"), TooltipText = RelationshipUi("network.list"), Name = "relationship-network-list-mode" };
        tools.AddChild(toggle);
        var magnification = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        dock.AddChild(magnification);
        var zoomOut = AddButton(magnification, "−", () => _networkChart.ChangeZoom(-0.2f));
        var zoomIn = AddButton(magnification, "+", () => _networkChart.ChangeZoom(0.2f));
        var reset = AddButton(magnification, "1:1", () => _networkChart.ResetCamera());

        _networkChart = new RelationshipNetworkView
        {
            Name = "relationship-network-chart", PlateFont = _displayFont,
            TooltipText = BiographyText("Arrows move between entries. Enter opens the dossier.", "Стрелки — выбор связи. Enter — открыть досье."),
            UnchartedCaption = BiographyText("Undocumented depths", "Неизученная глубина")
        };
        body.AddChild(_networkChart);
        _networkChart.NodeChosen += ChooseRelationshipNetworkNode;
        _networkChart.ReturnRequested += ReturnToIceberg;
        _networkChart.SheetChanged += RefreshIcebergSheet;
        zoomOut.TooltipText = RelationshipUi("network.zoom-out");
        zoomIn.TooltipText = RelationshipUi("network.zoom-in");
        reset.TooltipText = RelationshipUi("network.reset");
        _networkList = NewList(115);
        _networkList.Name = "relationship-network-known-list";
        _networkList.Hide();
        body.AddChild(_networkList);
        _networkList.ItemActivated += row => ChooseRelationshipNetworkNode(_networkList.GetItemMetadata((int)row).AsString());
        var open = AddButton(tools, RelationshipUi("network.open"), () =>
        {
            var selected = _networkList.GetSelectedItems();
            if (selected.Length > 0) ChooseRelationshipNetworkNode(_networkList.GetItemMetadata(selected[0]).AsString());
        });
        open.Hide();
        toggle.Toggled += list =>
        {
            _networkChart.Visible = zoomOut.Visible = zoomIn.Visible = reset.Visible = !list;
            _networkList.Visible = open.Visible = list;
            RefreshIcebergSheet();
            if (list) _networkList.GrabFocus();
        };

        _networkEmpty = RelationshipBody(body);
        _networkEmpty.Text = RelationshipUi("network.empty");
        _networkEmpty.Hide();
        _networkPanel.FoldingChanged += folded => { if (!folded) RefreshRelationshipNetwork(); };
        _networkSearch.TextChanged += _ => ApplyNetworkFilters();
        _networkTier.ItemSelected += _ => ApplyNetworkFilters();
        _networkDepth.ItemSelected += _ => ApplyNetworkFilters();
        _networkSearch.TextSubmitted += _ =>
        {
            if (_networkList.Visible) _networkList.GrabFocus();
            else _networkChart.GrabFocus();
        };
    }

    private void RefreshIcebergSheet()
    {
        _networkSheetTools.Visible = _networkChart.Visible && _networkChart.SheetCount > 1;
        _networkPrevious.Disabled = _networkChart.SheetNumber == 1;
        _networkNext.Disabled = _networkChart.SheetNumber == _networkChart.SheetCount;
        _networkSheetNumber.Text = BiographyText("Sheet", "Лист") + $" {_networkChart.SheetNumber} / {_networkChart.SheetCount}";
    }

    private void ApplyNetworkFilters()
    {
        _networkChart.ResetCamera();
        ShowRelationshipNetwork();
    }

    private void RefreshRelationshipNetwork()
    {
        if (_networkPanel.Folded || !_networkPanel.IsVisibleInTree()) return;
        var observer = GetSelectedOrganization().Id;
        _networkChart.ObserverBadge = ClubBadge(GetSelectedOrganization().ClubId);
        if (_networkObserver != observer)
        {
            _networkObserver = observer;
            _disclosedNetworkSubject = null;
            _networkChart.ResetCamera();
            _networkSearch.Text = "";
            _networkDepth.Select(0);
            _networkTier.Select(0);
        }
        _networkNodes = _world.Organizations.Values.Where(subject => subject.Id != observer)
            .Select(subject => _simulator.ViewIceberg(observer, subject.Id))
            .Select(RelationshipMapNode).OfType<RelationshipNetworkView.Node>()
            .OrderBy(node => node.Title, StringComparer.Create(UiCulture, ignoreCase: false)).ToArray();
        ShowRelationshipNetwork();
    }

    private RelationshipNetworkView.Node RelationshipMapNode(RelationshipIcebergView dossier)
    {
        var knownPublicly = dossier.AboveSurface.Any(entry => entry.WordingKey is "shared-club" or "exchange"
            || entry.Basis is "Public partnership" or "Visible disagreement" or "Public meeting");
        var knownPrivately = dossier.BelowSurface.Count > 0 || dossier.Claims.Any(claim => claim.Status == ClaimStatus.Confirmed);
        if (!knownPublicly && !knownPrivately && dossier.Claims.Count == 0) return null;
        var depths = new List<RelationshipNetworkView.Depth>();
        if (knownPublicly) depths.Add(RelationshipNetworkView.Depth.Public);
        if (knownPrivately) depths.Add(RelationshipNetworkView.Depth.Confirmed);
        if (dossier.Claims.Any(claim => claim.Status != ClaimStatus.Confirmed)) depths.Add(RelationshipNetworkView.Depth.Unverified);
        return new RelationshipNetworkView.Node(dossier.SubjectId.Value.ToString(), dossier.SubjectName,
            TierName(dossier.Tier.Visible), depths[0]) { KnownDepths = depths, Grade = TierMark(dossier.Tier.Visible),
                Badge = ClubBadge(_world.Organizations[dossier.SubjectId].ClubId),
                ShortTierLabel = dossier.Tier.Visible == RelationshipTier.Unknown ? BiographyText("Unrated", "Тир не определён") : null };
    }

    private void ShowRelationshipNetwork()
    {
        var query = _networkSearch.Text.Trim();
        var tierId = _networkTier.GetSelectedId();
        var depthId = _networkDepth.GetSelectedId();
        var tierLabel = tierId == 0 ? null : TierName((RelationshipTier)(tierId - 1));
        var matches = _networkNodes.Where(node => (depthId == 0 || node.KnownDepths.Any(layer => (int)layer + 1 == depthId))
            && (query.Length == 0 || UiCulture.CompareInfo.IndexOf(node.Title, query,
                System.Globalization.CompareOptions.IgnoreCase) >= 0)).ToArray();
        var nodes = matches.Where(node => tierLabel is null || node.TierLabel == tierLabel).ToArray();
        _networkSummary.Text = BiographyText($"GROUPS BY TIER   /   {nodes.Length}", $"ГРУППЫ ПО ТИРАМ   /   {nodes.Length}");
        foreach (var (tier, button) in _tierKeys)
        {
            var mark = TierMark(tier);
            var count = matches.Count(node => node.Grade == mark);
            var active = tierId == (int)tier + 1;
            button.Text = $"{mark}   {count}";
            button.AccessibilityName = $"{TierName(tier)} · {count}";
            button.Disabled = !active && count == 0;
            button.Flat = !active && count == 0;
            button.AddThemeColorOverride("font_disabled_color", new Color("989991"));
            button.AddThemeColorOverride("font_color", active ? Ink : Sheet);
            button.AddThemeColorOverride("font_focus_color", active ? Ink : Sheet);
            button.AddThemeColorOverride("font_hover_color", Colors.White);
            var tint = tier switch
            {
                RelationshipTier.S or RelationshipTier.A or RelationshipTier.B => new Color("305849"),
                RelationshipTier.E or RelationshipTier.F => Burgundy,
                _ => new Color("443e34")
            };
            TerracePresentation.UseStyle(button, "normal", PaperStyle(active ? TerraceDesign.Focus : tint, Ink, 5, 3));
        }
        var current = _disclosedNetworkSubject?.Value.ToString() ?? string.Empty;
        if (!nodes.Any(node => node.Id == current) || _disclosedNetworkSubject != _icebergSubjectId)
        {
            _disclosedNetworkSubject = null;
            current = string.Empty;
        }
        var plotted = nodes.SelectMany(node => node.KnownDepths.Where(layer => depthId == 0 || (int)layer + 1 == depthId)
            .Select(layer => node with { Layer = layer })).ToArray();
        _networkChart.Present(GetSelectedOrganization().Name, _networkDepthLabels, plotted, current);
        _networkList.Clear();
        foreach (var node in nodes)
        {
            var depths = string.Join(" / ", node.KnownDepths.Where(layer => depthId == 0 || (int)layer + 1 == depthId)
                .Select(layer => _networkDepthLabels[(int)layer]));
            var row = _networkList.AddItem($"{node.Title} · {node.TierLabel} · {depths}");
            _networkList.SetItemMetadata(row, node.Id);
            if (node.Id == current) _networkList.Select(row);
        }
        _networkEmpty.Visible = nodes.Length == 0;
        ClearChildren(_networkInspector);
        var selected = nodes.FirstOrDefault(node => node.Id == current);
        _networkDetailMount.Visible = selected is not null;
        _networkIndex.Visible = selected is null;
        if (selected is null)
        {
            ClearChildren(_networkIndex);
            var cover = Panel(_networkIndex, PaperStyle(Ink, Ink, 12, 10), 1f);
            var file = cover.GetParent<Control>();
            file.CustomMinimumSize = new Vector2(0, 130);
            PrintPhoto(file, (Texture2D)TerraceKitArt.Crop("ref13", new Rect2(496,180,839,341))
                ?? GD.Load<Texture2D>("res://art/supporter-register.jpg"), .44f, .46f);
            BoldLabel(cover, LongDate(_world.CurrentDate), 17, new Color("edcd96"));
            var headingLabel = EditorialLabel(cover, BiographyText("FIELD NOTES", "ЖУРНАЛ СВЕДЕНИЙ"), 30, Sheet);
            if (_displayFont != null) headingLabel.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
            OverviewLabel(cover, GetSelectedOrganization().Name, 19, Sheet);
            for (int i = 0; i < _networkDepthLabels.Length; i++)
            {
                var layer = i;
                if (depthId != 0 && depthId != i + 1) continue;
                Rule(_networkIndex, RuleInk, 1);
                var count = nodes.Count(n => n.KnownDepths.Contains((RelationshipNetworkView.Depth)layer));
                var label = _networkDepthLabels[i] + "  ·  " + count;
                if (count == 0) OverviewLabel(_networkIndex, label, 18, new Color("b4b1a6"));
                else RoomLink(_networkIndex, label, () =>
                {
                    _networkDepth.Select(layer + 1);
                    ApplyNetworkFilters();
                    _networkChart.GrabFocus();
                });
            }
            Rule(_networkIndex, RuleInk, 1);
            if (nodes.Length > 0)
            {
                var book = DocumentSurface(_networkIndex, "archive_folder", new Color("e2d4b8"), 1, 10, 8);
                book.Name = "iceberg-visible-index";
                var heading = BoldLabel(book, BiographyText("Group files", "Дела групп").ToUpper(UiCulture), 16, Burgundy);
                heading.AddThemeFontOverride("font", _figureFont);
                foreach (var node in nodes.Take(4))
                {
                    var line = RoomLink(book, node.Grade + "   /   " + node.Title, () => ChooseRelationshipNetworkNode(node.Id));
                    if (Guid.TryParse(node.Id, out var key) && _world.Organizations.TryGetValue(new OrganizationId(key), out var contact))
                    {
                        line.Icon = ClubBadge(contact.ClubId);
                        line.AddThemeConstantOverride("icon_max_width", 26);
                    }
                    line.TooltipText = node.Title + " · " + node.TierLabel;
                    line.Name = "iceberg-file-" + node.Id;
                    line.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                    line.ClipText = true;
                    line.Alignment = HorizontalAlignment.Left;
                    line.AddThemeFontSizeOverride("font_size", 17);
                }
            }
            OverviewLabel(_networkIndex, BiographyText(
                "Depth shows the evidence available. The tier beside a name shows your relationship.",
                "Глубина показывает, что вам известно. Тир у названия показывает характер отношений."), 17, TerraceDesign.Muted)
                .Name = "iceberg-reading-key";
            return;
        }
        _returnToIceberg = RoomLink(_networkInspector, BiographyText("Full map", "Вся карта"), ReturnToIceberg);
        _returnToIceberg.Name = "relationship-network-back";
        // Collapsing the dock changes the scrollable document under the pointer.
        _returnToIceberg.ActionMode = BaseButton.ActionModeEnum.Press;
        _returnToIceberg.TooltipText = BiographyText("Return to the full map (Esc)", "Вернуться к полной карте (Esc)");
        var view = _simulator.ViewIceberg(GetSelectedOrganization().Id, new OrganizationId(Guid.Parse(selected.Id)));
        var jacket = Panel(_networkInspector, PaperStyle(Ink, Ink, 12, 9), 1);
        var mount = jacket.GetParent<Control>();
        mount.CustomMinimumSize = new Vector2(0, 124);
        PrintPhoto(mount, TerraceKitArt.Photo("world_ground_gate") ?? GD.Load<Texture2D>("res://art/supporter-register.jpg"), .39f, .48f);
        jacket.Alignment = BoxContainer.AlignmentMode.Center;
        var headingRow = Columns(jacket, 10);
        headingRow.Name = "iceberg-dossier-heading";
        ClubPrint(headingRow, _world.Clubs[_world.Organizations[view.SubjectId].ClubId], 53);
        var title = EditorialLabel(headingRow, selected.Title, 29, Sheet);
        if (_displayFont != null) title.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.VerticalAlignment = VerticalAlignment.Center;
        BoldLabel(jacket, BiographyText("Relationship grade", "Тир отношений") + " · " + selected.TierLabel, 19, new Color("f5d298"));
        EvidenceStrip(_networkInspector, view);
        var focusedLayer = _networkChart.FocusedLayer(selected.Id);
        if (focusedLayer == RelationshipNetworkView.Depth.Confirmed) PrivateNote();
        if (focusedLayer == RelationshipNetworkView.Depth.Unverified) Report();
        PublicRecord();
        if (focusedLayer != RelationshipNetworkView.Depth.Confirmed) PrivateNote();
        if (focusedLayer != RelationshipNetworkView.Depth.Unverified) Report();

        void PublicRecord()
        {
            Rule(_networkInspector, RuleInk, 1);
            BoldLabel(_networkInspector, RelationshipUi("public.title"), 20, new Color("b8cacf"));
            var known = view.AboveSurface.Where(item => item.Date.HasValue)
                .OrderByDescending(item => item.Date).FirstOrDefault();
            if (known is not null)
            {
                BoldLabel(_networkInspector, IcebergEvidenceBasis(known) + " · " + LongDate(known.Date!.Value), 17,
                    new Color("dcbd91")).Name = "relationship-evidence-source";
                EditorialLabel(_networkInspector, IcebergEvidenceWording(known), 21, Sheet);
            }
            else if (view.AboveSurface.FirstOrDefault(e => e.WordingKey == "shared-club") is { } publicFile)
                OverviewLabel(_networkInspector, IcebergEvidenceBasis(publicFile) + " · " +
                    BiographyText("undated", "без даты"), 17, new Color("dcbd91")).Name = "relationship-evidence-source";
            foreach (var fact in view.AboveSurface.Where(item => item.WordingKey is "shared-club" or "principles" or "leader").Take(3))
                OverviewLabel(_networkInspector, IcebergEvidenceWording(fact), 18, Sheet);
        }
        void PrivateNote()
        {
            var privateNote = view.BelowSurface.OrderByDescending(note => note.Date).FirstOrDefault();
            if (privateNote is not null)
            {
                Rule(_networkInspector, RuleInk, 1);
                BoldLabel(_networkInspector, RelationshipUi("network.confirmed"), 17, new Color("a6c8c8"));
                OverviewLabel(_networkInspector, IcebergEvidenceLine(privateNote), 18, Sheet);
            }
        }
        void Report()
        {
            var claim = view.Claims.OrderByDescending(item => item.LearnedOn).FirstOrDefault();
            if (claim is not null)
            {
                Rule(_networkInspector, RuleInk, 1);
                BoldLabel(_networkInspector, IcebergClaimLabel(claim.Status) + " · " + OverviewDate(claim.LearnedOn), 17, new Color("ebb399"));
                if (claim.EvidenceDetails.OrderBy(item => item.Date).LastOrDefault() is { } source)
                    OverviewLabel(_networkInspector, RelationshipUi($"claims.method-{source.Method}") + " · " + LongDate(source.Date),
                        17, new Color("dcbd91")).Name = "relationship-claim-source";
                EditorialLabel(_networkInspector, IcebergClaimStatement(claim.LeadId, claim.Statement), 21, Sheet);
            }
        }
        var sources = view.AboveSurface.Where(item => item.Date.HasValue)
            .Select(item => (On: item.Date.Value, Text: IcebergEvidenceWording(item)))
            .Concat(view.Claims.SelectMany(c => c.EvidenceDetails)
                .Select(e => (On: e.Date, Text: RelationshipUi($"claims.method-{e.Method}"))))
            .Distinct().OrderByDescending(item => item.On).ToArray();
        if (sources.Length > 1)
        {
            var history = new FoldableContainer { Name = "iceberg-source-history", Folded = true,
                Title = BiographyText($"Dated sources  ·  {sources.Length}", $"Источники по датам  ·  {sources.Length}") };
            _networkInspector.AddChild(history);
            StyleRegisterCover(history);
            var chronicle = new VBoxContainer();
            history.AddChild(chronicle);
            foreach (var item in sources)
            {
                BoldLabel(chronicle, LongDate(item.On), 17, Burgundy).AddThemeFontOverride("font", _figureFont);
                OverviewLabel(chronicle, item.Text, 18, Ink);
            }
        }
        RoomLink(_networkInspector, BiographyText("Read the dossier", "Открыть досье"), () =>
        {
            _icebergSubjectSelector.GrabFocus();
            _campaignScroll.EnsureControlVisible(_icebergSubjectSelector);
        });
    }

    public override void _ShortcutInput(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Keycode: Key.Escape } || _disclosedNetworkSubject is null ||
            !_networkPanel.IsVisibleInTree() || GetViewport().GuiGetFocusOwner() is not { } focus || !_networkPanel.IsAncestorOf(focus)) return;
        ReturnToIceberg();
        GetViewport().SetInputAsHandled();
    }

    private void ReturnToIceberg()
    {
        _disclosedNetworkSubject = null;
        _networkChart.ResetCamera();
        ShowRelationshipNetwork();
        if (_networkList.Visible) _networkList.GrabFocus();
        else
        {
            _networkChart.GrabFocus();
            _campaignScroll.ScrollVertical = 0;
        }
    }

    private void ChooseRelationshipNetworkNode(string identity)
    {
        if (!_networkNodes.Any(node => node.Id == identity) || !Guid.TryParse(identity, out var id)) return;
        _disclosedNetworkSubject = _icebergSubjectId = new OrganizationId(id);
        RefreshIceberg();
    }

    // All five readings come from the observer projection. No private world queries.
    private void EvidenceStrip(VBoxContainer parent, RelationshipIcebergView view)
    {
        var paper = DocumentSurface(parent, "archive_folder", new Color("dfd0b4"), 1, 13, 11);
        paper.Name = "iceberg-evidence-strip";
        var stamps = new HBoxContainer();
        stamps.AddThemeConstantOverride("separation", 3);
        paper.AddChild(stamps);
        foreach (var grade in Enum.GetValues<RelationshipTier>())
        {
            var chosen = grade == view.Tier.Visible;
            var fill = chosen ? Burgundy : new Color("e8deca");
            var tab = Panel(stamps, PaperStyle(fill, chosen ? Burgundy : RuleInk, 2, 2), 1f);
            var mark = BoldLabel(tab, grade == RelationshipTier.Unknown ? "?" : grade.ToString(), 19, chosen ? Sheet : Ink);
            mark.HorizontalAlignment = HorizontalAlignment.Center;
            mark.AddThemeFontOverride("font", _figureFont);
        }
        // Preserve the difference between a report and a dated public observation.
        var evidence = view.AboveSurface.Where(e => e.Date.HasValue).Select(e => (Day:e.Date.Value, Source:BiographyText("Public", "Открыто"), Text:IcebergEvidenceLine(e)))
            .Concat(view.BelowSurface.Where(e => e.Date.HasValue).Select(e => (Day:e.Date.Value, Source:BiographyText("Confirmed", "Подтверждено"), Text:IcebergEvidenceLine(e))))
            .Concat(view.Claims.Select(c => (Day:c.LearnedOn, Source:IcebergClaimLabel(c.Status), Text:IcebergClaimStatement(c.LeadId,c.Statement))))
            .OrderByDescending(entry => entry.Day).Take(12).ToArray();
        if (evidence.Length > 0)
        {
            Rule(paper, RuleInk, 1);
            var dates = new OptionButton { Name = "iceberg-observed-on", FitToLongestItem = false, ClipText = true };
            paper.AddChild(dates);
            foreach (var item in evidence) dates.AddItem(OverviewDate(item.Day) + "  /  " + item.Source);
            var quote = OverviewLabel(paper, evidence[0].Text, 17, Ink);
            quote.AddThemeFontOverride("font", _editorialFont);
            dates.ItemSelected += index => quote.Text = evidence[(int)index].Text;
        }
        var observed = view.Tier.Inputs;
        if (observed.Partnerships > 0 || observed.OpenGrievances.Count > 0)
        {
            var state = BiographyText($"Partnerships  {observed.Partnerships}", $"Союзы  {observed.Partnerships}");
            BoldLabel(paper, state, 17, Ink);
            foreach (var grievance in observed.OpenGrievances.OrderBy(g => g.Since).Take(3))
                OverviewLabel(paper, BiographyText("Dispute since ", "Спор с ") + MatchDate(grievance.Since), 17, Burgundy);
        }
        var observations = view.Observations;
        string certainty = Ui(view.Tier.Confidence switch { TierConfidence.High => "iceberg-confidence-high",
            TierConfidence.Moderate => "iceberg-confidence-moderate", _ => "iceberg-confidence-low" });
        var confidence = view.Tier.Visible == RelationshipTier.Unknown ?
            Ui("iceberg-insufficient", view.Tier.Inputs.Evidence, _simulator.TierPolicy.MinimumEvidence) :
            Ui("iceberg-confidence", certainty, view.Tier.Inputs.Evidence);
        OverviewLabel(paper, confidence, 17, Ink);
        if (view.Tier.IfOpenClaimsHold is { } estimate && estimate != view.Tier.Visible)
            BoldLabel(paper, BiographyText("If the reports hold", "Если сведения подтвердятся") + " · " + TierName(estimate), 17, Burgundy);
        string[] labels = { BiographyText("Public", "Открыто"), BiographyText("Confirmed", "Подтверждено"),
            BiographyText("Reports", "Сообщения"), BiographyText("Known disputes", "Известные обиды"), BiographyText("Uncharted","Неизвестно") };
        int[] counts = { view.AboveSurface.Count, view.BelowSurface.Count, view.Claims.Count, view.Tier.Inputs.OpenGrievances.Count };
        for (int i = 0; i < labels.Length; i++)
        {
            var row = new HBoxContainer();
            paper.AddChild(row);
            var caption = OverviewLabel(row, labels[i], 16, Ink);
            caption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var number = BoldLabel(row, i < counts.Length ? counts[i].ToString(UiCulture) : "?", 16, Burgundy);
            number.AddThemeFontOverride("font", _figureFont);
            number.AutowrapMode = TextServer.AutowrapMode.Off;
        }
        if (observations.Accepted + observations.Declined + observations.Repaid + observations.Missed > 0)
            OverviewLabel(paper, BiographyText($"Accepted {observations.Accepted} · Declined {observations.Declined}\nRepaid {observations.Repaid} · Missed {observations.Missed}",
                $"Принято {observations.Accepted} · Отказов {observations.Declined}\nВозвращено {observations.Repaid} · Просрочено {observations.Missed}"), 17, Ink);
    }

    private void BuildRelationshipTimeline(VBoxContainer parent)
    {
        var panel = new FoldableContainer { Name = "dossier-chronology", Title = RelationshipUi("network.timeline"), Folded = true };
        parent.AddChild(panel);
        var body = new VBoxContainer();
        panel.AddChild(body);
        _contactsRecord = ColumnBody(body);
        _contactsRecord.Name = "contact-record";
        _relationshipTimeline = NewList(98);
        _relationshipTimeline.Name = "relationship-timeline";
        StyleRegisterIndex(_relationshipTimeline);
        body.AddChild(_relationshipTimeline);
        _timelineDetail = RelationshipBody(body);
        _relationshipTimeline.ItemSelected += row => _timelineDetail.Text = _relationshipTimeline.GetItemMetadata((int)row).AsString();
    }

    private void RefreshRelationshipTimeline(RelationshipIcebergView view)
    {
        PrintContacts(view);
        var selected = _relationshipTimeline.GetSelectedItems();
        var last = selected.Length == 0 ? null : _relationshipTimeline.GetItemMetadata(selected[0]).AsString();
        _relationshipTimeline.Clear();
        _timelineDetail.Text = string.Empty;
        if (view is null) return;
        var recorded = view.AboveSurface.Concat(view.BelowSurface).Where(entry => entry.Date.HasValue)
            .Select(entry => (Date: entry.Date!.Value, Wording: IcebergEvidenceWording(entry) + " · " + IcebergEvidenceBasis(entry)));
        var claims = view.Claims.Select(claim => (Date: claim.LearnedOn,
            Wording: $"[{IcebergClaimLabel(claim.Status)}] {IcebergClaimStatement(claim.LeadId, claim.Statement)}"));
        foreach (var (date, wording) in recorded.Concat(claims).OrderByDescending(entry => entry.Date).Take(100))
        {
            var row = _relationshipTimeline.AddItem($"{FormatDate(date)}    /    {wording}");
            _relationshipTimeline.SetItemMetadata(row, LongDate(date) + "   /   " + wording);
            _relationshipTimeline.SetItemTooltip(row, wording);
        }
        if (_relationshipTimeline.ItemCount > 0)
        {
            int row = Enumerable.Range(0, _relationshipTimeline.ItemCount).FirstOrDefault(i =>
                _relationshipTimeline.GetItemMetadata(i).AsString() == last);
            _relationshipTimeline.Select(row);
            _relationshipTimeline.EnsureCurrentIsVisible();
            _timelineDetail.Text = _relationshipTimeline.GetItemMetadata(row).AsString();
        }
        else
            _relationshipTimeline.SetItemSelectable(_relationshipTimeline.AddItem(RelationshipUi("network.no-history")), false);
    }
}
