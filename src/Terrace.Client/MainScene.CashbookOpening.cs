using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private HBoxContainer _cashbookOpening = null!;
    private VBoxContainer _cashbookDue = null!;
    private Label _cashbookDate = null!;
    private Button _cashbookLatest;
    private HFlowContainer _cashbookMonth;
    private VBoxContainer _cashbookMovements;
    private Control _cashbookPlot;
    private decimal[] _cashDays = Array.Empty<decimal>();
    private int _postedThrough;
    private Guid? _cashbookLatestTransaction;

    private void BuildCashbookOpening(VBoxContainer records)
    {
        var opening = _cashbookOpening = new HBoxContainer { Name = "cashbook-opening", FocusMode = FocusModeEnum.All };
        opening.AddThemeConstantOverride("separation", 0);
        records.AddChild(opening);

        var cover = PhotographicSpread(opening, "ref03", new Rect2(445, 467, 825, 189), "cashbook-desk", 1.9f, 255);
        var deskHeading = BoldLabel(cover, Ui("ledger-title").ToUpper(UiCulture), 21, new Color("efc985"));
        deskHeading.AddThemeFontOverride("font", _figureFont);
        deskHeading.AddThemeColorOverride("font_shadow_color", new Color("181712"));
        OverviewLabel(cover, _russian ? "Свободные деньги" : "Spendable cash", 24, Sheet);
        _balanceLabel = EditorialLabel(cover, string.Empty, 64, Sheet);
        _balanceLabel.Name = "cashbook-spendable";
        _balanceLabel.AddThemeFontOverride("font", _figureFont);
        _balanceLabel.AddThemeColorOverride("font_shadow_color", Ink);
        _cashbookDate = OverviewLabel(cover, string.Empty, 18, Sheet);
        _ledgerFunds = OverviewLabel(cover, string.Empty, 17, Sheet);
        _ledgerFunds.Name = "ledger-restricted-funds";
        _ledgerFunds.Hide();

        var docket = DocumentSurface(opening, "receipt", new Color("d9cdb6"), 1f, 24, 18);
        var dueHeading = BoldLabel(docket, _russian ? "БЛИЖАЙШИЙ ПЛАТЁЖ" : "NEXT PAYMENT", 23, Burgundy);
        dueHeading.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        Rule(docket, Ink, 2);
        _cashbookDue = new VBoxContainer { Name = "cashbook-due" };
        docket.AddChild(_cashbookDue);
        _cashbookMonth = new HFlowContainer { Name = "cashbook-month" };
        _cashbookMonth.AddThemeConstantOverride("h_separation", 15);
        var monthBand = DocumentSurface(records, "panel_dark", TerraceDesign.Panel, 1, 13, 7);
        monthBand.AddChild(_cashbookMonth);
        _cashbookPlot = new Control { Name = "cashbook-daily-balance", CustomMinimumSize = new Vector2(0, 76),
            SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Pass };
        records.AddChild(_cashbookPlot);
        _cashbookPlot.Resized += _cashbookPlot.QueueRedraw;
        _cashbookPlot.Draw += DrawDailyPostings;
        _cashbookMovements = new VBoxContainer { Name = "cashbook-breakdown", Visible = false };
        records.AddChild(_cashbookMovements);
        var bookmarks = new HFlowContainer { Name = "cashbook-bookmarks" };
        records.AddChild(bookmarks);
        var index = RoomLink(bookmarks, _russian ? "Открыть архивную опись" : "Open the archive index", FocusArchiveIndex);
        index.Name = "cashbook-archive-index";
        index.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _cashbookLatest = RoomLink(bookmarks, string.Empty, () =>
        {
            if (_cashbookLatestTransaction is { } id) FocusPayment(id);
        });
        _cashbookLatest.Name = "cashbook-latest-posting";
    }

    private void DrawDailyPostings()
    {
        if (_cashDays.Length == 0) return;
        var paper = _cashbookPlot;
        float mid = paper.Size.Y * .43f;
        float pitch = paper.Size.X / _cashDays.Length;
        var peak = Math.Max(1m, _cashDays.Max(value => Math.Abs(value)));
        paper.DrawRect(new Rect2(Vector2.Zero, paper.Size), new Color("e4dbc6"));
        paper.DrawRect(new Rect2(_postedThrough*pitch, 0, (_cashDays.Length-_postedThrough)*pitch, paper.Size.Y),
            new Color("c9beab"));
        paper.DrawLine(new Vector2(0,mid), new Vector2(paper.Size.X,mid), MutedInk, 1);
        for (int i = 0; i < _cashDays.Length; i++)
        {
            float x = pitch*i, h = (float)(_cashDays[i]/peak) * (mid - 4);
            paper.DrawLine(new Vector2(x,0), new Vector2(x,paper.Size.Y), RuleInk);
            if (h != 0) paper.DrawRect(new Rect2(x + pitch*.23f, mid - Math.Max(0,h), pitch*.54f, Math.Abs(h)),
                h > 0 ? new Color("28564c") : Burgundy);
            paper.DrawString(_figureFont, new Vector2(x,paper.Size.Y-3), (i+1).ToString("00", UiCulture),
                HorizontalAlignment.Center, pitch, 15, Ink);
        }
    }

    private void RefreshCashbookOpening(Organization organization)
    {
        _cashbookDate.Text = organization.Name + "    /    " + MatchDate(_world.CurrentDate);
        ClearChildren(_cashbookMonth);
        ClearChildren(_cashbookMovements);
        _cashbookMovements.Hide();
        var today = _world.CurrentDate;
        var postings = _ledgerEntries.Where(e => e.Date.Year == today.Year && e.Date.Month == today.Month && e.Date <= today)
            .Where(e => LedgerCashEffect(e) != 0m).ToArray();
        _cashDays = new decimal[DateTime.DaysInMonth(today.Year, today.Month)];
        _postedThrough = today.Day;
        foreach (var posting in postings) _cashDays[posting.Date.Day-1] += LedgerCashEffect(posting);
        _cashbookPlot.Visible = postings.Length > 0;
        var heading = BiographyText("Net daily movement in spendable cash · above zero is income", "Изменение свободной кассы за день · выше нуля прирост");
        var days = postings.Select(p => p.Date).Distinct().Order().Select(date =>
            $"{MatchDate(date)}   {Signed(_cashDays[date.Day-1])}");
        _cashbookPlot.TooltipText = _cashbookPlot.AccessibilityDescription = heading + "\n" + string.Join("\n", days);
        _cashbookPlot.AccessibilityName = heading;
        ClearChildren(_cashbookPlot);
        // Keep the entire accounting day clickable even if receipts cancel out to zero.
        foreach (var group in postings.GroupBy(x => x.Date).OrderBy(x => x.Key))
        {
            var date = group.Key;
            var links = group.ToArray();
            var tab = new Button { Flat = true, Name = $"cash-day-{date:yyyy-MM-dd}",
                MouseDefaultCursorShape = CursorShape.PointingHand, AccessibilityName = LongDate(date),
                TooltipText = LongDate(date) + "\n" + string.Join("\n", links.Select(p =>
                    LedgerCategoryText(p.Category) + "   " + Signed(LedgerCashEffect(p)))) };
            _cashbookPlot.AddChild(tab);
            tab.AnchorLeft = (date.Day - 1f) / _cashDays.Length;
            tab.AnchorRight = (float)date.Day / _cashDays.Length;
            tab.AnchorBottom = 1;
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
                TerracePresentation.UseStyle(tab, state, TerraceDesign.FlatStyle(
                    state == "normal" ? Colors.Transparent : new Color("a96d2844"), Ink, 0, 0, 0));
            TerracePresentation.UseStyle(tab, "focus", TerraceDesign.FocusStyle(Burgundy, 2));
            tab.Pressed += () =>
            {
                if (links.Length == 1) { FocusPayment(links[0].Id); return; }
                ClearChildren(_cashbookMovements);
                _cashbookMovements.SetMeta("column", tab.Name.ToString());
                _cashbookMovements.Show();
                foreach (var posting in links)
                {
                    var item = RoomLink(_cashbookMovements, MatchDate(date) + "   /   "
                        + LedgerCategoryText(posting.Category) + "   " + Signed(LedgerCashEffect(posting)),
                        () => FocusPayment(posting.Id));
                    item.SetMeta("transaction_id", posting.Id.ToString("N"));
                }
                _cashbookMovements.GetChild<Button>(0).GrabFocus();
            };
        }
        _cashbookPlot.QueueRedraw();
        // Fund deposits and spending have no impact on the ordinary cash account.
        var refunds = _world.MatchdayPlans.Where(p => p.OrganizationId == organization.Id)
            .Select(p => p.Cancellation?.RefundTransactionId).OfType<Guid>().ToHashSet();
        var month = BoldLabel(_cashbookMonth, today.ToString("MMMM yyyy", UiCulture).ToUpper(UiCulture), 18, TerraceDesign.Text);
        month.AutowrapMode = TextServer.AutowrapMode.Off;
        month.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        void Column(string key, string heading, Func<FinancialTransaction, bool> include)
        {
            var items = postings.Where(include).ToArray();
            var figure = heading + "    " + Money(items.Sum(e => Math.Abs(e.Amount)));
            var button = RoomLink(_cashbookMonth, figure, () =>
            {
                var same = _cashbookMovements.Visible && _cashbookMovements.GetMeta("column").AsString() == key;
                ClearChildren(_cashbookMovements);
                _cashbookMovements.Visible = !same;
                if (same) return;
                _cashbookMovements.SetMeta("column", key);
                foreach (var entry in items)
                {
                    var line = MatchDate(entry.Date) + "   /   " + LedgerCategoryText(entry.Category) + "   " + Money(entry.Amount);
                    var link = RoomLink(_cashbookMovements, line, () => FocusPayment(entry.Id));
                    link.SetMeta("transaction_id", entry.Id.ToString("N"));
                }
            });
            button.Name = "cashbook-" + key;
            button.Disabled = items.Length == 0;
            if (button.Disabled)
            {
                button.TooltipText = BiographyText("No entries in this category this month.", "За этот месяц таких проводок нет.");
                button.AccessibilityDescription = button.TooltipText;
                TerracePresentation.UseStyle(button, "disabled", TerraceDesign.FlatStyle(TerraceDesign.Panel, TerraceDesign.Rule, 12, 6));
                button.AddThemeColorOverride("font_disabled_color", new Color("c6c2b9"));
            }
            button.AddThemeFontOverride("font", _figureFont);
        }
        Column("inflow", BiographyText("In", "Приход"), e => e.Amount > 0 && !refunds.Contains(e.Id));
        Column("outflow", BiographyText("Out", "Расход"), e => e.Amount < 0);
        Column("refunds", BiographyText("Travel refunds", "Возвраты за выезды"), e => refunds.Contains(e.Id));
        var net = _cashDays.Sum();
        var summary = BoldLabel(_cashbookMonth, BiographyText("Net  ", "Итого  ") + Signed(net), 21,
            net < 0 ? new Color("f5ac99") : net == 0 ? TerraceDesign.Muted : new Color("acd9b3"));
        summary.Name = "cashbook-month-net";
        summary.AutowrapMode = TextServer.AutowrapMode.Off;
        summary.VerticalAlignment = VerticalAlignment.Center;
        summary.AddThemeFontOverride("font", _figureFont);
        var latest = _ledgerEntries.FirstOrDefault();
        _cashbookLatestTransaction = latest?.Id;
        _cashbookLatest.Visible = latest is not null;
        if (latest is not null)
        {
            var signed = (latest.Amount < 0 ? "−" : "+") + Money(Math.Abs(latest.Amount));
            _cashbookLatest.Text = _russian ? $"Последняя проводка · {signed}  →" : $"Latest posting · {signed}  →";
            _cashbookLatest.SetMeta("transaction_id", latest.Id.ToString("N"));
        }
        ClearChildren(_cashbookDue);
        var due = _simulator.CashbookPaymentsOf(organization.Id);
        if (due.Count == 0)
        {
            EditorialLabel(_cashbookDue, _russian ? "Назначенных платежей нет" : "No payments due", 25, Ink)
                .Name = "cashbook-no-payment";
            Rule(_cashbookDue, RuleInk, 1);
            var paidDays = postings.Select(p => p.Date).Distinct().Count();
            var count = BiographyText($"Days with entries   {paidDays} / {today.Day}",
                $"Дней с проводками   {paidDays} / {today.Day}");
            OverviewLabel(_cashbookDue, count, 18, MutedInk).AddThemeFontOverride("font", _figureFont);
            var activeDays = postings.Select(p => p.Date.Day).ToHashSet();
            // The account tape marks days with postings, including days whose net change was zero.
            var tape = new Control { Name = "cashbook-posted-days", CustomMinimumSize = new Vector2(0, 29),
                SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
            _cashbookDue.AddChild(tape);
            tape.Resized += tape.QueueRedraw;
            tape.Draw += () =>
            {
                var pitch = tape.Size.X / _cashDays.Length;
                for (int day = 1; day <= _cashDays.Length; day++)
                {
                    var x = (day - 1) * pitch;
                    var dye = activeDays.Contains(day) ? Burgundy : day <= today.Day ? Ink : RuleInk;
                    var mark = new Rect2(x, 4, Math.Max(1f, pitch - 3), 14);
                    if (day <= today.Day) tape.DrawRect(mark, dye);
                    else tape.DrawRect(mark, dye, false, 1);
                    if (day == today.Day) tape.DrawLine(new Vector2(x, 24), new Vector2(x + pitch - 3, 24), Burgundy, 3);
                }
            };
            if (postings.Length > 0)
                RoomLink(_cashbookDue, BiographyText("Last receipt", "Последняя квитанция"),
                    () => FocusPayment(postings.OrderByDescending(p => p.Date).First().Id));
            return;
        }
        var dates = due.GroupBy(payment => payment.Due).ToList();
        DrawDueDate(_cashbookDue, dates[0], organization.Cash);
        if (dates.Count == 1) return;
        var later = new FoldableContainer { Folded = true, Title = _russian ? "Другие сроки" : "Other payment dates" };
        _cashbookDue.AddChild(later);
        var pages = new VBoxContainer();
        later.AddChild(pages);
        foreach (var date in dates.Skip(1)) DrawDueDate(pages, date, null);
    }

    private void DrawDueDate(VBoxContainer page, IGrouping<DateOnly, CashbookPayment> payments, decimal? cash)
    {
        var date = MatchDate(payments.Key);
        var heading = payments.Key < _world.CurrentDate ? (_russian ? $"Просрочено · {date}" : $"Overdue · {date}")
            : payments.Key == _world.CurrentDate ? (_russian ? $"Сегодня · {date}" : $"Due today · {date}") : date;
        EditorialLabel(page, heading, 25, Ink);
        foreach (var entry in payments)
        {
            var purpose = entry.Kind == CashbookPaymentKind.DebtRepayment && entry.Creditor is { } creditor
                ? (_russian ? $"Возврат долга · {OrganizationName(creditor)}" : $"Repayment · {OrganizationName(creditor)}")
                : (_russian ? "Аренда штаба" : "Headquarters rent");
            var text = $"{Money(entry.Amount)}   {purpose}";
            if (entry.Agreement is { } agreement)
            {
                var link = RoomLink(page, text, () => OpenArchiveRecord(agreement));
                link.Name = $"cashbook-agreement-{agreement.Value:N}";
                link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                link.Alignment = HorizontalAlignment.Left;
                link.TooltipText = _russian ? "Открыть запись о соглашении" : "Open the agreement on file";
            }
            else OverviewLabel(page, text, 20, Ink);
        }
        if (cash is { } balance && balance >= payments.Sum(payment => payment.Amount))
        {
            var remaining = Money(balance - payments.Sum(payment => payment.Amount));
            OverviewLabel(page, _russian ? $"После оплаты останется {remaining}" : $"Cash after payment {remaining}", 18, MutedInk)
                .Name = "cashbook-after-next-payment";
        }
        else if (cash is { } available)
        {
            var missing = Money(payments.Sum(payment => payment.Amount) - available);
            BoldLabel(page, _russian ? $"В кассе не хватает {missing}" : $"Cash short by {missing}", 18, Burgundy)
                .Name = "cashbook-shortfall";
        }
    }
}
