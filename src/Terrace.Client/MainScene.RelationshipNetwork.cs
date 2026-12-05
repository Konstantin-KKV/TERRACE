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
    private ItemList _relationshipTimeline = null!;
    private Label _timelineDetail = null!;
    private IReadOnlyList<RelationshipNetworkView.Node> _networkNodes = Array.Empty<RelationshipNetworkView.Node>();
    private string[] _networkDepthLabels = Array.Empty<string>();

    private void BuildRelationshipNetwork(VBoxContainer workspace)
    {
        _networkPanel = new FoldableContainer
        {
            Name = "relationship-network", Title = RelationshipUi("network.title"), Folded = false
        };
        workspace.AddChild(_networkPanel);
        var spread = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 13);
        _networkPanel.AddChild(spread);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 2.8f };
        spread.AddChild(body);
        _networkInspector = Panel(spread, PaperStyle(new Color("242625"), RuleInk, 12, 12), 1f);
        if (TerraceKitArt.Skin("panel_dark", 12) is { } backing)
            ((PanelContainer)_networkInspector.GetParent()).AddThemeStyleboxOverride("panel", backing);
        _networkInspector.Name = "relationship-network-inspector";

        var filters = new HFlowContainer();
        body.AddChild(filters);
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

        var tools = new HFlowContainer();
        body.AddChild(tools);
        var toggle = new CheckButton { Text = RelationshipUi("network.list"), Name = "relationship-network-list-mode" };
        tools.AddChild(toggle);
        var zoomOut = AddButton(tools, RelationshipUi("network.zoom-out"), () => _networkChart.ChangeZoom(-0.2f));
        var zoomIn = AddButton(tools, RelationshipUi("network.zoom-in"), () => _networkChart.ChangeZoom(0.2f));
        var reset = AddButton(tools, RelationshipUi("network.reset"), () => _networkChart.ResetCamera());

        _networkChart = new RelationshipNetworkView
        {
            Name = "relationship-network-chart",
            TooltipText = BiographyText("Arrows move between entries. Enter opens the dossier.", "Стрелки — выбор связи. Enter — открыть досье."),
            UnchartedCaption = BiographyText("Undocumented depths", "Неизученная глубина")
        };
        body.AddChild(_networkChart);
        _networkChart.NodeChosen += ChooseRelationshipNetworkNode;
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

    private void ApplyNetworkFilters()
    {
        _networkChart.ResetCamera();
        ShowRelationshipNetwork();
    }

    private void RefreshRelationshipNetwork()
    {
        if (_networkPanel.Folded || !_networkPanel.IsVisibleInTree()) return;
        var observer = GetSelectedOrganization().Id;
        if (_networkObserver != observer)
        {
            _networkObserver = observer;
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
            TierName(dossier.Tier.Visible), depths[0]) { KnownDepths = depths };
    }

    private void ShowRelationshipNetwork()
    {
        var query = _networkSearch.Text.Trim();
        var tierId = _networkTier.GetSelectedId();
        var depthId = _networkDepth.GetSelectedId();
        var tierLabel = tierId == 0 ? null : TierName((RelationshipTier)(tierId - 1));
        var nodes = _networkNodes.Where(node => (tierLabel is null || node.TierLabel == tierLabel)
            && (depthId == 0 || node.KnownDepths.Any(layer => (int)layer + 1 == depthId))
            && (query.Length == 0 || UiCulture.CompareInfo.IndexOf(node.Title, query,
                System.Globalization.CompareOptions.IgnoreCase) >= 0)).ToArray();
        var current = _icebergSubjectId?.Value.ToString() ?? string.Empty;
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
        if (selected is null)
        {
            OverviewLabel(_networkInspector, BiographyText("Select a documented connection.", "Выберите связь, о которой есть сведения."), 19, new Color("c2baaa"));
            return;
        }
        var view = _simulator.ViewIceberg(GetSelectedOrganization().Id, new OrganizationId(Guid.Parse(selected.Id)));
        BoldLabel(_networkInspector, selected.TierLabel, 19, new Color("ebb399"));
        EditorialLabel(_networkInspector, selected.Title, 26, Sheet);
        Rule(_networkInspector, RuleInk, 1);
        var known = view.AboveSurface.Where(item => item.Date.HasValue)
            .OrderByDescending(item => item.Date).FirstOrDefault();
        if (known is not null)
        {
            BoldLabel(_networkInspector, OverviewDate(known.Date!.Value), 17, new Color("c2baaa"));
            OverviewLabel(_networkInspector, IcebergEvidenceLine(known), 18, Sheet);
        }
        else if (view.AboveSurface.FirstOrDefault(item => item.WordingKey == "shared-club") is { } shared)
            OverviewLabel(_networkInspector, IcebergEvidenceLine(shared), 18, Sheet);
        var claim = view.Claims.OrderByDescending(item => item.LearnedOn).FirstOrDefault();
        if (claim is not null)
        {
            Rule(_networkInspector, RuleInk, 1);
            BoldLabel(_networkInspector, IcebergClaimLabel(claim.Status) + " · " + OverviewDate(claim.LearnedOn), 17, new Color("ebb399"));
            OverviewLabel(_networkInspector, BiographyText("Latest observed claim", "Последнее известное свидетельство"), 17, new Color("c2baaa"));
        }
        RoomLink(_networkInspector, BiographyText("Read the dossier", "Открыть досье"), () =>
        {
            _icebergSubjectSelector.GrabFocus();
            _campaignScroll.EnsureControlVisible(_icebergSubjectSelector);
        });
    }

    private void ChooseRelationshipNetworkNode(string identity)
    {
        if (!_networkNodes.Any(node => node.Id == identity) || !Guid.TryParse(identity, out var id)) return;
        _icebergSubjectId = new OrganizationId(id);
        RefreshIceberg();
    }

    private void BuildRelationshipTimeline(VBoxContainer parent)
    {
        var panel = new FoldableContainer { Title = RelationshipUi("network.timeline"), Folded = true };
        parent.AddChild(panel);
        var body = new VBoxContainer();
        panel.AddChild(body);
        _relationshipTimeline = NewList(98);
        _relationshipTimeline.Name = "relationship-timeline";
        body.AddChild(_relationshipTimeline);
        _timelineDetail = RelationshipBody(body);
        _relationshipTimeline.ItemSelected += row => _timelineDetail.Text = _relationshipTimeline.GetItemMetadata((int)row).AsString();
    }

    private void RefreshRelationshipTimeline(RelationshipIcebergView view)
    {
        _relationshipTimeline.Clear();
        _timelineDetail.Text = string.Empty;
        if (view is null) return;
        var recorded = view.AboveSurface.Concat(view.BelowSurface).Where(entry => entry.Date.HasValue)
            .Select(entry => (Date: entry.Date!.Value, Wording: IcebergEvidenceLine(entry)));
        var claims = view.Claims.Select(claim => (Date: claim.LearnedOn,
            Wording: $"[{IcebergClaimLabel(claim.Status)}] {IcebergClaimStatement(claim.LeadId, claim.Statement)}"));
        foreach (var (date, wording) in recorded.Concat(claims).OrderByDescending(entry => entry.Date).Take(100))
        {
            var row = _relationshipTimeline.AddItem($"{OverviewDate(date)} · {wording}");
            _relationshipTimeline.SetItemMetadata(row, wording);
        }
        if (_relationshipTimeline.ItemCount == 0)
            _relationshipTimeline.SetItemSelectable(_relationshipTimeline.AddItem(RelationshipUi("network.no-history")), false);
    }
}
