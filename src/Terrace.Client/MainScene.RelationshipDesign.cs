using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private Label _relationshipConfidence = null!;
    private Label _relationshipActionNote = null!;
    private Button _relationshipRequest = null!;
    private TriggeredEventId? _relationshipRequestId;
    private readonly Dictionary<RelationshipTier, Label> _relationshipScale = new();

    private void BuildRelationshipEdition(VBoxContainer workspace)
    {
        RelationshipHeading(workspace, "Who can we rely on?", 37);
        var brief = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        brief.AddThemeConstantOverride("separation", 30);
        workspace.AddChild(brief);

        var standing = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1 };
        standing.AddThemeConstantOverride("separation", 13);
        brief.AddChild(standing);
        var evidence = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.65f };
        evidence.AddThemeConstantOverride("separation", 12);
        brief.AddChild(evidence);

        RelationshipHeading(standing, "From our group to", 23);
        _icebergSubjectSelector = new OptionButton
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true, FitToLongestItem = false
        };
        _icebergSubjectSelector.ItemSelected += OnIcebergSubjectSelected;
        standing.AddChild(_icebergSubjectSelector);

        _icebergTier = RelationshipHeading(standing, string.Empty, 31);
        var scale = new HBoxContainer();
        scale.AddThemeConstantOverride("separation", 3);
        standing.AddChild(scale);
        foreach (var tier in Enum.GetValues<RelationshipTier>())
        {
            var mark = RelationshipHeading(scale, tier == RelationshipTier.Unknown ? "?" : tier.ToString(), 22);
            mark.MouseFilter = MouseFilterEnum.Stop;
            mark.TooltipText = RelationshipTierPolicy.Label(tier);
            mark.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            mark.HorizontalAlignment = HorizontalAlignment.Center;
            _relationshipScale.Add(tier, mark);
        }
        standing.AddChild(new HSeparator());
        _relationshipConfidence = RelationshipBody(standing);
        _relationshipRequest = AddButton(standing, string.Empty, OpenRelationshipRequest);
        _relationshipRequest.Visible = false;
        _icebergUncertainty = RelationshipBody(standing);
        _icebergTheirView = RelationshipBody(standing);
        var actions = new VBoxContainer();
        standing.AddChild(actions);
        _inquiryButton = AddButton(actions, $"Make discreet inquiries ({RelationshipIcebergPolicy.InquiryCost:0} units)", MakeInquiry);
        _meetingButton = AddButton(actions, $"Hold an open meeting ({RelationshipIcebergPolicy.MeetingCost:0} units)", HoldMeeting);
        _relationshipActionNote = RelationshipBody(standing);
        _relationshipActionNote.AddThemeColorOverride("font_color", MutedInk);
        _icebergError = RelationshipBody(standing);
        _icebergError.Visible = false;
        _icebergError.AddThemeColorOverride("font_color", new Color("773630"));

        RelationshipHeading(evidence, "Public record", 26);
        _icebergAbove = RelationshipBody(evidence);

        // Keep private sources and their checks together below the public record.
        var privateSheet = new PanelContainer();
        var waterline = new StyleBoxFlat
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
        privateSheet.AddChild(privateEvidence);
        RelationshipHeading(privateEvidence, "Below the surface", 26);
        _icebergBelow = RelationshipBody(privateEvidence);
        privateEvidence.AddChild(new HSeparator());
        RelationshipHeading(privateEvidence, "Claims to check", 23);
        _icebergClaimList = NewList(90);
        _icebergClaimList.ItemSelected += OnIcebergClaimSelected;
        privateEvidence.AddChild(_icebergClaimList);
        _icebergClaimDetails = RelationshipBody(privateEvidence);
        _icebergClaimButtons = new HFlowContainer();
        privateEvidence.AddChild(_icebergClaimButtons);
    }

    private void MarkRelationshipTier(RelationshipTier? current)
    {
        foreach (var (tier, mark) in _relationshipScale)
        {
            mark.AddThemeColorOverride("font_color", tier == current ? Burgundy : MutedInk);
            mark.Text = tier == RelationshipTier.Unknown ? "?" : tier.ToString();
            if (tier == current) mark.Text = $"[{mark.Text}]";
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
        _relationshipRequest.Text = request is null ? string.Empty : $"Open decision · {EventTitle(request)}";
    }

    private void OpenRelationshipRequest()
    {
        if (_relationshipRequestId is not { } id) return;
        _selectedPendingEventId = id;
        RefreshPendingEvents();
        ShowWorkspace(Workspace.Group);
        _pendingEventList.GrabFocus();
    }

    private static Label RelationshipBody(Container container)
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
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
