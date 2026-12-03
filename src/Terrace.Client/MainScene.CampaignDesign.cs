using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private enum Workspace { Overview, Group, Matchday, Relationships, Culture, World, Records }

    private static readonly Color CanvasPaper = new("eae4d7");
    private static readonly Color Sheet = new("f7f2e7");
    private static readonly Color Ink = new("242420");
    private static readonly Color MutedInk = new("645d52");
    private static readonly Color RuleInk = new("bfb4a1");
    private static readonly Color Burgundy = new("773630");

    private readonly Dictionary<Workspace, VBoxContainer> _workspaces = new();
    private readonly Dictionary<Workspace, Button> _navigationButtons = new();
    private Control _workspaceNavigation = null!;
    private ScrollContainer _campaignScroll = null!;
    private VBoxContainer _overview = null!;
    private Font _editorialFont = null!;

    private Theme BuildCampaignTheme()
    {
        _editorialFont = GD.Load<Font>("res://fonts/PT_Serif-Web-Regular.ttf");
        var uiFont = GD.Load<Font>("res://fonts/PT_Sans-Web-Regular.ttf");
        var theme = new Theme { DefaultFont = uiFont, DefaultFontSize = 21 };
        theme.SetColor("font_color", "Label", Ink);

        foreach (var type in new[] { "Button", "OptionButton", "CheckButton", "CheckBox" })
        {
            theme.SetColor("font_color", type, Ink);
            theme.SetColor("font_hover_color", type, Ink);
            theme.SetColor("font_focus_color", type, Ink);
            theme.SetColor("font_pressed_color", type, Sheet);
            theme.SetColor("font_hover_pressed_color", type, Sheet);
            theme.SetColor("font_disabled_color", type, new Color("827b70"));
            theme.SetStylebox("normal", type, PaperStyle(Sheet, RuleInk, 12, 8));
            theme.SetStylebox("hover", type, PaperStyle(new Color("e2d7c6"), RuleInk, 12, 8));
            theme.SetStylebox("pressed", type, PaperStyle(Burgundy, Burgundy, 12, 8));
            theme.SetStylebox("disabled", type, PaperStyle(CanvasPaper, RuleInk, 12, 8));
            theme.SetStylebox("focus", type, FocusOutline());
        }

        theme.SetColor("font_color", "ItemList", Ink);
        theme.SetColor("font_selected_color", "ItemList", Sheet);
        theme.SetStylebox("panel", "ItemList", PaperStyle(new Color("eee7da"), RuleInk, 10, 7));
        theme.SetStylebox("selected", "ItemList", PaperStyle(Burgundy, Burgundy, 6, 2));
        theme.SetStylebox("selected_focus", "ItemList", PaperStyle(Burgundy, Burgundy, 6, 2));
        theme.SetStylebox("focus", "ItemList", FocusOutline());
        theme.SetConstant("v_separation", "ItemList", 6);

        theme.SetColor("font_color", "LineEdit", Ink);
        theme.SetColor("font_placeholder_color", "LineEdit", MutedInk);
        theme.SetColor("caret_color", "LineEdit", Ink);
        theme.SetStylebox("normal", "LineEdit", PaperStyle(Sheet, RuleInk, 12, 7));
        theme.SetStylebox("focus", "LineEdit", FocusOutline());
        theme.SetColor("default_color", "RichTextLabel", Ink);
        theme.SetStylebox("panel", "PanelContainer", PaperStyle(Sheet, RuleInk, 24, 19));
        theme.SetStylebox("panel", "PopupMenu", PaperStyle(Sheet, RuleInk, 8, 6));
        theme.SetStylebox("hover", "PopupMenu", PaperStyle(new Color("e2d7c6"), RuleInk, 8, 6));
        theme.SetColor("font_color", "PopupMenu", Ink);
        theme.SetColor("font_hover_color", "PopupMenu", Ink);
        theme.SetColor("font_disabled_color", "PopupMenu", MutedInk);
        theme.SetStylebox("panel", "TooltipPanel", PaperStyle(Sheet, RuleInk, 10, 8));
        theme.SetColor("font_color", "TooltipLabel", Ink);
        theme.SetStylebox("separator", "HSeparator", PaperStyle(RuleInk, RuleInk, 0, 0));
        theme.SetConstant("separation", "VBoxContainer", 12);
        theme.SetConstant("separation", "HBoxContainer", 10);
        return theme;
    }

    private static StyleBoxFlat PaperStyle(Color fill, Color border, int horizontal, int vertical)
    {
        var style = new StyleBoxFlat
        {
            BgColor = fill,
            BorderColor = border,
            ContentMarginLeft = horizontal,
            ContentMarginRight = horizontal,
            ContentMarginTop = vertical,
            ContentMarginBottom = vertical
        };
        style.SetBorderWidthAll(1);
        return style;
    }

    private static StyleBoxFlat FocusOutline()
    {
        var style = new StyleBoxFlat { DrawCenter = false, BorderColor = new Color("95694f") };
        style.SetBorderWidthAll(2);
        return style;
    }

    private void BuildCampaignHeader(VBoxContainer page)
    {
        var header = new HBoxContainer();
        page.AddChild(header);
        var title = EditorialLabel(header, "TERRACE", 37, Burgundy);
        title.CustomMinimumSize = new Vector2(198, 0);

        _dateLabel = new Label();
        _dateLabel.AddThemeColorOverride("font_color", MutedInk);
        header.AddChild(_dateLabel);
        header.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _organizationHeader = new Label { Text = "Organization" };
        header.AddChild(_organizationHeader);
        _organizationSelector = new OptionButton { CustomMinimumSize = new Vector2(254, 0) };
        _organizationSelector.ItemSelected += OnOrganizationSelected;
        header.AddChild(_organizationSelector);
        _careerModeButton = AddButton(header, "Personal career", ToggleCareerMode);
        AddButton(header, "+1 day", () => AdvanceTime(1));
        AddButton(header, "+7 days", () => AdvanceTime(7));
        _nextFixtureButton = AddButton(header, "To next fixture", AdvanceToNextFixture);
        AddButton(header, "Save", SaveCampaign);
        AddButton(header, "Load", LoadCampaign);
        page.AddChild(new HSeparator());
    }

    private void BuildWorkspaceNavigation(HBoxContainer body)
    {
        var navigation = new VBoxContainer { CustomMinimumSize = new Vector2(205, 0) };
        navigation.AddThemeConstantOverride("separation", 9);
        body.AddChild(navigation);
        _workspaceNavigation = navigation;

        foreach (var (workspace, label) in new[]
        {
            (Workspace.Overview, "Overview"), (Workspace.Group, "Group"), (Workspace.Matchday, "Matchday"),
            (Workspace.Relationships, "Relationships"), (Workspace.Culture, "Terrace culture"),
            (Workspace.World, "World"), (Workspace.Records, "Finances & history")
        })
        {
            var button = AddButton(navigation, label, () => ShowWorkspace(workspace));
            button.Alignment = HorizontalAlignment.Left;
            button.CustomMinimumSize = new Vector2(0, 49);
            var unselected = PaperStyle(CanvasPaper, RuleInk, 12, 8);
            unselected.SetBorderWidthAll(0);
            unselected.BorderWidthBottom = 1;
            button.AddThemeStyleboxOverride("normal", unselected);
            button.ToggleMode = true;
            _navigationButtons.Add(workspace, button);
        }
    }

    private VBoxContainer CreateWorkspace(Workspace workspace)
    {
        var container = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _organizationMode.AddChild(container);
        _workspaces.Add(workspace, container);
        return container;
    }

    private void ShowWorkspace(Workspace workspace)
    {
        foreach (var entry in _workspaces)
            entry.Value.Visible = entry.Key == workspace;
        foreach (var entry in _navigationButtons)
            entry.Value.SetPressedNoSignal(entry.Key == workspace);
        _campaignScroll.ScrollVertical = 0;
    }

    private void BuildCampaignOverview(VBoxContainer container) => _overview = container;

    private void RefreshCampaignOverview()
    {
        ClearChildren(_overview);
        var organization = GetSelectedOrganization();
        var club = _world.Clubs[organization.ClubId];

        EditorialLabel(_overview, organization.Name, 58, Ink);
        var identity = EditorialLabel(_overview, $"{club.Name}  /  {organization.Locality ?? club.City}", 23, MutedInk);
        identity.AddThemeConstantOverride("line_spacing", 2);

        var columns = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 24);
        _overview.AddChild(columns);

        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.65f };
        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1f };
        columns.AddChild(left);
        columns.AddChild(right);
        DrawOverviewDecision(left, organization);
        DrawOverviewFixtures(left, organization);
        DrawOverviewGroup(right, organization);
        DrawOverviewHistory(right, organization);

    }

    private void DrawOverviewDecision(VBoxContainer parent, Organization organization)
    {
        var box = OverviewSheet(parent, "Next decision", emphasized: true);
        var pending = _simulator.PendingPlayerEvents().FirstOrDefault();
        if (pending is not null && _world.EventDefinitions.TryGetValue(pending.DefinitionId, out var definition))
        {
            EditorialLabel(box, definition.Title, 40, Ink);
            AddOverviewLink(box, "Open decision", Workspace.Group);
            return;
        }

        var fixture = _simulator.UpcomingMatchdays(organization.Id).FirstOrDefault();
        if (fixture is null)
        {
            EditorialLabel(box, "No upcoming matchday", 38, Ink);
            AddOverviewLink(box, "View group", Workspace.Group);
            return;
        }

        var venue = _simulator.MatchdayVenueFor(organization.Id, fixture.Id);
        var plan = _simulator.MatchdayPlanFor(organization.Id, fixture.Id);
        EditorialLabel(box, plan is not null ? "Matchday plan confirmed" : venue == MatchdayVenue.Home
            ? "Prepare the home stand" : "Plan an away trip", 40, Ink);
        EditorialLabel(box, $"{OverviewDate(fixture.Date)}  /  {FixtureLabel(fixture)}", 23, MutedInk);

        if (plan is null)
        {
            var viable = _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id).Where(item => item.UnavailableReason is null).ToList();
            var quote = viable.Count > 0
                ? $"{(viable.Count == 1 ? "Preparation" : "Options from")} {viable.Min(item => item.Option.Cost):0.##} units"
                : "Review access and booking conditions.";
            OverviewLabel(box, quote, 22, Ink);
        }
        else OverviewLabel(box, $"{plan.Cost:0.##} units paid from the group’s funds", 22, Ink);

        AddOverviewLink(box, plan is null ? "Open matchday planning" : "Review the booking", Workspace.Matchday);
    }

    private void DrawOverviewFixtures(VBoxContainer parent, Organization organization)
    {
        var nextFixtureShownAbove = _simulator.PendingPlayerEvents().Count == 0;
        var box = OverviewSheet(parent, nextFixtureShownAbove ? "Following fixtures" : "Coming up");
        var fixtures = _simulator.UpcomingMatchdays(organization.Id).Skip(nextFixtureShownAbove ? 1 : 0).Take(3).ToList();
        if (fixtures.Count == 0) OverviewLabel(box, "No further fixtures on the calendar.", 22, MutedInk);
        foreach (var fixture in fixtures)
        {
            box.AddChild(new HSeparator());
            var row = new HBoxContainer();
            box.AddChild(row);
            var date = OverviewLabel(row, OverviewDate(fixture.Date), 20, Burgundy);
            date.AutowrapMode = TextServer.AutowrapMode.Off;
            date.CustomMinimumSize = new Vector2(115, 0);
            OverviewLabel(row, FixtureLabel(fixture), 22, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var venue = _simulator.MatchdayVenueFor(organization.Id, fixture.Id);
            OverviewLabel(row, venue == MatchdayVenue.Home ? "Home" : "Away", 19, MutedInk)
                .AutowrapMode = TextServer.AutowrapMode.Off;
        }
    }

    private void DrawOverviewGroup(VBoxContainer parent, Organization organization)
    {
        var box = OverviewSheet(parent, "The group");
        OverviewLabel(box, "Available funds", 20, MutedInk);
        EditorialLabel(box, $"{organization.Cash:0.##} units", 44, Ink);
        box.AddChild(new HSeparator());
        foreach (var member in organization.Members.Where(item => WorldState.IsCurrentMember(item.Value))
                     .OrderByDescending(item => item.Key == organization.LeaderId)
                     .ThenBy(item => CharacterName(item.Key), StringComparer.Ordinal).Take(4))
        {
            var description = member.Key == organization.LeaderId ? "Group lead" : member.Value switch
            {
                MembershipStatus.ActiveMember => "Active member",
                MembershipStatus.RegularMember => "Member",
                MembershipStatus.NewMember => "New member",
                _ => member.Value.ToString()
            };
            var row = new HBoxContainer();
            box.AddChild(row);
            OverviewLabel(row, CharacterName(member.Key), 22, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            OverviewLabel(row, description, 19, MutedInk).AutowrapMode = TextServer.AutowrapMode.Off;
        }
        AddOverviewLink(box, "View group", Workspace.Group);
    }

    private void DrawOverviewHistory(VBoxContainer parent, Organization organization)
    {
        var box = OverviewSheet(parent, "Recent record");
        var latest = _simulator.VisibleHistory(organization.Id).FirstOrDefault(item => item.Type != "CampaignStarted");
        if (latest is null) OverviewLabel(box, "The group’s campaign record starts today.", 22, MutedInk);
        else OverviewLabel(box, latest.Text, 22, Ink);
        AddOverviewLink(box, "Open records", Workspace.Records);
    }

    private VBoxContainer OverviewSheet(VBoxContainer parent, string title, bool emphasized = false)
    {
        var panel = new PanelContainer();
        parent.AddChild(panel);
        if (emphasized)
        {
            var style = PaperStyle(Sheet, RuleInk, 28, 22);
            style.BorderColor = Burgundy;
            style.BorderWidthTop = 4;
            panel.AddThemeStyleboxOverride("panel", style);
        }
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 8);
        panel.AddChild(body);
        OverviewLabel(body, title, 22, Burgundy);
        return body;
    }

    private void AddOverviewLink(VBoxContainer parent, string text, Workspace target)
    {
        var button = AddButton(parent, text + "  →", () => ShowWorkspace(target));
        button.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        button.AddThemeStyleboxOverride("normal", PaperStyle(Burgundy, Burgundy, 13, 8));
        button.AddThemeStyleboxOverride("hover", PaperStyle(new Color("642d29"), Burgundy, 13, 8));
        button.AddThemeColorOverride("font_color", Sheet);
        button.AddThemeColorOverride("font_hover_color", Sheet);
        button.AddThemeColorOverride("font_focus_color", Sheet);
    }

    private Label EditorialLabel(Container parent, string text, int size, Color color)
    {
        var label = OverviewLabel(parent, text, size, color);
        if (_editorialFont is not null) label.AddThemeFontOverride("font", _editorialFont);
        return label;
    }

    private static Label OverviewLabel(Container parent, string text, int size, Color color)
    {
        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        parent.AddChild(label);
        return label;
    }

    private static string OverviewDate(DateOnly date) => date.ToString("d MMM", CultureInfo.InvariantCulture);
}
