using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private enum Workspace { Overview, Group, Matchday, Relationships, Culture, Museum, World, Records }

    private static readonly Color CanvasPaper = new("D5CCB9");
    private static readonly Color Sheet = TerraceDesign.Paper;
    private static readonly Color Ink = new("19262D");
    private static readonly Color MutedInk = new("47575D");
    private static readonly Color RuleInk = new("A89F8A");
    private static readonly Color Burgundy = new("66302E");

    private readonly Dictionary<Workspace, VBoxContainer> _workspaces = new();
    private readonly Dictionary<Workspace, Button> _navigationButtons = new();
    private Control _workspaceNavigation = null!;
    private ScrollContainer _campaignScroll = null!;
    private bool? _paperSurface;
    private VBoxContainer _overview = null!;
    private Font _figureFont;
    private Font _labelFont;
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
        _displayFont = TerraceKitArt.Typeface("oswald", _displayFont);
        _figureFont = TerraceKitArt.Typeface("ibm-plex-mono", uiFont);
        _labelFont = TerraceKitArt.Typeface("ibm-plex-sans", uiFont);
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
            TerracePresentation.UseStyle(theme, "hover", type, PaperStyle(new Color("E0D4BA"), RuleInk, 12, 8));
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
        TerracePresentation.UseStyle(theme, "hover", "PopupMenu", PaperStyle(new Color("D1DBD9"), RuleInk, 8, 6));
        theme.SetColor("font_color", "PopupMenu", Ink);
        theme.SetColor("font_hover_color", "PopupMenu", Ink);
        theme.SetColor("font_disabled_color", "PopupMenu", MutedInk);
        TerracePresentation.UseStyle(theme, "panel", "TooltipPanel", PaperStyle(Sheet, RuleInk, 10, 8));
        theme.SetColor("font_color", "TooltipLabel", Ink);
        TerracePresentation.UseStyle(theme, "separator", "HSeparator", PaperStyle(RuleInk, RuleInk, 0, 0));
        TerracePresentation.UseStyle(theme, "tab_selected", "TabContainer", PaperStyle(Sheet, Burgundy, 14, 8));
        TerracePresentation.UseStyle(theme, "tab_unselected", "TabContainer", PaperStyle(CanvasPaper, RuleInk, 14, 8));
        TerracePresentation.UseStyle(theme, "tab_hovered", "TabContainer", PaperStyle(new Color("D1DBD9"), RuleInk, 14, 8));
        TerracePresentation.UseStyle(theme, "tab_focus", "TabContainer", FocusOutline());
        TerracePresentation.UseStyle(theme, "panel", "TabContainer", PaperStyle(Sheet, RuleInk, 18, 12));
        theme.SetColor("font_selected_color", "TabContainer", Ink);
        theme.SetColor("font_unselected_color", "TabContainer", MutedInk);
        theme.SetColor("font_hovered_color", "TabContainer", Ink);
        TerracePresentation.UseStyle(theme, "title_panel", "FoldableContainer", PaperStyle(new Color("E7DDC8"), RuleInk, 12, 6));
        TerracePresentation.UseStyle(theme, "title_collapsed_panel", "FoldableContainer", PaperStyle(new Color("E7DDC8"), RuleInk, 12, 6));
        TerracePresentation.UseStyle(theme, "title_hover_panel", "FoldableContainer", PaperStyle(CanvasPaper, RuleInk, 12, 6));
        TerracePresentation.UseStyle(theme, "title_collapsed_hover_panel", "FoldableContainer", PaperStyle(CanvasPaper, RuleInk, 12, 6));
        TerracePresentation.UseStyle(theme, "panel", "FoldableContainer", PaperStyle(Sheet, RuleInk, 12, 6));
        TerracePresentation.UseStyle(theme, "focus", "FoldableContainer", FocusOutline());
        theme.SetColor("font_color", "FoldableContainer", Ink);
        theme.SetColor("hover_font_color", "FoldableContainer", Ink);
        theme.SetColor("collapsed_font_color", "FoldableContainer", MutedInk);
        theme.SetConstant("separation", "VBoxContainer", 12);
        theme.SetConstant("separation", "HBoxContainer", 10);
        TerraceDesign.PrintedControls(theme, _labelFont, false);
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
        // Plain paper sits flush on the table. Reserve the keyline for small fields.
        if (horizontal >= 16) style.BorderWidthBottom = 2;
        else style.SetBorderWidthAll(1);
        return style;
    }

    private static StyleBoxFlat FocusOutline()
    {
        var style = new StyleBoxFlat { DrawCenter = false, BorderColor = new Color("1664A6") };
        style.SetBorderWidthAll(2);
        return style;
    }

    private Theme BuildCampaignFrame()
    {
        var frame = new Theme { DefaultFont = Theme.DefaultFont, DefaultFontSize = 21 };
        TerraceDesign.RegisterTokens(frame);
        TerraceDesign.ApplyShellFrameTheme(frame);
        TerraceDesign.PrintedControls(frame, _labelFont, true);
        return frame;
    }

    private void RefreshCampaignFrame(FootballClub club)
    {
        var style = TerraceDesign.ResolveClubTheme(club);
        var accent = style.CustomInk;
        _campaignWordmark.AddThemeColorOverride("font_color", accent);
        _campaignClub.Text = club.Name;
        _campaignClub.TooltipText = club.Name;
        var badge = ClubBadge(club.Id);
        _clubBadge.Texture = badge;
        _clubBadge.Visible = badge is not null;
        var clubBand = TerraceDesign.WayfindingStyle(TerraceDesign.Panel, style.Palette.Accent, 4, 0, 9, 1);
        TerracePresentation.UseStyle(_clubStrip, "panel", clubBand);
        _campaignClub.AddThemeFontOverride("font", _displayFont);
        _campaignClub.AddThemeColorOverride("font_color", TerraceDesign.Text);
        RefreshCampaignIdentity();
        foreach (var button in _navigationButtons.Values)
        {
            TerraceDesign.ApplyNavButtonStyles(button, style);
            button.AddThemeColorOverride("font_color", new Color("e6dfce"));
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
        TerracePresentation.UseStyle(rail, "panel", TerraceDesign.FlatStyle(TerraceDesign.Base, TerraceDesign.Rule, 4, 0, 0));
        page.AddChild(rail);
        var bands = new VBoxContainer();
        bands.AddThemeConstantOverride("separation", 0);
        rail.AddChild(bands);

        // A flow, not a box: under the larger presentation scale the file controls wrap below the identity instead of clipping.
        var masthead = new HFlowContainer { Name = "campaign-masthead" };
        masthead.AddThemeConstantOverride("h_separation", 7);
        masthead.AddThemeConstantOverride("v_separation", 6);
        bands.AddChild(masthead);

        _campaignWordmark = EditorialLabel(masthead, "TERRACE", 37, TerracePresentation.Text);
        _campaignWordmark.CustomMinimumSize = new Vector2(145, 0);
        _campaignWordmark.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _campaignWordmark.AutowrapMode = TextServer.AutowrapMode.Off;
        if (TerraceKitArt.Wordmark() is { } mark)
        {
            _campaignWordmark.Hide();
            var brand = TerraceKitArt.Plate(mark, "campaign-kit-wordmark");
            brand.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
            brand.CustomMinimumSize = new Vector2(124, 44);
            brand.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
            brand.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            brand.AccessibilityName = "TERRACE";
            masthead.AddChild(brand);
        }

        _clubStrip = new PanelContainer { CustomMinimumSize = new Vector2(188, 46), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        masthead.AddChild(_clubStrip);
        var clubMasthead = new HBoxContainer();
        _clubStrip.AddChild(clubMasthead);
        _clubBadge = new TextureRect
        {
            Name = "campaign-club-print", CustomMinimumSize = new Vector2(43, 43), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore
        };
        clubMasthead.AddChild(_clubBadge);
        _campaignClub = OverviewLabel(clubMasthead, string.Empty, 23, TerracePresentation.Text);
        _campaignClub.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _campaignClub.Name = "campaign-club-identity";
        _campaignClub.Uppercase = true;
        _campaignClub.ClipText = true;
        _campaignClub.AutowrapMode = TextServer.AutowrapMode.Off;
        _campaignClub.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _campaignClub.SizeFlagsVertical = SizeFlags.ShrinkCenter;

        _department = EditorialLabel(masthead, string.Empty, 37, TerraceDesign.Text);
        _department.Name = "campaign-department";
        _department.AutowrapMode = TextServer.AutowrapMode.Off;
        _department.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        if (_displayFont is not null) _department.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont, 0.8f));
        BuildCampaignIdentity(masthead);

        var system = new HBoxContainer { Name = "campaign-system", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        system.AddThemeConstantOverride("separation", 2);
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
            if (FindChild("matchday-replay", true, false) is Button replay) SetReplayAccess(replay);
        }));
        display.Name = "presentation-open";
        QuietSystemControl(display);
        // Keep the file controls reachable even while reading a long group name.
        var fold = new Button { Name = "campaign-tools", ToggleMode = true, Text = "‹",
            CustomMinimumSize = new Vector2(44, 44), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        masthead.AddChild(fold);
        TerraceDesign.ApplyQuietButtonStyles(fold);
        fold.AddThemeFontSizeOverride("font_size", 26);
        void SetTools(bool closed)
        {
            system.Visible = !closed;
            fold.Text = closed ? "•••" : "›";
            fold.AccessibilityName = fold.TooltipText = closed
                ? BiographyText("Show save, load and settings", "Показать сохранение, загрузку и настройки")
                : BiographyText("Fold file controls", "Свернуть служебные кнопки");
        }
        fold.Toggled += SetTools;
        SetTools(false);

        BuildMatchClock(bands);
    }

    private void SetReplayAccess(Button replay)
    {
        replay.Disabled = PresentationSettingsDialog.ReducedMotion;
        replay.TooltipText = replay.Disabled
            ? BiographyText("Motion is reduced in settings", "В настройках уменьшено движение")
            : BiographyText("Reconstruction from the recorded matchday",
                "Реконструкция по записям этого матча");
    }

    private Control _campaignIdentity;
    private TerraceDesign.AngularStripe _campaignAccent;
    private PanelContainer _clubStrip;
    private Label _department;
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
            CustomMinimumSize = new Vector2(308, 0)
        };
        identity.AddThemeConstantOverride("separation", 12);
        masthead.AddChild(identity);
        _campaignIdentity = identity;
        _campaignAccent = new TerraceDesign.AngularStripe()
        {
            CustomMinimumSize = new Vector2(14, 0), MouseFilter = MouseFilterEnum.Ignore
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
        var context = new HBoxContainer();
        context.AddThemeConstantOverride("separation", 12);
        names.AddChild(context);
        _organizationHeader = new Label { Text = Ui("organization"), Uppercase = true };
        _organizationHeader.AddThemeFontSizeOverride("font_size", 15);
        _organizationHeader.AddThemeColorOverride("font_color", TerracePresentation.QuietText);
        context.AddChild(_organizationHeader);
        _campaignPersonaKicker = ClockKicker(context, CareerUi("diary-kicker"));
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

        _campaignAllegiance = OverviewLabel(context, string.Empty, 16, TerracePresentation.QuietText);
        _campaignAllegiance.SizeFlagsHorizontal = SizeFlags.ExpandFill;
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
        if (_displayFont is not null) selector.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        selector.AddThemeFontSizeOverride("font_size", 23);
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
        control.AddThemeFontSizeOverride("font_size", 17);
        control.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        if (control is not Button button) return;
        button.CustomMinimumSize = new Vector2(0, 44);
        TerraceDesign.ApplyQuietButtonStyles(button);
        TerracePresentation.UseStyle(button, "normal",
            TerraceDesign.WayfindingStyle(TerraceDesign.Base, TerraceDesign.Rule, 1, 0, 10, 5));
    }

    // Match programmes, membership cards and the header use the same print block.
    // No names, file paths or user-entered lettering enter the SVG.
    private readonly Dictionary<ClubId, Texture2D> _clubBlocks = new();

    private Texture2D ClubBadge(ClubId id)
    {
        if (_clubBlocks.TryGetValue(id, out var saved)) return saved;
        var colours = TerraceDesign.PaletteFor(id);
        var dark = "#" + colours.Deep.ToHtml(false);
        var colour = "#" + colours.Accent.ToHtml(false);
        const string linen = "#f4e7c9";
        var seed = id.Value.ToByteArray().Aggregate(17u, (code, value) => unchecked(code * 31 + value));
        var pilot = id.Value.ToString("D") switch
        {
            "10000000-0000-0000-0000-000000000001" => 1,
            "10000000-0000-0000-0000-000000000002" => 16,
            _ => 0
        };
        var cut = pilot == 1 ? 0u : pilot == 16 ? 1u : seed % 8;
        var outline = cut switch
        {
            0 => "M50 4 L95 49 50 96 5 49Z",
            1 => "M12 9 H88 V55 Q88 78 50 95 Q12 78 12 55Z",
            2 => "M50 4 A46 46 0 1 1 49.99 4Z",
            3 => "M9 10 H91 V51 Q91 79 50 96 Q9 79 9 51Z",
            4 => "M28 5 H72 L95 28 V72 L72 95 H28 L5 72 V28Z",
            5 => "M50 4 L96 82 L50 96 L4 82Z",
            6 => "M50 5 L94 27 V73 L50 95 L6 73 V27Z",
            _ => "M50 4 L90 20 85 71 50 96 15 71 10 20Z"
        };
        // One-colour engravings with an open counter for the two original kit badges.
        var charge = ((seed >> 3) % 10) switch
        {
            0 => "M50 26L56 42H74L60 54L65 72L50 61L35 72L40 54L26 42H44Z",
            1 => "M29 36H42V29H58V36H71V50H63V69H54V55H46V69H37V50H29Z",
            2 => "M26 39L50 27L74 39V46L50 36L26 46ZM26 57L50 45L74 57V64L50 54L26 64Z",
            3 => "M27 50Q39 35 50 47Q61 59 73 43V53Q61 69 50 57Q39 45 27 60ZM46 27H54V41H46Z",
            4 => "M31 38H41V69H31Z M46 31H55V69H46Z M60 38H70V69H60Z",
            5 => "M32 54L50 34L68 54L62 60L50 47L38 60Z M34 64H66V71H34Z",
            6 => "M32 40H68V48H53V59H68V67H32V59H45V48H32Z",
            7 => "M32 39H42V49H53V39H64V61H53V70H42V60H32Z",
            8 => "M32 42L48 56L64 42L70 48L48 69L26 48Z",
            _ => "M27 32H73L63 42H54V69H46V42H37Z"
        };
        var engraving = pilot != 0 && TerraceKitArt.Active ? DesignKitPreview.Picture($"fictional_badges_{pilot:00}.png") : null;
        var ribbon = seed >> 10 & 3;
        var field = pilot != 0 ? "" : ribbon switch
        {
            0 => "M35 21H65V78H35Z",
            1 => "M16 45H84V65H16Z",
            2 => "M19 54L65 18L80 34L34 80Z",
            _ => "M23 27H77V36H23Z M23 64H77V73H23Z"
        };
        var motif = engraving is null ? (field.Length == 0 ? "" : $"<path fill='{colour}' opacity='.58' d='{field}'/>")
            + $"<path fill='{linen}' stroke='#151717' stroke-width='1.5' d='{charge}'/>" : "";
        var svg = $"<svg xmlns='http://www.w3.org/2000/svg' width='200' height='200' viewBox='0 0 100 100'>"
            + $"<path d='{outline}' fill='{dark}' stroke='#151717' stroke-width='6'/>"
            + $"<path d='{outline}' fill='{colour}' stroke='{linen}' stroke-width='3'/>"
            + $"<path transform='translate(8 8) scale(.84)' d='{outline}' fill='{dark}' stroke='{linen}' stroke-width='1.5'/>"
            + motif + "</svg>";
        using var img = new Image();
        if (img.LoadSvgFromString(svg) != Error.Ok) return engraving;
        if (engraving != null)
        {
            using var stamp = engraving.GetImage();
            stamp.Resize(92, 92, Image.Interpolation.Lanczos);
            img.BlendRect(stamp, new Rect2I(0, 0, 92, 92), new Vector2I(54, 53));
        }
        img.GenerateMipmaps();
        return _clubBlocks[id] = ImageTexture.CreateFromImage(img);
    }

    // Paired ticket edges and the passport binding share the home ground's print pattern.
    // These are fictional club marks, never a claim about a real city or its supporters.
    private static void DrawClubBinding(Control strip, FootballClub team, Rect2 box)
    {
        if (box.Size.X < 1 || box.Size.Y < 1) return;
        var colours = TerraceDesign.ResolveClubTheme(team);
        var stock = colours.TextOnDeep;
        var tone = colours.Palette.Accent;
        float h = box.Size.Y, w = box.Size.X;
        var start = box.Position;
        strip.DrawRect(box, colours.Palette.Deep);
        string key = StandSectionProof.ForFixture(team.HomeVenueId?.Value)?.Key;
        if (key == "italian-curved")
        {
            strip.DrawRect(new Rect2(start + Vector2.Down * h * .33f, new Vector2(w,h*.34f)), stock);
            strip.DrawRect(new Rect2(start + Vector2.Down * h * .67f, new Vector2(w,h*.33f)), tone);
            return;
        }
        for (float x = 0; x+h*2 <= w; x += h*2)
        {
            var a = start + Vector2.Right * x;
            switch (key)
            {
                case "balkan-terrace":
                    strip.DrawRect(new Rect2(a, new Vector2(h,h*.5f)), stock);
                    strip.DrawRect(new Rect2(a + new Vector2(h,h*.5f), new Vector2(h,h*.5f)), stock);
                    break;
                case "modern-arena":
                    strip.DrawLine(a + Vector2.Down*h, a + Vector2.Right*h, tone, h*.35f);
                    strip.DrawLine(a + new Vector2(h,h), a + Vector2.Right*h*2, stock, h*.15f);
                    break;
                case "south-american":
                    strip.DrawRect(new Rect2(a, new Vector2(h*.32f,h)), stock);
                    strip.DrawRect(new Rect2(a + Vector2.Right*h*.38f, new Vector2(h,h)), tone);
                    break;
                case "eastern-europe":
                    strip.DrawColoredPolygon([a + Vector2.Down*h*.5f, a + Vector2.Right*h, a + new Vector2(2*h,h*.5f), a + new Vector2(h,h)], stock);
                    strip.DrawCircle(a + new Vector2(h,h*.5f), h*.24f, tone);
                    break;
                case "compact-english":
                    strip.DrawRect(new Rect2(a, new Vector2(h,h)), tone);
                    strip.DrawRect(new Rect2(a + Vector2.Right*h, new Vector2(h*.22f,h)), stock);
                    break;
                default:
                    strip.DrawLine(a + Vector2.Down*h*.5f, a + new Vector2(h*2,h*.5f), tone, h*.36f);
                    break;
            }
        }
    }

    private TextureRect ClubPrint(Container host, FootballClub team, int size)
    {
        var crest = new TextureRect { CustomMinimumSize = new Vector2(size, size), Texture = ClubBadge(team.Id),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsVertical = SizeFlags.ShrinkCenter, TooltipText = team.Name, AccessibilityName = team.Name,
            MouseFilter = MouseFilterEnum.Pass };
        host.AddChild(crest);
        return crest;
    }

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
                _campaignAllegiance.Text = ClockUi("supports", club.Name, AtlasCityLabel(club.City));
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
            _campaignAllegiance.Text = ClockUi("allegiance", club.Name, AtlasCityLabel(club.City));
        }
        _campaignAllegiance.Visible = _campaignAllegiance.Text.Length > 0;
        _campaignAllegiance.TooltipText = _campaignAllegiance.Text;
        _campaignAccent.SetClubTheme(TerraceDesign.ResolveClubTheme(club));
        var badge = club is null ? null : ClubBadge(club.Id);
        _headerBadge.Texture = badge;
        _headerBadge.Visible = personal && badge is not null;
        _clubStrip.Visible = !personal;
        _department.Visible = !personal;
        RefreshMatchClock();
    }

    private void BuildWorkspaceNavigation(VBoxContainer page)
    {
        var navigation = new HBoxContainer { Name = "campaign-navigation", Theme = _campaignFrame };
        navigation.AddThemeConstantOverride("separation", 0);
        page.AddChild(navigation);
        _workspaceNavigation = navigation;
        page.MoveChild(navigation, 0);
        // Keep the mark with the chapter strip. Personal mode has no strip and uses the identity row.
        var brand = page.FindChild("campaign-kit-wordmark", true, false) as Control ?? _campaignWordmark;
        var mark = TerraceKitArt.Wordmark();
        Control heading = mark == null
            ? EditorialLabel(navigation, "TERRACE", 33, TerraceDesign.Text)
            : TerraceKitArt.Plate(mark, "nav-wordmark", 46);
        if (heading is TextureRect logo)
        {
            logo.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
            navigation.AddChild(logo);
        }
        heading.MouseFilter = MouseFilterEnum.Ignore;
        heading.CustomMinimumSize = new Vector2(151, 46);
        heading.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        heading.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        void SyncMark() => brand.Visible = !navigation.Visible || !heading.Visible;
        navigation.VisibilityChanged += SyncMark;
        foreach (var (workspace, label) in new[]
        {
            (Workspace.Overview, Ui("nav-room")), (Workspace.Group, Ui("nav-assembly")), (Workspace.Matchday, Ui("nav-matchday")),
            (Workspace.Relationships, Ui("nav-relationships")), (Workspace.Culture, Ui("nav-workshop")),
            (Workspace.Museum, Ui("nav-museum")), (Workspace.World, Ui("nav-world")), (Workspace.Records, Ui("nav-ledger"))
        })
        {
            var button = AddButton(navigation, label, () => ShowWorkspace(workspace));
            button.Name = "nav-" + workspace.ToString().ToLowerInvariant();
            var number = _navigationButtons.Count + 1;
            var shortcut = new Shortcut();
            shortcut.Events = new Godot.Collections.Array {
                new InputEventKey { Keycode = (Key)((long)Key.Key0 + number), AltPressed = true }
            };
            button.Shortcut = shortcut;
            button.Alignment = HorizontalAlignment.Center;
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.CustomMinimumSize = new Vector2(0, 46);
            button.Text = workspace switch
            {
                Workspace.Overview => _russian ? "ШТАБ" : "HQ",
                Workspace.Group => _russian ? "СОВЕТ" : "COUNCIL",
                Workspace.Culture => _russian ? "МАСТЕРСКАЯ" : "WORKSHOP",
                _ => label.ToUpperInvariant()
            };
            button.TooltipText = label;
            button.AccessibilityDescription = $"{label}   ·   Alt + {number}";
            button.AddThemeFontSizeOverride("font_size", 17);
            button.AddThemeFontOverride("font", _displayFont);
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

            }
            button.ToggleMode = true;
            button.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
            _navigationButtons.Add(workspace, button);
        }
        var menu = AddButton(navigation, Ui("main-menu") + "  →", ReturnToMainMenu);
        menu.Alignment = HorizontalAlignment.Center;
        menu.AddThemeFontSizeOverride("font_size", 19);
        menu.Name = "campaign-main-menu";
        TerraceDesign.ApplyQuietNavExitStyles(menu);
        menu.CustomMinimumSize = new Vector2(0, 46);
        // Keep all destinations on one keyboard row, including at a 150% display scale.
        var icons = _navigationButtons.Values.Select(button => (button, button.Icon)).ToArray();
        var viewport = GetViewport();
        void FitNavigation()
        {
            float width = viewport.GetVisibleRect().Size.X;
            bool narrow = width < 1220;
            heading.Visible = width >= 1480;
            SyncMark();
            // Keep the full chapter name on the navigation tab. The masthead can use the shorter title.
            _department.AddThemeFontSizeOverride("font_size", width < 1700 ? 29 : 37);
            if (_navigationButtons.FirstOrDefault(entry => entry.Value.ButtonPressed).Value is { } current)
                SetDepartment(current);
            foreach (var (button, icon) in icons)
            {
                button.Icon = width < 1850 ? null : icon;
                button.AddThemeConstantOverride("icon_max_width", width < 1440 ? 20 : 27);
                button.AddThemeConstantOverride("h_separation", narrow ? 2 : 9);
                button.AddThemeFontSizeOverride("font_size", narrow ? 16 : width < 1650 ? 19 : 23);
            }
            menu.AddThemeFontSizeOverride("font_size", narrow ? 16 : 19);
        }
        viewport.SizeChanged += FitNavigation;
        navigation.TreeExiting += () => viewport.SizeChanged -= FitNavigation;
        FitNavigation();
    }

    private VBoxContainer CreateWorkspace(Workspace workspace)
    {
        var container = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _organizationMode.AddChild(container);
        _workspaces.Add(workspace, container);
        return container;
    }

    private void SetDepartment(Button current)
    {
        _department.TooltipText = current.Text;
        _department.Text = GetViewport().GetVisibleRect().Size.X < 1700 ? current.Name.ToString() switch
        {
            "nav-world" => BiographyText("WORLD", "МИР"),
            "nav-records" => BiographyText("LEDGER", "КАССА"),
            _ => current.Text
        } : current.Text;
    }

    private Tween _departmentTurn;

    private void ShowWorkspace(Workspace workspace)
    {
        CloseReading();
        ResetWorldPages();
        bool changed = !_workspaces[workspace].Visible;
        _departmentTurn?.Kill();
        _department.SelfModulate = Colors.White;
        if (changed && !PresentationSettingsDialog.ReducedMotion && _department.IsVisibleInTree())
        {
            _department.SelfModulate = new Color("efcba1");
            _departmentTurn = _department.CreateTween();
            _departmentTurn.TweenProperty(_department, "self_modulate", Colors.White, .16);
        }
        SetDepartment(_navigationButtons[workspace]);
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
        if (_workspaces.GetValueOrDefault(Workspace.Culture)?.Visible == true && _workshopTabs?.CurrentTab == 0
            && !(_careerPanel?.Visible ?? false)) paper = false;
        if (_paperSurface == paper) return;
        _paperSurface = paper;
        var colour = paper ? CanvasPaper : TerracePresentation.Graphite;
        StyleBox baseLayer = TerraceKitArt.Material(paper ? "material_paper" : "material_graphite", paper ? 12 : 0, paper ? 8 : 0);
        TerracePresentation.UseStyle(_campaignScroll, "panel", baseLayer ?? PaperStyle(colour, colour, paper ? 12 : 0, paper ? 8 : 0));
    }

    private void BuildCampaignOverview(VBoxContainer container) => _overview = container;

    /// <summary>The Overview workspace is the Group Room; see MainScene.GroupRoom.cs.</summary>
    private void RefreshCampaignOverview() => BuildGroupRoom();

    // Numbered section bands repeat the reading order of the Phase 5 master.
    private Label PressBand(Container parent, string text, bool production = false)
    {
        var club = TerraceDesign.ResolveClubTheme(_world is null || _world.SelectedOrganizationId is null
            ? null : _world.Clubs[GetSelectedOrganization().ClubId]);
        var baseInk = production ? TerraceDesign.Focus : club.Palette.Deep;
        var holder = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        parent.AddChild(holder);
        var edge = production ? TerraceDesign.Base : club.Palette.Accent;
        TerracePresentation.UseStyle(holder, "panel", TerraceDesign.WayfindingStyle(baseInk, edge, 0, 0, 12, 4));
        var grain = TerraceKitArt.Photo(production ? "material_metal" : "material_cloth");
        if (grain != null)
            holder.Draw += () => holder.DrawTextureRect(grain, new Rect2(Vector2.Zero, holder.Size), false,
                new Color(1, 1, 1, .10f));
        var label = OverviewLabel(holder, text, 20, TerraceDesign.ReadableTextOn(baseInk));
        label.AddThemeFontOverride("font", _displayFont);
        label.Uppercase = true;
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        return label;
    }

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
        label.AddThemeFontSizeOverride("font_size", Math.Max(size, 15));
        if (size >= 19 && size <= 26) label.AddThemeConstantOverride("line_spacing", 2);
        label.AddThemeColorOverride("font_color", color);
        parent.AddChild(label);
        return label;
    }

    private string OverviewDate(DateOnly date) => date.ToString(_russian ? "d MMMM" : "d MMM", UiCulture);
}
