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
    private TextureRect _clubBadge;
    private Theme _campaignFrame = null!;

    public override void _ExitTree()
    {
        _observation?.Record(StudyObservation.Action.Interrupted, _studyStep);
        if (_study != null) GetTree().NodeAdded -= ObserveStudyButton;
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
        TerracePresentation.UseStyle(theme, "separator", "HSeparator", PaperStyle(RuleInk, RuleInk, 0, 0));
        TerracePresentation.UseStyle(theme, "panel", "TabContainer", PaperStyle(Sheet, RuleInk, 18, 12));
        theme.SetConstant("separation", "VBoxContainer", 12);
        theme.SetConstant("separation", "HBoxContainer", 10);
        TerraceDesign.PrintedControls(theme, _labelFont, false);
        return theme;
    }

    private static void StyleRegisterCover(FoldableContainer fold)
    {
        fold.AddThemeFontSizeOverride("font_size", 21);
        fold.MouseDefaultCursorShape = CursorShape.PointingHand;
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
        RefreshCampaignIdentity();
        foreach (var button in _navigationButtons.Values)
        {
            TerraceDesign.ApplyNavButtonStyles(button, style);
            button.AddThemeColorOverride("font_color", new Color("e6dfce"));
        }
    }

    private Button _toolSwitch;
    private HBoxContainer _fileBar;
    private HBoxContainer _masthead;

    // Chapters and file actions occupy the first line. Club, date and decisions
    // share the second. Opening preferences is the only way to add a third line.
    private void BuildCampaignHeader(VBoxContainer page)
    {
        _campaignFrame ??= BuildCampaignFrame();
        var rail = new PanelContainer { Name = "campaign-header", Theme = _campaignFrame };
        TerracePresentation.UseStyle(rail, "panel", TerraceDesign.WayfindingStyle(TerraceDesign.Panel, TerraceDesign.Rule, 0, 1, 0, 0));
        page.AddChild(rail);
        var bands = new VBoxContainer();
        bands.AddThemeConstantOverride("separation", 0);
        rail.AddChild(bands);
        _masthead = new HBoxContainer { Name = "campaign-masthead" };
        _masthead.AddThemeConstantOverride("separation", 8);
        bands.AddChild(_masthead);
        BuildCampaignIdentity(_masthead);
        BuildMatchClock(_masthead);
        _personalMatchDetail = OverviewLabel(bands, string.Empty, 18, TerracePresentation.Text);
        _personalMatchDetail.Name = "clock-personal-detail";
        _personalMatchDetail.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _personalMatchDetail.Visible = false;

        _fileBar = new HBoxContainer { Name = "campaign-files", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        _fileBar.AddThemeConstantOverride("separation", 0);
        _masthead.AddChild(_fileBar);
        var saveCommand = AddButton(_fileBar, Ui("save"), SaveCampaign);
        var loadCommand = AddButton(_fileBar, Ui("load"), LoadCampaign);
        saveCommand.Name = "campaign-save-command";
        loadCommand.Name = "campaign-load-command";
        var destination = _study == null ? Ui("campaign-current-slot", _saveSlot)
            : BiographyText("Practice saves separately", "Отдельное учебное сохранение");
        foreach (var button in new[] { saveCommand, loadCommand })
        {
            button.TooltipText = destination;
            QuietSystemControl(button);
        }

        var system = new HBoxContainer
        {
            Name = "campaign-system", Visible = false, Alignment = BoxContainer.AlignmentMode.End
        };
        system.AddThemeConstantOverride("separation", 10);
        bands.AddChild(system);
        var note = ClockKicker(system, destination);
        note.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        AddLanguageSelector(system);
        var language = system.GetChild<OptionButton>(-1);
        QuietSystemControl(language);
        var display = AddButton(system, Ui("display-settings"), () =>
        {
            CloseToolStrip();
            bool briefBefore=PresentationSettingsDialog.BriefNotices;
            PresentationSettingsDialog.Open(this, _russian, () =>
            {
                RefreshWorkspaceKeys();
                UpdateChantVolume();
                ShowChantAudioButton();
                if (FindChild("matchday-replay", true, false) is Button replay) SetReplayAccess(replay);
                if (briefBefore!=PresentationSettingsDialog.BriefNotices && _world.Opening?.Kind==OpeningKind.Pause)
                    RefreshIceberg();
                if (briefBefore!=PresentationSettingsDialog.BriefNotices && _world.Career is {IsPersonalMode:true})
                    RefreshPersonalCareer();
            });
        });
        display.Name = "presentation-open";
        QuietSystemControl(display);
        var handbook = AddButton(system, BiographyText("Handbook    F1", "Справочник    F1"), OpenHandbook);
        handbook.Name = "handbook-command";
        QuietSystemControl(handbook);
        _toolSwitch = new Button { Name = "campaign-tools", ToggleMode = true, Text = "•••" };
        _fileBar.AddChild(_toolSwitch);
        QuietSystemControl(_toolSwitch);
        _toolSwitch.CustomMinimumSize = new Vector2(54, 46);
        _toolSwitch.AccessibilityName = _toolSwitch.TooltipText = BiographyText("Handbook (F1), language, display and sound", "Справочник (F1), язык, экран и звук");
        _toolSwitch.Toggled += opened =>
        {
            system.Visible = opened;
            _toolSwitch.Text = opened ? "×" : "•••";
            if (opened) language.GrabFocus();
        };
    }

    private void CloseToolStrip()
    {
        _toolSwitch.ButtonPressed = false;
        _toolSwitch.GrabFocus();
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
    private Label _campaignPersona;
    private Label _campaignAllegiance;

    private void BuildCampaignIdentity(Container masthead)
    {
        var identity = new HBoxContainer
        {
            Name = "campaign-identity", SizeFlagsVertical = SizeFlags.ShrinkCenter,
            CustomMinimumSize = new Vector2(465, 0)
        };
        identity.AddThemeConstantOverride("separation", 9);
        masthead.AddChild(identity);
        _campaignIdentity = identity;
        _campaignAccent = new TerraceDesign.AngularStripe
        {
            CustomMinimumSize = new Vector2(10, 0), MouseFilter = MouseFilterEnum.Ignore
        };
        identity.AddChild(_campaignAccent);
        _clubBadge = new TextureRect
        {
            Name = "campaign-club-print", CustomMinimumSize = new Vector2(45, 45),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter
        };
        identity.AddChild(_clubBadge);
        var names = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        names.AddThemeConstantOverride("separation", 0);
        identity.AddChild(names);
        var context = new HBoxContainer();
        context.AddThemeConstantOverride("separation", 10);
        names.AddChild(context);
        _organizationHeader = ClockKicker(context, string.Empty);
        _organizationHeader.Name = "campaign-club-identity";
        _organizationHeader.ClipText = true;
        _organizationHeader.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _organizationHeader.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _campaignAllegiance = ClockKicker(context, string.Empty);
        _campaignAllegiance.Name = "campaign-allegiance";
        _campaignAllegiance.ClipText = true;
        _campaignAllegiance.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _campaignAllegiance.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _organizationSelector = new OptionButton
        {
            Name = "campaign-group", CustomMinimumSize = new Vector2(220, 0), ClipText = true, FitToLongestItem = false,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AccessibilityName = Ui("organization")
        };
        _organizationSelector.ItemSelected += OnOrganizationSelected;
        _organizationSelector.GetPopup().AboutToPopup += CompareStands;
        _organizationSelector.GetPopup().PopupHide += RestoreStandNames;
        StyleHeadlineSelector(_organizationSelector);
        names.AddChild(_organizationSelector);
        _campaignPersona = OverviewLabel(names, string.Empty, 23, TerracePresentation.Text);
        _campaignPersona.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        _campaignPersona.Name = "campaign-persona";
        _campaignPersona.AutowrapMode = TextServer.AutowrapMode.Off;
        _campaignPersona.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _campaignPersona.ClipText = true;
        _campaignPersona.Visible = false;
        _careerModeButton = AddButton(identity, Ui("career"), ToggleCareerMode);
        _careerModeButton.Name = "campaign-career-mode";
        QuietSystemControl(_careerModeButton);
        _organizationSelector.VisibilityChanged += RefreshCampaignIdentity;
        _organizationSelector.Resized += FitGroupNames;
    }

    // The logical canvas can be 1920 wide at both 720p and 1080p. Use the
    // real window width as well, so small windows get readable captions
    // without magnifying the entire game or overriding the player's UI scale.
    private int MastheadType()
    {
        var actual = GetWindow().Size.X;
        var logical = GetViewport().GetVisibleRect().Size.X;
        return actual > 0 ? Math.Clamp(Mathf.CeilToInt(12 * logical / actual), 16, 18) : 16;
    }

    private void FitIdentityWidth()
    {
        var narrow = GetViewport().GetVisibleRect().Size.X < 1700;
        var width = narrow ? 470 : 520 + (MastheadType() - 16) * 10;
        // Personal mode shares this row with the file controls. The group picker is absent.
        if (narrow && _campaignPersona.Visible && !_choosingCareer) width = 374;
        _campaignIdentity.CustomMinimumSize = new Vector2(width, 0);
    }

    private static void FitType(Control control, int size)
    {
        if (control.GetThemeFontSize("font_size") != size) control.AddThemeFontSizeOverride("font_size", size);
    }

    private void FitGroupNames()
    {
        if (!_organizationSelector.Visible || !_organizationSelector.IsInsideTree() || _organizationSelector.Size.X < 1) return;
        var width = _organizationSelector.Size.X;
        var face = _organizationSelector.GetThemeFont("font");
        var room = width - _organizationSelector.GetThemeStylebox("normal").GetMinimumSize().X
            - _organizationSelector.GetThemeIcon("arrow").GetWidth() - _organizationSelector.GetThemeConstant("h_separation");
        int captionSize = MastheadType();
        var size = captionSize + (GetViewport().GetVisibleRect().Size.X < 1700 ? 4 : 6);
        while (size > 16 && face.GetStringSize(_organizationSelector.Text, fontSize: size).X > room - 3) size--;
        if (size != _organizationSelector.GetThemeFontSize("font_size"))
            _organizationSelector.AddThemeFontSizeOverride("font_size", size);

        // A city can be read in the selector tooltip. Give a long club the
        // whole line first, then show its city when both labels fit.
        var caption = _organizationHeader.GetThemeFont("font");
        float Measure(Label label) => caption.GetStringSize(label.Text.ToUpper(UiCulture), fontSize: captionSize).X;
        while (captionSize > 15 && Measure(_organizationHeader) + 4 > width) captionSize--;
        FitType(_organizationHeader, captionSize);
        FitType(_campaignAllegiance, captionSize);
        var team = Measure(_organizationHeader);
        var city = Measure(_campaignAllegiance);
        _campaignAllegiance.Visible = city > 0 && team + city + 18 <= width;
        // Splitting the line evenly used to truncate a long city despite free room beside the club.
        _organizationHeader.SizeFlagsStretchRatio = (team + 4) / Math.Max(4f, city + 4);
    }

    /// <summary>The selector reads as the group's name in display type; its frame appears only on hover and focus.</summary>
    private void StyleHeadlineSelector(OptionButton selector)
    {
        if (_displayFont is not null) selector.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        selector.AddThemeFontSizeOverride("font_size", 21);
        foreach (var slot in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
            selector.AddThemeColorOverride(slot, TerracePresentation.Text);
        StyleBoxFlat Flat(Color fill, Color border)
        {
            var style = PaperStyle(fill, border, 6, 0);
            style.SetBorderWidthAll(0);
            style.BorderWidthBottom = 1;
            style.ContentMarginRight = 6;
            return style;
        }
        TerracePresentation.UseStyle(selector, "normal", Flat(new Color(0, 0, 0, 0), new Color(0, 0, 0, 0)));
        TerracePresentation.UseStyle(selector, "hover", Flat(TerracePresentation.Hover, TerracePresentation.QuietText));
        TerracePresentation.UseStyle(selector, "pressed", Flat(TerracePresentation.Hover, TerracePresentation.QuietText));
        TerracePresentation.UseStyle(selector, "hover_pressed", Flat(TerraceDesign.PanelPressed, TerraceDesign.Focus));
        TerracePresentation.UseStyle(selector, "focus", TerraceDesign.FocusStyle(TerraceDesign.Focus, 2));
    }

    private void QuietSystemControl(Button button)
    {
        button.AddThemeFontOverride("font", _labelFont);
        button.AddThemeFontSizeOverride("font_size", 17);
        button.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        button.CustomMinimumSize = new Vector2(0, 46);
        button.MouseDefaultCursorShape = CursorShape.PointingHand;
        foreach (var slot in new[] { "normal", "hover", "pressed", "hover_pressed" })
        {
            var fill = slot == "normal" ? Colors.Transparent : slot == "hover" ? TerraceDesign.PanelHover : TerraceDesign.PanelPressed;
            TerracePresentation.UseStyle(button, slot, TerraceDesign.WayfindingStyle(fill, TerraceDesign.Rule, 1, 0, 11, 3));
        }
        button.AddThemeColorOverride("font_color", new Color("d8d6ca"));
        button.AddThemeColorOverride("font_hover_color", TerraceDesign.Text);
        button.AddThemeColorOverride("font_pressed_color", TerraceDesign.Focus);
        button.AddThemeColorOverride("font_hover_pressed_color", TerraceDesign.Focus);
        button.AddThemeColorOverride("font_disabled_color", new Color("969d9e"));
        TerracePresentation.UseStyle(button, "focus", TerraceDesign.FocusStyle(TerraceDesign.Focus, 2));
    }

    // Match programmes, membership cards and the header use the same print block.
    // No names, file paths or user-entered lettering enter the SVG.
    private readonly Dictionary<ClubId, Texture2D> _clubBlocks = new();

    private static readonly Dictionary<ClubId,string> ChannelCharges = new()
    {
        [new ClubId(new Guid("10000000-0000-0008-0006-000000000001"))]="M24 70V31H76V70H67V40H33V70ZM46 40H54V58H46ZM41 62H59V69H41Z",
        [new ClubId(new Guid("10000000-0000-0008-0006-000000000002"))]="M26 28H34V72H26ZM66 28H74V72H66ZM36 36H64V42H36ZM36 48H64V53H36ZM36 59H64V65H36Z",
        [new ClubId(new Guid("10000000-0000-0008-0006-000000000003"))]="M46 23H54V30H46ZM31 37L50 29L69 37ZM33 41H67L62 65H38ZM41 47L44 59H56L59 47ZM32 69H68V74H32Z",
        [new ClubId(new Guid("10000000-0000-0008-0006-000000000004"))]="M25 70V33H75V70H60V52Q50 34 40 52V70Z",
        [new ClubId(new Guid("10000000-0000-0008-0006-000000000005"))]="M29 30H71V37H29ZM36 41L64 38V45L36 48ZM36 51L64 48V55L36 58ZM36 61L64 58V62L36 65ZM29 68H71V74H29Z",
        [new ClubId(new Guid("10000000-0000-0008-0006-000000000006"))]="M44 45L50 25L56 45L75 50L56 55L50 75L44 55L25 50Z",
        [new ClubId(new Guid("10000000-0000-0008-0006-000000000007"))]="M37 70Q17 33 47 39Q79 28 64 63Q60 76 48 69ZM50 35Q52 21 68 25Q63 38 50 35Z",
        [new ClubId(new Guid("10000000-0000-0008-0006-000000000008"))]="M23 57L33 33L49 25V50L34 68ZM53 27L70 36L77 62L55 70ZM40 70L50 58V72Z",
        [new ClubId(new Guid("10000000-0000-0008-0006-000000000009"))]="M27 28L42 34L43 44L71 67L66 73L39 49L28 48ZM73 28L58 34L57 43L63 48L72 45ZM28 68L42 55L47 60L34 74Z",
        [new ClubId(new Guid("10000000-0000-0008-0006-00000000000a"))]="M34 27H66V34H34ZM39 38H61L73 50L65 71H35L27 50ZM35 51L39 60H61L65 51Z",
        [new ClubId(new Guid("10000000-0000-0008-0006-00000000000b"))]="M23 45L34 32H74V42H39L34 49L41 58H74V68H35ZM45 46H69V54H45Z",
        [new ClubId(new Guid("10000000-0000-0008-0006-00000000000c"))]="M28 70V33H36V42H64V33H72V70H64V50H53V70H47V50H36V70Z",
        [new ClubId(new Guid("10000000-0000-0008-0006-00000000000d"))]="M25 44Q36 34 50 44Q61 53 75 44V54Q61 63 50 54Q36 44 25 54ZM25 60Q36 50 50 60Q61 69 75 60V69Q61 78 50 69Q36 59 25 69ZM46 27H54V36H46Z",
        [new ClubId(new Guid("10000000-0000-0008-0006-00000000000e"))]="M28 32H70V63H60V44Q59 33 48 42Q37 33 36 44V61H28ZM38 58Q48 52 58 58V70H38Z",
        [new ClubId(new Guid("10000000-0000-0008-0006-00000000000f"))]="M39 28A12 12 0 1 1 38.9 28ZM39 35A5 5 0 1 0 39.1 35ZM45 45L70 67L64 73L58 67L54 71L48 65L52 61L39 50Z",
        [new ClubId(new Guid("10000000-0000-0008-0006-000000000010"))]="M45 29H55V42L68 62H32L45 42ZM39 47H61V52H39ZM24 67H76V73H24Z",
        [new ClubId(new Guid("10000000-0000-0008-0007-000000000001"))]="M22 50L34 33H66L78 50L66 67H34ZM35 50L42 56H58L65 50L58 44H42Z",
        [new ClubId(new Guid("10000000-0000-0008-0007-000000000002"))]="M24 32H73V39H56V52Q65 67 49 72Q34 74 31 58H40Q49 70 50 57V39H24Z",
        [new ClubId(new Guid("10000000-0000-0008-0007-000000000003"))]="M30 25H70L64 70H36ZM40 35L42 46H58L60 35ZM44 54H56L55 63H45Z",
        [new ClubId(new Guid("10000000-0000-0008-0007-000000000004"))]="M24 37H76V57H69Q50 34 31 57H24ZM27 62H73V69H27Z",
        [new ClubId(new Guid("10000000-0000-0008-0007-000000000005"))]="M34 29H41L38 71H29ZM59 29H66L71 71H62ZM26 38H74V44H26ZM24 53H76V60H24Z",
        [new ClubId(new Guid("10000000-0000-0008-0007-000000000006"))]="M43 25H49V72H43ZM52 29L75 38L52 48ZM27 54H40V61H27Z",
        [new ClubId(new Guid("10000000-0000-0008-0007-000000000007"))]="M28 26H38V63H69V71H28ZM45 31H65V40H45ZM50 44H57V57H50Z",
        [new ClubId(new Guid("10000000-0000-0008-0007-000000000008"))]="M33 26H43V46H33ZM57 26H67V46H57ZM26 50H74V58H54V73H46V58H26Z",
        [new ClubId(new Guid("10000000-0000-0008-0007-000000000009"))]="M23 39H77V47H23ZM29 52H38V71H29ZM46 52H54V65H46ZM62 52H71V71H62ZM46 25H54V35H46Z",
        [new ClubId(new Guid("10000000-0000-0008-0007-00000000000a"))]="M26 64L49 25V64ZM54 30L73 54H54ZM23 68H77L68 76H31Z",
        [new ClubId(new Guid("10000000-0000-0008-0007-00000000000b"))]="M27 73L53 31Q68 19 70 33Q72 44 62 47ZM56 39Q69 33 62 30Q57 31 56 39Z",
        [new ClubId(new Guid("10000000-0000-0008-0007-00000000000c"))]="M26 70L34 41H66L74 70H58V61Q50 48 42 61V70ZM37 29H63V37H37Z",
        [new ClubId(new Guid("10000000-0000-0008-0007-00000000000d"))]="M50 24A26 26 0 1 1 49.9 24ZM50 32A18 18 0 1 0 50.1 32ZM47 36H53V48L64 55L60 61L47 54Z",
        [new ClubId(new Guid("10000000-0000-0008-0007-00000000000e"))]="M46 67Q23 50 32 30Q60 39 46 67ZM53 56Q48 31 71 29Q73 50 53 56ZM50 73H55V60H50Z",
        [new ClubId(new Guid("10000000-0000-0008-0007-00000000000f"))]="M47 24H53V33L69 47L53 65V74H47V65L31 47L47 33ZM42 47L50 55L58 47L50 41Z",
        [new ClubId(new Guid("10000000-0000-0008-0007-000000000010"))]="M30 28H70V70H30ZM38 38V61L50 52L62 61V38L50 47Z",
    };

    private static readonly Dictionary<ClubId,string> RiverCharges = new()
    {
        [new ClubId(new Guid("10000000-0000-0008-0008-000000000001"))]="M28 27H72V36H28ZM38 40H62V48H38ZM25 52H75V62H25ZM32 66H68V72H32Z",
        [new ClubId(new Guid("10000000-0000-0008-0008-000000000002"))]="M34 32H41V25H47V32H54V25H61V32H67L64 71H36ZM45 38V50H55V38ZM46 60V71H54V60Z",
        [new ClubId(new Guid("10000000-0000-0008-0008-000000000003"))]="M23 55Q50 22 77 55V65H69Q50 39 31 65H23ZM31 68H69V73H31Z",
        [new ClubId(new Guid("10000000-0000-0008-0008-000000000004"))]="M24 61V46Q50 16 76 46V61ZM34 55H66V49Q50 31 34 49ZM27 65H73V72H27Z",
        [new ClubId(new Guid("10000000-0000-0008-0008-000000000005"))]="M23 61L39 35L47 45L57 26L77 61H66L57 44L49 61L39 49L34 61ZM46 66H57V73H46Z",
        [new ClubId(new Guid("10000000-0000-0008-0008-000000000006"))]="M23 43L31 28H69L77 43H69V70H60V48H40V70H31V43ZM46 50H54V70H46Z",
        [new ClubId(new Guid("10000000-0000-0008-0008-000000000007"))]="M30 25H38V75H30ZM62 25H70V75H62ZM26 32H74V39H26ZM26 48H74V55H26ZM26 64H74V71H26Z",
        [new ClubId(new Guid("10000000-0000-0008-0008-000000000008"))]="M25 69Q25 23 50 23Q75 23 75 69H67Q67 33 50 33Q33 33 33 69ZM39 69V50H61V69H54V57H46V69Z",
        [new ClubId(new Guid("10000000-0000-0008-0008-000000000009"))]="M49 24A26 26 0 1 1 48 24L48 42L30 47L30 53L46 58L48 75H54L56 58L71 53V47L56 42L55 24Z",
        [new ClubId(new Guid("10000000-0000-0008-0008-00000000000a"))]="M27 28H47V47H27ZM53 28H73V47H53ZM27 53H47V72H27ZM53 53H73V72H53Z",
        [new ClubId(new Guid("10000000-0000-0008-0008-00000000000b"))]="M46 23H54V77H46ZM25 43L29 36L75 59L71 66ZM25 59L71 36L75 43L29 66Z",
        [new ClubId(new Guid("10000000-0000-0008-0008-00000000000c"))]="M49 23L67 45H59L73 65H54V74H46V65H27L41 45H33Z",
        [new ClubId(new Guid("10000000-0000-0008-0008-00000000000d"))]="M29 32L35 25L71 67L65 74ZM26 55Q61 25 73 37Q83 48 38 53V47Q67 43 63 40Q56 38 30 61Z",
        [new ClubId(new Guid("10000000-0000-0008-0008-00000000000e"))]="M45 26H54V74H45ZM29 29H43V37H29ZM57 41H71V49H57ZM36 65H63V74H36Z",
        [new ClubId(new Guid("10000000-0000-0008-0009-000000000001"))]="M32 25H68V46H59V32H41V46H32ZM28 48H72L77 70H23ZM36 59V65H64V59Z",
        [new ClubId(new Guid("10000000-0000-0008-0009-000000000002"))]="M26 28H74V71H55V59H64V39H36V59H45V71H26Z",
        [new ClubId(new Guid("10000000-0000-0008-0009-000000000003"))]="M29 46A14 14 0 1 1 28.9 46ZM29 54A6 6 0 1 0 29.1 54ZM66 37A17 17 0 1 1 65.9 37ZM66 45A9 9 0 1 0 66.1 45ZM32 33H57V39H32Z",
        [new ClubId(new Guid("10000000-0000-0008-0009-000000000004"))]="M24 40Q39 25 50 36T76 32V42Q62 55 50 45T24 50ZM24 59Q39 44 50 55T76 51V61Q62 74 50 64T24 69Z",
        [new ClubId(new Guid("10000000-0000-0008-0009-000000000005"))]="M47 23H52V62H47ZM55 30L73 56H55ZM43 37V56H28ZM23 61H77L68 71H33Z",
        [new ClubId(new Guid("10000000-0000-0008-0009-000000000006"))]="M28 70V34H72V70H60V54L50 47L40 54V70ZM45 25H55V34H45Z",
        [new ClubId(new Guid("10000000-0000-0008-0009-000000000007"))]="M39 30L68 24V62Q59 75 49 67Q46 56 60 54V39L45 42V67Q36 79 26 70Q24 58 38 58Z",
        [new ClubId(new Guid("10000000-0000-0008-0009-000000000008"))]="M30 71V39Q50 14 70 39V71ZM38 62H46V39L38 44ZM54 62H62V44L54 39Z",
        [new ClubId(new Guid("10000000-0000-0008-0009-000000000009"))]="M46 73V28H54V73ZM42 45Q27 43 27 30Q42 29 42 45ZM58 45Q73 43 73 30Q58 29 58 45ZM42 63Q27 61 27 48Q42 47 42 63ZM58 63Q73 61 73 48Q58 47 58 63Z",
        [new ClubId(new Guid("10000000-0000-0008-0009-00000000000a"))]="M24 48H76L64 63H36ZM29 68H71V73H29ZM38 27L66 59L61 65L32 32Z",
        [new ClubId(new Guid("10000000-0000-0008-0009-00000000000b"))]="M26 25H34V75H26ZM66 25H74V75H66ZM38 30H45V70H38ZM55 30H62V70H55ZM34 47H66V53H34Z",
        [new ClubId(new Guid("10000000-0000-0008-0009-00000000000c"))]="M28 34L64 25L74 64L38 74ZM38 40L42 61L64 56L58 35Z",
        [new ClubId(new Guid("10000000-0000-0008-0009-00000000000d"))]="M23 42L37 27L51 42L37 57ZM50 42L64 27L78 42L64 57ZM36 58L50 43L64 58L50 73Z",
        [new ClubId(new Guid("10000000-0000-0008-0009-00000000000e"))]="M34 69L26 30L33 27L41 69ZM47 69V24H54V69ZM60 69L66 30L74 32L67 69ZM27 70H73V75H27Z",
    };

    private static readonly Dictionary<ClubId,string> IslandCharges = new()
    {
        [new ClubId(new Guid("10000000-0000-0008-000a-000000000001"))]="M46 69V54L31 57L34 48L24 42L38 39L39 29L46 32L50 21L56 33L64 28L63 41L77 44L66 48L70 57L54 53V69Z", // Plane tree
        [new ClubId(new Guid("10000000-0000-0008-000a-000000000002"))]="M26 50A24 24 0 1 1 74 50A24 24 0 1 1 26 50ZM33 50A17 17 0 1 0 67 50A17 17 0 1 0 33 50ZM47 36H53V48L62 56L57 61L47 52Z", // Clock face
        [new ClubId(new Guid("10000000-0000-0008-000a-000000000003"))]="M24 33H76L66 49H34ZM25 54Q36 47 50 54Q64 61 75 54V62Q64 69 50 62Q36 55 25 62Z", // Wake
        [new ClubId(new Guid("10000000-0000-0008-000a-000000000004"))]="M49 24L61 43L49 62L37 43ZM29 41L40 58L34 68L23 51ZM70 41L76 51L65 68L59 58Z", // Salt crystals
        [new ClubId(new Guid("10000000-0000-0008-000a-000000000005"))]="M29 36L47 26L56 37L43 50ZM59 40L74 43L67 63L52 58ZM29 48L46 57L42 72L25 63Z", // Pebbles
        [new ClubId(new Guid("10000000-0000-0008-000a-000000000006"))]="M27 29H34V72H27ZM66 29H73V72H66ZM38 33H45V48H38ZM54 33H61V48H54ZM37 53H62V61H37ZM38 65H62V71H38Z", // Loom
        [new ClubId(new Guid("10000000-0000-0008-000a-000000000007"))]="M32 29H67V39H32ZM28 43H72V70H59V58Q50 44 41 58V70H28Z", // Kiln
        [new ClubId(new Guid("10000000-0000-0008-000a-000000000008"))]="M48 43L24 35L32 24L52 42L64 25L75 35L56 49L73 59L64 72L50 56L35 75L24 64Z", // Mill
        [new ClubId(new Guid("10000000-0000-0008-000a-000000000009"))]="M24 62H37V53H49V43H61V32H72V72H24Z", // Steps
        [new ClubId(new Guid("10000000-0000-0008-000a-00000000000a"))]="M47 25H54V73H47ZM28 38L34 35L43 67L36 70ZM58 65L66 32L73 34L65 68Z", // Reeds
        [new ClubId(new Guid("10000000-0000-0008-000a-00000000000b"))]="M25 35H75V42H25ZM30 46H38V69H30ZM62 46H70V69H62ZM42 46H58V53H42Z", // Pergola
        [new ClubId(new Guid("10000000-0000-0008-000a-00000000000c"))]="M23 32L50 59L77 32V44L50 71L23 44ZM42 35L50 27L58 35L50 43Z", // Net
        [new ClubId(new Guid("10000000-0000-0008-000a-00000000000d"))]="M33 29H67V43Q67 54 54 58V65H64V72H36V65H46V58Q33 54 33 43ZM40 36V43Q50 58 60 43V36Z", // Cup
        [new ClubId(new Guid("10000000-0000-0008-000a-00000000000e"))]="M29 29H63L74 44H55V71H45V44H29Z", // Hammer
        [new ClubId(new Guid("10000000-0000-0008-000a-00000000000f"))]="M23 38H77V64H68Q50 29 32 64H23ZM37 66Q50 45 63 66Z", // Bridge
        [new ClubId(new Guid("10000000-0000-0008-000a-000000000010"))]="M34 28H66L70 39H30ZM30 43H70V56H30ZM30 60H70L66 71H34Z", // Barrel
        [new ClubId(new Guid("10000000-0000-0008-000a-000000000011"))]="M24 57Q21 27 47 33L54 49L60 46L55 33Q77 31 76 57ZM25 62H75L68 70H32Z", // Loaf
        [new ClubId(new Guid("10000000-0000-0008-000a-000000000012"))]="M33 71L27 68L56 28Q73 18 70 37ZM56 40L63 33L61 31L54 38ZM54 58H74V65H54Z", // Needle
        [new ClubId(new Guid("10000000-0000-0008-000a-000000000013"))]="M26 32H74V68H68V50Q62 38 55 50V68H45V50Q38 38 32 50V68H26Z", // Arcade
        [new ClubId(new Guid("10000000-0000-0008-000a-000000000014"))]="M41 25H59V53L50 64L41 53ZM23 38H36V59L30 68L23 59ZM64 38H77V59L70 68L64 59Z", // Lanterns
    };

    private static readonly Dictionary<ClubId,string> TurnaCharges = new()
    {
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000001"))]="M25 67V46Q25 23 50 23Q75 23 75 46V67H63V46Q63 34 50 34Q37 34 37 46V67ZM45 20H55V36H45Z", // Diyarbakır Kemer
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000002"))]="M26 56Q48 48 52 22V56ZM56 28L74 56H56ZM24 60H76Q60 76 24 68Z", // Trabzon Yelken
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000003"))]="M44 21H56L57 29L65 32L72 29L77 38L71 44V52L77 57L71 66L63 63L56 67L55 74H45L44 67L37 63L29 66L23 57L29 52V44L23 38L28 29L35 32L43 29ZM38 48A12 12 0 1 0 62 48A12 12 0 1 0 38 48Z", // İstanbul Çark
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000004"))]="M26 28L46 37L43 51L48 60L43 72L26 66ZM74 28L55 36L51 48L56 60L52 72L74 64Z", // İstanbul Yaka
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000005"))]="M46 71V53L26 49L30 33L42 30L50 20L61 29L69 32L74 47L54 54V71ZM48 48L52 49L53 29Z", // İstanbul Gürgen
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000006"))]="M27 48L46 42L64 22L58 42L75 48L54 54L36 74L42 54ZM49 42L44 49L51 54L56 47Z", // Ankara Pusula
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000007"))]="M24 38H32V27H40V38H60V27H68V38H76V47H69V67H60V56Q50 42 40 56V67H31V47H24Z", // Ankara Köprü
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000008"))]="M46 39V30H54V39H68V46H54V62L65 56L62 51L77 49Q72 67 50 74Q28 67 23 49L38 51L35 56L46 62V46H32V39ZM43 22H57V31H43Z", // İzmir Çapa
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000009"))]="M23 27L48 42L58 36L75 29L58 52L75 70L50 60L29 72L39 54Z", // İzmir Kırlangıç
        [new ClubId(new Guid("10000000-0000-0008-000b-00000000000a"))]="M24 51L41 32H65L76 46L61 65H36ZM38 50L44 56H57L64 47L57 41H46Z", // Bursa Mekik
        [new ClubId(new Guid("10000000-0000-0008-000b-00000000000b"))]="M46 24H54V34H66V42H54V59L69 50V43L76 49L72 63L50 73L28 63L24 49L31 43V50L46 59V42H34V34H46Z", // Samsun Çıpa
        [new ClubId(new Guid("10000000-0000-0008-000b-00000000000c"))]="M50 20Q55 32 68 45A20 20 0 1 1 32 45Q45 32 50 20ZM37 49Q33 64 50 66V59Q43 58 43 49Z", // Rize Damla
        [new ClubId(new Guid("10000000-0000-0008-000b-00000000000d"))]="M23 31H76V46H61L56 57L68 62V69H32V62L44 57L39 46Q29 44 23 31Z", // Gaziantep Örs
        [new ClubId(new Guid("10000000-0000-0008-000b-00000000000e"))]="M26 48A24 24 0 1 1 74 48A24 24 0 1 1 26 48ZM35 48A15 15 0 1 0 65 48A15 15 0 1 0 35 48ZM43 48A7 7 0 1 1 57 48A7 7 0 1 1 43 48Z", // Konya Daire
        [new ClubId(new Guid("10000000-0000-0008-000b-00000000000f"))]="M25 45L36 28H64L75 45L68 53L60 46L50 54L40 46L32 53ZM46 53H54V72H46Z", // Antalya Gölgelik
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000010"))]="M25 26L56 37L73 33L62 45H40ZM34 46L67 49L58 59H43ZM42 61H59L50 73Z", // Kayseri Kanat
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000011"))]="M29 25H39L50 43L61 25H71L56 50V71H45V50ZM29 50H39V71H29ZM61 50H71V71H61Z", // Eskişehir Makas
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000012"))]="M33 53Q17 33 37 33Q50 11 63 33Q83 33 67 53L51 60ZM25 50Q47 54 50 64Q54 54 75 50Q66 70 50 70Q34 70 25 50Z", // Adana Pamuk
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000013"))]="M24 50H76V58H24ZM31 46A19 19 0 0 1 69 46H60A10 10 0 0 0 40 46ZM32 62H68L62 69H38Z", // Van Ufuk
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000014"))]="M25 67V58H36V47H47V36H58V25H72V34H66V45H55V56H44V67Z", // Mardin Basamak
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000015"))]="M46 23H54V40L69 31L74 38L58 48L74 58L69 65L54 56V73H46V56L31 65L26 58L42 48L26 38L31 31L46 40Z", // Kars Kar
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000016"))]="M24 31H76V58H24ZM32 38V50H45V38ZM54 38V50H68V38ZM31 60H45V69H31ZM55 60H69V69H55Z", // Sivas Vagon
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000017"))]="M50 20L70 36V57L50 74L30 57V36ZM50 30L41 49L50 64L59 49Z", // Erzurum Kristal
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000018"))]="M49 22L61 30L50 44L38 30ZM36 35L47 49L36 58L27 47ZM64 35L73 47L64 58L53 49ZM50 54L62 63L50 74L38 63Z", // Bolu Kozalak
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000019"))]="M56 21L36 41L44 46L26 67L51 54L43 76L74 44L58 46L68 31L54 36Z", // İzmit Kıvılcım
        [new ClubId(new Guid("10000000-0000-0008-000b-00000000001a"))]="M26 48A24 24 0 1 1 74 48A24 24 0 1 1 26 48ZM46 32Q39 32 34 44L46 48ZM54 32V48L66 44Q61 32 54 32ZM35 51Q50 78 65 51L50 57Z", // Adapazarı Jant
        [new ClubId(new Guid("10000000-0000-0008-000b-00000000001b"))]="M50 21L76 48L50 75L24 48ZM50 33L36 48L50 63L64 48ZM50 40L57 48L50 56L43 48Z", // Denizli Desen
        [new ClubId(new Guid("10000000-0000-0008-000b-00000000001c"))]="M29 70L50 41Q54 22 75 26Q71 43 56 44L51 51Q67 44 72 53Q63 64 45 58L36 73ZM30 50Q17 33 32 29Q47 31 39 48Z", // Aydın Zeytin
        [new ClubId(new Guid("10000000-0000-0008-000b-00000000001d"))]="M25 38H51Q62 38 58 31L52 33L49 26Q63 17 68 31Q73 46 52 46H25ZM25 50H62Q80 52 72 67Q66 76 54 69L58 62Q68 66 64 58H25Z", // Balıkesir Rüzgâr
        [new ClubId(new Guid("10000000-0000-0008-000b-00000000001e"))]="M26 28H74V37H26ZM31 40H49L42 51L47 67H29L35 52ZM51 40H69L65 52L71 67H53L58 51Z", // Elazığ Perde
        [new ClubId(new Guid("10000000-0000-0008-000b-00000000001f"))]="M41 34L50 23L59 34ZM39 37H61V48H39ZM43 50H57L66 71H34ZM25 30L37 39L25 45ZM75 30V45L63 39Z", // Zonguldak Fener
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000020"))]="M23 45Q50 53 77 45L64 62H36ZM28 66L43 63L56 67L72 63V70L57 74L43 70L28 73ZM44 44L61 24L70 27L53 44Z", // Mersin Sandal
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000021"))]="M47 36Q32 37 31 24Q42 20 51 27L66 21L63 32ZM28 39H72L63 51H37ZM36 54H64L56 64H44ZM45 66H55L50 75Z", // Manisa Salkım
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000022"))]="M24 49Q32 20 62 29Q40 36 58 46Q66 50 76 39Q68 66 46 53Q32 44 24 56ZM28 62Q34 52 46 59Q57 66 69 59V67Q62 76 46 68Q39 62 28 70Z", // Ordu Dalga
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000023"))]="M24 67V37L50 26L76 37V67H68V52Q62 40 56 52V67H44V52Q38 40 32 52V67Z", // Edirne Kemerli
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000024"))]="M24 32H76V64H24ZM33 40V56H67V40ZM47 44H74V52H47Z", // Çorum Toka
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000025"))]="M26 39L50 23L74 39ZM33 41H40V53H60V41H67V53H72V70H28V53H33ZM46 42H54V49H46Z", // Şanlıurfa Kuyu
        [new ClubId(new Guid("10000000-0000-0008-000b-000000000026"))]="M27 49A23 23 0 1 1 73 49A23 23 0 1 1 27 49ZM36 49A14 14 0 1 0 64 49A14 14 0 1 0 36 49ZM24 45H76V53H24Z", // Batman Çember
    };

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
        // Local print, river and workshop motifs from the Drini and Lana circuits.
        if (RiverCharges.TryGetValue(id,out var river)) charge=river;
        if (TurnaCharges.TryGetValue(id,out var turna)) charge=turna;
        if (IslandCharges.TryGetValue(id,out var island)) charge=island;
        // Firth and Lough use original trade, landscape and ground motifs.
        if (ChannelCharges.TryGetValue(id,out var local)) charge=local;
        // Original local marks for the fictional Ibai circuit. A club mark is never a regional flag.
        if (id.Value.ToString("D").StartsWith("10000000-0000-0008-0005-", StringComparison.Ordinal))
            charge = id.Value.ToByteArray()[15] switch
            {
                1 => "M26 69V50A24 24 0 0 1 74 50V69H65V50A15 15 0 0 0 35 50V69ZM43 53H57V69H43Z", // Vault
                2 => "M47 24H52V56H47ZM43 28V54H26ZM56 33L73 54H56ZM24 58H76L64 71H36Z", // Sailing boat
                3 => "M30 71L57 53L40 40L55 28H70L52 40L71 53L47 71Z",
                4 => "M47 25H53L56 40H44ZM32 30L42 43L25 39ZM68 30L75 39L58 43ZM36 47H64V54H36ZM42 58H58L66 73H34Z",
                5 => "M26 39V31H74V39H45V48H63V56H45V65H74V73H26V65H36V39Z",
                6 => "M22 51L42 39H59L78 51L59 63H42ZM38 51L45 55H55L62 51L55 47H45Z", // Shuttle
                7 => "M46 23H54V29H46ZM37 39L50 30L63 39ZM40 42H60V48H40ZM42 51H58L66 73H34ZM25 35L37 42L25 48ZM75 35V48L63 42Z",
                8 => "M25 42H57Q70 42 65 34Q61 30 55 35L50 30Q64 18 73 33Q80 49 58 49H25ZM29 53H59Q74 53 69 67Q64 78 52 69L57 63Q62 67 63 63Q65 60 58 60H29Z",
                9 => "M28 34H41V43H47V27H54V43H60V34H72V69H56V55H44V69H28Z",
                10 => "M26 57H74V65H26ZM31 53Q41 35 47 37V30H53V37Q62 35 69 53ZM44 68H56L50 74Z",
                11 => "M24 47L42 28L56 34L75 52L67 60L47 41L32 55ZM46 48L54 56L38 72L30 64Z",
                12 => "M25 72V53H33V30H42V53L54 44V53L69 44V72ZM34 60V66H43V60ZM52 60V66H61V60Z",
                13 => "M25 34H75L67 69H33ZM36 41L40 61H46V41ZM54 41V61H60L64 41Z",
                14 => "M39 37H56L62 72H34ZM38 29H57V34H38ZM49 25Q60 13 72 26L66 31Q59 23 54 28Z",
                15 => "M45 73V55Q20 57 31 39Q27 29 44 31Q53 18 62 34Q78 35 69 51Q65 58 55 55V73Z",
                16 => "M25 66Q32 26 65 32L74 43Q47 39 52 55Q59 68 75 54Q72 75 49 69Q39 65 40 54L34 68Z",
                _ => charge
            };
        if (id.Value.ToString("D").StartsWith("10000000-0000-0008-0004-", StringComparison.Ordinal))
            charge = id.Value.ToByteArray()[15] switch
            {
                1 => "M26 69V52Q50 11 74 52V69H64V55Q50 31 36 55V69Z", // Stone span
                2 => "M30 46H70L64 32H36ZM45 50H55V69H45ZM24 63L35 51L39 57L31 69ZM61 57L65 51L76 63L69 69Z",
                3 => "M38 31H45L37 70H27ZM55 31H62L73 70H63ZM36 39H64V45H36ZM31 55H68V61H31Z", // Tracks
                4 => "M29 30H71V70H29ZM37 38V62H46V38ZM54 38V62H63V38Z",
                5 => "M30 64L58 36L59 29L66 25L75 34L71 41L64 42L36 70ZM27 71H73V76H27Z",
                6 => "M47 29H63L54 46H71V62L54 54V71H38L46 54H29V38L47 46Z", // Mill
                7 => "M32 29H68V37H32ZM38 40H62V60H38ZM32 63H68V71H32Z",
                8 => "M50 28A22 22 0 1 1 49 28ZM50 37A13 13 0 1 0 51 37ZM46 41H54V59H46Z",
                9 => "M47 38L50 27L55 38V70H47ZM31 35L44 43V53L31 45ZM69 35L58 43V53L69 45ZM31 51L44 59V69L31 61ZM69 51L58 59V69L69 61Z",
                10 => "M27 67L36 39L52 29L64 38L73 67ZM40 58H53L49 42Z",
                11 => "M26 40L38 30H62L74 40L50 72ZM40 43L50 60L60 43Z",
                12 => "M50 28A22 22 0 1 1 49 28ZM46 35V54H62V47H54V35Z",
                13 => "M26 39Q38 25 50 39T74 39V48Q62 62 50 48T26 48ZM26 57Q38 43 50 57T74 57V66Q62 80 50 66T26 66Z",
                14 => "M35 32H65V69H35ZM40 38V43H60V38ZM40 49V54H60V49ZM40 60V64H55V60Z",
                _ => charge
            };
        // Local printers used the outline of a familiar object as their mark.
        // Keep the same charge on the directory, ticket and museum impression.
        if (id.Value.ToString("D").StartsWith("10000000-0000-0008-0003-", StringComparison.Ordinal))
            charge = id.Value.ToByteArray()[15] switch
            {
                1 => "M26 33L47 39V71L26 65ZM53 39L74 33V65L53 71Z", // Open book
                2 => "M27 29H37V46H63V29H73V69H63V55H37V69H27Z", // Canal gates
                3 => "M25 42H44L70 30V67L44 55H25ZM36 59H46L49 71H39Z", // Horn
                4 => "M30 33H70V57L59 69H41L30 57ZM38 40V51H62V40Z", // Tram
                5 => "M30 28H40L51 44L62 28H72L55 52V72H46V52Z", // Junction
                6 => "M26 32H74V40H45V72H35V40H26ZM63 43H70V60H59V54H63Z", // Crane
                7 => "M30 62L59 33L68 42L39 71H30ZM62 30L68 24L77 33L71 39Z", // Pencil
                8 => "M25 43Q50 19 75 43V63H65Q50 40 35 63H25Z", // Bridge
                9 => "M27 36H42V63H27ZM47 29H56V70H47ZM61 36H74V63H61Z", // Loom
                10 => "M34 38L50 26L66 38V61H34ZM38 65H62V72H38Z", // Lamp
                11 => "M27 36H73L50 52ZM27 45L50 61L73 45V67H27Z", // Letter
                12 => "M28 34H72V43H39V70H28ZM46 51H72V60H46Z", // Square
                _ => charge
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
        _campaignPersona.Visible = personal;
        FitIdentityWidth();
        FootballClub club;
        if (personal)
        {
            if (_world.Career is { } career && _world.Characters.TryGetValue(career.CharacterId, out var supporter))
            {
                club = _world.Clubs[_world.PrimaryClub(supporter.Id)];
                _campaignPersona.Text = supporter.Name;
                _campaignAllegiance.Text = club.Name;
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
            _organizationHeader.Text = _organizationHeader.TooltipText = club.Name;
            _campaignAllegiance.Text = _world.OverseasRoom()?.BranchOrganizationId==organization.Id
                ? BiographyText("Berlin","Берлин") : AtlasCityLabel(club.City);
            _organizationSelector.TooltipText = organization.Name + " · " + ClockUi("allegiance", club.Name, AtlasCityLabel(club.City));
        }
        _careerModeButton.TooltipText = personal ? Ui("organization-mode") : Ui("career");
        _campaignAllegiance.Visible = _campaignAllegiance.Text.Length > 0;
        _campaignAllegiance.AccessibilityName = _campaignAllegiance.TooltipText = personal && club != null
            ? ClockUi("supports", club.Name, AtlasCityLabel(club.City)) : _campaignAllegiance.Text;
        _campaignAccent.SetClubTheme(TerraceDesign.ResolveClubTheme(club));
        var badge = club is null ? null : ClubBadge(club.Id);
        _clubBadge.Texture = badge;
        _clubBadge.Visible = badge is not null;
        if (!personal) FitGroupNames();
        RefreshMatchClock();
    }

    private void RefreshWorkspaceKeys()
    {
        var mode = PresentationSettingsDialog.Keys;
        var alternate = mode == PresentationSettingsDialog.WorkspaceKeys.ControlShift;
        int number = 0;
        foreach (var button in _navigationButtons.Values)
        {
            var chord = PresentationSettingsDialog.WorkspaceKey(++number);
            button.AccessibilityDescription = chord.Length == 0 ? button.TooltipText : $"{button.TooltipText}   ·   {chord}";
            button.Shortcut = chord.Length == 0 ? null : new Shortcut
            {
                Events = new Godot.Collections.Array
                {
                    new InputEventKey { Keycode = (Key)((long)Key.Key0 + number),
                        AltPressed = !alternate, CtrlPressed = alternate, ShiftPressed = alternate }
                }
            };
        }
    }

    private void BuildWorkspaceNavigation(VBoxContainer page)
    {
        var navigation = new HBoxContainer { Name = "campaign-navigation", Theme = _campaignFrame };
        navigation.AddThemeConstantOverride("separation", 0);
        page.AddChild(navigation);
        _workspaceNavigation = navigation;
        page.MoveChild(navigation, 0);
        var mark = TerraceKitArt.Wordmark();
        Control heading = mark == null
            ? EditorialLabel(navigation, "TERRACE", 33, TerraceDesign.Text)
            : TerraceKitArt.Plate(mark, "nav-wordmark", 46);
        if (heading is TextureRect logo)
        {
            logo.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
            navigation.AddChild(logo);
        }
        if (heading is Label wordmark)
        {
            wordmark.AutowrapMode = TextServer.AutowrapMode.Off;
            wordmark.HorizontalAlignment = HorizontalAlignment.Center;
            wordmark.VerticalAlignment = VerticalAlignment.Center;
            wordmark.AddThemeFontSizeOverride("font_size", 25);
        }
        heading.MouseFilter = MouseFilterEnum.Ignore;
        heading.CustomMinimumSize = new Vector2(151, 46);
        heading.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        heading.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        // Personal mode has no group chapters, but its save and settings controls stay available.
        var files = _fileBar;
        var masthead = _masthead;
        files.Reparent(navigation, false);
        navigation.VisibilityChanged += () =>
        {
            if (!navigation.IsInsideTree() || !masthead.IsInsideTree()) return;
            var target = navigation.Visible ? navigation : masthead;
            if (files.GetParent() != target) files.Reparent(target, false);
        };
        foreach (var (workspace, label) in new[]
        {
            (Workspace.Overview, Ui("nav-room")), (Workspace.Group, Ui("nav-assembly")), (Workspace.Matchday, Ui("nav-matchday")),
            (Workspace.Relationships, Ui("nav-relationships")), (Workspace.Culture, Ui("nav-workshop")),
            (Workspace.Museum, Ui("nav-museum")), (Workspace.World, Ui("nav-world")), (Workspace.Records, Ui("nav-ledger"))
        })
        {
            var button = AddButton(navigation, label, () => ShowWorkspace(workspace));
            button.Name = "nav-" + workspace.ToString().ToLowerInvariant();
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
                button.IconAlignment = HorizontalAlignment.Left;
            }
            button.ToggleMode = true;
            button.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
            _navigationButtons.Add(workspace, button);
        }
        RefreshWorkspaceKeys();
        var menu = AddButton(navigation, BiographyText("Menu", "Меню") + "  →", ReturnToMainMenu);
        menu.TooltipText = Ui("main-menu");
        menu.Alignment = HorizontalAlignment.Center;
        menu.AddThemeFontSizeOverride("font_size", 19);
        menu.Name = "campaign-main-menu";
        TerraceDesign.ApplyQuietNavExitStyles(menu);
        menu.CustomMinimumSize = new Vector2(0, 46);
        navigation.MoveChild(files, -1);
        // Keep all destinations on one keyboard row, including at a 150% display scale.
        var icons = _navigationButtons.Values.Select(button => (button, button.Icon)).ToArray();
        var viewport = GetViewport();
        void FitNavigation()
        {
            float width = viewport.GetVisibleRect().Size.X;
            bool narrow = width < 1700;
            heading.Visible = width >= 1460;
            heading.CustomMinimumSize = new Vector2(narrow ? 108 : 144, 46);
            int caption = MastheadType();
            FitIdentityWidth();
            FitType(_careerModeButton, narrow ? 16 : caption + 1);
            foreach (var command in files.GetChildren().OfType<Button>())
                FitType(command, narrow ? 17 : caption + 1);
            FitGroupNames();
            FitMatchClock();
            foreach (var (button, icon) in icons)
            {
                button.Icon = width < 1770 ? null : icon;
                button.AddThemeConstantOverride("icon_max_width", width < 1900 ? 19 : 23);
                button.AddThemeConstantOverride("h_separation", narrow ? 2 : 7);
                button.AddThemeFontSizeOverride("font_size", narrow ? 18 : width < 1900 ? 19 : 22);
            }
            FitType(menu, narrow ? 16 : caption + 1);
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

    private void ShowWorkspace(Workspace workspace)
    {
        CloseReading();
        ResetWorldPages();
        if (_toolSwitch.ButtonPressed) _toolSwitch.ButtonPressed = false;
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
