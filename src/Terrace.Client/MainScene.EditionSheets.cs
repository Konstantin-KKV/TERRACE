using System;
using Godot;
using Terrace.Core;

/// <summary>
/// The printed edition as one piece of newsprint, shared by the fanzine shelf and the museum's edition archive. It sets only what
/// the saved issue holds: title, text, signature, print run, price and date. Nothing is added to the edition that the group did
/// not print, so there is no picture on the sheet and no invented byline.
/// </summary>
public partial class MainScene
{
    private static readonly Color Newsprint = new("e8dfcb");
    private static readonly Color NewsprintRule = new("b3a68f");
    /// <summary>Proof marks are blue; violet stays reserved for a binding payment and the date it was made.</summary>
    private static readonly Color ProofBlue = new("2d5784");
    /// <summary>Roughly 60 to 70 characters of the serif body face: a short notice reads as one comfortable column.</summary>
    private const float SingleColumnMeasure = 620;
    private const float GalleyMeasure = 700;

    private Font _mastheadFont;
    private Font _folioFont;

    private Font MastheadFont => _mastheadFont ??= new FontVariation { BaseFont = _editorialFont ?? BoldFont, SpacingGlyph = 1 };
    private Font FolioFont => _folioFont ??= new FontVariation { BaseFont = BoldFont, SpacingGlyph = 1 };

    /// <summary>The labels of one composed sheet, kept so a selection only changes text and never rebuilds the page.</summary>
    private sealed class EditionPlate
    {
        public Control Root;
        public Label LeftEar;
        public Label RightEar;
        public Label Masthead;
        public Label Folio;
        public Label Stamp;
        public Label Title;
        public EditionMeasure Measure;
        public Label First;
        public Control ColumnRule;
        public Label Second;
        public Label Signature;
        public Label Imprint;
        public Button ReadingCopy;
        public string Body;
        public bool SingleColumn;
        public Button JacketTab;
        public VBoxContainer Jacket;
        public Action BindJacket;
        public Control Columns;
    }

