using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private Label _relationshipConfidence = null!;
    private Button _relationshipRequest = null!;
    private TriggeredEventId? _relationshipRequestId;

    private void BuildRelationshipEdition(VBoxContainer workspace)
    {
        var brief = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        brief.AddThemeConstantOverride("separation", 30);
        workspace.AddChild(brief);

        var standing = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1 };
        standing.AddThemeConstantOverride("separation", 13);
        brief.AddChild(standing);
        var evidence = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.65f };
        evidence.AddThemeConstantOverride("separation", 12);
        brief.AddChild(evidence);

        RelationshipHeading(standing, "Whose standing are we assessing?", 23);
        _icebergSubjectSelector = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _icebergSubjectSelector.ItemSelected += OnIcebergSubjectSelected;
        standing.AddChild(_icebergSubjectSelector);
        standing.AddChild(new HSeparator());

        _icebergTier = RelationshipHeading(standing, string.Empty, 43);
        _relationshipConfidence = RelationshipBody(standing);
        _relationshipRequest = AddButton(standing, string.Empty, OpenRelationshipRequest);
        _relationshipRequest.Visible = false;
        _icebergUncertainty = RelationshipBody(standing);
        _icebergTheirView = RelationshipBody(standing);
        var actions = new VBoxContainer();
        standing.AddChild(actions);
        _inquiryButton = AddButton(actions, $"Make discreet inquiries ({RelationshipIcebergPolicy.InquiryCost:0} units)", MakeInquiry);
        _meetingButton = AddButton(actions, $"Hold an open meeting ({RelationshipIcebergPolicy.MeetingCost:0} units)", HoldMeeting);
        _icebergError = RelationshipBody(standing);
        _icebergError.Visible = false;
        _icebergError.AddThemeColorOverride("font_color", new Color("773630"));

        RelationshipHeading(evidence, "Public record", 26);
        _icebergAbove = RelationshipBody(evidence);

        // A rule marks the boundary between public information and evidence held by the current observer.
        var waterline = new PanelContainer();
        var rule = new StyleBoxFlat
        {
            BgColor = new Color("dce1dc"),
            ContentMarginLeft = 14,
            ContentMarginRight = 14,
            ContentMarginTop = 8,
            ContentMarginBottom = 8
        };
        rule.BorderWidthTop = 2;
        rule.BorderColor = new Color("5b726a");
        waterline.AddThemeStyleboxOverride("panel", rule);
        evidence.AddChild(waterline);
        RelationshipHeading(waterline, "Below the surface · our evidence", 22);

        _icebergBelow = RelationshipBody(evidence);
        RelationshipHeading(evidence, "Claims to check", 25);
        _icebergClaimList = NewList(90);
        _icebergClaimList.ItemSelected += OnIcebergClaimSelected;
        evidence.AddChild(_icebergClaimList);
        _icebergClaimDetails = RelationshipBody(evidence);
        _icebergClaimButtons = new HFlowContainer();
        evidence.AddChild(_icebergClaimButtons);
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
