using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private Control _fanzinePage = null!;
    private LineEdit _fanzineTitle = null!;
    private TextEdit _fanzineText = null!;
    private OptionButton _fanzineCopies = null!;
    private CharacterId? _fanzineEditor;
    private OptionButton _fanzineByline = null!;
    private Label _fanzineQuote = null!;
    private Button _fanzinePrint = null!;
    private ItemList _fanzineArchive = null!;
    private Control _printedCover = null!;
    private Label _coverTitle = null!;
    private Label _coverMasthead = null!;
    private Label _coverImprint = null!;
    private Label _fanzineIssue = null!;
    private Label _fanzineSecondColumn = null!;
    private Control _fanzineProof = null!;
    private Control _fanzineShelf = null!;
    private Button _fanzineWrite = null!;
    private Button _fanzineRead = null!;
    private bool _editingFanzine;
    private List<FanzineIssue> _fanzineEntries = new();
    private FanzineIssueId? _fanzineSelected;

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
        var proof = new VBoxContainer { Name = "fanzine-proof", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _fanzineProof = proof;
        paper.AddChild(proof);
        var bed = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bed.AddThemeConstantOverride("separation", 15);
        proof.AddChild(bed);
        if (TerraceKitArt.Photo("ref13") is not null)
        {
            var block = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = .8f };
            block.AddThemeStyleboxOverride("panel", TerraceKitArt.Skin("panel_dark", 10));
            bed.AddChild(block);
            AddSupporterPhoto(block, "ref13", new Rect2(483, 205, 864, 328), 150, 282, expand: true);
        }
        var copyPage = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.3f };
        bed.AddChild(copyPage);
        EditorialLabel(copyPage, FanzineCopy("Print proof", "Макет номера"), 34, Ink);
        _fanzineTitle = new LineEdit
        {
            Name = "fanzine-title", PlaceholderText = FanzineCopy("Issue title", "Заголовок номера"),
            MaxLength = FanzineCatalog.MaximumTitleLength
        };
        copyPage.AddChild(_fanzineTitle);
        _fanzineText = new TextEdit
        {
            Name = "fanzine-text", PlaceholderText = FanzineCopy("Write the issue here", "Текст номера"),
            WrapMode = TextEdit.LineWrappingMode.Boundary, CustomMinimumSize = new Vector2(0, 190)
        };
        _fanzineText.AddThemeColorOverride("font_color", Ink);
        _fanzineText.AddThemeColorOverride("font_placeholder_color", MutedInk);
        TerracePresentation.UseStyle(_fanzineText, "normal", PaperStyle(Sheet, RuleInk, 12, 8));
        TerracePresentation.UseStyle(_fanzineText, "focus", FocusOutline());
        copyPage.AddChild(_fanzineText);

        var print = new HFlowContainer();
        copyPage.AddChild(print);
        _fanzineCopies = new OptionButton { Name = "fanzine-copies" };
        foreach (var run in FanzineCatalog.CopyChoices)
            _fanzineCopies.AddItem(FanzineCopy($"{run} copies", $"{run} экз."), run);
        _fanzineCopies.Select(0);
        print.AddChild(_fanzineCopies);
        _fanzineByline = new OptionButton { Name = "fanzine-byline", FitToLongestItem = true };
        _fanzineByline.ItemSelected += index =>
        {
            var value = _fanzineByline.GetItemMetadata((int)index).AsString();
            _fanzineEditor = Guid.TryParse(value, out var id) ? new CharacterId(id) : null;
        };
        print.AddChild(_fanzineByline);
        _fanzinePrint = AddButton(print, string.Empty, PrintFanzine);
        _fanzinePrint.Name = "fanzine-print";
        PrimaryStyle(_fanzinePrint);
        _fanzineQuote = OverviewLabel(copyPage, string.Empty, 21, Ink);
        _fanzineTitle.TextChanged += _ => ShowFanzineQuote();
        _fanzineText.TextChanged += ShowFanzineQuote;
        _fanzineCopies.ItemSelected += _ => ShowFanzineQuote();

        var spread = new HBoxContainer { Name = "fanzine-reader", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _fanzineShelf = spread;
        spread.AddThemeConstantOverride("separation", 20);
        paper.AddChild(spread);
        var cover = Panel(spread, PaperStyle(new Color("e6decb"), Ink, 24, 18), 2.8f);
        _printedCover = (Control)cover.GetParent();
        _coverMasthead = BoldLabel(cover, string.Empty, 17, Burgundy);
        Rule(cover, Ink, 4);
        _coverTitle = EditorialLabel(cover, string.Empty, 44, Ink);
        AddSupporterPhoto(cover, "ref13", new Rect2(482, 205, 864, 328), 0, 270, expand: true);
        var columns = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 22);
        cover.AddChild(columns);
        _fanzineIssue = OverviewLabel(columns, string.Empty, 21, Ink);
        _fanzineSecondColumn = OverviewLabel(columns, string.Empty, 21, Ink);
        _fanzineIssue.SizeFlagsHorizontal = _fanzineSecondColumn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Rule(cover, RuleInk, 1);
        _coverImprint = OverviewLabel(cover, string.Empty, 17, MutedInk);
        RoomLink(cover, FanzineCopy("Open the printing receipt", "Открыть запись об оплате тиража"), () =>
        {
            var issue = _fanzineEntries.Find(item => item.Id == _fanzineSelected);
            if (issue is not null) OpenArchiveRecord(issue.HistoryId);
        }).Name = "fanzine-receipt";
        // Editions are paper, not accessioned objects: this opens the museum's separate edition archive on this very issue,
        // filtered to whoever signed it.
        RoomLink(cover, FanzineCopy("Find this edition in the museum's edition archive", "Найти номер в архиве изданий музея"), () =>
        {
            if (_fanzineSelected is { } id) OpenEditionArchive(id);
        }).Name = "fanzine-edition-archive";
        var archive = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(190, 0) };
        spread.AddChild(archive);
        EditorialLabel(archive, FanzineCopy("Printed issues", "Подшивка"), 26, Ink);
        _fanzineArchive = NewList(145);
        _fanzineArchive.Name = "fanzine-issues";
        _fanzineArchive.ItemSelected += row => ShowFanzineIssue((int)row);
        archive.AddChild(_fanzineArchive);
        _fanzineIssue.Name = "fanzine-issue-detail";
    }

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
        _fanzineByline.Clear();
        _fanzineByline.AddItem(FanzineCopy("Editorial collective", "Редколлегия"));
        _fanzineByline.SetItemMetadata(0, "");
        foreach (var editor in editors)
        {
            _fanzineByline.AddItem(editor.Name);
            _fanzineByline.SetItemMetadata(_fanzineByline.ItemCount - 1, editor.Id.Value.ToString());
            if (editor.Id == _fanzineEditor) _fanzineByline.Select(_fanzineByline.ItemCount - 1);
        }
        _fanzineEntries = _simulator.FanzineIssuesOf(group.Id).Reverse().ToList();
        _fanzineArchive.Clear();
        foreach (var issue in _fanzineEntries)
            _fanzineArchive.AddItem($"{OverviewDate(issue.PublishedOn)} · {issue.Title}");
        _printedCover.Visible = _fanzineEntries.Count > 0;
        if (_fanzineEntries.Count > 0)
        {
            var selected = Math.Max(0, _fanzineEntries.FindIndex(issue => issue.Id == _fanzineSelected));
            _fanzineArchive.Select(selected);
            ShowFanzineIssue(selected);
        }
        else
            _fanzineArchive.SetItemSelectable(_fanzineArchive.AddItem(FanzineCopy("No printed issues yet", "Пока нет отпечатанных номеров")), false);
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
        _fanzinePrint.Text = FanzineCopy($"Print for {Money(quote.Cost)}", $"Печатать за {Money(quote.Cost)}");
        var reason = FanzineReason(group, quote);
        _fanzineQuote.Text = reason ?? FanzineCopy($"After payment: {Money(group.Cash - quote.Cost)}.", $"После оплаты: {Money(group.Cash - quote.Cost)}.");
        SetAvailability(_fanzinePrint, reason);
    }

    private string FanzineReason(Organization group, FanzineQuote quote)
    {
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

    private void PrintFanzine() => RunCultureAction(() =>
    {
        var issue = _simulator.PublishFanzine(GetSelectedOrganization().Id, _fanzineTitle.Text, _fanzineText.Text, _fanzineCopies.GetSelectedId(), _fanzineEditor);
        _fanzineTitle.Text = _fanzineText.Text = string.Empty;
        _editingFanzine = false;
        _fanzineSelected = issue.Id;
        return FanzineCopy($"Printed {issue.Copies} copies of {issue.Title}.", $"Отпечатано {issue.Copies} экз. «{issue.Title}».");
    });

    private void OpenPrintedFanzine(FanzineIssueId id)
    {
        var row = _fanzineEntries.FindIndex(issue => issue.Id == id);
        if (row < 0) return;
        ShowWorkspace(Workspace.Culture);
        _workshopTabs.CurrentTab = _workshopTabs.GetTabIdxFromControl(_fanzinePage);
        _editingFanzine = false;
        ShowFanzineMode();
        _fanzineArchive.Select(row);
        ShowFanzineIssue(row);
        _fanzineArchive.GrabFocus();
    }

    private void ShowFanzineIssue(int row)
    {
        var issue = _fanzineEntries[row];
        _fanzineSelected = issue.Id;
        _coverMasthead.Text = GetSelectedOrganization().Name.ToUpper(UiCulture) + "     № " + (_fanzineEntries.Count - row)
            + "     " + MatchDate(issue.PublishedOn);
        _coverTitle.Text = issue.Title;
        var (first, second) = FanzineColumns(issue.Text);
        _fanzineIssue.Text = first;
        _fanzineSecondColumn.Visible = second is not null;
        _fanzineSecondColumn.Text = second ?? string.Empty;
        var editor = issue.EditorId is { } id && _world.Characters.TryGetValue(id, out var contributor)
            ? contributor.Name : GetSelectedOrganization().Name;
        _coverImprint.Text = FanzineCopy($"Edited by {editor}", $"Редакция: {editor}") + " · " + FanzinePrintRun(issue);
    }

    private string FanzinePrintRun(FanzineIssue issue) =>
        FanzineCopy($"{issue.Copies} copies · paid {Money(issue.Cost)}", $"{issue.Copies} экз. · оплачено {Money(issue.Cost)}");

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
            .OrderBy(i => body[i] == '\n' ? 0 : 1)
            .ThenBy(i => Math.Abs(i - middle)).DefaultIfEmpty(-1).First();
        return split < 0 ? (body, null) : (body[..split], body[split..].TrimStart());
    }
}