    /// <summary>
    /// Builds an empty newspaper sheet under <paramref name="parent"/>. Controls are named <c>{prefix}-sheet</c>, <c>-title</c>,
    /// <c>-text</c>, <c>-signature</c> and <c>-imprint</c>, so the museum keeps its established names.
    /// </summary>
    private EditionPlate BuildEditionPlate(BoxContainer parent, string prefix, float ratio)
    {
        var plate = new EditionPlate();
        var sheet = new PanelContainer { Name = prefix + "-sheet", SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = ratio };
        StyleBox stock = TerraceKitArt.Material("material_paper", 30, 24);
        if (stock is null)
        {
            var paper = PaperStyle(Newsprint, NewsprintRule, 30, 24);
            paper.ShadowColor = new Color(0, 0, 0, .35f);
            paper.ShadowSize = 6;
            paper.ShadowOffset = new Vector2(2, 4);
            stock = paper;
        }
        TerracePresentation.UseStyle(sheet, "panel", stock);
        parent.AddChild(sheet);
        plate.Root = sheet;
        var page = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        page.AddThemeConstantOverride("separation", 8);
        sheet.AddChild(page);

        // Masthead with ears, as on a real front page: number on the left, print run on the right, the group's name between.
        var head = new HBoxContainer { Name = prefix + "-masthead" };
        head.AddThemeConstantOverride("separation", 14);
        page.AddChild(head);
        plate.LeftEar = EditionEar(head);
        plate.Masthead = OverviewLabel(head, string.Empty, 34, Ink);
        plate.Masthead.AddThemeFontOverride("font", MastheadFont);
        plate.Masthead.HorizontalAlignment = HorizontalAlignment.Center;
        plate.Masthead.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        plate.RightEar = EditionEar(head);
        Rule(page, Ink, 5);
        Rule(page, Ink, 1);
        var folioRow = new HBoxContainer();
        page.AddChild(folioRow);
        plate.Folio = OverviewLabel(folioRow, string.Empty, 15, MutedInk);
        plate.Folio.AddThemeFontOverride("font", FolioFont);
        plate.Folio.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        plate.Folio.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        plate.ReadingCopy = AddButton(folioRow, "", () =>
        {
            if (plate.Body is null) return;
            SetReadingCopy(plate, !plate.SingleColumn);
            TurnSheet(plate.Columns);
        });
        plate.ReadingCopy.Name = prefix + "-reading-copy";
        plate.Stamp = EditionStamp(folioRow, StampViolet, prefix + "-stamp");
        Rule(page, Ink, 1);
        plate.JacketTab = AddButton(folioRow, BiographyText("Cover", "Обложка"), () =>
        {
            if (plate.Body is null) return;
            ShowIssueJacket(plate, !plate.Jacket.Visible);
            TurnSheet(plate.Jacket.Visible ? plate.Jacket : plate.Root);
        });
        plate.JacketTab.Name = prefix + "-cover";
        plate.JacketTab.TooltipText = BiographyText("View the archive cover", "Открыть архивную обложку");
        plate.Jacket = new VBoxContainer { Name = prefix + "-jacket", Visible = false };
        page.AddChild(plate.Jacket);

        plate.Title = OverviewLabel(page, string.Empty, 44, Ink);
        plate.Title.Name = prefix + "-title";
        if (_displayFont is not null) plate.Title.AddThemeFontOverride("font", _displayFont);

        // One HBox serves both settings: a short notice is held to a reading measure; a long piece runs in two ruled columns.
        var columns = new HBoxContainer { Name = prefix + "-text", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 18);
        page.AddChild(columns);
        plate.Columns = columns;
        plate.Measure = new EditionMeasure { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        columns.AddChild(plate.Measure);
        plate.First = EditionBody(plate.Measure);
        plate.ColumnRule = new ColorRect
        {
            Color = NewsprintRule, CustomMinimumSize = new Vector2(1, 0), SizeFlagsVertical = SizeFlags.Fill,
            MouseFilter = MouseFilterEnum.Ignore
        };
        columns.AddChild(plate.ColumnRule);
        plate.Second = EditionBody(columns);
        plate.Second.Name = prefix + "-right-column";
        plate.Second.SizeFlagsHorizontal = SizeFlags.ExpandFill;

        Rule(page, NewsprintRule, 1);
        plate.Signature = BoldLabel(page, string.Empty, 19, Ink);
        plate.Signature.Name = prefix + "-signature";
        plate.Signature.HorizontalAlignment = HorizontalAlignment.Right;
        plate.Imprint = OverviewLabel(page, string.Empty, 19, Ink);
        plate.Imprint.Name = prefix + "-imprint";
        if (_editorialFont is not null) plate.Imprint.AddThemeFontOverride("font", _editorialFont);
        return plate;
    }

    /// <summary>Sets one saved issue on the sheet, exactly as it was printed.</summary>
    private void FillEditionPlate(EditionPlate plate, FanzineIssue issue, int number, string publisher)
    {
        plate.Root.Visible = true;
        plate.LeftEar.Text = EditionUi("ear-number", number);
        plate.RightEar.Text = EditionUi("ear-run", issue.Copies);
        var club = _world.Clubs[_world.Organizations[issue.OrganizationId].ClubId];
        var ink = TerraceDesign.ResolveClubTheme(club).Palette.Deep;
        plate.Masthead.AddThemeColorOverride("font_color", ink);
        plate.Masthead.Text = publisher.ToUpper(UiCulture);
        plate.Folio.Text = EditionUi("folio", MatchDate(issue.PublishedOn)).ToUpper(UiCulture);
        plate.Stamp.Text = EditionUi("stamp", OverviewDate(issue.PublishedOn)).ToUpper(UiCulture);
        plate.Title.Text = issue.Title;
        plate.Title.AddThemeFontSizeOverride("font_size", issue.Title.Length > 34 ? 36 : 44);

        plate.Body = issue.Text;
        ClearChildren(plate.Jacket);
        plate.BindJacket = () => ComposeIssueJacket(plate, issue, number);
        ShowIssueJacket(plate, false);
        SetReadingCopy(plate, false);
        plate.Signature.Text = "— " + EditionSignature(issue);
        plate.Imprint.Text = EditionUi("imprint", publisher, issue.Copies, Money(issue.Cost));
    }

    // A removable archival sleeve. The illustration belongs to the binding, never to the saved article.
    private void ComposeIssueJacket(EditionPlate plate, FanzineIssue issue, int number)
    {
        ClearChildren(plate.Jacket);
        var group = _world.Organizations[issue.OrganizationId];
        var club = _world.Clubs[group.ClubId];
        // Change the composition as well as the ink. The saved article is read independently.
        var layout = number % 3;
        var colours = TerraceDesign.ResolveClubTheme(club);
        var dye = layout == 2 ? new Color("1d2020") : colours.Palette.Deep;
        var cover = Panel(plate.Jacket, PaperStyle(dye, Ink, 16, 11), 1);
        var top = new HBoxContainer();
        cover.AddChild(top);
        ClubPrint(top, club, 76);
        var identity = EditorialLabel(top, ClubTableName(club.Id).ToUpper(UiCulture) + "   /   " + AtlasCityLabel(club.City), 28, Sheet);
        identity.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        identity.VerticalAlignment = VerticalAlignment.Center;
        var serial = EditorialLabel(top, "№ " + number.ToString("00", UiCulture), 46, Sheet);
        serial.AutowrapMode = TextServer.AutowrapMode.Off;
        var age = Math.Max(0, _world.CurrentDate.DayNumber - issue.PublishedOn.DayNumber);
        float fading = Mathf.Clamp(age / 3650f, 0, 1);
        var binding = new Control { CustomMinimumSize = new Vector2(0, 13), MouseFilter = MouseFilterEnum.Ignore };
        cover.AddChild(binding);
        binding.Draw += () => DrawClubBinding(binding, club, new Rect2(Vector2.Zero, binding.Size));
        var picture = (number % 3) switch
        {
            1 => TerraceKitArt.Photo("world_ground_gate"),
            2 => TerraceKitArt.Photo("world_station_platform"),
            _ => PhaseSixArt.Environment("print-workshop")
        };
        Container spread = cover;
        if (layout == 2)
        {
            var paste = new HBoxContainer { Name = "jacket-pasteup" };
            paste.AddThemeConstantOverride("separation", 20);
            cover.AddChild(paste);
            spread = paste;
        }
        if (picture != null && TerraceKitArt.Active)
        {
            var cut = TerraceKitArt.Plate(picture, "archive-cover-illustration");
            cut.CustomMinimumSize = new Vector2(0, layout == 2 ? 267 : 204);
            cut.SizeFlagsStretchRatio = 1.38f;
            cut.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            cut.AccessibilityName = BiographyText("Archive cover illustration", "Иллюстрация архивной обложки");
            spread.AddChild(cut);
            // Print the supplied plate in two inks. Keep type outside the halftone screen.
            var screen = new ShaderMaterial { Shader = new Shader { Code = """
                shader_type canvas_item;
                uniform vec4 dye : source_color;
                uniform float fading;
                void fragment() {
                    float l = dot(texture(TEXTURE, UV).rgb, vec3(0.24, 0.62, 0.14));
                    vec2 cell = fract(vec2(FRAGCOORD.x + FRAGCOORD.y, FRAGCOORD.y - FRAGCOORD.x) / 5.0) - 0.5;
                    float dots = smoothstep(0.27, 0.62, length(cell));
                    float key = smoothstep(0.12, 0.83, l * 1.18 + (dots - 0.4) * 0.19);
                    vec3 ink = mix(vec3(0.065), dye.rgb, 0.6);
                    vec3 paper = mix(vec3(0.94,0.875,0.74), vec3(0.80,0.69,0.48), fading);
                    float crease = 1.0 - smoothstep(0.001, 0.013, abs(UV.x - 0.5));
                    vec3 print_colour = mix(ink, paper, key);
                    COLOR = vec4(mix(print_colour, paper, fading * (0.13 + 0.28 * crease)), 1.0);
                }
                """ } };
            screen.SetShaderParameter("dye", dye);
            screen.SetShaderParameter("fading", fading);
            cut.Material = screen;
        }
        else Rule(cover, Sheet, 3);
        var title = EditorialLabel(spread, issue.Title, issue.Title.Length > 34 ? 38 : 54, Sheet);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        title.VerticalAlignment = VerticalAlignment.Center;
        title.HorizontalAlignment = layout == 2 ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        title.AddThemeFontOverride("font", layout == 1 ? _editorialFont : _displayFont);
        if (layout == 0) cover.MoveChild(title, 1);
        if (layout == 2)
        {
            title.Uppercase = true;
            Rule(cover, colours.Palette.Accent, 7);
        }
        GroupColours(cover, group, "issue-knit", EditionSignature(issue) + "   /   " + MatchDate(issue.PublishedOn));
        Rule(cover, Sheet, 1);
        var imprint = OverviewLabel(cover, BiographyText("ARCHIVE COVER", "АРХИВНАЯ ОБЛОЖКА") + "   /   "
            + EditionUi("ear-run", issue.Copies) + "   /   " + MatchDate(issue.PublishedOn), 16, Sheet);
        imprint.AddThemeFontOverride("font", _figureFont);
        imprint.TooltipText = EditionSignature(issue) + "   /   " + Money(issue.Cost);
    }

    private void ShowIssueJacket(EditionPlate plate, bool open)
    {
        if (open && plate.BindJacket != null)
        {
            plate.BindJacket();
            plate.BindJacket = null;
        }
        plate.Jacket.Visible = open;
        plate.Columns.Visible = plate.Title.Visible = !open;
        plate.ReadingCopy.Disabled = open;
        plate.JacketTab.Text = open ? BiographyText("Read", "Читать") : BiographyText("Cover", "Обложка");
        plate.JacketTab.TooltipText = open ? BiographyText("Back to the issue", "К тексту номера")
            : BiographyText("View the archive cover", "Открыть архивную обложку");
    }

    private void SetReadingCopy(EditionPlate plate, bool reading)
    {
        var (first, second) = FanzineColumns(plate.Body);
        plate.ReadingCopy.Visible = second is not null;
        plate.ReadingCopy.Text = reading ? BiographyText("Newspaper", "Газетная полоса") : BiographyText("Single column", "В одну колонку");
        plate.SingleColumn = reading;
        if (reading) { first = plate.Body; second = null; }
        var single = second is null;
        plate.Measure.MaxWidth = single ? SingleColumnMeasure : float.PositiveInfinity;
        plate.First.Text = first;
        plate.First.AddThemeFontSizeOverride("font_size", single ? 23 : 19);
        plate.First.AddThemeConstantOverride("line_spacing", single ? 7 : 5);
        plate.ColumnRule.Visible = plate.Second.Visible = !single;
        plate.Second.Text = second ?? string.Empty;
    }

    /// <summary>Empties a sheet so nothing from another group's issue lingers in a hidden label.</summary>
    private static void ClearEditionPlate(EditionPlate plate)
    {
        plate.Root.Visible = false;
        plate.Body = null;
        plate.BindJacket = null;
        ClearChildren(plate.Jacket);
        plate.Jacket.Visible = false;
        foreach (var label in new[] { plate.LeftEar, plate.RightEar, plate.Masthead, plate.Folio, plate.Stamp, plate.Title,
                     plate.First, plate.Second, plate.Signature, plate.Imprint })
            label.Text = string.Empty;
    }

    private Label EditionEar(HBoxContainer head)
    {
        var box = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(92, 0) };
        var style = new StyleBoxFlat { DrawCenter = false, BorderColor = Ink };
        style.SetBorderWidthAll(1);
        style.ContentMarginLeft = style.ContentMarginRight = 8;
        style.ContentMarginTop = style.ContentMarginBottom = 4;
        TerracePresentation.UseStyle(box, "panel", style);
        head.AddChild(box);
        var label = OverviewLabel(box, string.Empty, 15, Ink);
        label.AddThemeFontOverride("font", FolioFont);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        label.HorizontalAlignment = HorizontalAlignment.Center;
        return label;
    }

