using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private enum Workspace { Overview, Group, Matchday, Relationships, Culture, Museum, World, Records }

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
    private Label _campaignWordmark = null!;
    private Label _campaignClub = null!;
    private Theme _campaignFrame = null!;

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
        theme.SetStylebox("tab_selected", "TabContainer", PaperStyle(Sheet, Burgundy, 14, 8));
        theme.SetStylebox("tab_unselected", "TabContainer", PaperStyle(CanvasPaper, RuleInk, 14, 8));
        theme.SetStylebox("tab_hovered", "TabContainer", PaperStyle(new Color("e2d7c6"), RuleInk, 14, 8));
        theme.SetStylebox("tab_focus", "TabContainer", FocusOutline());
        theme.SetStylebox("panel", "TabContainer", PaperStyle(Sheet, RuleInk, 18, 12));
        theme.SetColor("font_selected_color", "TabContainer", Ink);
        theme.SetColor("font_unselected_color", "TabContainer", MutedInk);
        theme.SetColor("font_hovered_color", "TabContainer", Ink);
        theme.SetStylebox("title_panel", "FoldableContainer", PaperStyle(Sheet, RuleInk, 12, 6));
        theme.SetStylebox("title_collapsed_panel", "FoldableContainer", PaperStyle(Sheet, RuleInk, 12, 6));
        theme.SetStylebox("title_hover_panel", "FoldableContainer", PaperStyle(CanvasPaper, RuleInk, 12, 6));
        theme.SetStylebox("title_collapsed_hover_panel", "FoldableContainer", PaperStyle(CanvasPaper, RuleInk, 12, 6));
        theme.SetStylebox("panel", "FoldableContainer", PaperStyle(Sheet, RuleInk, 12, 6));
        theme.SetStylebox("focus", "FoldableContainer", FocusOutline());
        theme.SetColor("font_color", "FoldableContainer", Ink);
        theme.SetColor("hover_font_color", "FoldableContainer", Ink);
        theme.SetColor("collapsed_font_color", "FoldableContainer", MutedInk);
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

    private Theme BuildCampaignFrame()
    {
        var frame = new Theme { DefaultFont = Theme.DefaultFont, DefaultFontSize = 21 };
        foreach (var type in new[] { "Button", "OptionButton" })
        {
            frame.SetColor("font_color", type, TerracePresentation.Text);
            frame.SetColor("font_pressed_color", type, TerracePresentation.Text);
            frame.SetColor("font_hover_color", type, TerracePresentation.Text);
            frame.SetColor("font_hover_pressed_color", type, TerracePresentation.Text);
            frame.SetColor("font_focus_color", type, TerracePresentation.Text);
            frame.SetColor("font_disabled_color", type, TerracePresentation.QuietText);
            frame.SetStylebox("normal", type, PaperStyle(TerracePresentation.Panel, TerracePresentation.Rule, 10, 7));
            frame.SetStylebox("hover", type, PaperStyle(TerracePresentation.Hover, TerracePresentation.QuietText, 10, 7));
            frame.SetStylebox("pressed", type, PaperStyle(TerracePresentation.Hover, TerracePresentation.Rule, 10, 7));
            frame.SetStylebox("disabled", type, PaperStyle(TerracePresentation.Graphite, TerracePresentation.Rule, 10, 7));
            var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = TerracePresentation.Focus };
            focus.SetBorderWidthAll(2);
            frame.SetStylebox("focus", type, focus);
        }
        frame.SetColor("font_color", "Label", TerracePresentation.Text);
        frame.SetColor("font_color", "PopupMenu", TerracePresentation.Text);
        frame.SetColor("font_hover_color", "PopupMenu", TerracePresentation.Text);
        frame.SetStylebox("panel", "PopupMenu", PaperStyle(TerracePresentation.Graphite, TerracePresentation.QuietText, 8, 6));
        frame.SetStylebox("hover", "PopupMenu", PaperStyle(TerracePresentation.Hover, TerracePresentation.Rule, 8, 6));
        return frame;
    }

    private void RefreshCampaignFrame(FootballClub club)
    {
        var accent = TerracePresentation.AccentFor(club.Id);
        _campaignWordmark.AddThemeColorOverride("font_color", accent);
        _campaignClub.Text = club.Name;
        _campaignClub.AddThemeColorOverride("font_color", accent);
        foreach (var button in _navigationButtons.Values)
        {
            var selected = PaperStyle(TerracePresentation.Hover, accent, 12, 8);
            selected.SetBorderWidthAll(0);
            selected.BorderWidthLeft = 4;
            button.AddThemeStyleboxOverride("pressed", selected);
            button.AddThemeStyleboxOverride("hover_pressed", selected);
        }
    }

    private void BuildCampaignHeader(VBoxContainer page)
    {
        _campaignFrame = BuildCampaignFrame();
        var rail = new PanelContainer { Theme = _campaignFrame };
        rail.AddThemeStyleboxOverride("panel", PaperStyle(TerracePresentation.Graphite, TerracePresentation.Rule, 16, 10));
        page.AddChild(rail);
        var header = new HFlowContainer();
        header.AddThemeConstantOverride("h_separation", 10);
        header.AddThemeConstantOverride("v_separation", 6);
        rail.AddChild(header);
        _campaignWordmark = EditorialLabel(header, "TERRACE", 37, TerracePresentation.Text);
        _campaignWordmark.CustomMinimumSize = new Vector2(178, 0);

        _dateLabel = new Label();
        _dateLabel.AddThemeColorOverride("font_color", TerracePresentation.QuietText);
        header.AddChild(_dateLabel);
        header.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _organizationHeader = new Label { Text = Ui("organization") };
        header.AddChild(_organizationHeader);
        _organizationSelector = new OptionButton
        {
            Name = "campaign-group", CustomMinimumSize = new Vector2(254, 0), ClipText = true, FitToLongestItem = false
        };
        _organizationSelector.ItemSelected += OnOrganizationSelected;
        header.AddChild(_organizationSelector);
        _careerModeButton = AddButton(header, Ui("career"), ToggleCareerMode);
        AddButton(header, Ui("one-day"), () => AdvanceTime(1));
        AddButton(header, Ui("one-week"), () => AdvanceTime(7));
        _nextFixtureButton = AddButton(header, Ui("next-fixture"), AdvanceToNextFixture);
        AddButton(header, Ui("save"), SaveCampaign).TooltipText = Ui("campaign-current-slot", _saveSlot);
        AddButton(header, Ui("load"), LoadCampaign).TooltipText = Ui("campaign-current-slot", _saveSlot);
        AddLanguageSelector(header);
        AddButton(header, Ui("display-settings"), () => PresentationSettingsDialog.Open(this, _russian)).Name = "presentation-open";
    }

    private void BuildWorkspaceNavigation(HBoxContainer body)
    {
        var rail = new PanelContainer
        {
            Theme = _campaignFrame, CustomMinimumSize = new Vector2(205, 0), SizeFlagsVertical = SizeFlags.ShrinkBegin
        };
        rail.AddThemeStyleboxOverride("panel", PaperStyle(TerracePresentation.Graphite, TerracePresentation.Rule, 10, 10));
        body.AddChild(rail);
        _workspaceNavigation = rail;
        var navigation = new VBoxContainer();
        navigation.AddThemeConstantOverride("separation", 6);
        rail.AddChild(navigation);
        _campaignClub = OverviewLabel(navigation, string.Empty, 20, TerracePresentation.Text);
        Rule(navigation, TerracePresentation.Rule, 1);

        foreach (var (workspace, label) in new[]
        {
            (Workspace.Overview, Ui("nav-room")), (Workspace.Group, Ui("nav-assembly")), (Workspace.Matchday, Ui("nav-matchday")),
            (Workspace.Relationships, Ui("nav-relationships")), (Workspace.Culture, Ui("nav-workshop")),
            (Workspace.Museum, Ui("nav-museum")), (Workspace.World, Ui("nav-world")), (Workspace.Records, Ui("nav-ledger"))
        })
        {
            var button = AddButton(navigation, label, () => ShowWorkspace(workspace));
            button.Alignment = HorizontalAlignment.Left;
            button.CustomMinimumSize = new Vector2(0, 49);
            var unselected = PaperStyle(TerracePresentation.Graphite, TerracePresentation.Rule, 12, 8);
            unselected.SetBorderWidthAll(0);
            unselected.BorderWidthBottom = 1;
            button.AddThemeStyleboxOverride("normal", unselected);
            button.ToggleMode = true;
            _navigationButtons.Add(workspace, button);
        }
        var menu = AddButton(navigation, Ui("main-menu") + "  →", ReturnToMainMenu);
        menu.Alignment = HorizontalAlignment.Left;
        menu.Name = "campaign-main-menu";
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
        if (workspace == Workspace.Museum) RefreshMuseum();
        if (workspace == Workspace.Relationships) RefreshRelationshipNetwork();
        if (workspace == Workspace.World) RefreshInternationalSection();
    }

    private void BuildCampaignOverview(VBoxContainer container) => _overview = container;

    /// <summary>The Overview workspace is the Group Room; see MainScene.GroupRoom.cs.</summary>
    private void RefreshCampaignOverview() => BuildGroupRoom();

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

    private string OverviewDate(DateOnly date) => date.ToString(_russian ? "d MMMM" : "d MMM", UiCulture);
}
