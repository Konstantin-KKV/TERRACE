using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;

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
    private Label _clockWeekday;
    private Label _clockDate;
    private HFlowContainer _clockStrip;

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
            ["book-by"] = ("Book by", "Оформить до"),
            ["book-by-today"] = ("Today is the last day", "Сегодня последний день"),
            ["closed"] = ("Booking", "Оформление"),
            ["closed-value"] = ("Closed for this match", "Для этого матча закрыто"),
            ["cancelled"] = ("Travel cancelled", "Поездка отменена"),
            ["agenda"] = ("Agenda", "Повестка"),
            ["agenda-waiting"] = ("{0} waiting", "ждут решения: {0}"),
            ["agenda-clear"] = ("Nothing waiting", "Решений не ждёт"),
            ["summary-next"] = ("Next match {0}, {1}: {2}, {3}.", "Ближайший матч {0}, {1}: {2}, {3}."),
            ["summary-date"] = ("Game date {0}.", "Дата в игре: {0}.")
        };

    /// <summary>Builds the date, the strip and the time controls in reading order, so Tab follows the eye left to right.</summary>
    private void BuildMatchClock(VBoxContainer rail)
    {
        _clockPanel = new PanelContainer { Name = "campaign-match-clock", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        TerracePresentation.UseStyle(_clockPanel, "panel", TerraceDesign.Binding("panel_dark", 12, 0, TerraceDesign.Panel, TerraceDesign.Rule, 0, 1));
        rail.AddChild(_clockPanel);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 11);
        _clockPanel.AddChild(row);

        var date = new VBoxContainer { Name = "campaign-game-date", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        date.AddThemeConstantOverride("separation", 0);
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

        row.AddChild(VerticalRule());

        _clockStrip = new HFlowContainer
        {
            Name = "campaign-fixture-strip", SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Pass
        };
        _clockStrip.AddThemeConstantOverride("h_separation", 15);
        _clockStrip.AddThemeConstantOverride("v_separation", 4);
        row.AddChild(_clockStrip);

        row.AddChild(VerticalRule());

        var advance = new HBoxContainer { Name = "campaign-advance", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        advance.AddThemeConstantOverride("separation", 6);
        row.AddChild(advance);
        AddButton(advance, Ui("one-day"), () => AdvanceTime(1)).Name = "campaign-advance-day";
        AddButton(advance, Ui("one-week"), () => AdvanceTime(7)).Name = "campaign-advance-week";
        _nextFixtureButton = AddButton(advance, Ui("next-fixture"), AdvanceToNextFixture);
        _nextFixtureButton.Name = "campaign-advance-fixture";
        StylePrimaryAdvance(_nextFixtureButton);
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
        var label = OverviewLabel(parent, text, 15, TerracePresentation.QuietText);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        label.Uppercase = true;
        return label;
    }

    /// <summary>One strip entry: a quiet kicker above its value, kept on one line so the flow wraps whole entries, never words.</summary>
    private void ClockSegment(string name, string kicker, string value, Color? ink = null)
    {
        var segment = new VBoxContainer { Name = name, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        segment.AddThemeConstantOverride("separation", 0);
        _clockStrip.AddChild(segment);
        LimitClockLabel(ClockKicker(segment, kicker), kicker.ToUpper(UiCulture));
        var line = OverviewLabel(segment, value, 19, ink ?? TerracePresentation.Text);
        line.AutowrapMode = TextServer.AutowrapMode.Off;
        LimitClockLabel(line, value);
    }

    private void ClockLink(string id, string hint, Action action)
    {
        if (_world.Career?.IsPersonalMode == true || _choosingCareer) return;
        var segment = _clockStrip.GetChild<VBoxContainer>(-1);
        var caption = segment.GetChild<Label>(-1);
        var open = new Button { Name = id, Flat = true, TooltipText = caption.Text + " · " + hint,
            AccessibilityName = hint + " · " + caption.Text, MouseDefaultCursorShape = CursorShape.PointingHand };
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

    private static void LimitClockLabel(Label line, string renderedText)
    {
        // Measure the shaped text directly. The container's cached minimum is still for the previous wrap mode.
        const int maxWidth = 420;
        var font = line.GetThemeFont("font");
        if (font.GetStringSize(renderedText, fontSize: line.GetThemeFontSize("font_size")).X <= maxWidth) return;
        line.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        line.ClipText = true;
        line.CustomMinimumSize = new Vector2(maxWidth, 0);
        line.TooltipText = line.Text;
        line.AccessibilityName = line.Text;
        line.MouseFilter = Control.MouseFilterEnum.Pass;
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

    private string ClockFixtureDate(DateOnly date)
    {
        var format = _russian ? "d MMMM" : "ddd d MMMM";
        if (date.Year != _world.CurrentDate.Year) format += " yyyy";
        if (_russian) format += ", ddd";
        return date.ToString(format, UiCulture);
    }

    /// <summary>Refreshes the clock from the live campaign. Safe to call at any time after the header exists.</summary>
    private void RefreshMatchClock()
    {
        if (_world is null || _clockStrip is null || !IsInstanceValid(_clockStrip) || !_clockStrip.IsInsideTree()) return;
        var today = _world.CurrentDate;
        // Weekday and year sit in the kicker, day and month in display type. The full "d MMMM yyyy" form stays reserved for the
        // dated records (payments, plans) so the header never stands in for, or masks, a record's own date.
        _clockWeekday.Text = $"{today.ToString("dddd", UiCulture)} · {today.Year.ToString(UiCulture)}";
        _clockDate.Text = today.ToString("d MMMM", UiCulture);
        var nextWorldMatch = _simulator.NextFixtureDate();
        _nextFixtureButton.TooltipText = nextWorldMatch.HasValue ? ClockUi("advance-league", ClockFixtureDate(nextWorldMatch.Value)) : Ui("no-next-fixture");
        _nextFixtureButton.AccessibilityDescription = _nextFixtureButton.TooltipText;
        ClearChildren(_clockStrip);

        var personal = _world.Career?.IsPersonalMode ?? _choosingCareer;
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
            summary += " " + AddFixtureSegments(fixtures.FirstOrDefault(), supporter.ClubAffinity);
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
            var agenda = waiting > 0 ? ClockUi("agenda-waiting", waiting) : ClockUi("agenda-clear");
            ClockSegment("clock-agenda", ClockUi("agenda"), agenda, waiting > 0 ? TerracePresentation.Focus : TerracePresentation.QuietText);
            summary += $" {ClockUi("agenda")}: {agenda}.";
        }
        SetClockSummary(summary);
    }

    private void SetClockSummary(string summary)
    {
        _clockPanel.TooltipText = summary;
        _clockPanel.AccessibilityName = ClockUi("clock-name");
        _clockPanel.AccessibilityDescription = summary;
    }

    /// <summary>Adds the next-match, fixture and competition entries; returns a sentence for tooltips and assistive technology.</summary>
    private string AddFixtureSegments(Fixture fixture, ClubId club)
    {
        if (fixture is null)
        {
            var none = ClockUi("no-match", _world.Clubs[club].Name);
            ClockSegment("clock-next-match", ClockUi("next-match"), none, TerracePresentation.QuietText);
            return none;
        }

        var when = DaysAway(fixture.Date);
        ClockSegment("clock-next-match", ClockUi("next-match"), $"{ClockFixtureDate(fixture.Date)} · {when}");
        ClockLink("clock-open-week", BiographyText("Open calendar", "Открыть календарь"), () =>
        {
            ShowWorkspace(Workspace.World);
            OpenWeekBook();
        });
        var city = AtlasCityLabel(_world.VenueOf(fixture).City);
        var venue = _world.SupporterVenueOf(club, fixture);
        var place = venue switch
        {
            MatchdayVenue.Home => ClockUi("home-at", city),
            MatchdayVenue.Away => ClockUi("away-at", city),
            _ => city
        };
        ClockSegment("clock-fixture", place, FixtureLabel(fixture));
        ClockLink("clock-open-match", BiographyText("Open matchday", "Открыть день матча"),
            () => OpenMatchday(fixture.Id));

        var competition = _simulator.SeasonRoundOf(fixture.Id) is { } placement
            ? ClockUi("round", placement.Season.CompetitionName, placement.Round)
            : fixture.Kind switch
            {
                FootballFixtureKind.NationalFriendly => ClockUi("national-friendly"),
                FootballFixtureKind.InternationalClubFriendly => ClockUi("club-exchange"),
                _ => string.Empty
            };
        if (competition.Length > 0) ClockSegment("clock-competition", ClockUi("competition"), competition, TerracePresentation.QuietText);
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
        if (_simulator.MatchdayPlanFor(organization.Id, fixture.Id) is { } plan) records.Add(OptionLabel(plan.OptionId));
        if (_simulator.ChoreographyFor(organization.Id, fixture.Id) is not null) records.Add(ClockUi("stand-display"));
        if (records.Count > 0)
        {
            var value = string.Join(" · ", records);
            ClockSegment("clock-arrangement", ClockUi("arranged"), value, TerracePresentation.Text);
            return $"{ClockUi("arranged")}: {value}.";
        }

        // A cancelled booking cannot be replaced, so no deadline is offered for that fixture.
        if (_simulator.CancelledMatchdayPlanFor(organization.Id, fixture.Id) is not null)
        {
            ClockSegment("clock-arrangement", ClockUi("closed"), ClockUi("cancelled"), TerracePresentation.QuietText);
            return $"{ClockUi("closed")}: {ClockUi("cancelled")}.";
        }

        var leads = _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id).Select(option => option.BookingDays).ToList();
        if (leads.Count == 0) return string.Empty;
        var lastDay = fixture.Date.AddDays(-leads.Min());
        if (lastDay >= _world.CurrentDate)
        {
            var value = lastDay == _world.CurrentDate ? ClockUi("book-by-today") : ClockFixtureDate(lastDay);
            ClockSegment("clock-deadline", ClockUi("book-by"), value, TerracePresentation.Focus);
            return $"{ClockUi("book-by")}: {value}.";
        }
        ClockSegment("clock-deadline", ClockUi("closed"), ClockUi("closed-value"), TerracePresentation.QuietText);
        return $"{ClockUi("closed")}: {ClockUi("closed-value")}.";
    }
}
