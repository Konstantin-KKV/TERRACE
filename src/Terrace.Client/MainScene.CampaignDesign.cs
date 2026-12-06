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
    private bool? _paperSurface;
    private VBoxContainer _overview = null!;
    private Font _displayFont = null!;
    private Font _editorialFont = null!;
    private Label _campaignWordmark = null!;
    private TextureRect _clubBadge;
    private Label _campaignClub = null!;
    private Theme _campaignFrame = null!;

    public override void _ExitTree()
    {
        _campaignFrame?.Dispose();
        _campaignFrame = null;
#if DEBUG
        // Godot issue 119984 describes a shutdown race with pending Mono finalizers.
        // On the Linux QA host, drain retired scenes while Godot's bindings still exist.
        if (OS.HasEnvironment("TERRACE_QA_DRAIN_MANAGED_SCENES"))
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
#endif
    }

    private Theme BuildCampaignTheme()
    {
        _editorialFont = GD.Load<Font>("res://fonts/PT_Serif-Web-Regular.ttf");
        _displayFont = GD.Load<Font>("res://fonts/RobotoCondensed.ttf");
        var uiFont = GD.Load<Font>("res://fonts/IBMPlexSans.ttf");
        var theme = new Theme { DefaultFont = uiFont, DefaultFontSize = 21 };
        TerracePresentation.RegisterInks(theme);
        theme.SetColor("font_color", "Label", Ink);

        foreach (var type in new[] { "Button", "OptionButton", "CheckButton", "CheckBox" })
        {
            theme.SetColor("font_color", type, Ink);
            theme.SetColor("font_hover_color", type, Ink);
            theme.SetColor("font_focus_color", type, Ink);
            theme.SetColor("font_pressed_color", type, Sheet);
            theme.SetColor("font_hover_pressed_color", type, Sheet);
            theme.SetColor("font_disabled_color", type, new Color("827b70"));
            TerracePresentation.UseStyle(theme, "normal", type, PaperStyle(Sheet, RuleInk, 12, 8));
            TerracePresentation.UseStyle(theme, "hover", type, PaperStyle(new Color("e2d7c6"), RuleInk, 12, 8));
            TerracePresentation.UseStyle(theme, "pressed", type, PaperStyle(Burgundy, Burgundy, 12, 8));
            TerracePresentation.UseStyle(theme, "disabled", type, PaperStyle(CanvasPaper, RuleInk, 12, 8));
            TerracePresentation.UseStyle(theme, "focus", type, FocusOutline());
        }

        foreach (var (variation, normal, hover) in new[]
        {
            ("TerracePrimary", Ink, new Color("3a3a33")),
            ("TerraceDestructive", new Color("743d35"), new Color("864b40"))
        })
        {
            theme.SetTypeVariation(variation, "Button");
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
                TerracePresentation.UseStyle(theme, state, variation,
                    PaperStyle(state == "normal" ? normal : hover, Ink, 14, 8));
            foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color",
                                           "font_hover_pressed_color", "font_focus_color" })
                theme.SetColor(state, variation, Sheet);
            using var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = TerracePresentation.Focus };
            focus.SetBorderWidthAll(3);
            theme.SetStylebox("focus", variation, focus);
        }

        theme.SetColor("font_color", "ItemList", Ink);
        theme.SetColor("font_selected_color", "ItemList", Sheet);
        TerracePresentation.UseStyle(theme, "panel", "ItemList", PaperStyle(new Color("eee7da"), RuleInk, 10, 7));
        TerracePresentation.UseStyle(theme, "selected", "ItemList", PaperStyle(Burgundy, Burgundy, 6, 2));
        TerracePresentation.UseStyle(theme, "selected_focus", "ItemList", PaperStyle(Burgundy, Burgundy, 6, 2));
        TerracePresentation.UseStyle(theme, "focus", "ItemList", FocusOutline());
        theme.SetConstant("v_separation", "ItemList", 6);

        theme.SetColor("font_color", "LineEdit", Ink);
        theme.SetColor("font_placeholder_color", "LineEdit", MutedInk);
        theme.SetColor("caret_color", "LineEdit", Ink);
        TerracePresentation.UseStyle(theme, "normal", "LineEdit", PaperStyle(Sheet, RuleInk, 12, 7));
        TerracePresentation.UseStyle(theme, "focus", "LineEdit", FocusOutline());
        theme.SetColor("default_color", "RichTextLabel", Ink);
        TerracePresentation.UseStyle(theme, "panel", "PanelContainer", PaperStyle(Sheet, RuleInk, 24, 19));
        TerracePresentation.UseStyle(theme, "panel", "PopupMenu", PaperStyle(Sheet, RuleInk, 8, 6));
        TerracePresentation.UseStyle(theme, "hover", "PopupMenu", PaperStyle(new Color("e2d7c6"), RuleInk, 8, 6));
        theme.SetColor("font_color", "PopupMenu", Ink);
        theme.SetColor("font_hover_color", "PopupMenu", Ink);
        theme.SetColor("font_disabled_color", "PopupMenu", MutedInk);
        TerracePresentation.UseStyle(theme, "panel", "TooltipPanel", PaperStyle(Sheet, RuleInk, 10, 8));
        theme.SetColor("font_color", "TooltipLabel", Ink);
        TerracePresentation.UseStyle(theme, "separator", "HSeparator", PaperStyle(RuleInk, RuleInk, 0, 0));
        TerracePresentation.UseStyle(theme, "tab_selected", "TabContainer", PaperStyle(Sheet, Burgundy, 14, 8));
        TerracePresentation.UseStyle(theme, "tab_unselected", "TabContainer", PaperStyle(CanvasPaper, RuleInk, 14, 8));
        TerracePresentation.UseStyle(theme, "tab_hovered", "TabContainer", PaperStyle(new Color("e2d7c6"), RuleInk, 14, 8));
        TerracePresentation.UseStyle(theme, "tab_focus", "TabContainer", FocusOutline());
        TerracePresentation.UseStyle(theme, "panel", "TabContainer", PaperStyle(Sheet, RuleInk, 18, 12));
        theme.SetColor("font_selected_color", "TabContainer", Ink);
        theme.SetColor("font_unselected_color", "TabContainer", MutedInk);
        theme.SetColor("font_hovered_color", "TabContainer", Ink);
        TerracePresentation.UseStyle(theme, "title_panel", "FoldableContainer", PaperStyle(Sheet, RuleInk, 12, 6));
        TerracePresentation.UseStyle(theme, "title_collapsed_panel", "FoldableContainer", PaperStyle(Sheet, RuleInk, 12, 6));
        TerracePresentation.UseStyle(theme, "title_hover_panel", "FoldableContainer", PaperStyle(CanvasPaper, RuleInk, 12, 6));
        TerracePresentation.UseStyle(theme, "title_collapsed_hover_panel", "FoldableContainer", PaperStyle(CanvasPaper, RuleInk, 12, 6));
        TerracePresentation.UseStyle(theme, "panel", "FoldableContainer", PaperStyle(Sheet, RuleInk, 12, 6));
        TerracePresentation.UseStyle(theme, "focus", "FoldableContainer", FocusOutline());
        theme.SetColor("font_color", "FoldableContainer", Ink);
        theme.SetColor("hover_font_color", "FoldableContainer", Ink);
        theme.SetColor("collapsed_font_color", "FoldableContainer", MutedInk);
        theme.SetConstant("separation", "VBoxContainer", 12);
        theme.SetConstant("separation", "HBoxContainer", 10);
        return theme;
    }

    private static void StyleRegisterCover(FoldableContainer fold)
    {
        if (TerraceKitArt.Photo("tab_normal") is null) return;
        foreach (var (slot, texture) in new[] {
            ("title_panel", "tab_normal"), ("title_collapsed_panel", "tab_normal"),
            ("title_hover_panel", "tab_hover"), ("title_collapsed_hover_panel", "tab_hover") })
        {
            var strip = TerraceKitArt.Skin(texture, 8);
            if (strip is null) continue;
            strip.ContentMarginLeft = strip.ContentMarginRight = 12;
            strip.ContentMarginTop = strip.ContentMarginBottom = 6;
            TerracePresentation.UseStyle(fold, slot, strip);
        }
        foreach (var slot in new[] { "font_color", "hover_font_color", "collapsed_font_color", "collapsed_hover_font_color" })
            fold.AddThemeColorOverride(slot, Sheet);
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
            TerracePresentation.UseStyle(frame, "normal", type, PaperStyle(TerracePresentation.Panel, TerracePresentation.Rule, 10, 7));
            TerracePresentation.UseStyle(frame, "hover", type, PaperStyle(TerracePresentation.Hover, TerracePresentation.QuietText, 10, 7));
            TerracePresentation.UseStyle(frame, "pressed", type, PaperStyle(TerracePresentation.Hover, TerracePresentation.Rule, 10, 7));
            TerracePresentation.UseStyle(frame, "disabled", type, PaperStyle(TerracePresentation.Graphite, TerracePresentation.Rule, 10, 7));
            using var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = TerracePresentation.Focus };
            focus.SetBorderWidthAll(2);
            frame.SetStylebox("focus", type, focus);
        }
        frame.SetColor("font_color", "Label", TerracePresentation.Text);
        frame.SetColor("font_color", "PopupMenu", TerracePresentation.Text);
        frame.SetColor("font_hover_color", "PopupMenu", TerracePresentation.Text);
        TerracePresentation.UseStyle(frame, "panel", "PopupMenu", PaperStyle(TerracePresentation.Graphite, TerracePresentation.QuietText, 8, 6));
        TerracePresentation.UseStyle(frame, "hover", "PopupMenu", PaperStyle(TerracePresentation.Hover, TerracePresentation.Rule, 8, 6));
        if (TerraceKitArt.Active)
            foreach (var type in new[] { "Button", "OptionButton" })
                foreach (var state in new[] { "normal", "hover", "pressed", "disabled" })
                    if (TerraceKitArt.Skin("tab_" + state, 6) is { } tab)
                        TerracePresentation.UseStyle(frame, state, type, tab);
        return frame;
    }

    private void RefreshCampaignFrame(FootballClub club)
    {
        var accent = TerracePresentation.AccentFor(club.Id);
        var fieldInk = Theme.GetColor(TerracePresentation.FieldInkFor(club.Id), "TerraceClub");
        _campaignWordmark.AddThemeColorOverride("font_color", accent);
        _campaignClub.Text = club.Name;
        _campaignClub.TooltipText = club.Name;
        var badge = ClubBadge(club.Id);
        _clubBadge.Texture = badge;
        _clubBadge.Visible = badge is not null;
        _campaignClub.AddThemeColorOverride("font_color", accent);
        if (_navigationAccent is not null) _navigationAccent.Color = accent;
        RefreshCampaignIdentity();
        foreach (var button in _navigationButtons.Values)
        {
            if (TerraceKitArt.Skin("primary_normal", 6) is { } activeTab)
            {
                using (activeTab)
                {
                    button.AddThemeStyleboxOverride("pressed", activeTab);
                    button.AddThemeStyleboxOverride("hover_pressed", activeTab);
                }
                continue;
            }
            using var selected = PaperStyle(TerracePresentation.Hover, fieldInk, 12, 8);
            selected.SetBorderWidthAll(0);
            selected.BorderWidthLeft = 4;
            button.AddThemeStyleboxOverride("pressed", selected);
            button.AddThemeStyleboxOverride("hover_pressed", selected);
        }
    }

    /// <summary>
    /// The campaign header has two bands. The masthead names whose campaign this is: the TERRACE mark, then the group (or, in
    /// personal mode, the supporter) as the largest type on the screen, with the club it follows beneath, and the file controls
    /// (save, load, language, display) kept quiet at the far end. The match clock below carries the game date, the side's next
    /// fixture and deadline, and the controls that move time. Tree order equals reading order, so Tab and arrow keys follow it.
    /// </summary>
    private void BuildCampaignHeader(VBoxContainer page)
    {
        _campaignFrame ??= BuildCampaignFrame();
        var rail = new PanelContainer { Name = "campaign-header", Theme = _campaignFrame };
        TerracePresentation.UseStyle(rail, "panel", PaperStyle(TerracePresentation.Graphite, TerracePresentation.Rule, 16, 8));
        if (TerraceKitArt.Material("material_graphite", 16, 8) is { } stock)
            TerracePresentation.UseStyle(rail, "panel", stock);
        page.AddChild(rail);
        var bands = new VBoxContainer();
        bands.AddThemeConstantOverride("separation", 8);
        rail.AddChild(bands);

        // A flow, not a box: under the larger presentation scale the file controls wrap below the identity instead of clipping.
        var masthead = new HFlowContainer { Name = "campaign-masthead" };
        masthead.AddThemeConstantOverride("h_separation", 16);
        masthead.AddThemeConstantOverride("v_separation", 6);
        bands.AddChild(masthead);

        _campaignWordmark = EditorialLabel(masthead, "TERRACE", 37, TerracePresentation.Text);
        _campaignWordmark.CustomMinimumSize = new Vector2(178, 0);
        _campaignWordmark.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _campaignWordmark.AutowrapMode = TextServer.AutowrapMode.Off;
        if (TerraceKitArt.Wordmark() is { } mark)
        {
            _campaignWordmark.Hide();
            var brand = TerraceKitArt.Plate(mark, "campaign-kit-wordmark");
            brand.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
            brand.CustomMinimumSize = new Vector2(144, 48);
            brand.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
            brand.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            brand.AccessibilityName = "TERRACE";
            masthead.AddChild(brand);
        }

        BuildCampaignIdentity(masthead);

        var system = new HBoxContainer { Name = "campaign-system", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        system.AddThemeConstantOverride("separation", 6);
        masthead.AddChild(system);
        foreach (var button in new[]
        {
            AddButton(system, Ui("save"), SaveCampaign), AddButton(system, Ui("load"), LoadCampaign)
        })
        {
            button.TooltipText = Ui("campaign-current-slot", _saveSlot);
            QuietSystemControl(button);
        }
        AddLanguageSelector(system);
        if (system.GetChild(system.GetChildCount() - 1) is Control language) QuietSystemControl(language);
        var display = AddButton(system, Ui("display-settings"), () => PresentationSettingsDialog.Open(this, _russian, () =>
        {
            UpdateChantVolume();
            ShowChantAudioButton();
        }));
        display.Name = "presentation-open";
        QuietSystemControl(display);

        BuildMatchClock(bands);
    }

    private Control _campaignIdentity;
    private ColorRect _campaignAccent;
    private ColorRect _navigationAccent;
    private TextureRect _headerBadge;
    private Label _campaignPersonaKicker;
    private Label _campaignPersona;
    private Label _campaignAllegiance;

    /// <summary>Club stripe, badge, kicker, the group selector as the headline, and the club and city it supports.</summary>
    private void BuildCampaignIdentity(Container masthead)
    {
        var identity = new HBoxContainer
        {
            Name = "campaign-identity", SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter,
            CustomMinimumSize = new Vector2(420, 0)
        };
        identity.AddThemeConstantOverride("separation", 12);
        masthead.AddChild(identity);
        _campaignIdentity = identity;
        _campaignAccent = new ColorRect
        {
            Color = TerracePresentation.NeutralAccent, CustomMinimumSize = new Vector2(4, 0), MouseFilter = MouseFilterEnum.Ignore
        };
        identity.AddChild(_campaignAccent);
        _headerBadge = new TextureRect
        {
            Name = "campaign-header-badge", CustomMinimumSize = new Vector2(46, 46), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ShrinkCenter, Visible = false
        };
        identity.AddChild(_headerBadge);

        var names = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        names.AddThemeConstantOverride("separation", 0);
        identity.AddChild(names);
        _organizationHeader = new Label { Text = Ui("organization"), Uppercase = true };
        _organizationHeader.AddThemeFontSizeOverride("font_size", 15);
        _organizationHeader.AddThemeColorOverride("font_color", TerracePresentation.QuietText);
        names.AddChild(_organizationHeader);
        _campaignPersonaKicker = ClockKicker(names, CareerUi("diary-kicker"));
        _campaignPersonaKicker.Visible = false;

        _organizationSelector = new OptionButton
        {
            Name = "campaign-group", CustomMinimumSize = new Vector2(240, 0), ClipText = true, FitToLongestItem = false,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AccessibilityName = Ui("organization")
        };
        _organizationSelector.ItemSelected += OnOrganizationSelected;
        StyleHeadlineSelector(_organizationSelector);
        names.AddChild(_organizationSelector);
        _campaignPersona = EditorialLabel(names, string.Empty, 32, TerracePresentation.Text);
        _campaignPersona.Name = "campaign-persona";
        _campaignPersona.AutowrapMode = TextServer.AutowrapMode.Off;
        _campaignPersona.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _campaignPersona.Visible = false;

        _campaignAllegiance = OverviewLabel(names, string.Empty, 17, TerracePresentation.QuietText);
        _campaignAllegiance.Name = "campaign-allegiance";
        _campaignAllegiance.AutowrapMode = TextServer.AutowrapMode.Off;
        _campaignAllegiance.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;

        _careerModeButton = AddButton(identity, Ui("career"), ToggleCareerMode);
        _careerModeButton.Name = "campaign-career-mode";
        _careerModeButton.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        // Personal mode hides the selector; the masthead swaps to the supporter's diary as soon as that happens.
        _organizationSelector.VisibilityChanged += RefreshCampaignIdentity;
    }

    /// <summary>The selector reads as the group's name in display type; its frame appears only on hover and focus.</summary>
    private void StyleHeadlineSelector(OptionButton selector)
    {
        if (_displayFont is not null) selector.AddThemeFontOverride("font", _displayFont);
        selector.AddThemeFontSizeOverride("font_size", 32);
        foreach (var slot in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
            selector.AddThemeColorOverride(slot, TerracePresentation.Text);
        StyleBoxFlat Flat(Color fill, Color border)
        {
            var style = PaperStyle(fill, border, 6, 0);
            style.SetBorderWidthAll(0);
            style.BorderWidthBottom = 1;
            style.ContentMarginRight = 30;
            return style;
        }
        TerracePresentation.UseStyle(selector, "normal", Flat(new Color(0, 0, 0, 0), new Color(0, 0, 0, 0)));
        TerracePresentation.UseStyle(selector, "hover", Flat(TerracePresentation.Hover, TerracePresentation.QuietText));
        TerracePresentation.UseStyle(selector, "pressed", Flat(TerracePresentation.Hover, TerracePresentation.QuietText));
        TerracePresentation.UseStyle(selector, "hover_pressed", Flat(TerracePresentation.Hover, TerracePresentation.QuietText));
    }

    /// <summary>File and display controls: smaller type and the darker stock skin, so they never compete with moving time.</summary>
    private static void QuietSystemControl(Control control)
    {
        control.AddThemeFontSizeOverride("font_size", 18);
        control.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        if (control is not Button button) return;
        button.AddThemeColorOverride("font_color", TerracePresentation.QuietText);
        foreach (var (state, key) in new[] {
            ("normal", "secondary_normal"), ("hover", "secondary_hover"), ("pressed", "secondary_pressed"), ("disabled", "secondary_disabled") })
            if (TerraceKitArt.Skin(key, 6) is { } skin)
            {
                skin.ContentMarginLeft = skin.ContentMarginRight = 10;
                TerracePresentation.UseStyle(button, state, skin);
            }
    }

    private static Texture2D ClubBadge(ClubId club) => club.Value.ToString("D") switch
    {
        "10000000-0000-0000-0000-000000000001" => DesignKitPreview.Picture("fictional_badges_01.png"),
        "10000000-0000-0000-0000-000000000002" => DesignKitPreview.Picture("fictional_badges_16.png"),
        _ => null
    };

    /// <summary>
    /// Group mode names the selected group and its club. Personal mode names only the supporter and their own club: the selected
    /// group's name, cash and agenda stay out of the masthead while the diary is open.
    /// </summary>
    private void RefreshCampaignIdentity()
    {
        if (_world is null || _campaignIdentity is null || !IsInstanceValid(_campaignIdentity) || !_campaignIdentity.IsInsideTree()) return;
        var personal = _world.Career?.IsPersonalMode ?? _choosingCareer;
        _campaignPersonaKicker.Visible = personal;
        _campaignPersona.Visible = personal;
        FootballClub club;
        if (personal)
        {
            if (_world.Career is { } career && _world.Characters.TryGetValue(career.CharacterId, out var supporter))
            {
                club = _world.Clubs[supporter.ClubAffinity];
                _campaignPersona.Text = supporter.Name;
                _campaignAllegiance.Text = ClockUi("supports", club.Name, club.City);
            }
            else
            {
                club = null;
                _campaignPersona.Text = CareerUi("chooser-title");
                _campaignAllegiance.Text = string.Empty;
            }
            _campaignPersona.TooltipText = _campaignPersona.Text;
        }
        else
        {
            var organization = GetSelectedOrganization();
            club = _world.Clubs[organization.ClubId];
            _campaignAllegiance.Text = ClockUi("allegiance", club.Name, club.City);
        }
        _campaignAllegiance.Visible = _campaignAllegiance.Text.Length > 0;
        _campaignAllegiance.TooltipText = _campaignAllegiance.Text;
        var accent = club is null ? TerracePresentation.NeutralAccent : TerracePresentation.AccentFor(club.Id);
        _campaignAccent.Color = accent;
        var badge = club is null ? null : ClubBadge(club.Id);
        _headerBadge.Texture = badge;
        _headerBadge.Visible = badge is not null;
        RefreshMatchClock();
    }

    private void BuildWorkspaceNavigation(HBoxContainer body)
    {
        var rail = new PanelContainer
        {
            Theme = _campaignFrame, CustomMinimumSize = new Vector2(205, 0), SizeFlagsVertical = SizeFlags.ShrinkBegin
        };
        TerracePresentation.UseStyle(rail, "panel", PaperStyle(TerracePresentation.Graphite, TerracePresentation.Rule, 10, 10));
        if (TerraceKitArt.Skin("nav_rail", 8) is { } railFrame)
            TerracePresentation.UseStyle(rail, "panel", railFrame);
        body.AddChild(rail);
        _workspaceNavigation = rail;
        var navigation = new VBoxContainer();
        navigation.AddThemeConstantOverride("separation", 6);
        rail.AddChild(navigation);
        var clubMasthead = new HBoxContainer();
        navigation.AddChild(clubMasthead);
        _clubBadge = new TextureRect
        {
            CustomMinimumSize = new Vector2(30, 30), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore
        };
        clubMasthead.AddChild(_clubBadge);
        _campaignClub = OverviewLabel(clubMasthead, string.Empty, 20, TerracePresentation.Text);
        _campaignClub.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _campaignClub.Name = "campaign-club-identity";
        _campaignClub.MaxLinesVisible = 2;
        _campaignClub.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        // The club's colour under its name ties the navigation to the same supporter organisation as the masthead stripe.
        _navigationAccent = new ColorRect
        {
            Color = TerracePresentation.Rule, CustomMinimumSize = new Vector2(0, 2), MouseFilter = MouseFilterEnum.Ignore
        };
        navigation.AddChild(_navigationAccent);

        foreach (var (workspace, label) in new[]
        {
            (Workspace.Overview, Ui("nav-room")), (Workspace.Group, Ui("nav-assembly")), (Workspace.Matchday, Ui("nav-matchday")),
            (Workspace.Relationships, Ui("nav-relationships")), (Workspace.Culture, Ui("nav-workshop")),
            (Workspace.Museum, Ui("nav-museum")), (Workspace.World, Ui("nav-world")), (Workspace.Records, Ui("nav-ledger"))
        })
        {
            var button = AddButton(navigation, label, () => ShowWorkspace(workspace));
            button.Name = "nav-" + workspace.ToString().ToLowerInvariant();
            button.Alignment = HorizontalAlignment.Left;
            button.CustomMinimumSize = new Vector2(0, 49);
            using var unselected = PaperStyle(TerracePresentation.Graphite, TerracePresentation.Rule, 12, 8);
            unselected.SetBorderWidthAll(0);
            unselected.BorderWidthBottom = 1;
            button.AddThemeStyleboxOverride("normal", unselected);
            if (TerraceKitArt.Active)
            {
                string icon = workspace switch
                {
                    Workspace.Overview => "hq", Workspace.Group => "council", Workspace.Matchday => "stadium",
                    Workspace.Relationships => "iceberg", Workspace.Culture => "banner", Workspace.Museum => "museum",
                    Workspace.World => "map", _ => "ledger"
                };
                button.Icon = TerraceKitArt.Photo("icon_" + icon);
                button.AddThemeConstantOverride("icon_max_width", 25);
                if (TerraceKitArt.Skin("tab_normal", 6) is { } tab)
                    TerracePresentation.UseStyle(button, "normal", tab);
            }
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
        ApplyWorkspaceSurface(workspace != Workspace.Overview || (_careerPanel?.Visible ?? false));
        _campaignScroll.ScrollVertical = 0;
        if (workspace == Workspace.Records) RefreshHistory();
        if (workspace == Workspace.Museum) RefreshMuseum();
        if (workspace == Workspace.Relationships) RefreshRelationshipNetwork();
        if (workspace == Workspace.World) RefreshInternationalSection();
        RefreshVisibleWorkspace(workspace);
    }

    private void ApplyWorkspaceSurface(bool paper)
    {
        if (TerraceKitArt.Active && !(_careerPanel?.Visible ?? false)
            && (_workspaces.GetValueOrDefault(Workspace.Museum)?.Visible == true
                || _workspaces.GetValueOrDefault(Workspace.Records)?.Visible == true
                || _workspaces.GetValueOrDefault(Workspace.Group)?.Visible == true))
            paper = false;
        if (_paperSurface == paper) return;
        _paperSurface = paper;
        if (TerraceKitArt.Material(paper ? "material_paper" : "material_graphite", paper ? 12 : 0, paper ? 8 : 0) is { } surface)
        {
            TerracePresentation.UseStyle(_campaignScroll, "panel", surface);
            return;
        }
        var colour = paper ? CanvasPaper : TerracePresentation.Graphite;
        TerracePresentation.UseStyle(_campaignScroll, "panel", PaperStyle(colour, colour, paper ? 12 : 0, paper ? 8 : 0));
    }

    private void BuildCampaignOverview(VBoxContainer container) => _overview = container;

    /// <summary>The Overview workspace is the Group Room; see MainScene.GroupRoom.cs.</summary>
    private void RefreshCampaignOverview() => BuildGroupRoom();

    private Label EditorialLabel(Container parent, string text, int size, Color color)
    {
        var label = OverviewLabel(parent, text, size, color);
        var face = size >= 32 ? _displayFont : _editorialFont;
        if (face is not null) label.AddThemeFontOverride("font", face);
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
