using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Application;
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
    private VBoxContainer _networkInspector = null!;
    private OrganizationId? _networkObserver;
    private OrganizationId? _disclosedNetworkSubject;
    private ReadingDesk _relationshipDesk;
    private RelationshipNetworkView.Node[] _filteredContacts = [];
    private string _mapCursor;
    private RelationshipNetworkView.Depth? _mapLayer;
    private VBoxContainer _networkIndex;
    private Label _networkSheetNumber;
    private Label _networkSummary;
    private readonly Dictionary<RelationshipTier, Button> _tierKeys = new();
    private HBoxContainer _networkSheetTools;
    private Button _networkPrevious, _networkNext;
    private Button _returnToIceberg;
    private ItemList _relationshipTimeline = null!;
    private LineEdit _timelineFilter;
    private OptionButton _contactRange;
    private int _rangeStart = -1;
    private const int ContactsPerRange = 12;
    private OrganizationId? _timelineObserver, _timelineSubject;
    private Label _timelineDetail = null!;
    private Button _timelinePaper = null!;
    private readonly Dictionary<int, EventId> _timelineRecords = new();
    private EventId? _timelineRecord;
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
        _networkSummary = EditorialLabel(key, "", 23, Sheet);
        _networkSummary.Name = "iceberg-reading-key";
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
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.84f };
        spread.AddChild(body);
        var dock = Panel(spread, PaperStyle(new Color("242625"), RuleInk, 12, 12), 1f);
        var backingPanel = (PanelContainer)dock.GetParent();
        if (TerraceKitArt.Skin("panel_dark", 12) is { } backing)
            backingPanel.AddThemeStyleboxOverride("panel", backing);
        backingPanel.CustomMinimumSize = new Vector2(395, 0);
        backingPanel.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        backingPanel.Name = "relationship-contact-file";
        dock.AddThemeConstantOverride("separation", 6);
        _networkSheetTools = new HBoxContainer { Name = "relationship-network-sheet-tools" };
        dock.AddChild(_networkSheetTools);
        _contactRange = new OptionButton
        {
            Name = "relationship-contact-range", FitToLongestItem = false, ClipText = true,
            CustomMinimumSize = new Vector2(122, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AccessibilityName = BiographyText("Known groups by name", "Известные группы по алфавиту")
        };
        _contactRange.ItemSelected += index =>
        {
            _rangeStart = ((int)index - 1) * ContactsPerRange;
            _networkChart.ResetCamera();
            ShowRelationshipNetwork();
        };
        _networkSheetTools.AddChild(_contactRange);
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
        _networkInspector.AddThemeConstantOverride("separation", 7);
        _networkInspector.Hide();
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
        key.AddChild(magnification);
        _networkChart.NodeHighlighted += (id, layer) => PreviewContact(id, layer);
        _networkChart.NodeChosen += ChooseRelationshipNetworkNode;
        _networkChart.IndexChosen += (position, id) =>
        {
            _rangeStart = position / ContactsPerRange * ContactsPerRange;
            _mapCursor = id;
            _mapLayer = null;
            _disclosedNetworkSubject = null;
            ShowRelationshipNetwork();
            _networkChart.GrabFocus();
        };
        _networkChart.ReturnRequested += ReturnToIceberg;
        _networkChart.SheetChanged += RefreshIcebergSheet;
        zoomOut.TooltipText = RelationshipUi("network.zoom-out");
        zoomIn.TooltipText = RelationshipUi("network.zoom-in");
        reset.TooltipText = RelationshipUi("network.reset");
        _networkList = NewList(380);
        StyleRegisterIndex(_networkList);
        RegisterEndKeys(_networkList);
        _networkList.AddThemeConstantOverride("v_separation", 11);
        _networkList.Name = "relationship-network-known-list";
        _networkList.Hide();
        body.AddChild(_networkList);
        _networkList.ItemSelected += row =>
        {
            var id = _networkList.GetItemMetadata((int)row).AsString();
            _networkChart.ShowContact(id);
            PreviewContact(id, _networkChart.FocusedLayer(id));
        };
        _networkList.ItemActivated += row => ChooseRelationshipNetworkNode(_networkList.GetItemMetadata((int)row).AsString());
        var open = AddButton(tools, RelationshipUi("network.open"), () =>
        {
            var selected = _networkList.GetSelectedItems();
            if (selected.Length > 0) ChooseRelationshipNetworkNode(_networkList.GetItemMetadata(selected[0]).AsString());
        });
        open.Hide();
        toggle.Toggled += list =>
        {
            _networkChart.Visible = magnification.Visible = !list;
            _networkList.Visible = open.Visible = list;
            RefreshIcebergSheet();
            if (list)
            {
                _networkList.GrabFocus();
                _networkList.EnsureCurrentIsVisible();
            }
            else _networkChart.GrabFocus();
        };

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
        var pages = _networkChart.Visible && _networkChart.SheetCount > 1;
        _networkSheetTools.Visible = _contactRange.Visible || pages;
        _networkPrevious.Visible = _networkNext.Visible = _networkSheetNumber.Visible = pages;
        _networkPrevious.Disabled = _networkChart.SheetNumber == 1;
        _networkNext.Disabled = _networkChart.SheetNumber == _networkChart.SheetCount;
        _networkSheetNumber.Text = BiographyText("Sheet", "Лист") + $" {_networkChart.SheetNumber} / {_networkChart.SheetCount}";
    }

    private void ApplyNetworkFilters()
    {
        _rangeStart = -1;
        _networkChart.ResetCamera();
        ShowRelationshipNetwork();
    }

    // These are observer-safe labels and badges only. The dossier still reads
    // live evidence. Re-entering an unchanged page must not scan decades of
    // history once per organization. Never share a projection between scenes.
    private CampaignSimulator _contactProjectionSource;
    private bool _contactProjectionRussian;

    private void RefreshRelationshipNetwork()
    {
        if (_networkPanel.Folded || !_networkPanel.IsVisibleInTree()) return;
        var observer = GetSelectedOrganization().Id;
        _networkChart.ObserverBadge = ClubBadge(GetSelectedOrganization().ClubId);
        if (_networkObserver != observer)
        {
            _contactProjectionSource = null;
            _networkObserver = observer;
            _rangeStart = -1;
            _disclosedNetworkSubject = null;
            _mapCursor = null;
            _mapLayer = null;
            _networkChart.ResetCamera();
            _networkSearch.Text = "";
            _networkDepth.Select(0);
            _networkTier.Select(0);
        }
        if (!ReferenceEquals(_contactProjectionSource, _simulator) || _contactProjectionRussian != _russian)
        {
            _networkNodes = _world.Organizations.Values.Where(subject => subject.Id != observer)
                .Select(subject => _simulator.ViewIceberg(observer, subject.Id))
                .Select(RelationshipMapNode).OfType<RelationshipNetworkView.Node>()
                .OrderBy(node => node.Title, StringComparer.Create(UiCulture, ignoreCase: false)).ToArray();
            _contactProjectionSource = _simulator;
            _contactProjectionRussian = _russian;
        }
        ShowRelationshipNetwork();
    }

    private RelationshipNetworkView.Node RelationshipMapNode(RelationshipIcebergView dossier)
    {
        var knowledge = ContactKnowledge.For(GetSelectedOrganization().Id, dossier);
        if (!knowledge.Known) return null;
        var depths = new List<RelationshipNetworkView.Depth>();
        if (knowledge.Public) depths.Add(RelationshipNetworkView.Depth.Public);
        if (knowledge.Confirmed) depths.Add(RelationshipNetworkView.Depth.Confirmed);
        if (knowledge.Unverified) depths.Add(RelationshipNetworkView.Depth.Unverified);
        var name = PilotNames.Of(_world.Organizations[dossier.SubjectId]);
        return new RelationshipNetworkView.Node(dossier.SubjectId.Value.ToString(), name.In(_russian),
            TierName(dossier.Tier.Visible), depths[0]) { AlternateTitle = name.In(!_russian), KnownDepths = depths, Grade = TierMark(dossier.Tier.Visible),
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
                System.Globalization.CompareOptions.IgnoreCase) >= 0
                || node.AlternateTitle?.Contains(query, StringComparison.OrdinalIgnoreCase) == true)).ToArray();
        var nodes = matches.Where(node => tierLabel is null || node.TierLabel == tierLabel).ToArray();
        var compact = matches.Select(n => n.Grade).Distinct().Count() <= 2;
        _networkSummary.Text = compact
            ? BiographyText("Depth — evidence type     /     Tier — relationship", "Глубина — тип сведений     /     Тир — характер отношений")
            : BiographyText($"GROUPS   /   {nodes.Length}", $"ГРУППЫ   /   {nodes.Length}");
        foreach (var (tier, button) in _tierKeys)
        {
            var mark = TierMark(tier);
            var count = matches.Count(node => node.Grade == mark);
            var active = tierId == (int)tier + 1;
            button.Visible = count > 0 || active;
            button.SizeFlagsHorizontal = compact ? SizeFlags.ShrinkEnd : SizeFlags.ExpandFill;
            button.CustomMinimumSize = new Vector2(compact ? 90 : 0, 0);
            button.Text = compact ? $"{TierName(tier)}   /   {count}" : $"{mark}   {count}";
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
        // The alphabetic index is built after observer, query, tier and evidence filtering.
        // A contact with three sources still occupies one place in its range.
        _contactRange.Clear();
        _contactRange.Visible = nodes.Length > ContactsPerRange;
        if (!_contactRange.Visible || _rangeStart >= nodes.Length) _rangeStart = -1;
        _contactRange.AddItem(BiographyText($"All · {nodes.Length}", $"Все · {nodes.Length}"));
        for (int first = 0; first < nodes.Length; first += ContactsPerRange)
        {
            int last = Math.Min(nodes.Length, first + ContactsPerRange) - 1;
            _contactRange.AddItem($"{first + 1}–{last + 1}   {nodes[first].Title} … {nodes[last].Title}");
        }
        _contactRange.Select(_rangeStart < 0 ? 0 : _rangeStart / ContactsPerRange + 1);
        _contactRange.TooltipText = _contactRange.Text;
        if (_rangeStart >= 0)
            _contactRange.Text = $"{_rangeStart + 1}–{Math.Min(nodes.Length, _rangeStart + ContactsPerRange)} / {nodes.Length}";
        _networkChart.BindIndex(nodes, ContactsPerRange, depthId);
        if (_rangeStart >= 0) nodes = nodes.Skip(_rangeStart).Take(ContactsPerRange).ToArray();
        RefreshIcebergSheet();
        _filteredContacts = nodes;
        var current = _disclosedNetworkSubject?.Value.ToString();
        if (current != null && (!nodes.Any(n => n.Id == current) || _disclosedNetworkSubject != _icebergSubjectId))
        {
            _disclosedNetworkSubject = null;
            current = null;
        }
        var preview = nodes.FirstOrDefault(n => n.Id == (current ?? _mapCursor)) ?? nodes.FirstOrDefault();
        if (_mapCursor != preview?.Id) _mapLayer = null;
        _mapCursor = preview?.Id;
        if (depthId != 0) _mapLayer = (RelationshipNetworkView.Depth)(depthId - 1);
        else if (preview == null || _mapLayer == null || !preview.KnownDepths.Contains(_mapLayer.Value)) _mapLayer = null;
        var plotted = nodes.SelectMany(node => node.KnownDepths.Where(layer => depthId == 0 || (int)layer + 1 == depthId)
            .Select(layer => node with { Layer = layer })).ToArray();
        _networkChart.Present(OrganizationName(GetSelectedOrganization().Id), _networkDepthLabels, plotted, _mapCursor);
        _networkList.Clear();
        foreach (var node in nodes)
        {
            var depths = string.Join(" / ", node.KnownDepths.Where(layer => depthId == 0 || (int)layer + 1 == depthId)
                .Select(layer => _networkDepthLabels[(int)layer]));
            var row = _networkList.AddItem($"{node.Title} · {node.TierLabel} · {depths}");
            _networkList.SetItemMetadata(row, node.Id);
            _networkList.SetItemTooltip(row, _networkList.GetItemText(row));
            if (node.Id == _mapCursor) _networkList.Select(row);
        }
        if (_networkList.Visible && preview != null) _networkList.EnsureCurrentIsVisible();
        RenderNetworkFile(preview, current != null);
    }

    private void PreviewContact(string id, RelationshipNetworkView.Depth? layer)
    {
        int row = Array.FindIndex(_filteredContacts, entry => entry.Id == id);
        if (row < 0) return;
        _mapCursor = id;
        _mapLayer = layer;
        _networkList.Select(row);
        if (_networkList.Visible) _networkList.EnsureCurrentIsVisible();
        if (_disclosedNetworkSubject?.Value.ToString() != id) _disclosedNetworkSubject = null;
        RenderNetworkFile(_filteredContacts[row], _disclosedNetworkSubject != null);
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
        ShowRelationshipNetwork();
        if (_networkList.Visible) _networkList.GrabFocus();
        else _networkChart.GrabFocus();
        _campaignScroll.ScrollVertical = 0;
    }

    private void ChooseRelationshipNetworkNode(string identity)
    {
        if (!_filteredContacts.Any(node => node.Id == identity) || !Guid.TryParse(identity, out var id)) return;
        _mapCursor = identity;
        _mapLayer = _networkChart.FocusedLayer(identity);
        if (_icebergSubjectId != new OrganizationId(id))
        {
            _selectedClaimId = null;
            ShowIcebergError(string.Empty);
        }
        _disclosedNetworkSubject = _icebergSubjectId = new OrganizationId(id);
        RefreshIceberg();
    }

    private void BuildRelationshipTimeline(VBoxContainer parent)
    {
        var panel = new FoldableContainer { Name = "dossier-chronology", Title = RelationshipUi("network.timeline"), Folded = true };
        parent.AddChild(panel);
        var body = new VBoxContainer();
        panel.AddChild(body);
        _contactsRecord = ColumnBody(body);
        _contactsRecord.Name = "contact-record";
        _timelineFilter = new LineEdit
        {
            Name = "relationship-history-search", ClearButtonEnabled = true,
            PlaceholderText = BiographyText("Find a date, source or statement", "Дата, источник или содержание записи")
        };
        _timelineFilter.AccessibilityName = _timelineFilter.PlaceholderText;
        body.AddChild(_timelineFilter);
        _timelineFilter.TextChanged += _ => FillTimeline(_relationshipDossier);
        _timelineFilter.TextSubmitted += _ => _relationshipTimeline.GrabFocus();
        _relationshipTimeline = NewList(98);
        _relationshipTimeline.Name = "relationship-timeline";
        StyleRegisterIndex(_relationshipTimeline);
        RegisterEndKeys(_relationshipTimeline);
        body.AddChild(_relationshipTimeline);
        _timelineDetail = RelationshipBody(body);
        _timelinePaper=RoomLink(body,BiographyText("Open the dated record","Открыть запись за эту дату"),()=>
        {
            if (_timelineObserver==GetSelectedOrganization().Id && _timelineSubject==_icebergSubjectId &&
                _timelineRecord is { } source && _world.History.Find(h=>h.Id==source) is { } paper &&
                _simulator.IsHistoryVisibleTo(paper,_timelineObserver.Value))
                OpenArchiveRecord(source);
        });
        _timelinePaper.Name="relationship-history-source";
        _timelinePaper.Visible=false;
        _relationshipTimeline.ItemSelected += row => SelectTimeline((int)row);
    }

    private void SelectTimeline(int row)
    {
        _timelineDetail.Text=_relationshipTimeline.GetItemMetadata(row).AsString();
        _timelineRecord=_timelineRecords.TryGetValue(row,out var source) ? source : null;
        _timelinePaper.Visible=_timelineRecord!=null;
        _timelinePaper.SetMeta("source",_timelineRecord?.Value.ToString("N") ?? "");
    }

    private void RefreshRelationshipTimeline(RelationshipIcebergView view)
    {
        PrintContacts(view);
        if (_timelineObserver != view?.ObserverId || _timelineSubject != view?.SubjectId)
        {
            _timelineObserver = view?.ObserverId;
            _timelineSubject = view?.SubjectId;
            _timelineFilter.Text = "";
        }
        FillTimeline(view);
    }

    private void FillTimeline(RelationshipIcebergView view)
    {
        var selected = _relationshipTimeline.GetSelectedItems();
        var last = selected.Length == 0 ? null : _relationshipTimeline.GetItemMetadata(selected[0]).AsString();
        var prior=_timelineRecord;
        _timelineRecord=null;
        _timelineRecords.Clear();
        _timelinePaper.Visible=false;
        _relationshipTimeline.Clear();
        _timelineDetail.Text = string.Empty;
        if (view is null) return;
        var recorded = view.AboveSurface.Concat(view.BelowSurface).Where(entry => entry.Date.HasValue)
            .Select(entry => (Date: entry.Date!.Value, Wording: IcebergEvidenceWording(entry) + " · " + IcebergEvidenceBasis(entry),Original: entry.Basis == "Public statement" ? entry.Text : "",entry.Record));
        // Preserve the original report separately from each later check. The
        // latest confidence is shown in the claim panel, never backdated.
        var claims=view.Claims.SelectMany(claim=>claim.EvidenceDetails.Select(step=>
            (Date:step.Date,Wording:EvidenceCaption(step)+" · "+IcebergClaimStatement(claim.LeadId,claim.Statement),Original: "",step.Record)));
        var query = _timelineFilter.Text.Trim();
        foreach (var (date, wording, original, source) in recorded.Concat(claims).Reverse().OrderByDescending(entry => entry.Date))
        {
            if (query.Length > 0 && !$"{date:yyyy-MM-dd} {LongDate(date)} {FormatDate(date)} {wording} {original}"
                .Contains(query, StringComparison.OrdinalIgnoreCase)) continue;
            var row = _relationshipTimeline.AddItem($"{FormatDate(date)}    /    {wording}");
            _relationshipTimeline.SetItemMetadata(row, LongDate(date) + "   /   " + wording);
            _relationshipTimeline.SetItemTooltip(row, wording);
            if (source is { } id) _timelineRecords[row]=id;
        }
        if (_relationshipTimeline.ItemCount > 0)
        {
            int row = Enumerable.Range(0, _relationshipTimeline.ItemCount).FirstOrDefault(i =>
                prior!=null ? _timelineRecords.TryGetValue(i,out var id) && id==prior : _relationshipTimeline.GetItemMetadata(i).AsString()==last);
            _relationshipTimeline.Select(row);
            _relationshipTimeline.EnsureCurrentIsVisible();
            SelectTimeline(row);
        }
        else
            _relationshipTimeline.SetItemSelectable(_relationshipTimeline.AddItem(query.Length == 0
                ? RelationshipUi("network.no-history") : BiographyText("No matching records", "Записей не найдено")), false);
        FitRegisterRows(_relationshipTimeline, 245);
    }
}
