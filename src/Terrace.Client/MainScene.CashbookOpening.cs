using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private HBoxContainer _cashbookOpening = null!;
    private VBoxContainer _cashbookDue = null!;
    private VBoxContainer _cashbookPlan = null!;
    private Label _cashbookReserve = null!;
    private Label _cashbookDate = null!;
    private Button _cashbookLatest;
    private HFlowContainer _cashbookMonth;
    private VBoxContainer _cashbookMovements;
    private Control _cashbookPlot;
    private decimal[] _cashDays = Array.Empty<decimal>();
    private int _postedThrough;
    private HashSet<int> _markedCashDays = [];
    private int _activeCashDay;
    private Label _cashbookDayReview;
    private Guid? _cashbookLatestTransaction;

    private void BuildCashbookOpening(VBoxContainer records)
    {
        var opening = _cashbookOpening = new HBoxContainer { Name = "cashbook-opening", FocusMode = FocusModeEnum.All };
        opening.AddThemeConstantOverride("separation", 0);
        records.AddChild(opening);

        var cover = PhotographicSpread(opening, "ref03", new Rect2(445, 467, 825, 189), "cashbook-desk", 1.12f, 272);
        var deskHeading = BoldLabel(cover, Ui("ledger-title").ToUpper(UiCulture), 21, new Color("efc985"));
        deskHeading.AddThemeFontOverride("font", _figureFont);
        deskHeading.AddThemeColorOverride("font_shadow_color", new Color("181712"));
        var caption = OverviewLabel(cover, BiographyText("Group cash · available", "Касса группы · доступно"), 24, Sheet);
        caption.Name = "cashbook-owner";
        caption.TooltipText = caption.AccessibilityDescription = BiographyText(
            "CU means campaign units. Restricted funds are separate. Upcoming bills have not been deducted.",
            "Суммы указаны в игровых единицах. Целевые фонды учитываются отдельно. Будущие платежи ещё не списаны.");
        _balanceLabel = EditorialLabel(cover, string.Empty, 64, Sheet);
        _balanceLabel.Name = "cashbook-spendable";
        _balanceLabel.AddThemeFontOverride("font", _figureFont);
        _balanceLabel.AddThemeColorOverride("font_shadow_color", Ink);
        _cashbookDate = OverviewLabel(cover, string.Empty, 18, Sheet);
        _ledgerFunds = OverviewLabel(cover, string.Empty, 17, Sheet);
        _ledgerFunds.Name = "ledger-restricted-funds";
        _ledgerFunds.Hide();
        _cashbookReserve = BoldLabel(cover, "", 20, new Color("efc985"));
        _cashbookReserve.Name = "cashbook-committed-balance";
        _cashbookReserve.AddThemeColorOverride("font_shadow_color", Ink);

        var docket = DocumentSurface(opening, "receipt", new Color("d9cdb6"), 1f, 24, 18);
        var dueHeading = BoldLabel(docket, _russian ? "БЛИЖАЙШИЙ ПЛАТЁЖ" : "NEXT PAYMENT", 23, Burgundy);
        dueHeading.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        Rule(docket, Ink, 2);
        _cashbookDue = new VBoxContainer { Name = "cashbook-due" };
        docket.AddChild(_cashbookDue);
        _cashbookPlan = DocumentSurface(opening, "archive_folder", Sheet, 1.45f, 20, 14);
        _cashbookPlan.Name = "cashbook-match-estimate";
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
        bookmarks.AddThemeConstantOverride("h_separation", 12);
        _cashbookDayReview = BoldLabel(bookmarks, "", 18, TerraceDesign.Text);
        _cashbookDayReview.Name = "cashbook-day-review";
        // Flow controls give wrapping text its minimum glyph width. Treat this
        // short equation as one line so it moves intact at larger UI scales.
        _cashbookDayReview.AutowrapMode = TextServer.AutowrapMode.Off;
        _cashbookDayReview.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _cashbookDayReview.AddThemeFontOverride("font", _figureFont);
        _cashbookDayReview.MouseFilter = MouseFilterEnum.Pass;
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
            if (_activeCashDay == i + 1)
                paper.DrawRect(new Rect2(x, 0, pitch, paper.Size.Y), new Color("e6af4944"));
            paper.DrawLine(new Vector2(x,0), new Vector2(x,paper.Size.Y), RuleInk);
            if (h == 0 && _markedCashDays.Contains(i + 1))
            {
                paper.DrawRect(new Rect2(x + pitch*.23f, mid - 5, pitch*.54f, 4), new Color("28564c"));
                paper.DrawRect(new Rect2(x + pitch*.23f, mid + 1, pitch*.54f, 4), Burgundy);
            }
            if (h != 0) paper.DrawRect(new Rect2(x + pitch*.23f, mid - Math.Max(0,h), pitch*.54f, Math.Abs(h)),
                h > 0 ? new Color("28564c") : Burgundy);
            paper.DrawString(_figureFont, new Vector2(x,paper.Size.Y-3), (i+1).ToString("00", UiCulture),
                HorizontalAlignment.Center, pitch, 15, Ink);
        }
    }

    private void ShowMovementLinks(FinancialTransaction[] items, int first, bool focus)
    {
        const int limit = 10;
        ClearChildren(_cashbookMovements);
        foreach (var entry in items.Skip(first).Take(limit))
        {
            var line = MatchDate(entry.Date) + "   /   " + _postingLabel(entry) + "   " + Signed(LedgerCashEffect(entry));
            var link = RoomLink(_cashbookMovements, line, () => FocusPayment(entry.Id));
            link.SetMeta("transaction_id", entry.Id.ToString("N"));
        }
        if (items.Length > limit)
        {
            var navigation = Columns(_cashbookMovements, 8);
            var newer = AddButton(navigation, BiographyText("← Newer", "← Новее"), () => ShowMovementLinks(items, first - limit, true));
            newer.Disabled = first == 0;
            OverviewLabel(navigation, $"{first + 1}–{Math.Min(first + limit, items.Length)} / {items.Length}", 17, Ink);
            var older = AddButton(navigation, BiographyText("Older →", "Старее →"), () => ShowMovementLinks(items, first + limit, true));
            older.Disabled = first + limit >= items.Length;
            older.Name = "cashbook-breakdown-older";
        }
        if (focus) _cashbookMovements.GetChild<Button>(0).GrabFocus();
    }

    private void RefreshCashbookOpening(Organization organization)
    {
        _cashbookDate.Text = OrganizationName(organization.Id) + "    /    " + MatchDate(_world.CurrentDate);
        ClearChildren(_cashbookMonth);
        ClearChildren(_cashbookMovements);
        _cashbookMovements.Hide();
        var today = _world.CurrentDate;
        var postings = _ledgerEntries.Where(e => e.Date.Year == today.Year && e.Date.Month == today.Month && e.Date <= today)
            .Where(e => LedgerCashEffect(e) != 0m).ToArray();
        _cashDays = new decimal[DateTime.DaysInMonth(today.Year, today.Month)];
        _postedThrough = today.Day;
        var daily = CashbookDay.FromBook(postings, LedgerCashEffect, _ledgerCashReconciled ? _ledgerCashAfter : null).ToArray();
        _markedCashDays = daily.Select(d => d.Date.Day).ToHashSet();
        _activeCashDay = 0;
        foreach (var line in daily) _cashDays[line.Date.Day - 1] = line.Net;
        _cashbookPlot.Visible = postings.Length > 0;
        string ReadDay(CashbookDay line)
        {
            var day = line.Date.ToString("dd.MM", UiCulture);
            var totals = $"+{Money(line.Inflow)}  −{Money(line.Outflow)}";
            var cash = line.Opening is { } start && line.Closing is { } end
                ? $"{Money(start)} → {Money(end)}"
                : BiographyText("Balance unconfirmed", "Остаток не подтверждён");
            return $"{day}   {totals}   /   {cash}";
        }
        var heading = BiographyText("Daily cash · in, out, opening and closing balances",
            "Касса за день · приход, расход, начало и конец дня");
        _cashbookPlot.TooltipText = _cashbookPlot.AccessibilityDescription = heading + "\n" + string.Join("\n", daily.Select(ReadDay));
        _cashbookPlot.AccessibilityName = heading;
        _cashbookDayReview.Visible = daily.Length > 0;
        void Inspect(CashbookDay line)
        {
            _activeCashDay = line.Date.Day;
            _cashbookDayReview.Text = ReadDay(line);
            _cashbookDayReview.TooltipText = _cashbookDayReview.AccessibilityDescription = heading + "\n" + _cashbookDayReview.Text;
            _cashbookDayReview.SetMeta("date", line.Date.ToString("yyyy-MM-dd", UiCulture));
            _cashbookPlot.QueueRedraw();
        }
        if (daily.Length > 0) Inspect(daily[^1]);
        ClearChildren(_cashbookPlot);
        // Keep the entire accounting day clickable even if receipts cancel out to zero.
        foreach (var line in daily)
        {
            var date = line.Date;
            var links = line.Entries.ToArray();
            var tab = new Button { Flat = true, Name = $"cash-day-{date:yyyy-MM-dd}",
                MouseDefaultCursorShape = CursorShape.PointingHand, AccessibilityName = LongDate(date),
                TooltipText = LongDate(date) + "\n" + string.Join("\n", links.Take(6).Select(p =>
                    LedgerCategoryText(p.Category) + "   " + Signed(LedgerCashEffect(p))))
                    + (links.Length > 6 ? BiographyText($"\n+ {links.Length - 6} more", $"\nЕщё {links.Length - 6}") : "") };
            _cashbookPlot.AddChild(tab);
            tab.AnchorLeft = (date.Day - 1f) / _cashDays.Length;
            tab.AnchorRight = (float)date.Day / _cashDays.Length;
            tab.AnchorBottom = 1;
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
                TerracePresentation.UseStyle(tab, state, TerraceDesign.FlatStyle(
                    state == "normal" ? Colors.Transparent : new Color("a96d2844"), Ink, 0, 0, 0));
            TerracePresentation.UseStyle(tab, "focus", TerraceDesign.FocusStyle(Burgundy, 2));
            tab.AccessibilityDescription = ReadDay(line);
            tab.FocusEntered += () => Inspect(line);
            tab.MouseEntered += () => Inspect(line);
            tab.Pressed += () =>
            {
                Inspect(line);
                if (links.Length == 1) { FocusPayment(links[0].Id); return; }
                ClearChildren(_cashbookMovements);
                _cashbookMovements.SetMeta("column", tab.Name.ToString());
                _cashbookMovements.Show();
                ShowMovementLinks(links, 0, true);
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
                ShowMovementLinks(items, 0, false);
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
        var committed = due.Sum(p => p.Amount);
        _cashbookReserve.Visible = committed > 0;
        _cashbookReserve.Text = BiographyText($"Due {Money(committed)}   /   after bills  ", $"К оплате {Money(committed)}   /   останется  ") +
            (organization.Cash >= committed ? Money(organization.Cash - committed) : CashbookRemainder(organization.Cash - committed));
        RefreshCashbookEstimate(organization, organization.Cash - committed);
        if (due.Count == 0)
        {
            EditorialLabel(_cashbookDue, _russian ? "Назначенных платежей нет" : "No payments due", 25, Ink)
                .Name = "cashbook-no-payment";
            Rule(_cashbookDue, RuleInk, 1);
            if (_ledgerCashReconciled)
            {
                var opening = Money(organization.Cash - net);
                var carry = BiographyText("At month start  ", "На начало месяца  ") + opening;
                OverviewLabel(_cashbookDue, carry, 18, Ink).Name = "cashbook-month-opening";
            }
            var count = BiographyText($"Cash movements  {postings.Length} · days  {daily.Length}",
                $"Проводок по кассе  {postings.Length} · дней  {daily.Length}");
            OverviewLabel(_cashbookDue, count, 18, MutedInk).Name = "cashbook-day-count";
            if (postings.Length > 0)
            {
                var last = postings.OrderByDescending(p => p.Date).First();
                var lastTitle = LedgerCategoryText(last.Category) + "   " + Signed(LedgerCashEffect(last));
                var link = RoomLink(_cashbookDue, lastTitle, () => FocusPayment(last.Id));
                link.Name = "cashbook-last-receipt";
                link.TooltipText = BiographyText("Last receipt", "Последняя квитанция") + " · " + MatchDate(last.Date);
                link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            }
            else
                OverviewLabel(_cashbookDue, BiographyText("The first payment this month will appear here.",
                    "Здесь появится первая квитанция за месяц."), 18, Ink);
            return;
        }
        var dates = due.GroupBy(payment => payment.Due).ToList();
        DrawDueDate(_cashbookDue, dates[0], organization.Cash);
        if (dates.Count == 1) return;
        var later = new FoldableContainer { Folded = true, Title = _russian ? "Другие сроки" : "Other payment dates" };
        _cashbookDue.AddChild(later);
        var pages = new VBoxContainer();
        later.AddChild(pages);
        var rolling = organization.Cash - dates[0].Sum(p => p.Amount);
        foreach (var date in dates.Skip(1))
        {
            DrawDueDate(pages, date, rolling);
            rolling -= date.Sum(p => p.Amount);
        }
    }

    private string CashbookRemainder(decimal value) => value < 0
        ? BiographyText($"Short by {Money(-value)}", $"Не хватает {Money(-value)}")
        : BiographyText($"Left {Money(value)}", $"Остаток {Money(value)}");

    private sealed record MatchEstimate(string Plan, decimal Price, DateOnly By, string Reason)
    {
        public bool Available => Reason == null;
    }

    private string DisplayBlock(Organization group, Fixture game, ChoreographyPreview preview)
    {
        var reason = preview.UnavailableReason;
        if (reason == null) return null;
        if (reason.StartsWith(group.Name + " cannot afford ", StringComparison.Ordinal))
            return Ui("matchday-booking-short", Money(preview.OrganizerCost), Money(group.Cash),
                Money(preview.OrganizerCost - group.Cash));
        if (preview.Layout.Design is { } art && reason.StartsWith(preview.Layout.Label + " needs ", StringComparison.Ordinal))
            return ExchangeUi("ticket-deadline", MatchDate(game.Date.AddDays(-art.PreparationDays)));
        return MotifReason(reason);
    }

    // Keep the cashbook, the calendar cut-offs and the depot timetable on today's same quote.
    // A price blocked by the current balance can explain a shortfall but cannot be selected.
    private MatchEstimate[] MatchEstimates(Organization group, Fixture game, bool away)
    {
        var days = game.Date.DayNumber - _world.CurrentDate.DayNumber;
        if (days < 1) return [];
        if (away)
        {
            if (_simulator.MatchdayPlanFor(group.Id, game.Id) != null || _simulator.CancelledMatchdayPlanFor(group.Id, game.Id) != null)
                return [];
            return _simulator.PreviewMatchdayOptions(group.Id, game.Id).Where(p => p.BookingDays <= days)
                .OrderBy(p => p.Option.Cost)
                .Select(p => new MatchEstimate(OptionLabel(p.Option.Id), p.Option.Cost,
                    game.Date.AddDays(-p.BookingDays), MatchdayBookingReason(p.UnavailableReason, game, p))).ToArray();
        }
        if (game.Kind == FootballFixtureKind.NationalFriendly || _simulator.ChoreographyFor(group.Id, game.Id) != null) return [];
        return _simulator.PreviewChoreographyOptions(group.Id, game.Id)
            .Where(p => p.PartnerId == null && (p.Layout.Design?.PreparationDays ?? 1) <= days).OrderBy(p => p.OrganizerCost)
            .Select(p => new MatchEstimate(LayoutName(p.Layout.Id, p.Layout.Label), p.OrganizerCost,
                game.Date.AddDays(-Math.Max(1, p.Layout.Design?.PreparationDays ?? 1)), DisplayBlock(group, game, p))).ToArray();
    }

    // A pencil estimate only. No draft is committed, no future income is assumed and no
    // confirmed/cancelled booking or earmarked fund is charged a second time.
    private void RefreshCashbookEstimate(Organization group, decimal free)
    {
        var sheet = _cashbookPlan;
        ClearChildren(sheet);
        var head = Columns(sheet, 8);
        var title = BoldLabel(head, BiographyText("IF BOOKED", "ПО СМЕТЕ"), 23, Burgundy);
        title.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var total = BoldLabel(head, "", 24, Ink);
        total.AddThemeFontOverride("font", _figureFont);
        total.Name = "cashbook-estimated-balance";
        total.AutowrapMode = TextServer.AutowrapMode.Off;
        Rule(sheet, Ink, 2);
        var working = OverviewLabel(sheet, "", 20, Ink);
        working.Name = "cashbook-estimate-working";
        working.AddThemeFontOverride("font", _figureFont);
        decimal stand = 0, away = 0;
        void Recount()
        {
            var value = free - stand - away;
            total.Text = CashbookRemainder(value);
            var reserve = group.Cash - free;
            var afterDue = reserve > 0 ? $" − {Money(reserve)}" : "";
            working.Text = $"{Money(group.Cash)}{afterDue} − {Money(stand)} − {Money(away)} = {Money(value)}";
            total.AddThemeColorOverride("font_color", value < 0 ? Burgundy : new Color("205141"));
            total.TooltipText = BiographyText("After scheduled payments", "После назначенных платежей")
                + $"   {Money(free)} − {Money(stand)} − {Money(away)} = {Money(value)}";
            total.AccessibilityDescription = total.TooltipText;
        }

        int choices = 0;
        void Choice(Fixture fixture, string label, string key, bool travel, Action<decimal> set)
        {
            var quotes = MatchEstimates(group, fixture, travel);
            if (quotes.Length == 0) return;
            var offers = quotes.Where(q => q.Available).ToArray();
            var date = label + "   " + OverviewDate(fixture.Date) + "   /   " + AtlasCityLabel(_world.VenueOf(fixture).City);
            var open = RoomLink(sheet, date, () => OpenMatchday(fixture.Id));
            open.Name = "cashbook-open-" + key;
            open.Alignment = HorizontalAlignment.Left;
            open.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            open.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            open.TooltipText = FixtureLabel(fixture);
            if (offers.Length == 0)
            {
                var lowest = quotes[0];
                var message = lowest.Plan + "   /   " + lowest.Reason;
                if (group.Cash > free && lowest.Price > free)
                    message += "\n" + BiographyText("After scheduled payments", "После назначенных платежей") +
                        "   /   " + CashbookRemainder(free - lowest.Price);
                OverviewLabel(sheet, message, 18, Burgundy).Name = "cashbook-block-" + key;
                return;
            }
            choices++;
            var picker = new OptionButton { Name = "cashbook-quote-" + key, AccessibilityName = date,
                FitToLongestItem = false, ClipText = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            sheet.AddChild(picker);
            picker.AddItem(BiographyText("Leave out of estimate", "Не учитывать в смете"));
            foreach (var offer in offers) picker.AddItem(Money(offer.Price) + "   /   " + offer.Plan);
            void Pick(int index)
            {
                set(index == 0 ? 0 : offers[index-1].Price);
                open.Text = index == 0 ? date : date + "   ·   " +
                    BiographyText("by ", "до ") + OverviewDate(offers[index-1].By);
                picker.TooltipText = picker.GetItemText(index) + (index == 0 ? "" : "\n"
                    + BiographyText("Decide by ", "Решить до ") + MatchDate(offers[index-1].By));
                Recount();
            }
            picker.ItemSelected += i => Pick((int)i);
            picker.Select(1);
            Pick(1);
        }

        var upcoming = _simulator.UpcomingMatchdays(group.Id);
        var home = upcoming.FirstOrDefault(f => f.HomeClubId == group.ClubId && f.Kind != FootballFixtureKind.NationalFriendly
            && _simulator.ChoreographyFor(group.Id, f.Id) == null);
        var trip = upcoming.FirstOrDefault(f => f.AwayClubId == group.ClubId
            && _simulator.MatchdayPlanFor(group.Id, f.Id) == null && _simulator.CancelledMatchdayPlanFor(group.Id, f.Id) == null);
        if (home != null) Choice(home, BiographyText("Stand", "Трибуна"), "stand", false, cost => stand = cost);
        if (trip != null) Choice(trip, BiographyText("Away", "Выезд"), "trip", true, cost => away = cost);
        Recount();
        if (choices == 0)
        {
            var budget = RoomLink(sheet, BiographyText("Review expenses and funds", "Проверить расходы и сборы"), () => OpenAccounts("audit"));
            budget.Name = "cashbook-review-budget";
        }
        OverviewLabel(sheet, free < group.Cash
            ? BiographyText("After bills due and estimates. Estimates do not reserve or debit cash.", "После обязательств и сметы. Смета не резервирует и не списывает деньги.")
            : BiographyText("Estimate only. No funds reserved or debited.", "Это смета. Деньги остаются в кассе."), 18, Ink);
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
