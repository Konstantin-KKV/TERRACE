using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>
/// The group's fanzine: an unsigned galley proof on the composing desk, and the signed, paid edition on the newsprint shelf.
/// The two never share a surface. The proof is white galley paper with blue proof marks and live setting notes; the edition is
/// the newsprint sheet from <see cref="BuildEditionPlate"/>, stamped violet with the date it was paid for.
/// </summary>
public partial class MainScene
{
    private VBoxContainer _fanzinePage = null!;
    private LineEdit _fanzineTitle = null!;
    private TextEdit _fanzineText = null!;
    private OptionButton _fanzineCopies = null!;
    private CharacterId? _fanzineEditor;
    private OptionButton _fanzineByline = null!;
    private Label _pressEstimate;
    private Label _editionInterval;
    private readonly Dictionary<int, Label> _pressBalances = new();
    private Label _fanzineQuote = null!;
    private Button _fanzinePrint = null!;
    private ItemList _fanzineArchive = null!;
    private Control _printedCover = null!;
    private Label _fanzineIssue = null!;
    private Control _fanzineProof = null!;
    private Control _fanzineShelf = null!;
    private Button _fanzineWrite = null!;
    private Button _fanzineRead = null!;
    private bool _editingFanzine;
    private List<FanzineIssue> _fanzineEntries = new();
    private FanzineIssueId? _fanzineSelected;

    // Galley proof marks: they describe the draft, never a printed edition.
    private Label _fanzineProofFolio = null!;
    private TextureRect _proofPrint;
    private Label _fanzineProofMasthead = null!;
    private Label _fanzineTitleCount = null!;
    private Label _fanzineTextCount = null!;
    private Label _fanzineSetting = null!;
    private Label _fanzineProofSignature = null!;

    // The signed edition and its file card on the shelf.
    private EditionPlate _fanzinePlate = null!;
    private Control _fanzineFile = null!;
    private Label _fanzinePrintedOn = null!;
    private Label _fanzineRecordLine = null!;
    private Button _fanzineReceipt = null!;

    private string FanzineCopy(string english, string russian) => _russian ? russian : english;

    private void BuildFanzineTab(TabContainer tabs)
    {
        var paper = _fanzinePage = AddDetailTab(tabs, "Fanzines");
        tabs.SetTabTitle(tabs.GetTabIdxFromControl(paper), FanzineCopy("Fanzines", "Фанзины"));
        var modes = new HBoxContainer();
        paper.AddChild(modes);
        _fanzineRead = RoomLink(modes, FanzineCopy("Return to printed issues", "Вернуться к отпечатанным номерам"), () =>
        {
            _editingFanzine = false;
            ShowFanzineMode();
            _fanzineArchive.GrabFocus();
        });
        _fanzineRead.Name = "fanzine-read";
        _fanzineWrite = RoomLink(modes, FanzineCopy("Prepare the next issue", "Готовить следующий номер"), () =>
        {
            _editingFanzine = true;
            ShowFanzineMode();
            _fanzineTitle.GrabFocus();
        });
        _fanzineWrite.Name = "fanzine-write";
        BuildFanzineProof(paper);
        BuildFanzineShelf(paper);
    }

