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
    private TextureRect _dossierBadge = null!;
    private Label _relationshipActionNote = null!;
    private FoldableContainer _relationshipTierReasonsPanel = null!;
    private Label _relationshipTierReasons = null!;
    private Button _relationshipRequest = null!;
    private Label _relationshipCommitments;
    private FoldableContainer _internalPolicyPanel = null!;
    private VBoxContainer _internalPolicyRecords = null!;
    private HBoxContainer _relationshipLedger = null!;
    private Label _relationshipPublicCount = null!;
    private Label _relationshipPrivateCount = null!;
    private Label _relationshipCheckableCount = null!;
    private Label _inquiryEffect, _meetingEffect;
    private Button _relationshipNextCheck = null!;
    private TriggeredEventId? _relationshipRequestId;
    private readonly Dictionary<RelationshipTier, Label> _relationshipScale = new();

    // Native QA selectors (stable across EN/RU rebuilds):
    //   relationship-subject, relationship-tier, relationship-tier-scale, relationship-tier-{S..F|Unknown},
    //   relationship-basis, relationship-their-view, relationship-public-record, relationship-waterline,
    //   relationship-private-record, relationship-claims, relationship-claim-evidence, relationship-claim-checks,
    //   relationship-actions, relationship-request, relationship-inquiry, relationship-meeting,
    //   relationship-evidence-ledger, relationship-ledger-{public|private|checks}, relationship-decision, relationship-next-check.
    private void BuildRelationshipEdition(ReadingDesk contacts)
    {
        _relationshipDesk = contacts;
        var workspace = contacts.Home;
        // One top line: whose standing we are reading. Wraps under the lead when Russian copy runs long.
        var top = new HFlowContainer { Name = "relationship-top", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        top.AddThemeConstantOverride("h_separation", 14);
        top.AddThemeConstantOverride("v_separation", 6);
        workspace.AddChild(top);
        var lead = RelationshipHeading(top, RelationshipUi("subject.lead").ToUpper(UiCulture), 29);
        if (_displayFont != null) lead.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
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
        workspace.MoveChild(_networkPanel, 0);

        var brief = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        brief.AddThemeConstantOverride("separation", 12);
        workspace.AddChild(brief);

        var dossierCover = new PanelContainer
        {
            Name = "relationship-standing",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkBegin
        };
        TerracePresentation.UseStyle(dossierCover, "panel", (StyleBox)TerraceKitArt.Skin("archive_folder", 16)
            ?? PaperStyle(Sheet, RuleInk, 16, 13));
        brief.AddChild(dossierCover);
        var standing = new VBoxContainer();
        standing.AddThemeConstantOverride("separation", 10);
        dossierCover.AddChild(standing);
        var evidence = new VBoxContainer { Name = "relationship-evidence", SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.65f };
        evidence.AddThemeConstantOverride("separation", 12);
        brief.AddChild(evidence);

        // Verdict: a kicker, the visible tier as the largest line, then the S-F ladder. The current rung is filled; the rung the
        // open claims would move us to is outlined, so the two read apart by shape as well as by colour.
        var print = Panel(standing, PaperStyle(Ink, Ink, 16, 12), 1f);
        var photograph = print.GetParent<Control>();
        photograph.Name = "relationship-file-print";
        photograph.CustomMinimumSize = new Vector2(0, 130);
        PrintPhoto(photograph, (Texture2D)TerraceKitArt.Crop("ref13", new Rect2(484, 200, 866, 332))
            ?? GD.Load<Texture2D>("res://art/supporter-register.jpg"), .41f, .52f);
        print.Alignment = BoxContainer.AlignmentMode.Center;
        var subject = Columns(print);
        _dossierBadge = new TextureRect
        {
            Name = "relationship-file-crest", MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(76, 76), SizeFlagsVertical = SizeFlags.ShrinkCenter,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize
        };
        subject.AddChild(_dossierBadge);
        var verdict = ColumnBody(subject);
        verdict.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var kicker = BoldLabel(verdict, StandingUi("standing.kicker").ToUpper(UiCulture), 17, new Color("efc58d"));
        kicker.Name = "relationship-standing-kicker";
        kicker.AddThemeFontOverride("font", _figureFont);
        _icebergTier = EditorialLabel(verdict, string.Empty, 34, Sheet);
        if (_displayFont is not null) _icebergTier.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        _icebergTier.Name = "relationship-tier";
        var scale = new HBoxContainer { Name = "relationship-tier-scale" };
        scale.AddThemeConstantOverride("separation", 4);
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
            mark.CustomMinimumSize = new Vector2(30, 38);
            mark.VerticalAlignment = VerticalAlignment.Center;
            _relationshipScale.Add(tier, mark);
        }
        _relationshipConfidence = RelationshipBody(standing);
        _relationshipConfidence.Name = "relationship-confidence";
        _relationshipConfidence.AddThemeColorOverride("font_color", Burgundy);

        // Evidence ledger: how much the observer actually holds, counted from its own projection.
        _relationshipLedger = new HBoxContainer { Name = "relationship-evidence-ledger", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _relationshipLedger.AddThemeConstantOverride("separation", 14);
        standing.AddChild(_relationshipLedger);
        _relationshipPublicCount = RelationshipFigure(_relationshipLedger, "relationship-ledger-public", StandingUi("ledger.public"));
        _relationshipPrivateCount = RelationshipFigure(_relationshipLedger, "relationship-ledger-private", StandingUi("ledger.private"));
        _relationshipCheckableCount = RelationshipFigure(_relationshipLedger, "relationship-ledger-checks", StandingUi("ledger.checks"));
        Rule(standing, RuleInk, 1);
        _icebergUncertainty = RelationshipBody(standing);
        _icebergUncertainty.Name = "relationship-basis";
        _icebergTheirView = RelationshipBody(standing);
        _icebergTheirView.Name = "relationship-their-view";
        _icebergTheirView.AddThemeColorOverride("font_color", MutedInk);

        // Decision block: the open request first, then the two paid actions and the next claim we can check, with any reason
        // an action is unavailable printed beneath rather than hidden in a tooltip.
        var decision = new PanelContainer { Name = "relationship-decision", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var decisionStyle = PaperStyle(new Color("ece4d2"), Burgundy, 14, 12);
        decisionStyle.SetBorderWidthAll(0);
        decisionStyle.BorderWidthTop = 3;
        TerracePresentation.UseStyle(decision, "panel", decisionStyle);
        standing.AddChild(decision);
        var actions = new VBoxContainer { Name = "relationship-actions" };
        actions.AddThemeConstantOverride("separation", 6);
        decision.AddChild(actions);
        BoldLabel(actions, StandingUi("decision.title"), 18, Burgundy);
        _relationshipCommitments = OverviewLabel(actions, "", 17, Ink);
        _relationshipCommitments.Name = "relationship-commitments";
        _relationshipRequest = RelationshipButton(actions, "relationship-request", string.Empty, OpenRelationshipRequest);
        _relationshipRequest.Visible = false;
        PrimaryStyle(_relationshipRequest);
        _programmeDesk = new VBoxContainer {Name="programme-debate", Visible=false};
        actions.AddChild(_programmeDesk);
        _inquiryButton = RelationshipButton(actions, "relationship-inquiry",
            RelationshipUi("action.inquiry", RelationshipIcebergPolicy.InquiryCost), MakeInquiry);
        _inquiryEffect = OverviewLabel(actions, string.Empty, 17, Ink);
        _inquiryEffect.Name = "relationship-inquiry-effect";
        _meetingButton = RelationshipButton(actions, "relationship-meeting",
            RelationshipUi("action.meeting", RelationshipIcebergPolicy.MeetingCost), HoldMeeting);
        _meetingEffect = OverviewLabel(actions, string.Empty, 17, Ink);
        _meetingEffect.Name = "relationship-meeting-effect";
        _relationshipNextCheck = RoomLink(actions, string.Empty, ReviewCheckableClaim);
        _relationshipNextCheck.Name = "relationship-next-check";
        _relationshipNextCheck.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _relationshipNextCheck.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _relationshipNextCheck.Alignment = HorizontalAlignment.Left;
        _relationshipNextCheck.Visible = false;
        _relationshipActionNote = RelationshipBody(actions);
        _relationshipActionNote.Name = "relationship-action-note";
        _relationshipActionNote.AddThemeColorOverride("font_color", MutedInk);
        _icebergError = RelationshipBody(actions);
        _icebergError.Name = "relationship-error";
        _icebergError.Visible = false;
        _icebergError.AddThemeColorOverride("font_color", new Color("773630"));

        // A public record sits on paper above the observer's private evidence.
        var publicSheet = new PanelContainer { Name = "relationship-public-sheet" };
        TerracePresentation.UseStyle(publicSheet, "panel", (StyleBox)TerraceKitArt.Skin("document", 14)
            ?? PaperStyle(Sheet, RuleInk, 14, 11));
        evidence.AddChild(publicSheet);
        var publicEvidence = new VBoxContainer();
        publicEvidence.AddThemeConstantOverride("separation", 5);
        publicSheet.AddChild(publicEvidence);
        var publicTitle = Columns(publicEvidence);
        var heading = PressName(publicTitle, RelationshipUi("public.title"), 26);
        heading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _dossierCount = BoldLabel(publicTitle, "", 18, Burgundy);
        _dossierCount.AutowrapMode = TextServer.AutowrapMode.Off;
        Rule(publicEvidence, RuleInk, 1);
        _icebergAbove = RelationshipBody(publicEvidence);
        _icebergAbove.Name = "relationship-public-record";

        // One waterline: the observer's private records and its claims stay together beneath it.
        var privateSheet = new PanelContainer { Name = "relationship-waterline", SizeFlagsVertical = SizeFlags.ShrinkBegin };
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
        PressName(privateEvidence, RelationshipUi("private.title"), 26);
        var scope = RelationshipBody(privateEvidence);
        scope.Text = RelationshipUi("private.scope");
        scope.AddThemeColorOverride("font_color", MutedInk);
        _icebergBelow = RelationshipBody(privateEvidence);
        _icebergBelow.Name = "relationship-private-record";
        _relationshipTierReasonsPanel = new FoldableContainer { Title = RelationshipUi("private.tier-reasons"), Folded = true };
        privateEvidence.AddChild(_relationshipTierReasonsPanel);
        _relationshipTierReasons = RelationshipBody(_relationshipTierReasonsPanel);
        Rule(privateEvidence, new Color("4c6267"), 2);
        BoldLabel(privateEvidence, RelationshipUi("claims.title"), 21, Ink);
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
        StyleRegisterIndex(_icebergClaimList);
        RegisterEndKeys(_icebergClaimList);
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
        EvidencePages(contacts, top, dossierCover, publicSheet, privateSheet,
            (FoldableContainer)privateEvidence.FindChild("dossier-chronology", true, false));
    }

    private Label _dossierCount;

    private string EvidenceReason(string reason)
    {
        if (!_russian) return reason;
        if (reason == "No dealings of our own are recorded yet, so our side of the assessment is neutral.")
            return "Совместных дел пока нет. По собственным записям оценка нейтральна.";
        return reason.Replace(" missed a repayment it owed us.", " пропустили срок возврата долга.")
            .Replace(" joint display(s) carried out together.", " совместных перформансов.");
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
        // RefreshIceberg sets the dossier and then calls here, so the ladder and ledger always follow the subject shown.
        _dossierBadge.Texture = view != null && _world.Organizations.TryGetValue(view.SubjectId, out var subject)
            ? ClubBadge(subject.ClubId) : null;
        _dossierBadge.Visible = _dossierBadge.Texture != null;
        ShowRelationshipLedger(view);
        _dossierCount.Text = view == null ? "" : view.AboveSurface.Count.ToString("00");
        if (view is null) return;
        MarkRelationshipTier(view.Tier.Visible, view.Tier.IfOpenClaimsHold);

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
            FitRegisterRows(_icebergClaimList, 179);
            return;
        }

        var selected = claims.FindIndex(item => item.Claim.Id == _selectedClaimId);
        if (selected < 0) selected = claims.Count - 1;
        foreach (var (claim, wording) in claims)
        {
            var row = _icebergClaimList.AddItem($"[{IcebergClaimLabel(claim.Status)}] {OverviewDate(claim.LearnedOn)} · {wording}");
            _icebergClaimList.SetItemMetadata(row, claim.Id.Value.ToString());
        }
        FitRegisterRows(_icebergClaimList, 179);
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
            var subject = new VBoxContainer { Name = $"relationship-policy-{policy.Id.Value:N}" };
            subject.SetMeta("dispute_id", policy.Id.Value.ToString("N"));
            _internalPolicyRecords.AddChild(subject);
            if (policy.SettledOn is { } day) RelationshipBody(subject).Text = OverviewDate(day);
            RelationshipHeading(subject, PolicyTitle(policy.PolicyId, policy.Title), 23);
            foreach (var stance in policy.DeclaredStances.OrderBy(item => CharacterName(item.CharacterId), StringComparer.Ordinal))
            {
                var name = CharacterName(stance.CharacterId);
                var position = PolicyPositionTitle(policy.PolicyId, stance.Position, policy.Label(stance.Position));
                var statement = new HBoxContainer();
                subject.AddChild(statement);
                AddSupporterMark(statement, stance.CharacterId, 44);
                var words = RelationshipBody(statement);
                words.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                words.Text = Ui("relationship-policy-member-stance", name, position);
                if (observer.LeaderId is { } leader && stance.CharacterId != leader
                    && observer.Members.ContainsKey(stance.CharacterId)
                    && _world.Relationships.FirstOrDefault(item => item.IsKnown && item.From == stance.CharacterId && item.To == leader) is { } tie)
                    RelationshipBody(subject).Text = Ui("relationship-policy-current-trust", name, CharacterName(leader), tie.Trust);
            }
            if (policy.DeclaredStances.Count == 0)
                RelationshipBody(subject).Text = Ui("relationship-policy-no-statements");
            var minutes = RoomLink(subject, Ui("assembly-open-minutes"), () => OpenArchiveRecord(history));
            minutes.Name = $"relationship-minutes-{policy.Id.Value:N}";
            minutes.SetMeta("history_id", history.Value.ToString("N"));
        }
        if (!_internalPolicyPanel.Visible) _internalPolicyPanel.Folded = true;
    }

    private async void OpenPolicyRelationships(PolicyDisputeId dispute)
    {
        ShowWorkspace(Workspace.Relationships);
        _internalPolicyPanel.Folded = false;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (IsInsideTree() && _internalPolicyRecords.GetNodeOrNull<VBoxContainer>($"relationship-policy-{dispute.Value:N}") is { } record
            && record.IsVisibleInTree())
        {
            record.GetNode<Button>($"relationship-minutes-{dispute.Value:N}").GrabFocus();
            _campaignScroll.EnsureControlVisible(record);
        }
    }

    /// <summary>
    /// The ladder: the visible rung filled in ink, the rung the open claims would move us to outlined, every other rung a plain
    /// underline. Shape carries the difference, so it survives without colour.
    /// </summary>
    private void MarkRelationshipTier(RelationshipTier? current, RelationshipTier? ifClaimsHold = null)
    {
        foreach (var (tier, mark) in _relationshipScale)
        {
            var here = tier == current;
            var possible = !here && tier == ifClaimsHold;
            var style = PaperStyle(here ? Burgundy : Sheet, here || possible ? Burgundy : RuleInk, 4, 4);
            style.DrawCenter = here;
            if (possible) style.SetBorderWidthAll(2);
            else if (!here)
            {
                style.SetBorderWidthAll(0);
                style.BorderWidthBottom = 2;
            }
            mark.AddThemeStyleboxOverride("normal", style);
            mark.AddThemeColorOverride("font_color", here ? Sheet : possible ? Burgundy : MutedInk);
            mark.Text = TierMark(tier);
        }
    }

    /// <summary>Counts from the observer's own projection only: what is public, what is in our records, and what we can check now.</summary>
    private void ShowRelationshipLedger(RelationshipIcebergView view)
    {
        _relationshipLedger.Visible = view is not null;
        _relationshipNextCheck.Visible = false;
        ShowContactCosts(view);
        if (view is null) return;
        _relationshipPublicCount.Text = view.AboveSurface.Count.ToString(UiCulture);
        _relationshipPrivateCount.Text = view.BelowSurface.Count.ToString(UiCulture);
        var checkable = view.Claims.Where(CanCheckNow).ToList();
        _relationshipCheckableCount.Text = checkable.Count.ToString(UiCulture);
        _relationshipCheckableCount.AddThemeColorOverride("font_color", checkable.Count > 0 ? Burgundy : Ink);
        if (checkable.Count == 0) return;
        _relationshipNextCheck.Visible = true;
        _relationshipNextCheck.Text = StandingUi(checkable.Count == 1 ? "decision.next-check-one" : "decision.next-check",
            checkable.Count) + "  →";
    }

    /// <summary>Interface wording for the standing ladder, evidence ledger and decision block (EN, RU).</summary>
    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> StandingText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["standing.kicker"] = ("Where we stand", "Наша оценка"),
            // Captions sit under a figure, so they are labels rather than phrases that must agree with the number.
            ["ledger.public"] = ("Public records", "Публичные записи"),
            ["ledger.private"] = ("Our records", "Наши записи"),
            ["ledger.checks"] = ("Claims to check now", "Проверить можно сейчас"),
            ["decision.title"] = ("What we can do", "Что можно сделать"),
            ["decision.next-check-one"] = ("Review the claim we can check now", "Открыть сведение, которое можно проверить"),
            ["decision.next-check"] = ("Review the oldest of {0} claims we can check now",
                "Открыть самое раннее из сведений на проверку ({0})")
        };

    private string StandingUi(string key, params object[] args) => LocalText(StandingText, key, args);

    private static bool CanCheckNow(IcebergClaimView claim) => claim.Checks.Any(check => check.UnavailableReason is null);

    /// <summary>Clears the claim filters and opens the oldest claim that can be checked today, with its checks beside it.</summary>
    private void ReviewCheckableClaim()
    {
        if (_relationshipDossier?.Claims.Where(CanCheckNow).OrderBy(claim => claim.LearnedOn).FirstOrDefault() is not { } claim) return;
        _claimConfidence.Select(0);
        _claimSearch.Text = string.Empty;
        _selectedClaimId = claim.Id;
        RefreshDossierClaims();
        _icebergClaimList.GrabFocus();
        Callable.From(() =>
        {
            if (_icebergClaimButtons.IsVisibleInTree()) _campaignScroll.EnsureControlVisible(_icebergClaimButtons);
        }).CallDeferred();
    }

    private Label RelationshipFigure(HBoxContainer ledger, string name, string caption)
    {
        var cell = new VBoxContainer { Name = name, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        cell.AddThemeConstantOverride("separation", 0);
        ledger.AddChild(cell);
        var value = EditorialLabel(cell, "0", 28, Ink);
        value.AddThemeFontOverride("font", _figureFont);
        value.AutowrapMode = TextServer.AutowrapMode.Off;
        OverviewLabel(cell, caption, 16, MutedInk);
        return value;
    }

    // Only the observer's own till and published terms. An open meeting never exposes the guest's hidden trust.
    private void ShowContactCosts(RelationshipIcebergView view)
    {
        _inquiryEffect.Visible = _meetingEffect.Visible = false;
        if (view is null || !_world.Organizations.TryGetValue(view.ObserverId, out var host)) return;

        void Quote(Button action, Label effect, decimal cost, int wait, string consequence)
        {
            if (action.Disabled) return;
            var cash = Money(host.Cash) + " → " + Money(host.Cash - cost);
            var repeat = _world.CurrentDate.DayNumber <= DateOnly.MaxValue.DayNumber - wait
                ? BiographyText("Repeat from ", "Повтор с ") + OverviewDate(_world.CurrentDate.AddDays(wait))
                : BiographyText($"Interval {wait} days", $"Интервал {wait} дн.");
            effect.Text = consequence + "\n" + BiographyText("Till ", "Касса ") + cash + "   /   " + repeat;
            effect.Visible = true;
            action.AccessibilityDescription = effect.Text;
            action.TooltipText = effect.Text;
        }

        Quote(_inquiryButton, _inquiryEffect, RelationshipIcebergPolicy.InquiryCost, RelationshipIcebergPolicy.InquiryCooldownDays,
            BiographyText("Private lead. Check it before relying on it.", "Сведения останутся у вас. Понадобится проверка."));
        var response=_meetingButton.Disabled ? null :
            MeetingResponse.Read(_world,view.ObserverId,view.SubjectId,_world.CurrentDate,_world.History.Count);
        var effect=BiographyText("Public record. Builds mutual trust.", "Публичная запись. Растёт взаимное доверие.");
        if(response!=null)
        {
            effect+=PublicProgrammeLine(response)+"\n"+BiographyText("Reliability in their eyes","Наша надёжность в их глазах")+
                " "+response.ReliabilityChange().ToString("+0;-0;0",System.Globalization.CultureInfo.InvariantCulture);
        }
        Quote(_meetingButton, _meetingEffect, RelationshipIcebergPolicy.MeetingCost, RelationshipIcebergPolicy.MeetingCooldownDays,effect);
    }

    private string ContactReason(string reason, bool inquiry)
    {
        if (!_russian || reason is null) return reason;
        if (reason.Contains("cannot afford ", StringComparison.Ordinal))
            return inquiry ? "В кассе не хватает средств на справки." : "В кассе не хватает средств на встречу.";
        if (reason.Contains("ask again from ", StringComparison.Ordinal) || reason.Contains("meeting is possible from ", StringComparison.Ordinal))
        {
            var last = reason.TrimEnd('.').Split(' ').Last();
            if (DateOnly.TryParseExact(last, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var when))
                return (inquiry ? "Снова навести справки можно с " : "Следующая встреча возможна с ") + MatchDate(when) + ".";
        }
        return reason switch
        {
            "Only the selected organization can act in this slice." => "Действовать может только выбранная группа.",
            "An organization cannot investigate or host itself." => "Выберите другую группу.",
            _ => reason
        };
    }

    private void ShowRelationshipActionReason(string inquiryReason, string meetingReason)
    {
        inquiryReason = ContactReason(inquiryReason, true);
        meetingReason = ContactReason(meetingReason, false);
        _inquiryButton.AccessibilityDescription = _inquiryButton.TooltipText = inquiryReason ?? string.Empty;
        _meetingButton.AccessibilityDescription = _meetingButton.TooltipText = meetingReason ?? string.Empty;
        var reasons = new[] { inquiryReason, meetingReason }.OfType<string>().Distinct().ToList();
        _relationshipActionNote.Text = string.Join("\n", reasons);
        _relationshipActionNote.Visible = reasons.Count > 0;
    }

    private void RefreshRelationshipRequest(OrganizationId? subject)
    {
        var observer = GetSelectedOrganization().Id;
        RefreshProgrammeDesk(observer,subject);
        var terms = subject is { } partner ? _world.Choreographies
            .Where(item => item.Outcome is null && item.Partner is not null && item.Involves(observer) && item.Involves(partner))
            .Join(_world.Fixtures, item => item.FixtureId, fixture => fixture.Id, (item, fixture) => (item, fixture))
            .OrderBy(row => row.fixture.Date)
            .Select(row => $"{FormatDate(row.fixture.Date)} · {row.item.LayoutLabel} · " +
                Money(row.item.OrganizationId == observer ? row.item.Cost : row.item.Partner.Cost)).ToArray() : [];
        _relationshipCommitments.Visible = terms.Length > 0;
        _relationshipCommitments.Text = terms.Length == 0 ? "" : BiographyText("Joint displays · our payment", "Совместные показы · наш взнос") +
            "\n" + string.Join("\n", terms);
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
        OpenAssemblyAdministration();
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
