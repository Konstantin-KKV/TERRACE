using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Space = TerraceDesign.Space;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>
/// The match clock: the second band of the campaign header. It reads left to right as the calendar of the side being played:
/// today's game date, then a compact fixture-and-deadline strip for that side, then the controls that move time forward.
/// In organization mode the strip belongs to the selected group only: its club's next unplayed fixture, what the group has on
/// record for it (or the last day an option can still be booked, taken from the simulator's own booking leads), and how many
/// decisions are waiting on its agenda. In personal mode it follows the supporter's club and shows nothing about any group.
/// Every value comes from <see cref="WorldState"/> or the simulator; nothing here is estimated or decorative.
/// </summary>
public partial class MainScene
{
    private PanelContainer _clockPanel;
    private Label _clockDetail;
    private Button _summaryToggle;
    private Button _dateToggle;
    private Label _clockWeekday;
    private Label _clockDate;
    private HBoxContainer _clockStrip;
    private Button _advanceDay, _advanceWeek;
    private Button _decisionAdvance;
    private MenuButton _decisionMenu;
    private readonly List<Action<int>> _fitClockCaptions = new();

    private string ClockUi(string key, params object[] args) => LocalText(ClockText, key, args);

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> ClockText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["clock-name"] = ("Campaign calendar", "Календарь кампании"),
            ["allegiance"] = ("Supporters of {0} · {1}", "Болельщики клуба «{0}» · {1}"),
            ["supports"] = ("Supports {0} · {1}", "Болеет за «{0}» · {1}"),
            ["next-match"] = ("Next club match", "Матч клуба"),
            ["advance-league"] = ("Advance to the next fixture on the world calendar, {0}.", "Перейти к ближайшему матчу в общем календаре, {0}."),
            ["no-match"] = ("No unplayed match of {0} is on the calendar.", "В календаре нет несыгранных матчей клуба «{0}»."),
            ["today"] = ("today", "сегодня"),
            ["tomorrow"] = ("tomorrow", "завтра"),
            ["in-days"] = ("in {0} days", "через {0} {1}"),
            ["home-at"] = ("home · {0}", "дома · {0}"),
            ["away-at"] = ("away · {0}", "в гостях · {0}"),
            ["competition"] = ("Competition", "Турнир"),
            ["round"] = ("{0} · round {1}", "{0} · тур {1}"),
            ["national-friendly"] = ("National friendly", "Матч сборных"),
            ["club-exchange"] = ("Club exchange", "Обмен болельщиков"),
            ["arranged"] = ("On record", "Оформлено"),
            ["stand-display"] = ("Stand display", "Оформление трибуны"),
            ["book-by"] = ("Book by", "Бронь до"),
            ["book-by-today"] = ("Today is the last day", "Сегодня последний день"),
            ["closed"] = ("Booking", "Оформление"),
            ["closed-value"] = ("Closed for this match", "Для этого матча закрыто"),
            ["cancelled"] = ("Travel cancelled", "Поездка отменена"),
            ["agenda"] = ("Pending", "Решения"),
            ["agenda-clear"] = ("None", "Нет"),
            ["summary-next"] = ("Next match {0}, {1}: {2}, {3}.", "Ближайший матч {0}, {1}: {2}, {3}."),
            ["summary-date"] = ("Game date {0}.", "Дата в игре: {0}.")
        };

    /// <summary>Builds the date, the strip and the time controls in reading order, so Tab follows the eye left to right.</summary>
    private void BuildMatchClock(Container rail)
    {
        _clockPanel = new PanelContainer { Name = "campaign-match-clock", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        TerracePresentation.UseStyle(_clockPanel, "panel", TerraceDesign.Binding("panel_dark", 12, 0, TerraceDesign.Panel, TerraceDesign.Rule, 0, 1));
        rail.AddChild(_clockPanel);

        var row = new HBoxContainer();
        Space.Row(row, Space.Inline);
        _clockPanel.AddChild(row);

        var date = new VBoxContainer { Name = "campaign-game-date", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        Space.Stack(date, Space.Flush);
        var stub = new PanelContainer { Name = "calendar-stub", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        row.AddChild(stub);
        TerracePresentation.UseStyle(stub, "panel", TerraceDesign.Binding("document", 11, 0, new Color("dfd1b3"), Ink));
        stub.AddChild(date);
        stub.Draw += () =>
        {
            for (float y = 2; y < stub.Size.Y; y += 7)
                stub.DrawCircle(new Vector2(stub.Size.X, y), 1.8f, TerraceDesign.Panel);
        };
        _clockWeekday = ClockKicker(date, string.Empty);
        _clockWeekday.AddThemeColorOverride("font_color", Burgundy);
        _clockDate = OverviewLabel(date, string.Empty, 23, Ink);
        _clockDate.AutowrapMode = TextServer.AutowrapMode.Off;
        if (_displayFont is not null) _clockDate.AddThemeFontOverride("font", _displayFont);
        // The campaign keeps writing the record-format date into the legacy label; it stays in the tree but out of sight.
        _dateLabel = new Label { Name = "campaign-date-record", Visible = false };
        date.AddChild(_dateLabel);

        // A single, marked stub opens the entire group report. Calendar and
        // match links keep their own actions and tab stops.
        _dateToggle = new Button
        {
            Name = "clock-group-summary", Flat = true, ToggleMode = true, Visible = false,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            AccessibilityName = BiographyText("Match and booking details", "Матч и сроки брони")
        };
        stub.AddChild(_dateToggle);
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
            TerracePresentation.UseStyle(_dateToggle, state, TerraceDesign.WayfindingStyle(Colors.Transparent,
                Burgundy, 0, state == "normal" ? 0 : 2, 0, 0));
        TerracePresentation.UseStyle(_dateToggle, "focus", TerraceDesign.FocusStyle(Burgundy, 2));
        _dateToggle.Toggled += opened =>
        {
            if (_summaryToggle != _dateToggle) return;
            _clockDetail.Visible = opened;
            SetDateKicker();
        };

        row.AddChild(VerticalRule());

        _clockStrip = new HBoxContainer
        {
            Name = "campaign-fixture-strip", SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Pass
        };
        Space.Row(_clockStrip, Space.Action);
        row.AddChild(_clockStrip);
        _clockStrip.Resized += FitMatchClock;

        row.AddChild(VerticalRule());

        var advance = new HBoxContainer { Name = "campaign-advance", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        Space.Row(advance, Space.Fact);
        row.AddChild(advance);
        var day = _advanceDay = AddButton(advance, Ui("one-day"), () => AdvanceTime(1));
        var week = _advanceWeek = AddButton(advance, Ui("one-week"), () => AdvanceTime(7));
        day.Name = "campaign-advance-day";
        week.Name = "campaign-advance-week";
        QuietSystemControl(day);
        QuietSystemControl(week);
        day.AccessibilityDescription = day.TooltipText = StepDescription(day,null);
        week.AccessibilityDescription = week.TooltipText = StepDescription(week,null);
        _decisionAdvance = AddButton(advance, BiographyText("To decision", "К решению"),
            OnDecisionAdvance);
        _decisionAdvance.Name = "campaign-advance-decision";
        QuietSystemControl(_decisionAdvance);
        _normalClockHint = _decisionAdvance.AccessibilityDescription = _decisionAdvance.TooltipText = BiographyText(
            "Advance up to 28 days. Stop for decisions and results. Use +1 day to leave a decision open.",
            "До 28 дней с остановкой на важных решениях и итогах. Чтобы пропустить выбор, нажмите «+1 день».");
        _decisionMenu = new MenuButton
        {
            Name = "campaign-decision-journal", Text = "▾", Flat = false, FocusMode = Control.FocusModeEnum.All
        };
        advance.AddChild(_decisionMenu);
        QuietSystemControl(_decisionMenu);
        _decisionMenu.AccessibilityName = _decisionMenu.TooltipText = BiographyText(
            "Decision journal · deadlines and commitments", "Журнал решений · сроки и обязательства");
        var popup = _decisionMenu.GetPopup();
        popup.AboutToPopup += () => BuildDecisionMenu(popup);
        popup.IdPressed += SelectDecision;
        _nextFixtureButton = AddButton(advance, Ui("next-fixture"), AdvanceToNextFixture);
        _nextFixtureButton.Name = "campaign-advance-fixture";
        StylePrimaryAdvance(_nextFixtureButton);
        WatchManualStep(day);
        WatchManualStep(week);
        WatchManualStep(_nextFixtureButton);
    }

    // Manual steps deliberately keep their original one-click behavior. Read
    // the same deadlines as the protected clock only while inspecting a step.
    private Label _stepWarning;
    private Button _stepOwner;
    private Action _refreshStep;

    private void WatchManualStep(Button button)
    {
        void Show()
        {
            HideStepWarning();
            if (_world == null || _stepWarning == null || _choosingCareer || button.Disabled || !button.IsVisibleInTree()) return;
            _stepOwner = button;
            _refreshStep = Show;
            var today = _world.CurrentDate;
            var target = button == _nextFixtureButton ? _simulator.NextFixtureDate()
                : DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber,
                    today.DayNumber + (button == _advanceDay ? 1 : 7)));
            if (target is not { } end || end <= today) return;
            var notices = _simulator.DeadlinesBefore(end);
            var baseline = StepDescription(button,end);
            if (end.DayNumber - today.DayNumber > CampaignSimulator.DecisionWindowDays)
                baseline += BiographyText(" Forecast covers the next 28 days."," Прогноз охватывает ближайшие 28 дней.");
            button.TooltipText = button.AccessibilityDescription = baseline;
            if (notices.Count == 0) return;
            var label = BiographyText("This step skips a deadline","При перемотке истечёт срок");
            var help = BiographyText("Use “To decision” to stop in time.","Чтобы остановиться вовремя, нажмите «К решению».");
            var extra = notices.Count > 3 ? BiographyText($"\n{notices.Count-3} more in the journal.",
                $"\nЕщё в журнале — {notices.Count-3}.") : "";
            var caption = baseline + "\n" + label + "\n" +
                string.Join("\n",notices.Take(3).Select(DecisionLine)) + extra + "\n" + help;
            button.TooltipText = button.AccessibilityDescription = caption;
            _stepWarning.Text = label + "   /   " + DecisionLine(notices[0]);
            _stepWarning.AccessibilityDescription = _stepWarning.TooltipText = caption;
            _stepWarning.SetMeta("deadlines", notices.Count);
            _statusLabel.Hide();
            _stepWarning.Show();
        }
        void Clear()
        {
            if (_stepOwner == button) HideStepWarning();
        }
        button.FocusEntered += Show;
        button.MouseEntered += Show;
        button.MouseExited += Clear;
        button.FocusExited += Clear;
    }

    private string StepDescription(Button button, DateOnly? next) =>
        button == _advanceDay ? BiographyText("Advance the campaign by one day.", "Перейти на следующий день.") :
        button == _advanceWeek ? BiographyText("Advance the campaign by seven days.", "Перейти на семь дней вперёд.") :
        next is { } date ? ClockUi("advance-league", ClockFixtureDate(date)) : Ui("no-next-fixture");

    private void HideStepWarning()
    {
        if (_stepOwner == null) return;
        _stepOwner.TooltipText = _stepOwner.AccessibilityDescription = StepDescription(_stepOwner,
            _stepOwner == _nextFixtureButton ? _simulator.NextFixtureDate() : null);
        _stepOwner = null;
        _refreshStep = null;
        _stepWarning.Hide();
        _stepWarning.Text = _stepWarning.AccessibilityDescription = _stepWarning.TooltipText = string.Empty;
        _stepWarning.SetMeta("deadlines", 0);
        _statusLabel.Show();
    }

    // Popup indices are only for display. Recheck the actor's current journal
    // before navigation, including after a mode switch or a save reload.
    private IReadOnlyList<DecisionEntry> _clockEntries = Array.Empty<DecisionEntry>();

    private void BuildDecisionMenu(PopupMenu menu)
    {
        menu.Clear(true);
        _clockEntries = _simulator.DecisionJournal();
        menu.AddSeparator(BiographyText("Decision journal", "Журнал решений"));
        AddJournalNotices(menu);
        if (_study == null && _world.CurrentDate < DateOnly.MaxValue)
        {
            menu.AddSeparator(BiographyText("Run until a decision · Space to pause", "До решения · пробел для паузы"));
            menu.AddItem(BiographyText("Up to one day per second", "До одного дня в секунду"), RunClock);
            menu.AddItem(BiographyText("Up to four days per second", "До четырёх дней в секунду"), FastClock);
        }
        menu.AddSeparator(BiographyText("Stop for decisions along the way", "С остановками на важных решениях"));
        var dates = new PopupMenu { Name = "campaign-decision-dates" };
        dates.IdPressed += SelectDecision;
        var available = Math.Min(CampaignSimulator.DecisionWindowDays, DateOnly.MaxValue.DayNumber - _world.CurrentDate.DayNumber);
        for (var days = 1; days <= available; days++)
            dates.AddItem(ClockFixtureDate(_world.CurrentDate.AddDays(days)), days);
        menu.AddSubmenuNodeItem(BiographyText("Choose a date", "Выбрать дату"), dates, 0);
        foreach (var days in new[] { 7, 14, CampaignSimulator.DecisionWindowDays })
            if (available >= days)
                menu.AddItem(BiographyText("Until ", "До ") + MatchDate(_world.CurrentDate.AddDays(days)), days);
    }

    private void SelectDecision(long id)
    {
        if (_choosingCareer || id <= 0) return;
        if (id is QuietNotices or RestoreNotices)
        {
            ConfigureNotices(id);
            return;
        }
        if (id is RunClock or FastClock)
        {
            StartClock(id == FastClock ? 4 : 1);
            return;
        }
        if (id <= CampaignSimulator.DecisionWindowDays)
        {
            ProtectedAdvance((int)id);
            return;
        }
        var index = (int)id - CampaignSimulator.DecisionWindowDays - 1;
        if (index >= _clockEntries.Count) return;
        var entry = _clockEntries[index];
        if (_simulator.DecisionJournal().Contains(entry)) OpenDecision(entry);
    }

    private void ProtectedAdvance(int days)
    {
        if (_choosingCareer) return;
        var end = DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber, _world.CurrentDate.DayNumber + days));
        AdvanceTo(end, protectDecisions: true);
    }

    private void ShowDecisionStop(CampaignSimulationResult result)
    {
        var reason = _simulator.DecisionStop(result.DaysAdvanced > 0);
        int days = result.DaysAdvanced, fixtures = result.FixturesResolved;
        if (_clockThrough is { } end)
        {
            _pacedDays += days;
            _pacedFixtures += fixtures;
            days = _pacedDays;
            fixtures = _pacedFixtures;
            if (reason == null && _world.CurrentDate < end && result.DaysAdvanced > 0)
            {
                ClockRunningStatus();
                return;
            }
            PauseClock();
        }
        var summary = Ui("advance", days, fixtures);
        if (reason != null) OpenDecision(reason);
        _statusLabel.ShowMessage(reason?.Priority == DecisionPriority.Deadline ? Feedback.Due : Feedback.Update, summary + (reason == null
            ? BiographyText("Planning period complete", "Период планирования завершён") : DecisionLine(reason)));
        _decisionAdvance.SetMeta("stop_reason", reason?.Topic.ToString() ?? "Period");
    }

    private string DecisionLine(DecisionEntry entry)
    {
        var kind = entry.Priority switch
        {
            DecisionPriority.Deadline => BiographyText("Decide by", "Решить до"),
            DecisionPriority.Result => BiographyText("Result", "Итог"),
            DecisionPriority.Commitment => BiographyText("Planned", "В плане"),
            _ => BiographyText("Optional", "По желанию")
        };
        var title = entry.Topic switch
        {
            DecisionTopic.Court when entry.Court is { } session => CourtPlanText(entry,session),
            DecisionTopic.HomeBudget when entry.Home is { } window =>
                BiographyText("Last day at home · save ","Последний день дома · экономия ") + Money(window.Saving),
            DecisionTopic.HomeBudget => BiographyText("Household", "Домашние расходы"),
            DecisionTopic.GroupBudget => BiographyText("Group payments", "Платежи группы"),
            DecisionTopic.TravelResponse => BiographyText("Away day", "Выезд или личные дела"),
            DecisionTopic.PersonalTicket when entry.Stay is { } stay =>
                CareerUi($"travel-{stay.Travel}") + BiographyText(" + two nights · "," + две ночи · ") + Money(stay.Stay.Total()),
            DecisionTopic.PersonalTicket when entry.Connection != null =>
                BiographyText("Two matches by rail", "Два матча на поезде") + " · " + Money(entry.ThroughFare),
            DecisionTopic.PersonalTicket when entry.Crossing is { Passage: { } rule } offer =>
                CareerUi($"travel-{offer.Travel}") + " · " + Money(offer.Cost) + " · " +
                PassageName(rule) + " " + CareerUi("hours-short",rule.BookingHours),
            DecisionTopic.PersonalTicket => BiographyText("Personal ticket", "Личный билет"),
            DecisionTopic.CrewBooking when entry.Crew is { } crew =>
                BiographyText("Unbooked trip · group fare from ", "Выезд без брони · из кассы группы от ") + Money(crew.Fare),
            DecisionTopic.HomeAccess => BiographyText("Fan ID or refund · ", "Fan ID или возврат · ") + Money(entry.Recoverable),
            DecisionTopic.EmptyTravel => BiographyText("No travellers forecast · refund ", "По прогнозу никто не едет · возврат ") +
                Money(entry.Recoverable),
            DecisionTopic.GroupBooking => BiographyText("Group booking", "Бронь группы"),
            DecisionTopic.StandOrder => BiographyText("Stand artwork", "Оформление трибуны"),
            DecisionTopic.Recommendation => BiographyText("Ask for a reference", "Попросить рекомендацию"),
            DecisionTopic.MembershipReview => BiographyText("Application review closes", "Конец рассмотрения заявки"),
            DecisionTopic.Admission => BiographyText("Application accepted", "Заявка одобрена"),
            DecisionTopic.Refusal => BiographyText("Application declined", "Заявка отклонена"),
            DecisionTopic.StandResponse => BiographyText("A voice on reopening group orders", "Голос по общим заказам"),
            DecisionTopic.TraineeReference when entry.Learner is { } applicant =>
                BiographyText($"Reference for {CharacterName(applicant.Person)} · {applicant.Hours}h",
                    $"Поручиться за {CharacterName(applicant.Person)} · {applicant.Hours}\u00a0ч"),
            DecisionTopic.ReturnShift when entry.Learner is { } pupil =>
                BiographyText($"Shared shift · {CharacterName(pupil.Person)} · {pupil.Hours}h",
                    $"Общая смена · {CharacterName(pupil.Person)} · {pupil.Hours}\u00a0ч"),
            DecisionTopic.Debrief => BiographyText("Review match with trainee", "Разобрать матч с новичком"),
            DecisionTopic.Leadership => BiographyText("Leadership", "Руководство группы"),
            DecisionTopic.StandPartners => BiographyText("Joint assignment", "Общее дело"),
            DecisionTopic.ArchiveLesson => BiographyText("Programme handover", "Передача программки"),
            DecisionTopic.Council => entry.Event is { } id && _simulator.PendingPlayerEvents().FirstOrDefault(e => e.Id == id) is { } pending
                ? EventTitle(pending) : Ui("nav-assembly"),
            _ => Ui("nav-matchday")
        };
        if (entry.Amount > 0 && entry.Topic!=DecisionTopic.Court) title += (entry.Priority == DecisionPriority.Deadline
            ? BiographyText(" · short ", " · не хватает ") : " · ") + Money(entry.Amount);
        if (entry.Fixture is { } fixture && _world.Fixtures.FirstOrDefault(f => f.Id == fixture) is { } game)
            title += " · " + FixtureLabel(game);
        else if (entry.Group is { } group && _world.Career?.IsPersonalMode == true) title += " · " + OrganizationName(group);
        if ((entry.Learner != null || entry.Topic == DecisionTopic.StandResponse) && entry.Due is { } lastDay)
            title += lastDay == entry.On ? BiographyText(" · last day"," · последний день")
                : BiographyText(" · through "," · до ") + OverviewDate(lastDay);
        else if (entry.Due is { } due && due != entry.On) title += " · " + OverviewDate(due);
        if (entry.Connection is { } last && _world.Fixtures.FirstOrDefault(f => f.Id == last) is { } next)
            title += " → " + AtlasCityLabel(_world.VenueOf(next).City) + " · " + OverviewDate(next.Date);
        return kind + " " + OverviewDate(entry.On) + "   /   " + title;
    }

    private async void FocusAdmissionTerms()
    {
        FocusCareer("home-access-changed");
        // The journal may wrap onto two lines at 125%. Use the final layout and
        // keep both alternatives in view without focusing a money action.
        for (int i = 0; i < 3; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!IsInstanceValid(this) || !IsInsideTree() || _reading != _journalDesk || _readingKey != "day") return;
        }
        if (_careerMode.FindChild("home-access-changed", true, false) is not Control notice || !notice.HasFocus()) return;
        var bounds = _campaignScroll.GetGlobalRect();
        var block = notice.GetGlobalRect();
        foreach (var key in new[] { "ticket-return", "fan-id" })
        {
            if (_careerMode.FindChild(key, true, false) is not Control control || !control.IsVisibleInTree()) continue;
            var combined = block.Merge(control.GetGlobalRect());
            if (combined.Size.Y + 16 <= bounds.Size.Y) block = combined;
        }
        var inset = Math.Min(bounds.Size.Y * 0.46f, Math.Max(0, bounds.Size.Y - block.Size.Y - 16f));
        _campaignScroll.ScrollVertical += (int)Math.Floor(block.Position.Y - bounds.Position.Y - inset);
    }

    private void OpenDecision(DecisionEntry entry)
    {
        if (_world.Career?.IsPersonalMode == true)
        {
            CloseReading();
            if (entry.Topic == DecisionTopic.StandResponse && entry.Group is { } ballotGroup)
            {
                ReadPaper(_journalDesk,"day");
                FocusCareer(StandPicker(ballotGroup));
            }
            else if (entry.Topic == DecisionTopic.CrewBooking && entry.Crew is { } crew)
                ReadCrewFare(crew);
            else if (entry.Topic==DecisionTopic.Court && entry.Court is { } session)
                ReviewCourtPlan(session);
            else if (entry.Priority == DecisionPriority.Result && entry.Topic == DecisionTopic.Match)
            {
                if (entry.PersonalOutcome is { } record)
                {
                    var away = _world.Career.AwayDays?.Find(d => d.Outcome == record);
                    OpenLifeSource(record,away is { Group: null } ? StoryKind.Life : StoryKind.Matches);
                    FocusCareer("career-path-events");
                }
                else ReadPaper(_journalDesk, "career-path");
            }
            else
            {
                if (entry.Group is { } team) _careerGroup = team;
                if (entry.Fixture is { } game) _personalFixture = game;
                RefreshPersonalCareer();
                ReadPaper(_journalDesk, entry.Group.HasValue ? "membership" : "day");
                if (entry.Topic == DecisionTopic.ReturnShift) FocusCareer("role-return-terms");
                else if (entry.Learner is { } learner) _showStoryPerson?.Invoke(learner.Person);
                else if (entry.Topic == DecisionTopic.HomeAccess) FocusAdmissionTerms();
                else if (entry.Home != null) FocusCareer("home-window");
                else if (entry.Topic == DecisionTopic.HomeBudget) FocusCareer("career-household-warning");
                else if (entry.Stay is { } window) FocusCareer("stay-terms-" + window.Travel);
                else if (entry.Connection is { } destination) FocusCareer("itinerary-terms-" + destination.Value);
                else if (entry.Fixture is { } fixture) FocusCareer("post-" + fixture.Value);
            }
        }
        else if (entry.Fixture is { } game)
        {
            OpenMatchday(game);
            if (entry.Topic == DecisionTopic.EmptyTravel) FocusTravelTerms(game);
        }
        else if (entry.Topic is DecisionTopic.ArchiveLesson or DecisionTopic.StandPartners && entry.Event is { } custody)
        {
            var record = _world.History.LastOrDefault(h => h.Type is ArchiveCustody.Taught or ArchiveCustody.Lost or "EventResolved"
                or StandReturn.Closer or StandReturn.Trained or StandReturn.Missed
                && h.RestrictedTo?.Contains(GetSelectedOrganization().Id) == true && h.RelatedEntityIds.FirstOrDefault() == custody.Value);
            if (record != null) OpenArchiveRecord(record.Id);
        }
        else if (entry.Topic == DecisionTopic.GroupBudget) OpenAccounts("audit");
        else
        {
            if (entry.Event is { } id)
            {
                _selectedPendingEventId = id;
                RefreshPendingEvents();
            }
            ShowWorkspace(Workspace.Group);
            if (entry.Event != null || entry.Topic == DecisionTopic.Leadership)
            {
                OpenAssemblyAdministration();
                Control target = entry.Event != null ? _pendingEventList : _termsLeaderSelector;
                target.GrabFocus();
                if (entry.Event!=null) RevealAgendaChoices();
                else _campaignScroll.EnsureControlVisible(target);
            }
        }
        _statusLabel.ShowMessage(entry.Priority == DecisionPriority.Deadline ? Feedback.Due : Feedback.Update, DecisionLine(entry));
    }

    /// <summary>The amber button marks the one control that jumps straight to a matchday; day and week steps stay quiet.</summary>
    private static void StylePrimaryAdvance(Button button)
    {
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
        {
            var fill = state switch
            {
                "hover" => TerraceDesign.Interaction.Lightened(.16f),
                "pressed" or "hover_pressed" => new Color("d1973b"),
                _ => TerraceDesign.Interaction
            };
            TerracePresentation.UseStyle(button, state, TerraceDesign.WayfindingStyle(fill, new Color("98662b"), 0, 3, 17, 8));
        }
        foreach (var slot in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color", "font_focus_color" })
            button.AddThemeColorOverride(slot, TerraceDesign.Base);
        TerracePresentation.UseStyle(button, "focus", TerraceDesign.FocusStyle(TerraceDesign.Text, 2, 2));
    }

    private static ColorRect VerticalRule() => new()
    {
        Color = TerracePresentation.Rule, CustomMinimumSize = new Vector2(1, 38), SizeFlagsVertical = SizeFlags.ShrinkCenter,
        MouseFilter = MouseFilterEnum.Ignore
    };

    private Label ClockKicker(Container parent, string text)
    {
        var label = OverviewLabel(parent, text, 15, new Color("bbbdb4"));
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        label.Uppercase = true;
        return label;
    }

    // Give the fixture every spare pixel on narrow screens. The tournament
    // remains in the accessible calendar summary when its column cannot fit.
    private void FitMatchClock()
    {
        if (_clockStrip == null || !_clockStrip.IsInsideTree()) return;
        var caption = MastheadType();
        FitType(_clockWeekday, caption);
        FitType(_clockDate, caption + 7);
        if (_advanceDay != null) FitType(_advanceDay, caption + 1);
        if (_advanceWeek != null) FitType(_advanceWeek, caption + 1);
        if (_decisionAdvance != null) FitType(_decisionAdvance, caption + 1);
        if (_clockStrip.GetNodeOrNull<Control>("clock-competition") is { } tournament)
            tournament.Visible = _clockStrip.Size.X >= 850 + 15 * (caption - 16);
        foreach (var fit in _fitClockCaptions) fit(caption);
    }

    private void ClockSegment(string name, string kicker, string value, Color? ink = null,
        string shortKicker = null, string shortValue = null)
    {
        var segment = new VBoxContainer { Name = name, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        Space.Stack(segment, Space.Flush);
        _clockStrip.AddChild(segment);
        segment.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        segment.SizeFlagsStretchRatio = name switch
        {
            "clock-next-match" => 1.22f, "clock-fixture" => 2.33f, "clock-competition" => 1.62f,
            "clock-agenda" => .87f, "clock-arrangement" => 1.5f, _ => 1.2f
        };
        var compact = name switch
        {
            "clock-agenda" => BiographyText("To do", "Дела"),
            "clock-arrangement" => BiographyText("File", "Запись"),
            "clock-deadline" => BiographyText("Due", "Срок"),
            "clock-fixture" => BiographyText("Game", "Матч"),
            "clock-competition" => BiographyText("Event", "Турнир"),
            _ => null
        };
        LimitClockLabel(ClockKicker(segment, kicker), shortKicker, compact);
        var line = OverviewLabel(segment, value, 18, ink ?? TerracePresentation.Text);
        line.AutowrapMode = TextServer.AutowrapMode.Off;
        LimitClockLabel(line, shortValue, name switch
        {
            "clock-fixture" => BiographyText("Matchday", "День матча"),
            "clock-arrangement" or "clock-competition" => BiographyText("Details", "Сводка"),
            _ => null
        });
    }

    private void ClockLink(string id, string hint, Action action)
    {
        if (_world.Career?.IsPersonalMode == true || _choosingCareer) return;
        var segment = _clockStrip.GetChild<VBoxContainer>(-1);
        var caption = segment.GetChild<Label>(-1);
        var context = segment.GetChild<Label>(0).TooltipText + " · " + caption.TooltipText;
        var open = new Button { Name = id, Flat = true, TooltipText = context + " · " + hint,
            AccessibilityName = hint + " · " + context, MouseDefaultCursorShape = CursorShape.PointingHand };
        caption.AddChild(open);
        open.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        // Read the arranged offset. The kicker can still have a cached, wrapped height here.
        void AlignLink() => open.OffsetTop = -caption.Position.Y;
        caption.ItemRectChanged += AlignLink;
        AlignLink();
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
            TerracePresentation.UseStyle(open, state, TerraceDesign.WayfindingStyle(Colors.Transparent,
                TerraceDesign.Focus, 0, state == "normal" ? 0 : 2, 0, 0));
        TerracePresentation.UseStyle(open, "focus", TerraceDesign.FocusStyle(TerraceDesign.Focus, 2));
        open.Pressed += action;
    }

    private void LimitClockLabel(Label line, string shortText, string compact)
    {
        line.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        line.ClipText = true;
        line.TooltipText = line.Text;
        line.AccessibilityName = line.Text;
        line.MouseFilter = Control.MouseFilterEnum.Pass;
        var full = line.Text;
        int target = line.GetThemeFontSize("font_size");
        void Fit()
        {
            if (line.Size.X < 1) return;
            var face = line.GetThemeFont("font");
            bool Fits(string text, int size) =>
                face.GetStringSize(line.Uppercase ? text.ToUpper(UiCulture) : text, fontSize: size).X + 3 <= line.Size.X;
            // Keep the full wording in the tooltip. Use a short form only if
            // it actually saves space, then trim the type one step at a time.
            string shown = full;
            int size = target;
            if (!Fits(full, size) && !string.IsNullOrEmpty(shortText) && Fits(shortText, size))
                shown = shortText;
            int floor = line.Uppercase ? 15 : 17;
            while (size > floor && !Fits(shown, size)) size--;
            if (!Fits(shown, size) && !string.IsNullOrEmpty(shortText) && Fits(shortText, size))
                shown = shortText;
            if (!Fits(shown, size) && !string.IsNullOrEmpty(compact) && Fits(compact, size))
                shown = compact;
            FitType(line, size);
            if (line.Text != shown) line.Text = shown;
        }
        line.Resized += Fit;
        _fitClockCaptions.Add(caption => { target = caption + (line.Uppercase ? 0 : 3); Fit(); });
    }

    private string DaysAway(DateOnly date)
    {
        var days = date.DayNumber - _world.CurrentDate.DayNumber;
        return days switch
        {
            <= 0 => ClockUi("today"),
            1 => ClockUi("tomorrow"),
            _ => ClockUi("in-days", days, RussianDays(days))
        };
    }

    private static string RussianDays(int count)
    {
        var tens = count % 100;
        if (tens is >= 11 and <= 14) return "дней";
        return (count % 10) switch { 1 => "день", 2 or 3 or 4 => "дня", _ => "дней" };
    }

    private string BriefFixtureDate(DateOnly date) =>
        date.ToString(date.Year == _world.CurrentDate.Year ? "d MMMM" : "dd.MM.yyyy", UiCulture);

    private string NumericFixtureDate(DateOnly date) =>
        date.ToString(date.Year == _world.CurrentDate.Year ? "dd.MM" : "dd.MM.yyyy", UiCulture);

    private string ClockFixtureDate(DateOnly date)
    {
        var format = _russian ? "d MMMM" : "ddd d MMMM";
        if (date.Year != _world.CurrentDate.Year) format += " yyyy";
        if (_russian) format += ", ddd";
        return date.ToString(format, UiCulture);
    }

    private void SetDateKicker()
    {
        var day = _world.CurrentDate;
        var mark = !_dateToggle.Visible ? "" : _dateToggle.ButtonPressed ? " ▴" : " ▾";
        _clockWeekday.Text = $"{day.ToString("ddd", UiCulture)} · {day.Year.ToString(UiCulture)}{mark}";
    }

    /// <summary>Refreshes the clock from the live campaign. Safe to call at any time after the header exists.</summary>
    private void RefreshMatchClock()
    {
        if (_world is null || _clockStrip is null || !IsInstanceValid(_clockStrip) || !_clockStrip.IsInsideTree()) return;
        var today = _world.CurrentDate;
        _decisionAdvance.Visible = _decisionMenu.Visible = !_choosingCareer;
        // Weekday and year sit in the kicker, day and month in display type. The full "d MMMM yyyy" form stays reserved for the
        // dated records (payments, plans) so the header never stands in for, or masks, a record's own date.
        var personal = _world.Career?.IsPersonalMode ?? _choosingCareer;
        _dateToggle.Visible = !personal && !_choosingCareer;
        _dateToggle.SetPressedNoSignal(false);
        _dateToggle.AccessibilityDescription = _dateToggle.TooltipText = string.Empty;
        SetDateKicker();
        _clockDate.Text = today.ToString("d MMMM", UiCulture);
        var nextWorldMatch = _simulator.NextFixtureDate();
        _nextFixtureButton.TooltipText = StepDescription(_nextFixtureButton,nextWorldMatch);
        _nextFixtureButton.AccessibilityDescription = _nextFixtureButton.TooltipText;
        // A second click or keypress can skip a different deadline without
        // ever leaving this button. Re-evaluate the open preview after refresh.
        _refreshStep?.Invoke();
        _fitClockCaptions.Clear();
        _summaryToggle = null;
        _clockDetail.Visible = false;
        _clockDetail.Text = string.Empty;
        ClearChildren(_clockStrip);

        _clockDetail.Name = personal ? "clock-personal-detail" : "clock-group-detail";
        var summary = ClockUi("summary-date", MatchDate(today));
        if (personal)
        {
            // Personal mode follows the supporter's own club; no group plan, agenda or cash appears here.
            if (_world.Career is not { } career || !_world.Characters.TryGetValue(career.CharacterId, out var supporter))
            {
                SetClockSummary(summary);
                return;
            }
            var fixtures = _simulator.UpcomingPersonalFixtures();
            var upcoming = fixtures.FirstOrDefault();
            var club = _world.PrimaryClub(supporter.Id);
            var report = AddFixtureSegments(upcoming, club, personal: true);
            summary += " " + report;
            BuildPersonalMatchSummary(upcoming, club, report);
            SetClockSummary(summary);
            return;
        }

        var organization = GetSelectedOrganization();
        var next = _simulator.UpcomingMatchdays(organization.Id).FirstOrDefault();
        summary += " " + AddFixtureSegments(next, organization.ClubId);
        if (_simulator.IsPlayerControlled(organization.Id))
        {
            if (next is not null) summary += " " + AddArrangementSegment(organization, next);
            var waiting = _simulator.PendingPlayerEvents().Count;
            var agenda = waiting > 0 ? waiting.ToString(UiCulture) : ClockUi("agenda-clear");
            ClockSegment("clock-agenda", ClockUi("agenda"), agenda,
                waiting > 0 ? TerracePresentation.Focus : TerracePresentation.QuietText,
                shortValue: waiting.ToString(UiCulture));
            if (waiting>0)
                ClockLink("clock-open-agenda",BiographyText("Open the council agenda","Открыть повестку совета"),()=>
                {
                    ShowWorkspace(Workspace.Group);
                    OpenAssemblyAdministration();
                    _pendingEventList.GrabFocus();
                    RevealAgendaChoices();
                });
            summary += $" {ClockUi("agenda")}: {agenda}.";
        }
        if (_dateToggle.Visible)
        {
            _summaryToggle = _dateToggle;
            _clockDetail.Text = summary;
            _dateToggle.AccessibilityDescription = _dateToggle.TooltipText = summary;
        }
        SetClockSummary(summary);
    }

    // A personal diary has no group navigation bar. Give its fixture the whole
    // remaining column. The expanded line always reads the same dated fixture.
    private void BuildPersonalMatchSummary(Fixture fixture, ClubId club, string report)
    {
        var detail = _clockDetail;
        detail.Text = report;
        var open = _summaryToggle = new Button
        {
            Name = "clock-personal-summary", ToggleMode = true, ClipText = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = HorizontalAlignment.Left,
            AccessibilityName = ClockUi("next-match"), AccessibilityDescription = report, TooltipText = report
        };
        _clockStrip.AddChild(open);
        QuietSystemControl(open);
        var pair = fixture == null ? string.Empty : FixtureLabel(fixture);
        var opponent = fixture == null ? string.Empty :
            fixture.HomeClubId == club && _world.Clubs.TryGetValue(fixture.AwayClubId, out var away) ? ClubTableName(away.Id) :
            fixture.AwayClubId == club && _world.Clubs.TryGetValue(fixture.HomeClubId, out var home) ? ClubTableName(home.Id) : pair;
        var date = fixture == null ? string.Empty : BriefFixtureDate(fixture.Date);
        var countdown = fixture == null ? string.Empty : DaysAway(fixture.Date);
        var numeric = fixture == null ? string.Empty : NumericFixtureDate(fixture.Date);
        void Fit()
        {
            var room = open.Size.X - open.GetThemeStylebox("normal").GetMinimumSize().X - 4;
            if (room <= 0) return;
            var face = open.GetThemeFont("font");
            bool Fits(string text) => face.GetStringSize(text, fontSize: open.GetThemeFontSize("font_size")).X <= room;
            var mark = open.ButtonPressed ? "  ▴" : "  ▾";
            var top = fixture == null ? ClockUi("next-match") : date + " · " + countdown;
            if (fixture != null && !Fits(top + mark)) top = Fits(date + mark) ? date : numeric;
            var bottom = fixture == null ? BiographyText("None scheduled", "Матчей нет")
                : Fits(pair) ? pair : Fits(opponent) ? opponent : BiographyText("Details", "Подробнее");
            var text = top + mark + "\n" + bottom;
            if (text != open.Text) open.Text = text;
        }
        open.Resized += Fit;
        _fitClockCaptions.Add(size => { FitType(open, size + 1); Fit(); });
        open.Toggled += expanded =>
        {
            detail.Visible = expanded;
            Fit();
        };
    }

    private void SetClockSummary(string summary)
    {
        FitMatchClock();
        _clockPanel.TooltipText = summary;
        _clockPanel.AccessibilityName = ClockUi("clock-name");
        _clockPanel.AccessibilityDescription = summary;
    }

    /// <summary>Adds the next-match, fixture and competition entries; returns a sentence for tooltips and assistive technology.</summary>
    private string AddFixtureSegments(Fixture fixture, ClubId club, bool personal = false)
    {
        // The week still contains council and community business between fixtures.
        void CalendarLink() => ClockLink("clock-open-week",BiographyText("Open calendar","Открыть календарь"),()=>
        {
            ShowWorkspace(Workspace.World);
            OpenWeekBook();
        });
        if (fixture is null)
        {
            var none = ClockUi("no-match", ClubTableName(club));
            if (!personal)
            {
                ClockSegment("clock-next-match", ClockUi("next-match"), none, TerracePresentation.QuietText,
                    shortKicker: BiographyText("Match","Матч"), shortValue: BiographyText("None scheduled","Матчей нет"));
                CalendarLink();
            }
            return none;
        }

        var when = DaysAway(fixture.Date);
        if (!personal)
        {
            ClockSegment("clock-next-match", when, BriefFixtureDate(fixture.Date),
                shortKicker: BiographyText("Match", "Матч"), shortValue: NumericFixtureDate(fixture.Date));
            CalendarLink();
        }
        var city = AtlasCityLabel(_world.VenueOf(fixture).City);
        var venue = _world.SupporterVenueOf(club, fixture);
        var place = venue switch
        {
            MatchdayVenue.Home => ClockUi("home-at", city),
            MatchdayVenue.Away => ClockUi("away-at", city),
            _ => city
        };
        if (!personal)
        {
            var opponent = fixture.HomeClubId == club ? fixture.AwayClubId : fixture.HomeClubId;
            // In a narrow column the crest at the left already identifies our side.
            var rival = (fixture.HomeClubId == club || fixture.AwayClubId == club)
                && _world.Clubs.TryGetValue(opponent, out var other) ? ClubTableName(other.Id) : null;
            ClockSegment("clock-fixture", place, FixtureLabel(fixture), shortKicker: city, shortValue: rival);
            ClockLink("clock-open-match", BiographyText("Open matchday", "Открыть день матча"),
                () => OpenMatchday(fixture.Id));
        }
        var competition = _simulator.SeasonRoundOf(fixture.Id) is { } placement
            ? placement.Season.CompetitionId==InvitationShield.Competition ? ShieldTitle()
                : placement.Season.CompetitionId==NationsCup.Competition ? NationsName()
                : ClockUi("round", CompetitionLabel(placement.Season), placement.Round)
            : fixture.Kind switch
            {
                FootballFixtureKind.NationalFriendly => ClockUi("national-friendly"),
                FootballFixtureKind.InternationalClubFriendly => ClockUi("club-exchange"),
                _ => string.Empty
            };
        if (!personal && competition.Length > 0) ClockSegment("clock-competition", ClockUi("competition"), competition, TerracePresentation.QuietText);
        return ClockUi("summary-next", ClockFixtureDate(fixture.Date), when, FixtureLabel(fixture), place)
            + (competition.Length > 0 ? $" {competition}." : string.Empty);
    }

    /// <summary>
    /// What the group has on record for its next match, or the last day any available option can still be confirmed. The deadline
    /// is the fixture date less the shortest booking lead the simulator itself quotes, so it never promises an option it will refuse.
    /// </summary>
    private string AddArrangementSegment(Organization organization, Fixture fixture)
    {
        var records = new List<string>();
        var plan = _simulator.MatchdayPlanFor(organization.Id, fixture.Id);
        if (plan != null) records.Add(OptionLabel(plan.OptionId));
        var display = _simulator.ChoreographyFor(organization.Id, fixture.Id);
        if (display is { Cancellation: null }) records.Add(BiographyText("Choreography", "Хореография"));
        if (_world.ChantPlans.Any(song => song.OrganizationId == organization.Id && song.FixtureId == fixture.Id))
            records.Add(BiographyText("Chant rehearsal", "Репетиция заряда"));
        if (records.Count > 0)
        {
            var value = string.Join(" · ", records);
            var shortValue = records.Count > 1 ? BiographyText($"{records.Count} orders", $"Заказов · {records.Count}")
                : plan != null ? TravelOrStandName(plan.OptionId) + " · " + Money(plan.Cost)
                : BiographyText("Display", "Показ");
            ClockSegment("clock-arrangement", ClockUi("arranged"), value, TerracePresentation.Text, shortValue: shortValue);
            return $"{ClockUi("arranged")}: {value}.";
        }

        if (display?.Cancellation is { } stopped)
        {
            var text = DisplayCalledOff(stopped);
            ClockSegment("clock-arrangement", ClockUi("closed"), text, TerracePresentation.QuietText,
                shortValue: BiographyText("No display","Без показа"));
            return text;
        }

        // A cancelled booking cannot be replaced, so no deadline is offered for that fixture.
        if (_simulator.CancelledMatchdayPlanFor(organization.Id, fixture.Id) is not null)
        {
            ClockSegment("clock-arrangement", ClockUi("closed"), ClockUi("cancelled"), TerracePresentation.QuietText,
                shortValue: BiographyText("Cancelled", "Отменена"));
            return $"{ClockUi("closed")}: {ClockUi("cancelled")}.";
        }

        var offers = _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id);
        if (offers.Count == 0) return string.Empty;
        var leads = offers.Where(option => option.UnavailableReason == null).Select(option => option.BookingDays);
        if (leads.Any())
        {
            var lastDay = fixture.Date.AddDays(-leads.Min());
            var value = lastDay == _world.CurrentDate ? ClockUi("book-by-today") : ClockFixtureDate(lastDay);
            ClockSegment("clock-deadline", ClockUi("book-by"), lastDay == _world.CurrentDate
                ? ClockUi("today") : BriefFixtureDate(lastDay), TerracePresentation.Focus,
                shortKicker: BiographyText("Book by", "Бронь до"),
                shortValue: lastDay == _world.CurrentDate ? ClockUi("today") : NumericFixtureDate(lastDay));
            return $"{ClockUi("book-by")}: {value}.";
        }
        if (offers.Any(option => fixture.Date.DayNumber - option.BookingDays >= _world.CurrentDate.DayNumber))
        {
            // Access or funding can change while the sales window is open.
            var unavailable = BiographyText("No option available now", "Пока нет доступных вариантов");
            ClockSegment("clock-deadline", ClockUi("closed"), unavailable, TerracePresentation.QuietText,
                shortValue: BiographyText("On hold", "Пауза"));
            return $"{ClockUi("closed")}: {unavailable}.";
        }
        ClockSegment("clock-deadline", ClockUi("closed"), ClockUi("closed-value"), TerracePresentation.QuietText,
            shortValue: BiographyText("Closed", "Закрыто"));
        return $"{ClockUi("closed")}: {ClockUi("closed-value")}.";
    }
}