    /// <summary>A rubber-stamp mark: violet for a paid, dated print run; proof blue for an unsigned galley.</summary>
    private Label EditionStamp(Container parent, Color ink, string name)
    {
        var stamp = new PanelContainer
        {
            Name = name, SizeFlagsVertical = SizeFlags.ShrinkCenter, SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
            MouseFilter = MouseFilterEnum.Ignore
        };
        var style = new StyleBoxFlat { DrawCenter = false, BorderColor = ink };
        style.SetBorderWidthAll(3);
        style.SetCornerRadiusAll(2);
        style.ContentMarginLeft = style.ContentMarginRight = 10;
        style.ContentMarginTop = style.ContentMarginBottom = 3;
        TerracePresentation.UseStyle(stamp, "panel", style);
        parent.AddChild(stamp);
        var label = OverviewLabel(stamp, string.Empty, 16, ink);
        label.AddThemeFontOverride("font", FolioFont);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        label.HorizontalAlignment = HorizontalAlignment.Center;
        return label;
    }

    private Label EditionBody(Container parent)
    {
        var body = OverviewLabel(parent, string.Empty, 19, Ink);
        if (_editorialFont is not null) body.AddThemeFontOverride("font", _editorialFont);
        body.SizeFlagsVertical = SizeFlags.Fill;
        body.VerticalAlignment = VerticalAlignment.Top;
        body.AddThemeConstantOverride("line_spacing", 5);
        return body;
    }