    /// <summary>The composing desk: the galley the editor types straight into, and the print order beside it.</summary>
    private void BuildFanzineProof(VBoxContainer paper)
    {
        var proof = new VBoxContainer { Name = "fanzine-proof", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _fanzineProof = proof;
        paper.AddChild(proof);
        var bed = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bed.AddThemeConstantOverride("separation", 16);
        proof.AddChild(bed);

        var galley = DocumentSurface(bed, "fanzine", Sheet, 1.75f, 28, 22);
        ((Control)galley.GetParent()).Name = "fanzine-galley";
        galley.AddThemeConstantOverride("separation", 8);
        var folioRow = new HBoxContainer();
        galley.AddChild(folioRow);
        _fanzineProofFolio = OverviewLabel(folioRow, string.Empty, 15, ProofBlue);
        _fanzineProofFolio.AddThemeFontOverride("font", FolioFont);
        _fanzineProofFolio.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _fanzineProofFolio.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        EditionStamp(folioRow, ProofBlue, "fanzine-proof-stamp").Text =
            FanzineCopy("Proof · unsigned", "Корректура · без подписи").ToUpper(UiCulture);
        Rule(galley, Ink, 3);
        var printLine = new HBoxContainer { Name = "fanzine-proof-block" };
        galley.AddChild(printLine);
        PressName(printLine, FanzineCopy("Fanzine", "Фанзин"), 71);
        var spine = VerticalRule();
        spine.Color = Ink;
        printLine.AddChild(spine);
        _proofPrint = new TextureRect { CustomMinimumSize = new Vector2(54, 54),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
        printLine.AddChild(_proofPrint);
        _fanzineProofMasthead = OverviewLabel(printLine, string.Empty, 30, Ink);
        _fanzineProofMasthead.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _fanzineProofMasthead.VerticalAlignment = VerticalAlignment.Center;
        _fanzineProofMasthead.AddThemeFontOverride("font", MastheadFont);
        _fanzineProofMasthead.HorizontalAlignment = HorizontalAlignment.Left;
        Rule(galley, Ink, 6);
        Rule(galley, Ink, 1);

        // The headline is typed in the headline face, on the page, rather than into a form box.
        _fanzineTitle = new LineEdit
        {
            Name = "fanzine-title", PlaceholderText = FanzineCopy("Issue title", "Заголовок номера"),
            MaxLength = FanzineCatalog.MaximumTitleLength, SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        if (_displayFont is not null) _fanzineTitle.AddThemeFontOverride("font", _displayFont);
        _fanzineTitle.AddThemeFontSizeOverride("font_size", 43);
        _fanzineTitle.AddThemeColorOverride("font_placeholder_color", Burgundy);
        _fanzineTitle.AddThemeColorOverride("font_color", Ink);
        _fanzineTitle.AddThemeColorOverride("caret_color", Burgundy);
        var headline = PaperStyle(Colors.Transparent, RuleInk, 4, 6);
        headline.SetBorderWidthAll(0);
        headline.BorderWidthBottom = 2;
        TerracePresentation.UseStyle(_fanzineTitle, "normal", headline);
        TerracePresentation.UseStyle(_fanzineTitle, "focus", FocusOutline());
        galley.AddChild(_fanzineTitle);
        _fanzineTitleCount = OverviewLabel(galley, string.Empty, 14, MutedInk);
        _fanzineTitleCount.HorizontalAlignment = HorizontalAlignment.Right;

        // The body is set in the edition's serif and held to a reading measure, so the proof reads as the copy will.
        var columns = new HBoxContainer { Name = "fanzine-editor-columns" };
        galley.AddChild(columns);
        var measure = new EditionMeasure { MaxWidth = GalleyMeasure, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.65f };
        columns.AddChild(measure);
        var clipping = PressPrint(columns, "fanzine-editor-print", 200);
        clipping.SelfModulate = new Color("e6d9bb");
        clipping.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        clipping.MouseFilter = MouseFilterEnum.Pass;
        clipping.TooltipText = FanzineCopy("Editorial reference. Not included in the issue.",
            "Снимок в редакции. В тираж не входит.");
        void FitClipping()
        {
            clipping.Visible = columns.Size.X >= 940;
            clipping.CustomMinimumSize = new Vector2(0, 270);
        }
        columns.Resized += FitClipping;
        _fanzineText = new TextEdit
        {
            Name = "fanzine-text", PlaceholderText = FanzineCopy("Write the issue here", "Текст номера"),
            WrapMode = TextEdit.LineWrappingMode.Boundary, CustomMinimumSize = new Vector2(0, 270),
            // The galley grows with the copy like a page, instead of scrolling inside the scrolling workspace.
            ScrollFitContentHeight = true
        };
        if (_editorialFont is not null) _fanzineText.AddThemeFontOverride("font", _editorialFont);
        _fanzineText.AddThemeFontSizeOverride("font_size", 20);
        _fanzineText.AddThemeConstantOverride("line_spacing", 6);
        _fanzineText.AddThemeColorOverride("font_color", Ink);
        _fanzineText.AddThemeColorOverride("font_placeholder_color", MutedInk);
        _fanzineText.AddThemeColorOverride("caret_color", Burgundy);
        TerracePresentation.UseStyle(_fanzineText, "normal", PaperStyle(new Color("fbf8f17d"), RuleInk, 16, 12));
        TerracePresentation.UseStyle(_fanzineText, "focus", FocusOutline());
        measure.AddChild(_fanzineText);
        // Tabs mean nothing in a printed column; Tab and Shift+Tab leave the galley like any other field.
        _fanzineText.GuiInput += input =>
        {
            if (input is not InputEventKey { Pressed: true, Keycode: Key.Tab } key || key.CtrlPressed || key.AltPressed || key.MetaPressed)
                return;
            var next = key.ShiftPressed ? _fanzineText.FindPrevValidFocus() : _fanzineText.FindNextValidFocus();
            next?.GrabFocus();
            _fanzineText.AcceptEvent();
        };
        _fanzineTitle.TextSubmitted += _ => _fanzineText.GrabFocus();

        var foot = new HBoxContainer();
        galley.AddChild(foot);
        _fanzineSetting = OverviewLabel(foot, string.Empty, 15, MutedInk);
        _fanzineSetting.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _fanzineTextCount = OverviewLabel(foot, string.Empty, 15, MutedInk);
        _fanzineTextCount.AutowrapMode = TextServer.AutowrapMode.Off;
        _fanzineTextCount.AddThemeFontOverride("font", _figureFont);
        _fanzineTitleCount.AddThemeFontOverride("font", _figureFont);
        Rule(galley, Ink, 2);
        _fanzineProofSignature = BoldLabel(galley, string.Empty, 18, MutedInk);
        _fanzineProofSignature.Name = "fanzine-proof-signature";
        _fanzineProofSignature.HorizontalAlignment = HorizontalAlignment.Right;
        // The printer's terms can unfold past the copy. Leave the unused end of the proof ruled for corrections.
        var notes = new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        galley.AddChild(notes);
        notes.Resized += notes.QueueRedraw;
        notes.Draw += () =>
        {
            for (float y = 22; y < notes.Size.Y - 12; y += 35)
                notes.DrawLine(new Vector2(0, y), new Vector2(notes.Size.X, y), new Color("72412c31"));
        };

        // The print order: who signs, how many copies, what it costs. The house terms are kept folded until asked for.
        var side = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(290, 0) };
        side.AddThemeConstantOverride("separation", 12);
        bed.AddChild(side);
        Control pressImage = null;
        if (PhaseSixArt.Environment("print-workshop") is { } press)
        {
            pressImage = TerraceKitArt.Plate(press, "fanzine-print-shop", 180);
            side.AddChild(pressImage);
        }
        var order = DocumentSurface(side, "receipt", Sheet, 1f, 20, 16);
        ((Control)order.GetParent()).Name = "fanzine-print-order";
        void FitOrder()
        {
            if (!side.IsInsideTree()) return;
            var height = GetViewportRect().Size.Y;
            if (pressImage != null)
                pressImage.CustomMinimumSize = new Vector2(0, height < 940 ? 68 : height < 1020 ? 108 : 180);
            order.AddThemeConstantOverride("separation", height < 940 ? 5 : 9);
        }
        side.Resized += FitOrder;
        side.TreeEntered += FitOrder;
        FitOrder();
        PressName(order, FanzineCopy("Print order", "Типография"), 37);
        var estimate = Columns(order, 10);
        BoldLabel(estimate, FanzineCopy("Typesetting", "Набор"), 17, Burgundy).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var baseCost = BoldLabel(estimate, Money(FanzineCatalog.BaseCost), 18, Ink);
        baseCost.AddThemeFontOverride("font", _figureFont);
        baseCost.AutowrapMode = TextServer.AutowrapMode.Off;
        var unit = Columns(order, 10);
        BoldLabel(unit, FanzineCopy("Per copy", "За экземпляр"), 17, Burgundy).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var rate = BoldLabel(unit, Money(FanzineCatalog.CostPerCopy), 18, Ink);
        rate.AddThemeFontOverride("font", _figureFont);
        rate.AutowrapMode = TextServer.AutowrapMode.Off;
        Rule(order, Ink, 2);

        _fanzineByline = new OptionButton
        {
            Name = "fanzine-byline", FitToLongestItem = false, ClipText = true, SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _fanzineByline.ItemSelected += index =>
        {
            var value = _fanzineByline.GetItemMetadata((int)index).AsString();
            _fanzineEditor = Guid.TryParse(value, out var id) ? new CharacterId(id) : null;
            ShowFanzineQuote();
        };
        OrderField(order, FanzineCopy("Signature", "Подпись"), _fanzineByline);
        _fanzineCopies = new OptionButton { Name = "fanzine-copies", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var run in FanzineCatalog.CopyChoices)
            _fanzineCopies.AddItem(FanzineCopy($"{run} copies", $"{run} экз."), run);
        _fanzineCopies.Select(0);
        OrderField(order, FanzineCopy("Print run", "Тираж"), _fanzineCopies);
        _issueHandout = NewHandoutPicker("fanzine-handout");
        OrderField(order, FanzineCopy("Hand out at", "Раздача на матче"), _issueHandout);
        _matchReport = RoomLink(order, FanzineCopy("Draft from last match", "Заметка о прошлом матче"),
            () => DraftMatchReport(GetSelectedOrganization(), _fanzineTitle, _fanzineText));
        _matchReport.Name = "fanzine-match-report";
        Rule(order, RuleInk, 1);
        _pressEstimate = BoldLabel(order, string.Empty, 18, Ink);
        _pressEstimate.Name = "press-estimate";
        _fanzinePrint = AddButton(order, string.Empty, PrintFanzine);
        _fanzinePrint.Name = "fanzine-print";
        PrimaryStyle(_fanzinePrint);
        _fanzineQuote = OverviewLabel(order, string.Empty, 18, Ink);

        var terms = new FoldableContainer
        {
            Name = "fanzine-terms", Title = FanzineCopy("Print-shop terms", "Условия типографии"), Folded = true
        };
        side.AddChild(terms);
        var tariff = DocumentSurface(terms, "receipt", Sheet);
        PressBand(tariff, FanzineCopy("RUN   /   TOTAL", "ТИРАЖ   /   ИТОГО"));
        _pressBalances.Clear();
        foreach (var copies in FanzineCatalog.CopyChoices)
        {
            var line = Columns(tariff);
            var pick = RoomLink(line, FanzineCopy($"{copies} copies", $"{copies} экз."), () =>
            {
                _fanzineCopies.Select(_fanzineCopies.GetItemIndex(copies));
                ShowFanzineQuote();
                _fanzineCopies.GrabFocus();
            });
            pick.Name = $"press-run-{copies}";
            pick.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var total = BoldLabel(line, Money(FanzineCatalog.CostOf(copies)), 19, Ink);
            total.AutowrapMode = TextServer.AutowrapMode.Off;
            total.AddThemeFontOverride("font", _figureFont);
            total.VerticalAlignment = VerticalAlignment.Center;
            var balance = OverviewLabel(tariff, string.Empty, 17, Ink);
            balance.Name = $"press-balance-{copies}";
            _pressBalances.Add(copies, balance);
        }
        Rule(tariff, Ink, 1);
        OverviewLabel(tariff, FanzineTerms(), 17, Ink);

        _fanzineTitle.TextChanged += _ => ShowFanzineQuote();
        _fanzineText.TextChanged += ShowFanzineQuote;
        _fanzineCopies.ItemSelected += _ => ShowFanzineQuote();
    }

    private void OrderField(VBoxContainer order, string caption, Control field)
    {
        var row = new VBoxContainer();
        row.AddThemeConstantOverride("separation", 3);
        order.AddChild(row);
        BoldLabel(row, caption, 15, MutedInk);
        row.AddChild(field);
    }

    private string FanzineTerms()
    {
        var runs = string.Join(", ", FanzineCatalog.CopyChoices);
        return FanzineCopy(
            $"Runs of {runs} copies. Setting costs {Money(FanzineCatalog.BaseCost)} and each copy {Money(FanzineCatalog.CostPerCopy)}, "
            + $"paid once from the group's cash. A headline of up to {FanzineCatalog.MaximumTitleLength} characters and up to "
            + $"{FanzineCatalog.MaximumTextLength} characters of text. One issue every {FanzineCatalog.IssueIntervalDays} days. "
            + "The printed edition keeps the title, text, signature and run exactly as they stand when it is printed, and its record "
            + "stays inside the group.",
            $"Тираж {runs} экз. Набор стоит {Money(FanzineCatalog.BaseCost)}, каждый экземпляр — {Money(FanzineCatalog.CostPerCopy)}; "
            + $"оплата один раз из кассы группы. Заголовок до {FanzineCatalog.MaximumTitleLength} знаков, текст до "
            + $"{FanzineCatalog.MaximumTextLength} знаков. Не больше одного номера за {FanzineCatalog.IssueIntervalDays} дней. "
            + "Отпечатанный номер сохраняет заголовок, текст, подпись и тираж такими, какими они были в момент печати; запись о выпуске "
            + "остаётся внутри группы.");
    }

    /// <summary>The shelf: the signed edition laid on the desk, and the bound volume with the edition's file card beside it.</summary>
    private void BuildFanzineShelf(VBoxContainer paper)
    {
        var spread = new HBoxContainer { Name = "fanzine-reader", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _fanzineShelf = spread;
        spread.AddThemeConstantOverride("separation", 18);
        paper.AddChild(spread);

        var desk = DocumentSurface(spread, "panel_dark", new Color("2a2a27"), 2.6f, 22, 22);
        _printedCover = (Control)desk.GetParent();
        _printedCover.Name = "fanzine-printed-cover";
        _fanzinePlate = BuildEditionPlate(desk, "fanzine-edition", 1f);
        _fanzineIssue = _fanzinePlate.First;
        _fanzineIssue.Name = "fanzine-issue-detail";

        var index = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(280, 0) };
        index.AddThemeConstantOverride("separation", 10);
        spread.AddChild(index);
        PressBand(index, FanzineCopy("Bound volume", "Подшивка"));
        _fanzineArchive = NewList(170);
        _fanzineArchive.Name = "fanzine-issues";
        StyleRegisterIndex(_fanzineArchive);
        _fanzineArchive.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _fanzineArchive.ItemSelected += row =>
        {
            if (IssueAt(_fanzineArchive, (int)row) is { } id) ShowFanzineIssue(id);
        };
        index.AddChild(_fanzineArchive);

        // The edition's provenance, read from its own saved identifiers: the print run, the group's record, the edition archive.
        var file = DocumentSurface(index, "museum_label", Sheet, 1f, 16, 12);
        _fanzineFile = (Control)file.GetParent();
        _fanzineFile.Name = "fanzine-edition-file";
        _fanzinePrintedOn = MuseumField(file, EditionUi("field-run"), 18);
        _fanzinePrintedOn.Name = "fanzine-edition-run";
        _editionInterval = OverviewLabel(file, "", 17, MutedInk);
        _editionInterval.Name = "fanzine-print-terms";
        _issueAudience = OverviewLabel(file, "", 17, Ink);
        _issueAudience.Name = "fanzine-readership";
        Rule(file, RuleInk, 1);
        _fanzineRecordLine = MuseumField(file, EditionUi("field-record"), 18);
        _fanzineReceipt = RoomLink(file, FanzineCopy("Open the printing receipt", "Открыть запись об оплате тиража"), () =>
        {
            var issue = _fanzineEntries.Find(item => item.Id == _fanzineSelected);
            if (issue is not null) OpenArchiveRecord(issue.HistoryId);
        });
        _fanzineReceipt.Name = "fanzine-receipt";
        BuildPublishedJacket(file);
        _fanzineReceipt.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _fanzineReceipt.Alignment = HorizontalAlignment.Left;
        _fanzineReceipt.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        // Editions are paper, not accessioned objects: this opens the museum's separate edition archive on this very issue,
        // filtered to whoever signed it.
        var archive = RoomLink(file, FanzineCopy("Museum edition file", "Карточка издания в музее"), () =>
        {
            if (_fanzineSelected is { } id) OpenEditionArchive(id);
        });
        archive.Name = "fanzine-edition-archive";
        archive.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        archive.Alignment = HorizontalAlignment.Left;
        archive.AutowrapMode = TextServer.AutowrapMode.WordSmart;
    }

    private static FanzineIssueId? IssueAt(ItemList list, int row) =>
        row >= 0 && row < list.ItemCount && Guid.TryParse(list.GetItemMetadata(row).AsString(), out var id) ? new FanzineIssueId(id) : null;

    private void ResetFanzineDraft()
    {
        _fanzineTitle.Text = _fanzineText.Text = string.Empty;
        _fanzineCopies.Select(0);
        _fanzineEditor = null;
        _fanzineSelected = null;
        _editingFanzine = false;
        ResetEditionArchive();
    }

    private void RefreshFanzines()
    {
        var group = GetSelectedOrganization();
        var editors = group.Members.Where(item => WorldState.IsCurrentMember(item.Value))
            .Select(item => _world.Characters[item.Key]).OrderBy(item => item.Name, StringComparer.Ordinal).ToList();
        if (_fanzineEditor is { } previous && editors.All(item => item.Id != previous)) _fanzineEditor = null;
        FillHandouts(_issueHandout, group);
        _matchReport.Visible = ReportSource(group) != null;
        _fanzineByline.Clear();
        _fanzineByline.AddItem(FanzineCopy("Editorial collective", "Редколлегия"));
        _fanzineByline.SetItemMetadata(0, "");
        foreach (var editor in editors)
        {
            _fanzineByline.AddItem(CharacterName(editor.Id));
            _fanzineByline.SetItemMetadata(_fanzineByline.ItemCount - 1, editor.Id.Value.ToString());
            if (editor.Id == _fanzineEditor) _fanzineByline.Select(_fanzineByline.ItemCount - 1);
        }

        // Newest first. Every row carries its issue's identifier; nothing is found again by its title.
        _fanzineEntries = _simulator.FanzineIssuesOf(group.Id).Reverse().ToList();
        _fanzineArchive.Clear();
        for (var i = 0; i < _fanzineEntries.Count; i++)
        {
            var issue = _fanzineEntries[i];
            var row = _fanzineArchive.AddItem(
                $"{EditionUi("ear-number", _fanzineEntries.Count - i)} · {OverviewDate(issue.PublishedOn)} · {issue.Title}");
            _fanzineArchive.SetItemMetadata(row, issue.Id.Value.ToString());
            _fanzineArchive.SetItemTooltip(row, $"{MatchDate(issue.PublishedOn)} · {issue.Title} · {EditionSignature(issue)}");
        }
        _printedCover.Visible = _fanzineFile.Visible = _fanzineEntries.Count > 0;
        if (_fanzineEntries.Count > 0)
        {
            var selected = Math.Max(0, _fanzineEntries.FindIndex(issue => issue.Id == _fanzineSelected));
            _fanzineArchive.Select(selected);
            ShowFanzineIssue(_fanzineEntries[selected].Id);
        }
        else
        {
            _fanzineSelected = null;
            ClearEditionPlate(_fanzinePlate);
            _fanzinePrintedOn.Text = _fanzineRecordLine.Text = string.Empty;
            _editionInterval.Text = _issueAudience.Text = "";
            _fanzineArchive.SetItemSelectable(_fanzineArchive.AddItem(FanzineCopy("No printed issues yet", "Пока нет отпечатанных номеров")), false);
        }
        ShowFanzineMode();
        ShowFanzineQuote();
    }

    private void ShowFanzineMode()
    {
        var hasIssues = _fanzineEntries.Count > 0;
        var composing = _editingFanzine || !hasIssues;
        _fanzineProof.Visible = composing;
        _fanzineShelf.Visible = !composing;
        _fanzineWrite.Visible = !composing;
        _fanzineRead.Visible = composing && hasIssues;
    }

    private void ShowFanzineQuote()
    {
        var group = GetSelectedOrganization();
        var copies = _fanzineCopies.GetSelectedId();
        var quote = _simulator.QuoteFanzine(group.Id, _fanzineTitle.Text, _fanzineText.Text, copies);
        _matchReport.Disabled = !string.IsNullOrWhiteSpace(_fanzineText.Text);
        _fanzinePrint.Text = FanzineCopy($"Print for {Money(quote.Cost)}", $"Печатать за {Money(quote.Cost)}");
        var reason = FanzineReason(group, quote);
        string RunCost(int count, decimal cost)
        {
            var each = CampaignCurrency.Format(cost / count, UiCulture, _russian, receipt: true);
            var remaining = group.Cash - cost;
            var tail = remaining < 0
                ? FanzineCopy($"short by {Money(-remaining)}", $"не хватает {Money(-remaining)}")
                : FanzineCopy($"cash left {Money(remaining)}", $"останется {Money(remaining)}");
            return FanzineCopy($"{each} per copy · {tail}", $"{each} за экз. · {tail}");
        }
        foreach (var (count, label) in _pressBalances)
        {
            var cost = FanzineCatalog.CostOf(count);
            label.Text = RunCost(count, cost);
            label.AddThemeColorOverride("font_color", cost > group.Cash ? Burgundy : Ink);
        }
        _pressEstimate.Text = FanzineCopy($"Cash {Money(group.Cash)}", $"В кассе {Money(group.Cash)}")
            + " · " + RunCost(copies, quote.Cost);
        _pressEstimate.AddThemeColorOverride("font_color", quote.Cost > group.Cash ? Burgundy : Ink);
        var next = MatchDate(FanzineCatalog.NextIssueDate(_world.CurrentDate));
        _fanzineQuote.Text = reason ?? FanzineCopy($"Print today and the next issue can run from {next}.",
            $"Если печатать сегодня, следующий номер можно выпустить с {next}.");
        SetAvailability(_fanzinePrint, reason);
        ShowFanzineProofMarks(group);
    }

    /// <summary>
    /// The galley's proof marks, all derived from the draft as it stands: what it will be numbered, how it will set, what it
    /// still lacks and who will sign it. The text is trimmed here exactly as printing will trim it.
    /// </summary>
    private void ShowFanzineProofMarks(Organization group)
    {
        var title = _fanzineTitle.Text.Trim();
        var body = _fanzineText.Text.Trim();
        var next = _simulator.FanzineIssuesOf(group.Id).Count + 1;
        _proofPrint.Texture = ClubBadge(group.ClubId);
        _proofPrint.AccessibilityName = ClubTableName(group.ClubId);
        _fanzineProofMasthead.AddThemeColorOverride("font_color", TerraceDesign.PaletteFor(group.ClubId).Deep);
        _fanzineProofMasthead.Text = OrganizationName(group.Id).ToUpper(UiCulture);
        _fanzineProofFolio.Text = FanzineCopy($"Proof for No. {next} · set {MatchDate(_world.CurrentDate)}",
            $"Корректура № {next} · набрано {MatchDate(_world.CurrentDate)}").ToUpper(UiCulture);

        _fanzineTitleCount.Text = $"{title.Length} / {FanzineCatalog.MaximumTitleLength}";
        var over = body.Length > FanzineCatalog.MaximumTextLength;
        _fanzineTextCount.Text = FanzineCopy($"{body.Length} / {FanzineCatalog.MaximumTextLength} characters",
            $"{body.Length} / {FanzineCatalog.MaximumTextLength} знаков");
        _fanzineTextCount.AddThemeColorOverride("font_color", over ? Burgundy : MutedInk);
        _fanzineSetting.Text = body.Length == 0 ? string.Empty
            : FanzineColumns(body).Second is null
                ? FanzineCopy("Sets as one column under the headline.", "Набирается в одну колонку под заголовком.")
                : FanzineCopy("Long enough to set in two columns.", "Достаточно длинный текст: набирается в две колонки.");

        var signer = _fanzineEditor is { } editor ? CharacterName(editor) : null;
        _fanzineProofSignature.Text = signer is null
            ? FanzineCopy("To be signed by the editorial collective when printed.", "При печати подпишет редколлегия.")
            : FanzineCopy($"To be signed by {signer} when printed.", $"При печати подпишет: {signer}.");
    }

    private string FanzineReason(Organization group, FanzineQuote quote)
    {
        if (quote.ProtectedHomeBudget > 0 && quote.UnavailableReason != null)
        {
            var reserve = Money(quote.ProtectedHomeBudget);
            return BiographyText($"Keep {reserve} for the stand and a month's reserve. The outgoing leader needs a home match to train a successor.",
                $"Оставьте {reserve} на трибуну и месячный запас. Уходящему руководителю нужен домашний матч для подготовки смены.");
        }
        if (!_russian) return quote.UnavailableReason;
        var reason = quote.UnavailableReason;
        return reason switch
        {
            "A fanzine issue needs a title." => "Введите заголовок номера.",
            "A fanzine issue needs some text." => "Добавьте текст номера.",
            _ when reason?.Contains("characters of text.", StringComparison.Ordinal) == true =>
                $"В тексте может быть не более {FanzineCatalog.MaximumTextLength} знаков.",
            _ when reason?.Contains("next can be printed from", StringComparison.Ordinal) == true =>
                $"Следующий тираж доступен {FanzineCatalog.NextIssueDate(_simulator.FanzineIssuesOf(group.Id).Last().PublishedOn).ToString("d MMMM", UiCulture)}.",
            _ when reason?.Contains("cannot afford this print run", StringComparison.Ordinal) == true =>
                $"На тираж нужно {Money(quote.Cost)}. В кассе {Money(group.Cash)}.",
            _ => reason
        };
    }

    private void PrintFanzine()
    {
        FanzineIssue printed = null;
        RunCultureAction(() =>
        {
            printed = _simulator.PublishFanzine(GetSelectedOrganization().Id, _fanzineTitle.Text, _fanzineText.Text,
                _fanzineCopies.GetSelectedId(), _fanzineEditor, HandoutChoice(_issueHandout));
            _fanzineTitle.Text = _fanzineText.Text = string.Empty;
            _editingFanzine = false;
            _fanzineSelected = printed.Id;
            return FanzineCopy($"Printed {printed.Copies} copies of {printed.Title}.", $"Отпечатано {printed.Copies} экз. «{printed.Title}».");
        });
        if (printed == null) return;
        PresentationAudio.Play(PresentationAudio.Cue.Print);
        TurnSheet(_fanzinePlate.Root);
        _fanzinePlate.JacketTab.GrabFocus();
    }

    private void OpenPrintedFanzine(FanzineIssueId id)
    {
        var row = _fanzineEntries.FindIndex(issue => issue.Id == id);
        if (row < 0) return;
        ShowWorkspace(Workspace.Culture);
        _workshopTabs.CurrentTab = _workshopTabs.GetTabIdxFromControl(_fanzinePage);
        _editingFanzine = false;
        ShowFanzineMode();
        _fanzineArchive.Select(row);
        ShowFanzineIssue(id);
        _fanzineArchive.GrabFocus();
    }

    private void ShowFanzineIssue(FanzineIssueId id)
    {
        var row = _fanzineEntries.FindIndex(item => item.Id == id);
        if (row < 0) return;
        var issue = _fanzineEntries[row];
        _fanzineSelected = issue.Id;
        ShowPublishedJacket(issue);
        var group = GetSelectedOrganization();
        FillEditionPlate(_fanzinePlate, issue, _fanzineEntries.Count - row, OrganizationName(group.Id));

        _fanzinePrintedOn.Text = EditionRun(issue);
        _issueAudience.Text = ReadershipText(issue);
        _issueAudience.Visible = _issueAudience.Text.Length > 0;
        // The receipt belongs to the selected issue. The current press interval
        // always starts at the most recent run, even while reading an older one.
        var next = FanzineCatalog.NextIssueDate(_fanzineEntries[0].PublishedOn);
        var unit = CampaignCurrency.Format(issue.Cost / issue.Copies, UiCulture, _russian, receipt: true);
        _editionInterval.Text = FanzineCopy($"{unit} per copy", $"{unit} за экз.");
        if (next > _world.CurrentDate)
            _editionInterval.Text += "\n" + FanzineCopy($"Next run from {MatchDate(next)}", $"Следующая печать с {MatchDate(next)}");
        var payment = EditionPayment(issue);
        if (payment != null)
            _editionInterval.Text += "\n" + FanzineCopy("Print docket", "Наряд на печать") + "   № " + PaperNumber(payment.Id);
        // The receipt link is offered only when the group's archive actually holds this edition's publication record.
        var record = _simulator.VisibleHistory(group.Id).FirstOrDefault(entry => entry.Id == issue.HistoryId);
        _fanzineRecordLine.Text = record is null ? EditionUi("record-missing") : EditionUi("record", MatchDate(record.Date));
        _fanzineReceipt.Visible = record is not null;
    }

    /// <summary>
    /// The printed text set in one or two columns, exactly as saved. Only breaks at a real word boundary; short notes read as one
    /// column, in which case <c>Second</c> is null.
    /// </summary>
    private static (string First, string Second) FanzineColumns(string body)
    {
        if (body.Length < 220) return (body, null);
        var middle = body.Length / 2;
        var split = Enumerable.Range(body.Length / 3, body.Length / 3)
            .Where(i => char.IsWhiteSpace(body[i]))
            .OrderBy(i => body[i] == '\n' && Math.Abs(i - middle) <= body.Length / 12 ? 0 : 1)
            .ThenBy(i => Math.Abs(i - middle)).DefaultIfEmpty(-1).First();
        return split < 0 ? (body, null) : (body[..split], body[split..].TrimStart());
    }
}
