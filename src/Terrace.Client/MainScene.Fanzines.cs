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
    private Label _fanzineQuote = null!;
    private Button _fanzinePrint = null!;
    private ItemList _fanzineArchive = null!;
    private Control _printedCover = null!;
    private Label _coverTitle = null!;
    private Label _coverMasthead = null!;
    private Label _coverImprint = null!;
    private Label _fanzineIssue = null!;
    private List<FanzineIssue> _fanzineEntries = new();
    private FanzineIssueId? _fanzineSelected;

    private string FanzineCopy(string english, string russian) => _russian ? russian : english;

    private void BuildFanzineTab(TabContainer tabs)
    {
        var paper = _fanzinePage = AddDetailTab(tabs, "Fanzines");
        tabs.SetTabTitle(tabs.GetTabIdxFromControl(paper), FanzineCopy("Fanzines", "Фанзины"));
        var spread = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 24);
        paper.AddChild(spread);

        var proof = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.25f };
        spread.AddChild(proof);
        EditorialLabel(proof, FanzineCopy("Print proof", "Макет номера"), 32, Ink);
        _fanzineTitle = new LineEdit
        {
            Name = "fanzine-title", PlaceholderText = FanzineCopy("Issue title", "Заголовок номера"),
            MaxLength = FanzineCatalog.MaximumTitleLength
        };
        proof.AddChild(_fanzineTitle);
        _fanzineText = new TextEdit
        {
            Name = "fanzine-text", PlaceholderText = FanzineCopy("Write the issue here", "Текст номера"),
            WrapMode = TextEdit.LineWrappingMode.Boundary, CustomMinimumSize = new Vector2(0, 190)
        };
        _fanzineText.AddThemeColorOverride("font_color", Ink);
        _fanzineText.AddThemeColorOverride("font_placeholder_color", MutedInk);
        TerracePresentation.UseStyle(_fanzineText, "normal", PaperStyle(Sheet, RuleInk, 12, 8));
        TerracePresentation.UseStyle(_fanzineText, "focus", FocusOutline());
        proof.AddChild(_fanzineText);

        var print = new HFlowContainer();
        proof.AddChild(print);
        _fanzineCopies = new OptionButton { Name = "fanzine-copies" };
        foreach (var run in FanzineCatalog.CopyChoices)
            _fanzineCopies.AddItem(FanzineCopy($"{run} copies", $"{run} экз."), run);
        _fanzineCopies.Select(0);
        print.AddChild(_fanzineCopies);
        _fanzinePrint = AddButton(print, string.Empty, PrintFanzine);
        _fanzinePrint.Name = "fanzine-print";
        PrimaryStyle(_fanzinePrint);
        _fanzineQuote = OverviewLabel(proof, string.Empty, 21, Ink);
        _fanzineTitle.TextChanged += _ => ShowFanzineQuote();
        _fanzineText.TextChanged += ShowFanzineQuote;
        _fanzineCopies.ItemSelected += _ => ShowFanzineQuote();

        var archive = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddChild(archive);
        EditorialLabel(archive, FanzineCopy("Printed issues", "Отпечатанные номера"), 30, Ink);
        _fanzineArchive = NewList(115);
        _fanzineArchive.Name = "fanzine-issues";
        _fanzineArchive.ItemSelected += row => ShowFanzineIssue((int)row);
        archive.AddChild(_fanzineArchive);
        var cover = Panel(archive, PaperStyle(new Color("e6decb"), Ink, 22, 16), 1f);
        _printedCover = (Control)cover.GetParent();
        _coverMasthead = BoldLabel(cover, string.Empty, 16, Burgundy);
        Rule(cover, Ink, 4);
        _coverTitle = EditorialLabel(cover, string.Empty, 43, Ink);
        _fanzineIssue = OverviewLabel(cover, string.Empty, 22, Ink);
        Rule(cover, RuleInk, 1);
        _coverImprint = OverviewLabel(cover, string.Empty, 17, MutedInk);
        _fanzineIssue.Name = "fanzine-issue-detail";
    }

    private void ResetFanzineDraft()
    {
        _fanzineTitle.Text = _fanzineText.Text = string.Empty;
        _fanzineCopies.Select(0);
        _fanzineSelected = null;
    }

    private void RefreshFanzines()
    {
        _fanzineEntries = _simulator.FanzineIssuesOf(GetSelectedOrganization().Id).Reverse().ToList();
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
        ShowFanzineQuote();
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
        var issue = _simulator.PublishFanzine(GetSelectedOrganization().Id, _fanzineTitle.Text, _fanzineText.Text, _fanzineCopies.GetSelectedId());
        _fanzineTitle.Text = _fanzineText.Text = string.Empty;
        _fanzineSelected = issue.Id;
        return FanzineCopy($"Printed {issue.Copies} copies of {issue.Title}.", $"Отпечатано {issue.Copies} экз. «{issue.Title}».");
    });

    private void OpenPrintedFanzine(FanzineIssueId id)
    {
        var row = _fanzineEntries.FindIndex(issue => issue.Id == id);
        if (row < 0) return;
        ShowWorkspace(Workspace.Culture);
        _workshopTabs.CurrentTab = _workshopTabs.GetTabIdxFromControl(_fanzinePage);
        _fanzineArchive.Select(row);
        ShowFanzineIssue(row);
        _fanzineArchive.GrabFocus();
    }

    private void ShowFanzineIssue(int row)
    {
        var issue = _fanzineEntries[row];
        _fanzineSelected = issue.Id;
        _coverMasthead.Text = GetSelectedOrganization().Name.ToUpper(UiCulture);
        _coverTitle.Text = issue.Title;
        _fanzineIssue.Text = issue.Text;
        _coverImprint.Text = MatchDate(issue.PublishedOn) + " · "
            + FanzineCopy($"{issue.Copies} copies · paid {Money(issue.Cost)}", $"{issue.Copies} экз. · оплачено {Money(issue.Cost)}");
    }
}