    /// <summary>The group's ledger line for this print run, matched by the transaction identifier the issue saved.</summary>
    private FinancialTransaction EditionPayment(FanzineIssue issue) =>
        _world.Transactions.Find(entry => entry.Id == issue.TransactionId);
}

/// <summary>
/// Holds its children to a readable measure: never wider than <see cref="MaxWidth"/>, aligned to the start of whatever room the
/// layout gives it, and free to shrink on a narrow window.
/// </summary>
internal partial class EditionMeasure : Container
{
    private float _maxWidth = float.PositiveInfinity;

    public float MaxWidth
    {
        get => _maxWidth;
        set
        {
            if (_maxWidth.Equals(value)) return;
            _maxWidth = value;
            QueueSort();
            UpdateMinimumSize();
        }
    }

    public override Vector2 _GetMinimumSize()
    {
        var size = Vector2.Zero;
        foreach (var node in GetChildren())
        {
            if (node is not Control { Visible: true } child) continue;
            var minimum = child.GetCombinedMinimumSize();
            size = new Vector2(Mathf.Max(size.X, minimum.X), Mathf.Max(size.Y, minimum.Y));
        }
        return size;
    }

    public override void _Notification(int what)
    {
        if (what != NotificationSortChildren) return;
        var width = Mathf.Min(Size.X, _maxWidth);
        foreach (var node in GetChildren())
            if (node is Control { Visible: true } child)
                FitChildInRect(child, new Rect2(0, 0, width, Size.Y));
    }
}
