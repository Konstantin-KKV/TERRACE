using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>
/// The group's week book: seven printed days from the pinned date (today by default). Each dated commitment is filed either as an
/// upcoming card (the decision or event still ahead) or as a recorded stub (a played fixture, a held event, a settled dispute,
/// finished works). Every line opens the fixture's matchday or the archive record it was read from; nothing here is invented.
/// </summary>
public partial class MainScene
{
    private FoldableContainer _weekBook;
    private VBoxContainer _weekRows;
    private Label _weekCaption;
    private Button _weekToday;
    private Button _weekFirstLink;
    private DateOnly? _pinnedWeek;

    private sealed record CalendarLine(DateOnly On, string Title, FixtureId? Fixture = null, EventId? Record = null,
        bool Recorded = false, string Detail = null, string Score = null, bool Deadline = false);

    private Label _weekTotals;
    private void BuildDatedCalendar(VBoxContainer world)
    {
        BuildSeasonDesk();
        _weekBook = new FoldableContainer { Name = "dated-calendar", Folded = true,
            Title = FanzineCopy("The group's week book", "Недельник объединения") };
        world.AddChild(_weekBook);
        var page = new VBoxContainer();
        page.AddThemeConstantOverride("separation", 8);
        _weekBook.AddChild(page);
        var strip = new HFlowContainer();
        page.AddChild(strip);
        AddButton(strip, FanzineCopy("− Month", "− Месяц"), () => StepCalendarMonth(-1)).Name = "week-book-month-back";
        AddButton(strip, FanzineCopy("Previous week", "Предыдущая неделя"), () => StepCalendarWeek(-7)).Name = "week-book-previous";
        _weekToday = AddButton(strip, FanzineCopy("Today", "Сегодня"), () => { _pinnedWeek = null; TurnWeekPage(); });
        _weekToday.Name = "week-book-today";
        AddButton(strip, FanzineCopy("Next week", "Следующая неделя"), () => StepCalendarWeek(7)).Name = "week-book-next";
        AddButton(strip, FanzineCopy("+ Month", "+ Месяц"), () => StepCalendarMonth(1)).Name = "week-book-month-forward";
        var mast = Panel(page, PaperStyle(TerraceDesign.Panel, Ink, 16, 8), 1f);
        var range = Columns(mast, 12);
        _weekCaption = EditorialLabel(range, string.Empty, 33, Sheet);
        _weekCaption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _weekTotals = BoldLabel(range, "", 18, new Color("edcf97"));
        _weekTotals.AddThemeFontOverride("font", _figureFont);
        _weekTotals.AutowrapMode = TextServer.AutowrapMode.Off;
        _weekTotals.VerticalAlignment = VerticalAlignment.Center;
        _weekCaption.AddThemeFontOverride("font", _displayFont);
        _weekCaption.Name = "week-book-range";

        // The key printed under the range: the same two stocks the days below are filed on.
        var key = new HFlowContainer { Name = "week-book-key" };
        key.AddThemeConstantOverride("h_separation", 12);
        page.AddChild(key);
        WeekKey(key, recorded: false);
        WeekKey(key, recorded: true);

        _weekRows = new VBoxContainer { Name = "week-book-records" };
        _weekRows.AddThemeConstantOverride("separation", 6);
        page.AddChild(_weekRows);
        _weekBook.FoldingChanged += folded => { if (!folded) RefreshDatedCalendar(); };
    }

    private void StepCalendarMonth(int months)
    {
        var day = _pinnedWeek ?? _world.CurrentDate;
        if ((months < 0 && day.Year == 1 && day.Month == 1) ||
            (months > 0 && day.Year == 9999 && day.Month == 12)) return;
        StepCalendarWeek(day.AddMonths(months).DayNumber - day.DayNumber);
    }

    private void StepCalendarWeek(int days)
    {
        var current = _pinnedWeek ?? _world.CurrentDate;
        _pinnedWeek = DateOnly.FromDayNumber(Math.Clamp(current.DayNumber + days, 0, DateOnly.MaxValue.DayNumber));
        TurnWeekPage();
    }

