using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private RelationshipIcebergView _relationshipDossier;
    private OptionButton _claimConfidence = null!;
    private LineEdit _claimSearch = null!;
    private Label _relationshipConfidence = null!;
    private Label _relationshipActionNote = null!;
    private FoldableContainer _relationshipTierReasonsPanel = null!;
    private Label _relationshipTierReasons = null!;
    private Button _relationshipRequest = null!;
    private FoldableContainer _internalPolicyPanel = null!;
    private VBoxContainer _internalPolicyRecords = null!;
    private TriggeredEventId? _relationshipRequestId;
    private readonly Dictionary<RelationshipTier, Label> _relationshipScale = new();

    // Native QA selectors (stable across EN/RU rebuilds):
    //   relationship-subject, relationship-tier, relationship-tier-scale, relationship-tier-{S..F|Unknown},
    //   relationship-basis, relationship-their-view, relationship-public-record, relationship-waterline,
    //   relationship-private-record, relationship-claims, relationship-claim-evidence, relationship-claim-checks,
    //   relationship-actions, relationship-request, relationship-inquiry, relationship-meeting.
    private void BuildRelationshipEdition(VBoxContainer workspace)
    {
        // One top line: whose standing we are reading. Wraps under the lead when Russian copy runs long.
        var top = new HFlowContainer { Name = "relationship-top", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        top.AddThemeConstantOverride("h_separation", 14);
        top.AddThemeConstantOverride("v_separation", 6);
        workspace.AddChild(top);
        var lead = RelationshipHeading(top, RelationshipUi("subject.lead"), 33);
        lead.Name = "relationship-lead";
        lead.AutowrapMode = TextServer.AutowrapMode.Off;
        lead.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        lead.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _icebergSubjectSelector = new OptionButton
        {
            Name = "relationship-subject",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            CustomMinimumSize = new Vector2(280, 0),
            ClipText = true,
            FitToLongestItem = false,
            TooltipText = RelationshipUi("subject.hint")
        };
        _icebergSubjectSelector.ItemSelected += OnIcebergSubjectSelected;
        top.AddChild(_icebergSubjectSelector);
        BuildRelationshipNetwork(workspace);

        var brief = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        brief.AddThemeConstantOverride("separation", 30);
        workspace.AddChild(brief);

        var dossierCover = new PanelContainer
        {
            Name = "relationship-standing",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkBegin
        };
        TerracePresentation.UseStyle(dossierCover, "panel", PaperStyle(Sheet, RuleInk, 16, 13));
        brief.AddChild(dossierCover);
        var standing = new VBoxContainer();
        standing.AddThemeConstantOverride("separation", 10);
        dossierCover.AddChild(standing);
        var evidence = new VBoxContainer { Name = "relationship-evidence", SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.65f };
        evidence.AddThemeConstantOverride("separation", 12);
        brief.AddChild(evidence);

        // Tier focus: the visible tier, the S-F scale, and the basis the observer's own projection gives for it.
        _icebergTier = RelationshipHeading(standing, string.Empty, 31);
        _icebergTier.Name = "relationship-tier";
        var scale = new HBoxContainer { Name = "relationship-tier-scale" };
        scale.AddThemeConstantOverride("separation", 3);
        standing.AddChild(scale);
        foreach (var tier in Enum.GetValues<RelationshipTier>())
        {
            var mark = RelationshipHeading(scale, TierMark(tier), 22);
            mark.Name = $"relationship-tier-{tier}";
            mark.AutowrapMode = TextServer.AutowrapMode.Off;
            mark.MouseFilter = MouseFilterEnum.Stop;
            // Definitions only: tooltips never carry counts, sources, or anything from below the waterline.
            mark.TooltipText = TierName(tier);
            mark.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            mark.HorizontalAlignment = HorizontalAlignment.Center;
            _relationshipScale.Add(tier, mark);
        }
        _relationshipConfidence = RelationshipBody(standing);
        _relationshipConfidence.Name = "relationship-confidence";
        _icebergUncertainty = RelationshipBody(standing);
        _icebergUncertainty.Name = "relationship-basis";
        _icebergTheirView = RelationshipBody(standing);
        _icebergTheirView.Name = "relationship-their-view";

        // Action area: the open request first, then the two paid actions with any reason they are unavailable.
        standing.AddChild(new HSeparator());
        var actions = new VBoxContainer { Name = "relationship-actions" };
        actions.AddThemeConstantOverride("separation", 6);
        standing.AddChild(actions);
        _relationshipRequest = RelationshipButton(actions, "relationship-request", string.Empty, OpenRelationshipRequest);
        _relationshipRequest.Visible = false;
        _inquiryButton = RelationshipButton(actions, "relationship-inquiry",
            RelationshipUi("action.inquiry", RelationshipIcebergPolicy.InquiryCost), MakeInquiry);
        _meetingButton = RelationshipButton(actions, "relationship-meeting",
            RelationshipUi("action.meeting", RelationshipIcebergPolicy.MeetingCost), HoldMeeting);
        _relationshipActionNote = RelationshipBody(actions);
        _relationshipActionNote.Name = "relationship-action-note";
        _relationshipActionNote.AddThemeColorOverride("font_color", MutedInk);
        _icebergError = RelationshipBody(actions);
        _icebergError.Name = "relationship-error";
        _icebergError.Visible = false;
        _icebergError.AddThemeColorOverride("font_color", new Color("773630"));

        // A public record sits on paper above the observer's private evidence.
        var publicSheet = new PanelContainer();
        TerracePresentation.UseStyle(publicSheet, "panel", PaperStyle(Sheet, RuleInk, 14, 11));
        evidence.AddChild(publicSheet);
        var publicEvidence = new VBoxContainer();
        publicEvidence.AddThemeConstantOverride("separation", 5);
        publicSheet.AddChild(publicEvidence);
        RelationshipHeading(publicEvidence, RelationshipUi("public.title"), 26);
        _icebergAbove = RelationshipBody(publicEvidence);
        _icebergAbove.Name = "relationship-public-record";

        // One waterline: the observer's private records and its claims stay together beneath it.
        var privateSheet = new PanelContainer { Name = "relationship-waterline" };
        using var waterline = new StyleBoxFlat
        {
            BgColor = new Color("dce5e5"),
            BorderColor = new Color("4c6267"),
            ContentMarginLeft = 14,
            ContentMarginRight = 14,
            ContentMarginTop = 11,
            ContentMarginBottom = 13
        };
        waterline.BorderWidthTop = 3;
        privateSheet.AddThemeStyleboxOverride("panel", waterline);
        evidence.AddChild(privateSheet);
        var privateEvidence = new VBoxContainer();
        privateEvidence.AddThemeConstantOverride("separation", 8);
        privateSheet.AddChild(privateEvidence);
        RelationshipHeading(privateEvidence, RelationshipUi("private.title"), 26);
        var scope = RelationshipBody(privateEvidence);
        scope.Text = RelationshipUi("private.scope");
        scope.AddThemeColorOverride("font_color", MutedInk);
        _icebergBelow = RelationshipBody(privateEvidence);
        _icebergBelow.Name = "relationship-private-record";
        _relationshipTierReasonsPanel = new FoldableContainer { Title = RelationshipUi("private.tier-reasons"), Folded = true };
        privateEvidence.AddChild(_relationshipTierReasonsPanel);
        _relationshipTierReasons = RelationshipBody(_relationshipTierReasonsPanel);
        privateEvidence.AddChild(new HSeparator());
        RelationshipHeading(privateEvidence, RelationshipUi("claims.title"), 23);
        var filters = new HFlowContainer();
        privateEvidence.AddChild(filters);
        _claimConfidence = new OptionButton { Name = "relationship-claim-confidence" };
        _claimConfidence.AddItem(RelationshipUi("claims.all-statuses"), 0);
        foreach (var status in Enum.GetValues<ClaimStatus>())
            _claimConfidence.AddItem(IcebergClaimLabel(status), (int)status + 1);
        _claimConfidence.Select(0);
        _claimConfidence.ItemSelected += _ => RefreshDossierClaims();
        filters.AddChild(_claimConfidence);
        _claimSearch = new LineEdit
        {
            Name = "relationship-claim-search", PlaceholderText = RelationshipUi("claims.search"),
            ClearButtonEnabled = true, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(220, 0)
        };
        _claimSearch.TextChanged += _ => RefreshDossierClaims();
        filters.AddChild(_claimSearch);
        _icebergClaimList = NewList(90);
        _icebergClaimList.Name = "relationship-claims";
        _icebergClaimList.ItemSelected += OnIcebergClaimSelected;
        privateEvidence.AddChild(_icebergClaimList);
        _icebergClaimDetails = RelationshipBody(privateEvidence);
        _icebergClaimDetails.Name = "relationship-claim-evidence";
        _icebergClaimButtons = new HFlowContainer { Name = "relationship-claim-checks" };
        privateEvidence.AddChild(_icebergClaimButtons);
        BuildRelationshipTimeline(privateEvidence);

        _internalPolicyPanel = new FoldableContainer { Title = Ui("relationship-internal-policy"), Folded = true };
        workspace.AddChild(_internalPolicyPanel);
        _internalPolicyRecords = new VBoxContainer { Name = "relationship-internal-policy" };
        _internalPolicyPanel.AddChild(_internalPolicyRecords);
    }

    private void ResetDossierFilters()
    {
        _relationshipDossier = null;
        _claimConfidence.Select(0);
        _claimSearch.Text = string.Empty;
    }

    private void RefreshDossierClaims()
    {
        var view = _relationshipDossier;
        ClearChildren(_icebergClaimButtons);
        _icebergClaimList.Clear();
        _icebergClaimDetails.Text = string.Empty;
        if (view is null) return;

        var status = _claimConfidence.GetSelectedId() - 1;
        var query = _claimSearch.Text.Trim();
        var claims = view.Claims.Where(claim => status < 0 || (int)claim.Status == status)
            .Select(claim => (Claim: claim, Wording: IcebergClaimStatement(claim.LeadId, claim.Statement)))
            .Where(item => query.Length == 0 || UiCulture.CompareInfo.IndexOf(item.Wording, query,
                System.Globalization.CompareOptions.IgnoreCase) >= 0)
            .OrderBy(item => item.Claim.LearnedOn).ToList();
        if (claims.Count == 0)
        {
            var empty = _icebergClaimList.AddItem(view.Claims.Count == 0 ? Ui("iceberg-no-claims") : RelationshipUi("claims.no-match"));
            _icebergClaimList.SetItemSelectable(empty, false);
            return;
        }

        var selected = claims.FindIndex(item => item.Claim.Id == _selectedClaimId);
        if (selected < 0) selected = claims.Count - 1;
        foreach (var (claim, wording) in claims)
        {
            var row = _icebergClaimList.AddItem($"[{IcebergClaimLabel(claim.Status)}] {OverviewDate(claim.LearnedOn)} · {wording}");
            _icebergClaimList.SetItemMetadata(row, claim.Id.Value.ToString());
        }
        _icebergClaimList.Select(selected);
        ShowClaim(claims[selected].Claim);
    }

    private void RefreshPolicyRelationships(Organization observer)
    {
        ClearChildren(_internalPolicyRecords);
        _internalPolicyPanel.Hide();
        foreach (var policy in _world.PolicyDisputes.Where(item => item.OrganizationId == observer.Id
            && item.SettledPosition is not null && item.SettledHistoryId is not null).OrderByDescending(item => item.SettledOn))
        {
            var history = policy.SettledHistoryId!.Value;
            if (_simulator.HistoryTextFor(history, observer.Id) is null) continue;
            _internalPolicyPanel.Show();
            var subject = new VBoxContainer { Name = $"relationship-policy-{policy.PolicyId}" };
            _internalPolicyRecords.AddChild(subject);
            RelationshipHeading(subject, PolicyTitle(policy.PolicyId, policy.Title), 23);
            foreach (var stance in policy.DeclaredStances.OrderBy(item => CharacterName(item.CharacterId), StringComparer.Ordinal))
            {
                var name = CharacterName(stance.CharacterId);
                var position = PolicyPositionTitle(policy.PolicyId, stance.Position, policy.Label(stance.Position));
                RelationshipBody(subject).Text = Ui("relationship-policy-member-stance", name, position);
                if (observer.LeaderId is { } leader && stance.CharacterId != leader
                    && observer.Members.ContainsKey(stance.CharacterId)
                    && _world.Relationships.FirstOrDefault(item => item.IsKnown && item.From == stance.CharacterId && item.To == leader) is { } tie)
                    RelationshipBody(subject).Text = Ui("relationship-policy-current-trust", name, CharacterName(leader), tie.Trust);
            }
            if (policy.DeclaredStances.Count == 0)
                RelationshipBody(subject).Text = Ui("relationship-policy-no-statements");
            RoomLink(subject, Ui("assembly-open-minutes"), () => OpenArchiveRecord(history)).Name = $"relationship-minutes-{policy.PolicyId}";
        }
        if (!_internalPolicyPanel.Visible) _internalPolicyPanel.Folded = true;
    }

    private async void OpenPolicyRelationships(string policyId)
    {
        ShowWorkspace(Workspace.Relationships);
        _internalPolicyPanel.Folded = false;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (IsInsideTree() && _internalPolicyRecords.GetNodeOrNull<VBoxContainer>($"relationship-policy-{policyId}") is { } record
            && record.IsVisibleInTree())
            _campaignScroll.EnsureControlVisible(record);
    }

    private void MarkRelationshipTier(RelationshipTier? current)
    {
        foreach (var (tier, mark) in _relationshipScale)
        {
            mark.AddThemeColorOverride("font_color", tier == current ? Burgundy : MutedInk);
            mark.Text = tier == current ? $"[{TierMark(tier)}]" : TierMark(tier);
        }
    }

    private void ShowRelationshipActionReason(string inquiryReason, string meetingReason)
    {
        var reasons = new[] { inquiryReason, meetingReason }.OfType<string>().Distinct().ToList();
        _relationshipActionNote.Text = string.Join("\n", reasons);
        _relationshipActionNote.Visible = reasons.Count > 0;
    }

    private void RefreshRelationshipRequest(OrganizationId? subject)
    {
        var request = subject is { } id
            ? _simulator.PendingPlayerEvents().FirstOrDefault(item => item.CounterpartOrganizationId == id)
            : null;
        _relationshipRequestId = request?.Id;
        _relationshipRequest.Visible = request is not null;
        // The event title is authored content and stays as recorded.
        _relationshipRequest.Text = request is null ? string.Empty : RelationshipUi("action.request", EventTitle(request));
    }

    private void OpenRelationshipRequest()
    {
        if (_relationshipRequestId is not { } id) return;
        _selectedPendingEventId = id;
        RefreshPendingEvents();
        ShowWorkspace(Workspace.Group);
        _pendingEventList.GrabFocus();
    }

    private void OpenRelationshipsFor(OrganizationId subject)
    {
        _icebergSubjectId = subject;
        _selectedClaimId = null;
        RefreshIceberg();
        ShowWorkspace(Workspace.Relationships);
        _icebergSubjectSelector.GrabFocus();
    }

    private OrganizationId? ExchangeCounterpart(OrganizationId observer, InternationalProgram program) =>
        program.OrganizerId == observer ? program.PartnerId : program.OrganizerId;

    /// <summary>A full-width action whose label wraps instead of clipping when Russian copy runs long.</summary>
    private static Button RelationshipButton(Container container, string name, string text, Action action)
    {
        var button = AddButton(container, text, action);
        button.Name = name;
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        button.Alignment = HorizontalAlignment.Left;
        return button;
    }

    private static Label RelationshipBody(Container container)
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        container.AddChild(label);
        return label;
    }

    private Label RelationshipHeading(Container container, string text, int size)
    {
        var label = RelationshipBody(container);
        label.Text = text;
        label.AddThemeFontSizeOverride("font_size", size);
        if (_editorialFont is not null) label.AddThemeFontOverride("font", _editorialFont);
        return label;
    }
}
