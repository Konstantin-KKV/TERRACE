using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private VBoxContainer _journeyPrint;
    private Button _journeySwitch;
    private bool _journeyRail;

    private void BindProgramme(Container header, Organization group, Fixture game, GroundReading reading)
    {
        var open = BiographyText("Match programme", "Программка");
        var back = BiographyText("← Stadium", "← Стадион");
        var tab = _journeySwitch = new Button { Name = "match-programme", Text = open, ToggleMode = true,
            TooltipText = BiographyText("Route, options and attendance", "Маршрут, варианты и посещаемость") };
        StyleIndexEntry(tab);
        header.AddChild(tab);
        var sheets = _matchdayGround.GetChildren().OfType<Control>().Skip(1).Where(n => n.Visible).ToArray();
        var page = _journeyPrint = ColumnBody(_matchdayGround);
        page.Name = "match-journey";
        page.Hide();
        _journeyRail = false;
        var hadDetails = false;
        tab.Toggled += visible =>
        {
            if (visible) hadDetails = _legacyMatchday.Visible;
            _legacyMatchday.Visible = !visible && hadDetails;
            if (visible && page.GetChildCount() == 0) BuildProgramme(page, group, game, reading);
            foreach (var sheet in sheets) sheet.Visible = !visible;
            page.Visible = visible;
            tab.Text = visible ? back : open;
            if (visible) TurnSheet(page);
            tab.GrabFocus();
            _campaignScroll.ScrollVertical = 0;
        };
    }

    private void BuildProgramme(VBoxContainer page, Organization group, Fixture game, GroundReading reading)
    {
        var plan = _simulator.CancelledMatchdayPlanFor(group.Id, game.Id) ?? _simulator.MatchdayPlanFor(group.Id, game.Id);
        var show = _simulator.ChoreographyFor(group.Id, game.Id);
        var away = _simulator.MatchdayVenueFor(group.Id, game.Id) == MatchdayVenue.Away;
        var club = _world.Clubs[group.ClubId];
        var venue = _world.VenueOf(game);
        var home = AtlasCityLabel(club.City);
        var destination = AtlasCityLabel(venue.City);
        var played = game.Result != null;
        var rail = plan?.OptionId is MatchdayPlanCatalog.AwayRail or MatchdayPlanCatalog.InternationalRail;
        _journeyRail = rail && plan.Cancellation == null && !played;
        var caption = MatchDate(game.Date) + "   /   " + CareerUi(away ? "away" : "home");
        var photos = Columns(page, 5);
        var first = WorldPhotograph(photos, "programme-origin", away ? (rail ? "world_station_platform" : "world_station_hall") : "hq_native",
            1, 202, BiographyText("01   /   Gathering", "01   /   Сбор"), home);
        OverviewLabel(first, group.Name, 18, Sheet);
        var gate = WorldPhotograph(photos, "programme-gate", "world_ground_gate", 1.17f, 202, "02   /   " + caption, destination);
        OverviewLabel(gate, venue.Ground, 18, Sheet);
        string title = game.Result is { } result ? $"{result.HomeGoals}–{result.AwayGoals}" :
            BiographyText("Kick-off", "Начало матча");
        var ground = StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(_world.GroundIdOf(game)?.Value));
        var end = WorldPhotograph(photos, "programme-end", "stadium_mountain_ground", 1.3f, 202,
            played ? BiographyText("03   /   Result", "03   /   Итог") : BiographyText("03   /   The stand", "03   /   Трибуна"),
            title, ground);
        OverviewLabel(end, FixtureLabel(game), 18, Sheet);
        var row = Columns(page, 10);
        var left = ColumnBody(row, 1.6f);
        var right = ColumnBody(row, 1);
        var paper = DocumentSurface(left, "document", Sheet);
        GroupColours(right, group, "match-knit", caption);
        if (plan == null && !played)
        {
            PressBand(paper, BiographyText("Compare arrangements", "Сравнение вариантов"));
            var options = _simulator.PreviewMatchdayOptions(group.Id, game.Id);
            var available = options.Where(p => p.UnavailableReason == null).ToArray();
            if (available.Length > 0)
            {
                var min = available.Min(p => p.Option.Cost);
                var max = available.Max(p => p.ProjectedAttendance);
                OverviewLabel(paper, BiographyText($"Lowest cost {Money(min)}   /   Largest forecast {max}",
                    $"От {Money(min)}   /   Наибольшая ожидаемая явка {max}"), 18, Burgundy);
            }
            var head = Columns(paper);
            void Terms(Container line, string order, string price, string count, string balance)
            {
                foreach (var (value, ratio) in new[] { (order, 2.3f), (price, 1f), (count, 1f), (balance, 1.2f) })
                {
                    var cell = OverviewLabel(line, value, 19, line == head ? Burgundy : Ink);
                    if (ratio < 2)
                    {
                        cell.HorizontalAlignment = HorizontalAlignment.Right;
                        cell.AddThemeFontOverride("font", _figureFont);
                    }
                    cell.VerticalAlignment = VerticalAlignment.Center;
                    cell.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                    cell.SizeFlagsStretchRatio = ratio;
                }
            }
            Terms(head, BiographyText("Plan", "Вариант"), BiographyText("Cost", "Цена"),
                BiographyText("Forecast", "Явка"), BiographyText("Cash left", "Остаток"));
            foreach (var q in options)
            {
                Rule(paper, RuleInk, 1);
                Terms(Columns(paper), OptionLabel(q.Option.Id), Money(q.Option.Cost),
                    $"{q.ProjectedAttendance}/{q.EligibleRoster}", Signed(q.BalanceAfter));
                if (q.UnavailableReason != null)
                    OverviewLabel(paper, MatchdayBookingReason(q.UnavailableReason, game, q), 17, Burgundy);
            }
            SeasonLink(paper, BiographyText("Review booking terms", "Перейти к условиям брони"), "programme-options",
                () => OpenMatchday(game.Id, legacy:true));
        }
        else
        {
            EditorialLabel(paper, plan?.Cancellation != null ? BiographyText("Cancelled", "Отменено") :
                played ? BiographyText("From the stand", "С трибуны") : BiographyText("Confirmed", "Подтверждено"), 30, Ink);
            Rule(paper, Burgundy, 2);
            foreach (string line in new[] {reading.Planned, reading.Actual, reading.PeopleText}.Where(s => !string.IsNullOrWhiteSpace(s)))
                OverviewLabel(paper, line, 19, Ink);
            if (plan != null)
            {
                var description = OptionLabel(plan.OptionId) + "   /   " + MatchDate(plan.ConfirmedOn) + "   /   " + Money(plan.Cost);
                SeasonLink(paper, description, "programme-receipt", () => { OpenAccounts("receipts"); FocusPayment(plan.TransactionId); });
                if (plan.Cancellation is { } refund)
                    OverviewLabel(paper, BiographyText($"Refund {Money(refund.Refund)} · Net {Money(plan.Cost - refund.Refund)}",
                        $"Возврат {Money(refund.Refund)} · Расход {Money(plan.Cost - refund.Refund)}"), 19, Burgundy);
            }
        }
        var mark = played ? _simulator.OrganizationPassport(group.Id).Entries.FirstOrDefault(e => e.FixtureId == game.Id) : null;
        if (mark != null)
            VisitStub(right, mark, () => OpenVisit(game.Id), "programme-visit", BiographyText("Open visit album", "Открыть альбом"));
        else
        {
            var slip = DocumentSurface(right, "ticket", Sheet);
            EditorialLabel(slip, played ? BiographyText("No group stamp", "Нет штампа группы") :
                BiographyText("Before the match", "До матча"), 25, Ink);
            OverviewLabel(slip, played ? BiographyText("No attendance is recorded for this group.",
                "За группой не записано посещений этого матча.") : reading.PeopleCount, 18, Ink);
            SeasonLink(slip, Ui("nav-world"), "programme-map", () =>
            {
                ShowWorkspace(Workspace.World);
                ChooseAtlasCity(venue.City, game.Id);
                OpenSeasonCities();
            });
        }
        if (played && _simulator.ChantsOf(group.Id).FirstOrDefault(c => c.FixtureId == game.Id) is { Outcome: { } song } chant)
        {
            OverviewLabel(paper, DescribeChant(chant, song), 19, Ink);
            if (song.CrowdIntensity > 0 && !ChantSoundMuted)
                SeasonLink(paper, BiographyText("Listen in the stand", "Слушать трибуну"), "programme-listen", () => PlayChant(chant));
        }
        if (show is not null)
        {
            var terms = LayoutName(show.LayoutId, show.LayoutLabel) + "   /   " + (show.Outcome is { } actual ?
                ResultLabel(actual.Result) : BiographyText($"Needed {show.MinimumParticipants}", $"Нужно {show.MinimumParticipants}"));
            SeasonLink(right, terms, "programme-display", () => _journeySwitch.ButtonPressed = false);
        }
        var run = DocumentSurface(page, "document", Sheet);
        BoldLabel(run, BiographyText("Next dates", "Дальше по календарю"), 19, Burgundy);
        var dates = MatchdayFixtures(group).Where(f => f.Date > game.Date).Take(3).ToArray();
        var next = Columns(run, 6);
        foreach (var date in dates)
        {
            var city = _world.VenueOf(date).City;
            string line = OverviewDate(date.Date) + "   /   " + AtlasCityLabel(city);
            if (date.Result is { } resultOnDay) line += $"   {resultOnDay.HomeGoals}–{resultOnDay.AwayGoals}";
            var link = SeasonLink(next, line, "programme-next-" + date.Id.Value, () => OpenMatchday(date.Id));
            link.TooltipText = FixtureLabel(date);
        }
        SeasonLink(next, BiographyText("Season book", "Книга сезонов"), "programme-season", () => OpenAccounts("comparison"));
        if (played)
            SeasonLink(right, Ui("nav-room"), "programme-return", () => ShowWorkspace(Workspace.Overview));
    }
}