    private void TurnWeekPage()
    {
        RefreshDatedCalendar();
        // Opening a busy week can change the height by several screens. Align
        // the embedded book with the reading area so its next/previous controls
        // remain reachable after Godot has measured the new entries.
        if (_worldInsert == _weekBook) return;
        Callable.From(() =>
        {
            if (!IsInsideTree() || !IsInstanceValid(_weekBook) || !_weekBook.IsVisibleInTree()
                || _worldInsert == _weekBook || _weekBook.Folded) return;
            _campaignScroll.ScrollVertical += (int)Math.Round(_weekBook.GlobalPosition.Y - _campaignScroll.GlobalPosition.Y);
        }).CallDeferred();
    }

    /// <summary>From the atlas mast: unfold the book on the current week, bring it into view and focus its first entry.</summary>
    private async void OpenWeekBook()
    {
        if (_weekBook is null) return;
        _pinnedWeek = null;
        _weekBook.Folded = false;
        RefreshDatedCalendar();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInsideTree() || !_weekBook.IsVisibleInTree()) return;
        _campaignScroll.ScrollVertical += (int)Math.Ceiling(_weekBook.GlobalPosition.Y - _campaignScroll.GlobalPosition.Y);
        var target = _weekFirstLink is { } link && IsInstanceValid(link) && link.IsVisibleInTree() ? link : _weekToday;
        target.GrabFocus();
    }

    private void RefreshDatedCalendar()
    {
        RefreshSeasonDesk();
        KeepDistinctNextMatch();
        if (_weekBook is null || _weekBook.Folded) return;
        var start = _pinnedWeek ?? _world.CurrentDate;
        var end = DateOnly.FromDayNumber(Math.Min(start.DayNumber + 6, DateOnly.MaxValue.DayNumber));
        var organization = GetSelectedOrganization();
        _weekCaption.Text = $"{MatchDate(start)} — {MatchDate(end)}";
        var entries = new List<CalendarLine>();
        bool InWeek(DateOnly date) => date >= start && date <= end;
        var plans = _world.MatchdayPlans.Where(plan => plan.OrganizationId == organization.Id)
            .ToLookup(plan => plan.FixtureId);
        foreach (var fixture in _world.Fixtures.Where(fixture => InWeek(fixture.Date)
            && _world.SupporterVenueOf(organization, fixture) is not null))
        {
            var title = FixtureLabel(fixture);
            foreach (var plan in plans[fixture.Id].Where(plan => plan.Venue == MatchdayVenue.Away))
                title += " · " + (plan.Cancellation is null ? OptionLabel(plan.OptionId) : FanzineCopy("trip cancelled", "выезд отменён"));
            var (ground, city) = _world.VenueOf(fixture);
            var side = _simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Away ? AtlasUi("trip-away") : AtlasUi("trip-home");
            var place = string.Join(", ", new[] { ground, AtlasCityLabel(city) }.Where(text => !string.IsNullOrWhiteSpace(text)));
            if (fixture.Result is { } score)
            {
                entries.Add(new(fixture.Date, title, Fixture: fixture.Id, Recorded: true,
                    Detail: $"{side} · {place}", Score: $"{score.HomeGoals}–{score.AwayGoals}"));
                continue;
            }
            var state = _simulator.CancelledMatchdayPlanFor(organization.Id, fixture.Id)?.Cancellation is not null ? AtlasUi("trip-cancelled")
                : _simulator.MatchdayPlanFor(organization.Id, fixture.Id) is not null ? AtlasUi("trip-planned")
                : AtlasUi("trip-open");
            entries.Add(new(fixture.Date, title, Fixture: fixture.Id, Detail: $"{side} · {place} · {state}"));
        }
        foreach (var charge in _world.HeadquartersCharges.Where(charge => charge.OrganizationId == organization.Id
            && charge.Kind == HeadquartersChargeKind.WeeklyRent && InWeek(charge.PaidOn)))
            entries.Add(new(charge.PaidOn, FanzineCopy("Room rent paid", "Аренда комнаты оплачена"), Record: charge.HistoryId, Recorded: true,
                Detail: Money(charge.Amount)));
        var obligations = _simulator.CashbookPaymentsOf(organization.Id);
        var balance = organization.Cash;
        foreach (var date in obligations.GroupBy(p => p.Due).OrderBy(g => g.Key))
        {
            balance -= date.Sum(p => p.Amount);
            if (!InWeek(date.Key)) continue;
            foreach (var charge in date)
            {
                var name = charge.Kind == CashbookPaymentKind.DebtRepayment && charge.Creditor is { } creditor
                    ? BiographyText("Repay ", "Возврат долга · ") + OrganizationName(creditor)
                    : FanzineCopy("Room rent due", "К оплате за комнату");
                var detail = Money(charge.Amount) + "   /   "
                    + BiographyText("After payments through this date", "После платежей по эту дату") + "   ·   " + CashbookRemainder(balance);
                entries.Add(new(date.Key, name, Record: charge.Agreement, Detail: detail));
            }
        }
        // A deadline is a choice, not a payment. Use the actual preparation and journey
        // lead times. A paid, cancelled or ineligible option is never offered again.
        if (end >= _world.CurrentDate)
        {
            foreach (var game in _simulator.UpcomingMatchdays(organization.Id).Where(f => f.Date > start))
            {
                bool travel = game.AwayClubId == organization.ClubId;
                if (!travel && game.HomeClubId != organization.ClubId) continue;
                var estimates = MatchEstimates(organization, game, travel);
                foreach (var cutoff in estimates.Where(p => p.Available && InWeek(p.By)).GroupBy(p => p.By))
                {
                    var title = BiographyText(travel ? "Last booking day" : "Last preparation day",
                        travel ? "Последний день брони" : "Последний день для заказа оформления");
                    var choices = string.Join("   /   ", cutoff.Select(p => $"{p.Plan} · {Money(p.Price)}"));
                    // This is a forecast only. A quote creates no debit. Show
                    // pressure on the cheapest choice after known payments.
                    decimal after = organization.Cash - obligations.Where(p => p.Due <= cutoff.Key).Sum(p => p.Amount)
                        - cutoff.Min(p => p.Price);
                    if (after < 0)
                        choices += "   /   " + BiographyText($"After scheduled payments, short by {Money(-after)} for the cheapest option.",
                            $"После обязательных платежей на самый дешёвый вариант не хватит {Money(-after)}.");
                    entries.Add(new(cutoff.Key, title + "   /   " + FixtureLabel(game), Fixture: game.Id, Deadline: true,
                        Detail: MatchDate(game.Date) + "   ·   " + choices));
                }
            }
        }
        foreach (var issue in _simulator.FanzineIssuesOf(organization.Id).Where(issue => InWeek(issue.PublishedOn)))
        {
            string press = FanzineCopy($"Printed {issue.Copies} copies · paid {Money(issue.Cost)}",
                $"Тираж {issue.Copies} экз. · оплачено {Money(issue.Cost)}");
            entries.Add(new(issue.PublishedOn, FanzineCopy("Fanzine", "Фанзин") + "   /   " + issue.Title,
                Record: issue.HistoryId, Recorded: true, Detail: $"{EditionSignature(issue)}   /   {press}"));
        }
        foreach (var item in _world.CommunityEvents.Where(item => item.OrganizationId == organization.Id && InWeek(item.EventDate)))
        {
            var detail = item.Outcome is not { } outcome ? null
                : (outcome.Result == CommunityEventResult.Completed ? FanzineCopy("Held", "Проведено") : FanzineCopy("Understaffed", "Не хватило людей"))
                  + (outcome.TournamentPlace is { } placeNumber ? FanzineCopy($" · place {placeNumber}", $" · место {placeNumber}") : string.Empty);
            var title = item.Name == CommunityEventCatalog.Find(item.Kind).Name ? CommunityEventName(item.Kind) : item.Name;
            entries.Add(new(item.EventDate, title + " · " + FiledPlace(item.Venue), Record: item.Outcome?.HistoryId ?? item.SchedulingHistoryId,
                Recorded: item.Outcome is not null, Detail: detail));
        }
        foreach (var work in _world.HeadquartersImprovements.Where(item => item.OrganizationId == organization.Id && InWeek(item.ReadyOn)
            && _world.HeadquartersImprovementStatusOn(item, item.ReadyOn) != HeadquartersImprovementStatus.EndedWithTenancy))
        {
            var ready = work.ReadyOn <= _world.CurrentDate;
            entries.Add(new(work.ReadyOn, ready ? FanzineCopy("Room fit-out ready", "Работы в штабе закончены")
                : FanzineCopy("Room fit-out due", "Окончание работ в штабе"), Record: work.HistoryId, Recorded: ready));
        }
        foreach (var item in _world.PolicyDisputes.Where(item => item.OrganizationId == organization.Id && InWeek(item.RaisedOn)))
        {
            var settled = !item.IsOpen;
            entries.Add(new(item.RaisedOn, PolicyTitle(item.PolicyId, item.Title),
                Record: item.RaisedHistoryId, Recorded: settled,
                Detail: item.Status == PolicyDisputeStatus.Lapsed ? FanzineCopy("Motion lapsed", "Вопрос снят") : settled
                    ? (item.SettledOn is { } settledOn ? FanzineCopy($"Settled {MatchDate(settledOn)}", $"Решено {MatchDate(settledOn)}")
                        : FanzineCopy("Closed", "Закрыто"))
                    : FanzineCopy("Open for the assembly", "Вынесено на собрание")));
        }
        // A decision may happen weeks after the question was raised. Keep its
        // signed record on the actual decision date, even outside the first week.
        foreach (var item in _world.PolicyDisputes.Where(item => item.OrganizationId == organization.Id
            && !item.IsOpen && item.SettledOn is { } date && InWeek(date) && item.SettledHistoryId.HasValue))
            entries.Add(new(item.SettledOn.GetValueOrDefault(),
                (item.Status == PolicyDisputeStatus.Lapsed ? FanzineCopy("Motion lapsed", "Вопрос снят")
                    : FanzineCopy("Council decision", "Решение совета")) + "   /   " + PolicyTitle(item.PolicyId, item.Title),
                Record: item.SettledHistoryId, Recorded: true,
                Detail: FanzineCopy("Raised ", "Внесено ") + MatchDate(item.RaisedOn)));

        int filed = entries.Count(item => item.Recorded);
        _weekTotals.Text = BiographyText($"Upcoming  {entries.Count - filed}   /   Recorded  {filed}",
            $"Предстоит  {entries.Count - filed}   /   Записано  {filed}");
        ClearChildren(_weekRows);
        _weekFirstLink = null;
        var strip = new HBoxContainer { Name = "week-book-strip" };
        strip.AddThemeConstantOverride("separation", 2);
        _weekRows.AddChild(strip);
        for (var n = start.DayNumber; n <= end.DayNumber; n++)
        {
            var date = DateOnly.FromDayNumber(n);
            var events = entries.Where(entry => entry.On == date).ToArray();
            var count = events.Length;
            var block = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            var ink = date == _world.CurrentDate ? TerraceDesign.Focus : count > 0 ? new Color("903b38") : TerraceDesign.Panel;
            TerracePresentation.UseStyle(block, "panel", TerraceDesign.FlatStyle(ink, ink, 10, 6));
            strip.AddChild(block);
            var label = new Label
            {
                Text = date.ToString("ddd  dd", UiCulture).ToUpper(UiCulture) + (count > 0 ? $"  ·  {count}" : ""),
                HorizontalAlignment = HorizontalAlignment.Center,
                TooltipText = LongDate(date)
            };
            label.AddThemeFontOverride("font", _figureFont);
            label.AddThemeFontSizeOverride("font_size", 19);
            label.AddThemeColorOverride("font_color", TerraceDesign.ReadableTextOn(ink));
            var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            column.AddThemeConstantOverride("separation", 2);
            block.AddChild(column);
            var tab = new Button
            {
                Name = $"week-tab-{date:yyyy-MM-dd}", Text = date.Day.ToString("00", UiCulture),
                AccessibilityName = LongDate(date), TooltipText = LongDate(date), Flat = true,
                CustomMinimumSize = new Vector2(0, 46)
            };
            tab.AddThemeFontOverride("font", _displayFont);
            tab.AddThemeFontSizeOverride("font_size", 30);
            tab.AddThemeColorOverride("font_color", TerraceDesign.ReadableTextOn(ink));
            tab.AddThemeColorOverride("font_focus_color", TerraceDesign.ReadableTextOn(ink));
            foreach (var state in new[] { "hover", "pressed", "hover_pressed" })
            {
                TerracePresentation.UseStyle(tab, state, PaperStyle(Sheet, Burgundy, 5, 2));
                tab.AddThemeColorOverride("font_" + state + "_color", Ink);
            }
            tab.AddThemeColorOverride("font_disabled_color", TerraceDesign.ReadableTextOn(ink));
            tab.Disabled = count == 0;
            tab.TooltipText = string.Join("\n", new[] { LongDate(date) }.Concat(events.Select(e => e.Title)));
            tab.AccessibilityDescription = tab.TooltipText;
            tab.Pressed += () =>
            {
                if (_weekRows.FindChild($"week-book-day-{date:yyyy-MM-dd}", false, false) is not Control day) return;
                day.FocusMode = FocusModeEnum.All;
                day.GrabFocus();
                _campaignScroll.EnsureControlVisible(day);
            };
            column.AddChild(tab);
            label.Text = date.ToString("ddd", UiCulture).ToUpper(UiCulture) + (count > 0 ? $" · {count}" : "");
            column.AddChild(label);
        }
        var games = _world.Fixtures.Where(f => f.Date >= start && _world.SupporterVenueOf(organization, f) is not null)
            .OrderBy(f => f.Date).ThenBy(f => f.Id.Value).ToList();
        var thisWeek = games.Where(f => f.Date <= end).Take(3).ToArray();
        // Keep the empty week truthful while giving the player a route to the next date.
        if (games.Count > 0)
        {
            var films = new HBoxContainer { Name = "week-itinerary" };
            _weekRows.AddChild(films);
            foreach (var match in thisWeek.Length == 0 ? games.Take(1) : thisWeek)
            {
                bool away = _world.SupporterVenueOf(organization, match) == MatchdayVenue.Away;
                var (_, city) = _world.VenueOf(match);
                string place = (away ? AtlasUi("trip-away") : AtlasUi("trip-home")) + "  /  " + AtlasCityLabel(city);
                var art = away ? TerraceKitArt.Photo("world_station_platform")
                    : StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(_world.GroundIdOf(match)?.Value));
                string heading = (match.Date > end ? BiographyText("After this week   ", "После этой недели   ") : "")
                    + MatchDate(match.Date) + "   ·   " + place;
                string detail = FixtureLabel(match);
                if (match.Result is { } result) detail += $"   {result.HomeGoals}–{result.AwayGoals}";
                else if (away && plans[match.Id].FirstOrDefault(p => p.Cancellation == null) is { } reservation)
                    detail += "   /   " + OptionLabel(reservation.OptionId);
                var go = PhotoLink(films, "week-match-" + match.Id.Value.ToString("N"), art, heading, detail,
                    () => OpenMatchday(match.Id), _worldInsert == _weekBook ? 166 : 128);
                go.AccessibilityDescription = BiographyText("Open matchday", "Открыть день матча");
            }
        }
        if (entries.Count == 0)
        {
            var free = DocumentSurface(_weekRows, "document", Sheet, 1f, 18, 12);
            var note = Columns(free, 12);
            var clear = EditorialLabel(note, FanzineCopy("No dated commitments this week.", "Дел с назначенной датой на эту неделю нет."), 23, Ink);
            clear.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            if (games.FirstOrDefault() is { } first && first.Date > end)
            {
                var link = RoomLink(note, BiographyText("Week of the match", "К неделе матча") + "   " + OverviewDate(first.Date), () =>
                {
                    _pinnedWeek = first.Date;
                    RefreshDatedCalendar();
                    _weekToday.GrabFocus();
                });
                link.Name = "week-book-go-to-fixture";
            }
            return;
        }

        // A printed fixture week: every day of the seven has its line, so a quiet day reads as quiet rather than missing.
        var byDay = entries.ToLookup(item => item.On);
        for (var number = start.DayNumber; number <= end.DayNumber; number++)
        {
            var day = DateOnly.FromDayNumber(number);
            Rule(_weekRows, RuleInk, 1);
            var lines = byDay[day].OrderBy(item => item.Recorded ? 1 : 0).ThenBy(item => item.Title, StringComparer.Ordinal).ToList();
            var row = new HBoxContainer { Name = $"week-book-day-{day:yyyy-MM-dd}", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            row.AddThemeConstantOverride("separation", 16);
            _weekRows.AddChild(row);
            var stamp = new VBoxContainer { CustomMinimumSize = new Vector2(92, 0) };
            stamp.AddThemeConstantOverride("separation", 0);
            row.AddChild(stamp);
            var today = day == _world.CurrentDate;
            int upcoming = lines.Count(item => !item.Recorded);
            if (upcoming > 1)
                BoldLabel(stamp, FanzineCopy($"{upcoming} due", $"Дел на день: {upcoming}"), 16, Burgundy)
                    .Name = "calendar-overlap";
            var weekday = BoldLabel(stamp, day.ToString("ddd", UiCulture).ToUpperInvariant(), 15, today ? Burgundy : MutedInk);
            weekday.AutowrapMode = TextServer.AutowrapMode.Off;
            if (lines.Count == 0)
            {
                OverviewLabel(stamp, day.ToString("d MMM", UiCulture), 17, MutedInk).AutowrapMode = TextServer.AutowrapMode.Off;
                OverviewLabel(row, "—", 17, MutedInk).SizeFlagsVertical = SizeFlags.ShrinkCenter;
                continue;
            }
            var dayNumber = EditorialLabel(stamp, day.Day.ToString(UiCulture), 34, today ? Burgundy : Ink);
            dayNumber.AutowrapMode = TextServer.AutowrapMode.Off;
            OverviewLabel(stamp, day.ToString("MMM", UiCulture), 15, MutedInk).AutowrapMode = TextServer.AutowrapMode.Off;
            if (today) BoldLabel(stamp, FanzineCopy("TODAY", "СЕГОДНЯ"), 13, Burgundy).AutowrapMode = TextServer.AutowrapMode.Off;
            var cards = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            cards.AddThemeConstantOverride("separation", 6);
            row.AddChild(cards);
            foreach (var item in lines) WeekCard(cards, item);
        }
    }

    private static StyleBox WeekStock(bool recorded)
    {
        if (recorded)
        {
            var stub = PaperStyle(new Color("dbccb0"), RuleInk, 16, 10);
            stub.SetBorderWidthAll(0);
            stub.BorderWidthLeft = 3;
            return (StyleBox)TerraceKitArt.Skin("ticket", 14) ?? stub;
        }
        var ahead = PaperStyle(new Color("ece4d2"), Burgundy, 16, 10);
        ahead.SetBorderWidthAll(0);
        ahead.BorderWidthTop = 3;
        return (StyleBox)TerraceKitArt.Skin("document", 12) ?? ahead;
    }

    private string WeekStamp(bool recorded) => recorded ? FanzineCopy("On record", "Записано") : FanzineCopy("Upcoming", "Предстоит");

    private void WeekKey(Container parent, bool recorded)
    {
        var chip = new PanelContainer { Name = recorded ? "week-book-key-recorded" : "week-book-key-upcoming", MouseFilter = MouseFilterEnum.Ignore };
        TerracePresentation.UseStyle(chip, "panel", WeekStock(recorded));
        parent.AddChild(chip);
        var text = recorded ? FanzineCopy("results, held events and settled matters", "результаты, прошедшие события и решённые вопросы")
            : FanzineCopy("fixtures and matters still to decide", "матчи и вопросы, которые ещё предстоит решить");
        var label = BoldLabel(chip, $"{WeekStamp(recorded).ToUpperInvariant()} · {text}", 14, recorded ? MutedInk : Burgundy);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
    }

    private void WeekCard(Container parent, CalendarLine item)
    {
        var card = new PanelContainer
        {
            Name = item.Deadline && item.Fixture is { } game ? $"week-deadline-{game.Value:N}-{item.On:yyyy-MM-dd}"
                : item.Fixture is { } id ? $"week-book-fixture-{id.Value:N}" : item.Record is { } record ? $"week-book-record-{record.Value:N}" : "week-book-entry",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        TerracePresentation.UseStyle(card, "panel", WeekStock(item.Recorded));
        parent.AddChild(card);
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 14);
        card.AddChild(line);
        var stamp = BoldLabel(line, item.Deadline ? BiographyText("DEADLINE", "СРОК")
            : WeekStamp(item.Recorded).ToUpperInvariant(), 14, item.Recorded ? MutedInk : Burgundy);
        stamp.AutowrapMode = TextServer.AutowrapMode.Off;
        stamp.CustomMinimumSize = new Vector2(104, 0);
        stamp.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 2);
        line.AddChild(body);
        var link = RoomLink(body, item.Title, () =>
        {
            if (item.Fixture is { } fixture) OpenMatchday(fixture);
            else if (item.Record is { } entry) OpenArchiveRecord(entry);
            else OpenAccounts("receipts");
        });
        link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        link.Alignment = HorizontalAlignment.Left;
        _weekFirstLink ??= link;
        if (!string.IsNullOrEmpty(item.Detail)) OverviewLabel(body, item.Detail, 17, MutedInk);
        if (item.Score is { } score)
        {
            var result = EditorialLabel(line, score, 32, Ink);
            result.AutowrapMode = TextServer.AutowrapMode.Off;
            result.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            result.HorizontalAlignment = HorizontalAlignment.Right;
            result.CustomMinimumSize = new Vector2(72, 0);
        }
    }
}
