using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Application;
using Terrace.Core;

public partial class MainScene
{
    private const int PostingsPerPage = 32;
    private readonly List<int> _ledgerMatches = new();
    private readonly Dictionary<int, string> _ledgerKeywords = new();
    private int _postingPage;
    private OrganizationId? _postingOwner;
    private OptionButton _postingMonth, _postingCategory;
    private LineEdit _postingQuery;
    private Button _olderPostings, _newerPostings, _clearPostings;
    private Label _postingCount, _cashHistory, _cashCategories;
    private Func<FinancialTransaction, string> _postingLabel;
    private IReadOnlyList<CashbookMonth> _cashMonths = Array.Empty<CashbookMonth>();

    private void BuildPostingFilters(VBoxContainer cashbook)
    {
        var period = Columns(cashbook, 8);
        OptionButton Picker(string name, string label)
        {
            var picker = new OptionButton { Name = name, AccessibilityName = label, ClipText = true,
                FitToLongestItem = false, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 42) };
            picker.AddThemeFontSizeOverride("font_size", 18);
            period.AddChild(picker);
            picker.ItemSelected += _ => FilterPostings(_selectedReceiptTransaction);
            return picker;
        }
        _postingMonth = Picker("cashbook-period", BiographyText("Posting month", "Месяц проводки"));
        _postingCategory = Picker("cashbook-category", BiographyText("Category", "Категория"));
        _postingCategory.SizeFlagsStretchRatio = 1.6f;
        var search = Columns(cashbook, 8);
        var hint = BiographyText("Purpose, amount or counterparty", "Назначение, сумма или получатель");
        _postingQuery = new LineEdit { Name = "cashbook-search", PlaceholderText = hint, AccessibilityName = hint,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, MaxLength = 100, ClearButtonEnabled = true };
        _postingQuery.AddThemeFontSizeOverride("font_size", 18);
        search.AddChild(_postingQuery);
        _postingQuery.TextChanged += _ => FilterPostings(_selectedReceiptTransaction);
        _clearPostings = AddButton(search, BiographyText("Reset", "Сбросить"), () =>
        {
            ResetPostingFilters();
            FilterPostings(_selectedReceiptTransaction);
            _postingQuery.GrabFocus();
        });
        _clearPostings.Name = "cashbook-reset";
        var cursor = Columns(cashbook, 6);
        _newerPostings = AddButton(cursor, BiographyText("← Newer", "← Новее"), () => ShowPostingPage(_postingPage - 1));
        _newerPostings.Name = "cashbook-newer";
        _postingCount = OverviewLabel(cursor, "", 17, Sheet);
        _postingCount.Name = "cashbook-count";
        _postingCount.HorizontalAlignment = HorizontalAlignment.Center;
        _postingCount.VerticalAlignment = VerticalAlignment.Center;
        _postingCount.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _olderPostings = AddButton(cursor, BiographyText("Older →", "Старее →"), () => ShowPostingPage(_postingPage + 1));
        _olderPostings.Name = "cashbook-older";
    }

    private void BuildMonthlyAccounts(VBoxContainer binding)
    {
        var spread = Columns(binding, 9);
        var history = DocumentSurface(spread, "document", Sheet, 1.6f, 16, 8);
        EditorialLabel(history, BiographyText("CASH BY MONTH", "КАССА ПО МЕСЯЦАМ"), 23, Ink);
        _cashHistory = OverviewLabel(history, "", 18, Ink);
        _cashHistory.Name = "cashbook-history";
        _cashHistory.AddThemeFontOverride("font", _figureFont);
        var summary = DocumentSurface(spread, "receipt", Sheet, 1, 16, 8);
        EditorialLabel(summary, BiographyText("SPENDING BY CATEGORY", "РАСХОДЫ ПО СТАТЬЯМ"), 23, Ink);
        _cashCategories = OverviewLabel(summary, "", 18, Ink);
        _cashCategories.Name = "cashbook-spending";
        OverviewLabel(history, BiographyText(
            "Months with postings. Dues are part of inflow. These totals use all cash entries, even during a search.",
            "Месяцы с проводками. Взносы включены в приход. Поиск по квитанциям не меняет итоги свободной кассы."), 16, MutedInk);
    }

    private static int MonthNumber(DateOnly date) => date.Year * 100 + date.Month;

    private void RefreshPostingIndex(Organization organization)
    {
        ReconcileLedger(organization);
        _cashMonths = CashbookMonth.FromBook(_ledgerEntries, LedgerCashEffect, _ledgerCashReconciled ? _ledgerCashAfter : null);
        _postingLabel = LedgerPurposeIndex(organization.Id);
        _ledgerKeywords.Clear();
        var sameBook = _postingOwner == organization.Id;
        if (!sameBook)
        {
            _ledgerEntryId = null;
            _postingQuery.Text = "";
            _postingOwner = organization.Id;
        }
        var previousMonth = sameBook ? _postingMonth.GetSelectedId() : 0;
        var previousCategory = sameBook && _postingCategory.Selected > 0
            ? _postingCategory.GetItemMetadata(_postingCategory.Selected).AsString() : "";
        _postingMonth.Clear();
        _postingMonth.AddItem(BiographyText("All dates", "Все даты"), 0);
        foreach (var month in _cashMonths)
            _postingMonth.AddItem(month.Month.ToString("MMMM yyyy", UiCulture), MonthNumber(month.Month));
        _postingMonth.Select(Math.Max(0, _postingMonth.GetItemIndex(previousMonth)));
        _postingCategory.Clear();
        _postingCategory.AddItem(BiographyText("All categories", "Все статьи"));
        foreach (var category in _ledgerEntries.Select(e => e.Category).Distinct().OrderBy(LedgerCategoryText))
        {
            _postingCategory.AddItem(LedgerCategoryText(category));
            _postingCategory.SetItemMetadata(_postingCategory.ItemCount - 1, category);
            if (category == previousCategory) _postingCategory.Select(_postingCategory.ItemCount - 1);
        }
        FilterPostings(_ledgerEntryId, remember: false);
    }

    private void ResetPostingFilters()
    {
        _postingMonth.Select(0);
        _postingCategory.Select(0);
        _postingQuery.Text = "";
    }

    private void FilterPostings(Guid? prefer, bool remember = true)
    {
        int month = _postingMonth.GetSelectedId();
        var category = _postingCategory.Selected > 0 ? _postingCategory.GetItemMetadata(_postingCategory.Selected).AsString() : null;
        var query = _postingQuery.Text.Trim();
        _clearPostings.Disabled = month == 0 && category == null && query.Length == 0;
        _postingCategory.TooltipText = _postingCategory.Text;
        _postingMonth.TooltipText = _postingMonth.Text;
        _ledgerMatches.Clear();
        int match = 0;
        for (int i = 0; i < _ledgerEntries.Count; i++)
        {
            var e = _ledgerEntries[i];
            if (month != 0 && MonthNumber(e.Date) != month || category != null && e.Category != category) continue;
            if (query.Length > 0)
            {
                if (!_ledgerKeywords.TryGetValue(i, out var words))
                    _ledgerKeywords[i] = words = $"{e.Date:yyyy-MM-dd} {e.Date:dd.MM.yyyy} {Signed(e.Amount)} {_postingLabel(e)} "
                        + LedgerCategoryText(e.Category) + " " + LedgerCounterparty(e, _postingOwner.Value);
                if (!words.Contains(query, StringComparison.OrdinalIgnoreCase)) continue;
            }
            if (e.Id == prefer) match = _ledgerMatches.Count;
            _ledgerMatches.Add(i);
        }
        ShowPostingPage(match / PostingsPerPage, match % PostingsPerPage, remember);
        ShowMonthlyAccounts(month);
    }

    private int SourceForPosting(int row) => _ledgerMatches[_postingPage * PostingsPerPage + row];

    private void ShowPostingPage(int page, int row = 0, bool remember = true)
    {
        _postingPage = Math.Clamp(page, 0, (_ledgerMatches.Count - 1) / PostingsPerPage);
        var first = _postingPage * PostingsPerPage;
        var count = Math.Min(PostingsPerPage, _ledgerMatches.Count - first);
        _transactionList.Clear();
        _newerPostings.Visible = _olderPostings.Visible = _ledgerMatches.Count > PostingsPerPage;
        _newerPostings.Disabled = first == 0;
        _olderPostings.Disabled = first + count == _ledgerMatches.Count;
        _postingCount.Text = count == 0 ? BiographyText("No matches", "Совпадений нет")
            : $"{first + 1}–{first + count} / {_ledgerMatches.Count}" + BiographyText("   ·   newest first", "   ·   сначала новые");
        _transactionList.Visible = _ledgerColumns.Visible = count > 0;
        if (count > 0)
        {
            AddLedgerPostings(_postingOwner.Value, _ledgerMatches.GetRange(first, count).Select(i => _ledgerEntries[i]).ToArray());
            _transactionList.Select(row);
            _transactionList.EnsureCurrentIsVisible();
        }
        ShowLedgerEntry(count == 0 ? -1 : SourceForPosting(row), remember: remember && count > 0);
    }

    private void ShowMonthlyAccounts(int month)
    {
        var start = month == 0 ? 0 : _cashMonths.TakeWhile(m => MonthNumber(m.Month) != month).Count();
        var lines = new List<string> { BiographyText("MONTH     IN     DUES       OUT       OPEN → CLOSE",
            "МЕСЯЦ     ПРИХОД  ВЗНОСЫ   РАСХОД    НАЧАЛО → КОНЕЦ") };
        string Value(decimal? value) => value.HasValue ? Money(value.Value) : "—";
        foreach (var m in _cashMonths.Skip(start).Take(6))
            lines.Add($"{m.Month:MM.yyyy} {Money(m.Inflow),8} {Money(m.MemberDues),7} {Money(m.Outflow),8} {Value(m.Opening),9} → {Value(m.Closing)}");
        if (!_ledgerCashReconciled) lines.Add(BiographyText("Balances unavailable for this record.", "Остатки за этот период не подтверждены."));
        _cashHistory.Text = string.Join("\n", lines);
        var period = month == 0 ? _cashMonths : _cashMonths.Skip(start).Take(1);
        var spent = period.SelectMany(m => m.Spending).GroupBy(p => p.Key)
            .Select(g => (Category: g.Key, Total: g.Sum(p => p.Value))).OrderByDescending(g => g.Total);
        _cashCategories.Text = _postingMonth.Text + "   /   " + Money(period.Sum(m => m.Outflow))
            + "\n" + string.Join("\n", spent.Select(g => LedgerCategoryText(g.Category) + "    " + Money(g.Total)));
    }
}
