using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    // A quotation belongs to this sheet alone. It never writes a booking to the campaign.
    private sealed class AwayForecast
    {
        public MatchdayPlanPreview Current { get; private set; }
        public IReadOnlyList<CharacterId> Order { get; private set; } = Array.Empty<CharacterId>();
        public Control FareBook { get; set; }
        public Action<MatchdayPlanPreview> Changed { get; set; }
        public void Select(MatchdayPlanPreview quote, IReadOnlyList<CharacterId> order)
        {
            Current = quote;
            Order = order;
            Changed?.Invoke(quote);
        }
    }

    private void BindGuestEnd(Container paper, GroundLocator map, AwayForecast forecast,
        Organization group, Fixture fixture)
    {
        var count = SpreadLabel(paper, "", 19, TerracePlanView.Stock);
        count.Name = "travel-ground-estimate";
        var faces = new HFlowContainer { Name = "matchday-ground-sketch", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        paper.AddChild(faces);
        var note = SpreadLabel(paper, "", 18, TerracePlanView.Pencil);
        note.Name = "matchday-ground-people";
        void Preview(MatchdayPlanPreview offer)
        {
            int seats = offer.ProjectedAttendance, total = offer.EligibleRoster;
            var transport = TravelOrStandName(offer.Option.Id) + " · " + Money(offer.Option.Cost);
            count.Text = transport + "   /   " + BiographyText($"Forecast · {seats} of {total}", $"Прогноз · {seats} из {total}");
            count.SetMeta("option", offer.Option.Id);
            map.People = seats;
            map.Expected = total;
            map.PeopleText = BiographyText("Forecast", "Прогноз") + $" · {seats}/{total}";
            map.QueueRedraw();
            ClearChildren(faces);
            foreach (var member in forecast.Order.Take(Math.Min(5, seats))) AddHolderPrint(faces, member);
            var reason = MatchdayBookingReason(offer.UnavailableReason, fixture, offer);
            note.Text = !string.IsNullOrEmpty(reason) ? reason : TravelShortfall(offer);
        }
        forecast.Changed += Preview;
        Preview(forecast.Current);
    }

    // Before departure the dated ticket IS the comparison sheet. Do not print a second
    // ticket alongside it. Confirmed and cancelled bookings still use the filed receipt.
    private VBoxContainer BuildTravelFares(VBoxContainer parent, Organization group, Fixture fixture,
        GroundReading reading, MatchdayPlanPreview[] fares, AwayForecast forecast)
    {
        int eligible = fares[0].EligibleRoster;
        bool paused = fares.All(f => f.UnavailableReason == StandCompact.Blocked);
        var board = Panel(parent, TerraceDesign.FlatStyle(TerraceDesign.Base, TerraceDesign.Rule, 5, 5), 1);
        board.Name = "travel-departure-board";
        board.SetMeta("phase", reading.Phase.ToString());
        board.AddThemeConstantOverride("separation", 6);
        var showRoute = BuildTravelHeading(board, group, fixture, fares);
        var book = DocumentSurface(board, "document", Sheet, 1, 16, 11);
        book.Name = "travel-fare-book";
        forecast.FareBook = book;
        GuestPlaces(book, fixture, group.Id);
        var row = Columns(book, 18);
        var keys = new ButtonGroup();
        var strips = new Dictionary<string, ColorRect>();
        var club = _world.Clubs[group.ClubId];
        var livery = TerraceDesign.ResolveClubTheme(club);
        var selected = fares.Where(q => q.UnavailableReason == null)
            .OrderBy(q => q.Option.Id == LeagueCalendar.PlayoffSeat && q.EligibleRoster > 1)
            .ThenBy(q => q.Option.Cost).FirstOrDefault() ?? fares[0];
        var compact = fares.Length > 3;
        var columns = Columns(row, compact ? 8 : 18);
        columns.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        columns.SizeFlagsStretchRatio = compact ? 2.45f : 2.15f;
        var tear = new Control { CustomMinimumSize = new Vector2(10, 0), MouseFilter = MouseFilterEnum.Ignore };
        row.AddChild(tear);
        tear.Resized += tear.QueueRedraw;
        tear.Draw += () =>
        {
            tear.DrawDashedLine(new Vector2(5, 0), new Vector2(5, tear.Size.Y), RuleInk, 1, 5);
            for (float y = 8; y < tear.Size.Y; y += 22) tear.DrawCircle(new Vector2(5, y), 2, RuleInk);
        };
        var summary = ColumnBody(row);
        summary.Name = "travel-manifest";
        var cashLine = Columns(summary, 8);
        var heading = BoldLabel(cashLine, BiographyText("GROUP CASH", "КАССА ГРУППЫ"), 23, Ink);
        heading.AddThemeFontOverride("font", _displayFont);
        heading.VerticalAlignment = VerticalAlignment.Center;
        heading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var balance = BoldLabel(cashLine, Money(group.Cash), 25, Ink);
        balance.Name = "travel-cash";
        balance.AutowrapMode = TextServer.AutowrapMode.Off;
        balance.AddThemeFontOverride("font", _figureFont);
        Rule(summary, RuleInk, 2);
        var dates = BoldLabel(summary, "", 19, Burgundy);
        dates.Name = "travel-booking-date";
        var detail = BoldLabel(summary, "", 20, Ink);
        detail.Name = "travel-fare-detail";
        if (!paused && fixture.Kind == FootballFixtureKind.Club && fixture.AwayClubId == group.ClubId)
        {
            var schedule = GroupTravelHours.For(_world, group.ClubId, fixture);
            var hours = schedule?.TotalHours() ?? PersonalAwayDay.Hours(AwayDayChoice.WithGroup);
            var legend = BiographyText($"Personal commitment · {hours} h", $"Личная заявка · {hours} ч");
            if (schedule != null && (schedule.Outward > 0 || schedule.Return > 0))
                legend += "   /   " + string.Join(" · ", schedule.Stages(fixture.Date)
                    .Select(stage => OverviewDate(stage.Day) + " " + CareerUi("hours-short", stage.Hours)));
            var reminder = OverviewLabel(summary, legend, 17, Ink);
            reminder.Name = "travel-personal-hours";
            reminder.SetMeta("hours", hours);
            reminder.AccessibilityDescription = reminder.TooltipText = BiographyText(
                "Time reserved only if you sign up in your career. Average share divides the group fare by projected travellers. It is not a personal charge.",
                "Время займёт только личная заявка в карьере. Средняя доля — цена для группы, делённая на число ожидаемых участников. Личные деньги не списываются.");
            reminder.MouseFilter = MouseFilterEnum.Pass;
        }
        var names = OverviewLabel(summary, "", 18, Ink);
        names.Name = "travel-party-forecast";
        var note = OverviewLabel(summary, "", 18, Burgundy);
        note.Name = "travel-fare-warning";
        var review = AddButton(summary, string.Empty,
            () => FocusBookingTerms(selected.Option.Id));
        review.Name = "travel-focus-fare";
        review.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        review.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        review.ThemeTypeVariation = TerraceDesign.PaperLink;
        // The default cheapest forecast is never consent. Show a separate dated
        // charge only after the player selects a valid column. Keep full terms
        // reachable, including their original keyboard and payment route.
        var charges = new Dictionary<string, Button>();
        foreach (var fare in fares.Where(item => item.UnavailableReason == null))
        {
            var pay = AddMatchdayBookingButton(summary, fixture, fare, "travel-pay");
            if (fare.Option.Id == LeagueCalendar.PlayoffSeat || fares.Length == 2 && fare.Option.Id is LeagueCalendar.LocalBus or MatchdayPlanCatalog.AwayRail or MatchdayPlanCatalog.AwayCharter)
            {
                pay.AccessibilityName = pay.Text;
                pay.Text = Ui("matchday-book-dated", Money(fare.Option.Cost), TravelOrStandName(fare.Option.Id), MatchDate(fixture.Date));
            }
            pay.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            pay.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            pay.Visible = false;
            charges.Add(fare.Option.Id, pay);
        }
        // A large party must not push the fare warning and the review action off the page.
        if (paused && _world.Compact(group.Id) != null)
            RoomLink(summary, BiographyText("Council minutes","Протокол совета"),OpenStandMinutes)
                .Name = "travel-read-compact";
        if (!paused && eligible > 4)
        {
            var more = RosterSwitch(summary, "travel-roster", BiographyText($"Group list ({eligible})",
                $"Состав группы ({eligible})"), true);
            summary.MoveChild(names, -1);
            names.Visible = false;
            more.Toggled += open => names.Visible = open;
        }
        void Choose(MatchdayPlanPreview quote, bool explicitChoice = false)
        {
            selected = quote;
            foreach (var (id, pay) in charges) pay.Visible = explicitChoice && id == quote.Option.Id;
            showRoute(quote);
            var roster = _simulator.PreviewAwayParty(group.Id, fixture.Id, quote);
            forecast.Select(quote, roster);
            var vehicle = TravelOrStandName(quote.Option.Id);
            review.Text = BiographyText($"Review {vehicle.ToLower(UiCulture)}", $"Проверить {vehicle.ToLower(UiCulture)}")
                + "   ·   " + Money(quote.Option.Cost);
            review.TooltipText = BiographyText("Review terms. Payment requires confirmation.",
                "Откроются условия. Для оплаты нужно подтверждение.");
            review.AccessibilityName = review.Text;
            book.SetMeta("option", quote.Option.Id);
            foreach (var (id, stripe) in strips) stripe.Color = id == quote.Option.Id ? livery.Palette.Deep : RuleInk;
            var count = quote.ProjectedAttendance;
            var deadline = fixture.Date.AddDays(-quote.BookingDays);
            dates.Text = paused ? BiographyText("Group travel on hold","Выезды на паузе")
                : (deadline < _world.CurrentDate ? BiographyText("Closed ", "Закрыта ")
                : BiographyText("Book through ", "Бронь по ")) + MatchDate(deadline) + "   /   " + ProductionBalance(quote.BalanceAfter);
            detail.Visible = !paused;
            detail.Text = paused ? string.Empty : TravelShortfall(quote);
            detail.SetMeta("transport_gap", quote.WithoutTransport);
            detail.SetMeta("ticket_gap", quote.WaitingForTicket);
            detail.SetMeta("staff_gap", quote.Unconfirmed);
            if (CombinedTravel.FromReceipt(quote.Option.Id, quote.Option.Capacity) is { } units)
                detail.Text += "\n" + TravelAllocation(units);
            names.Text = TravelNames(roster.Take(count), roster.Skip(count), true);
            if (paused || eligible <= 4) names.Visible = !paused && names.Text.Length > 0;
            var limitation = MatchdayBookingReason(quote.UnavailableReason, fixture, quote);
            var simpler = fares.Where(q => q.UnavailableReason == null && q.ProjectedAttendance == count && q.Option.Cost < quote.Option.Cost)
                .OrderBy(q => q.Option.Cost).FirstOrDefault();
            note.Text = limitation ?? (quote.Option.Id == RailPair.Id
                ? BiographyText("Two places only. You give up the queue for a third.",
                    "Едут двое. На третье место в очередь не встать.")
                : quote.Option.Id == MatchdayPlanCatalog.AwayRail && quote.GuestLimit == 2 && quote.EligibleRoster > 2
                ? BiographyText("Two tickets now. The third stays on the waiting list with no guarantee of entry.",
                    "Два билета сразу. Третий в очереди без гарантии входа.")
                : quote.Option.Id == LeagueCalendar.PlayoffSeat
                ? BiographyText("Only one travels. The group cannot add more places later.",
                    "Едет один человек. Докупить места для группы потом нельзя.")
                : simpler != null
                ? BiographyText($"Save {Money(quote.Option.Cost - simpler.Option.Cost)} with {OptionLabel(simpler.Option.Id)} for the same forecast.",
                    $"{OptionLabel(simpler.Option.Id)} дешевле на {Money(quote.Option.Cost - simpler.Option.Cost)} при той же явке по прогнозу.")
                : string.Empty);
            note.Visible = !string.IsNullOrEmpty(note.Text);
            review.Visible = quote.UnavailableReason == null;
        }
        var differentDeadlines = fares.Any(f => f.BookingDays != fares[0].BookingDays);
        foreach (var fare in fares)
        {
            if (columns.GetChildCount() != 0)
                columns.AddChild(new ColorRect { CustomMinimumSize = new Vector2(1, 0), Color = RuleInk,
                    MouseFilter = MouseFilterEnum.Ignore });
            var column = ColumnBody(columns);
            var option = fare.Option;
            var key = AddButton(column, fares.Length <= 2 ? OptionLabel(option.Id) : option.Id switch
            {
                LeagueCalendar.PlayoffSeat => BiographyText("One seat", "Одно место"),
                LeagueCalendar.LocalBus => BiographyText("Bus", "Рейсовый"),
                MatchdayPlanCatalog.AwayRail => BiographyText("Train", "Поезд"),
                RailPair.Id => OptionLabel(option.Id),
                MatchdayPlanCatalog.AwayCharter => BiographyText("Minibus", "Микроавтобус"),
                MatchdayPlanCatalog.InternationalRail => BiographyText("Intl. train", "Поезд"),
                MatchdayPlanCatalog.InternationalCoach => BiographyText("Intl. coach", "Автобус"),
                CombinedTravel.Domestic or CombinedTravel.International => BiographyText("Combined", "Сборный"),
                _ => OptionLabel(option.Id)
            }, () => Choose(fare, true));
            if (fares.Length > 2) key.CustomMinimumSize = new Vector2(0, 76);
            key.Name = "travel-preview-" + option.Id;
            key.ButtonGroup = keys;
            key.ToggleMode = true;
            key.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            key.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            key.AccessibilityName = TravelContract(option.Id, option.Capacity) + "   /   " + Money(option.Cost);
            key.TooltipText = key.AccessibilityName + "\n" + BiographyText("Compare route and forecast. No payment.", "Сравнить условия и прогноз без оплаты.");
            key.SetPressedNoSignal(fare == selected);
            key.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
            key.AddThemeFontSizeOverride("font_size", 25);
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
            {
                bool down = state is "pressed" or "hover_pressed";
                bool hovered = state is "hover" or "hover_pressed";
                var colour = down ? livery.Palette.Deep : hovered ? TerraceDesign.PanelPressed : TerraceDesign.Panel;
                var style = TerraceDesign.FlatStyle(colour, hovered ? TerraceDesign.Focus : Ink, 8, 6, hovered ? 2 : 1);
                style.ContentMarginLeft = 51;
                TerracePresentation.UseStyle(key, state, style);
                key.AddThemeColorOverride(state == "normal" ? "font_color" : "font_" + state + "_color",
                    down ? livery.TextOnDeep : TerraceDesign.Text);
            }
            var rail = option.Id is MatchdayPlanCatalog.AwayRail or RailPair.Id or MatchdayPlanCatalog.InternationalRail;
            var allocation = CombinedTravel.FromReceipt(option.Id, option.Capacity);
            key.Draw += () =>
            {
                var ink = key.ButtonPressed ? livery.TextOnDeep : TerraceDesign.Text;
                if (allocation == null) DrawTravelMark(key, rail, ink);
                else
                {
                    DrawTravelMark(key, false, ink, -16);
                    DrawTravelMark(key, allocation.RailSeats > 0, ink, 16);
                }
            };
            var stripe = new ColorRect { CustomMinimumSize = new Vector2(0, 4), MouseFilter = MouseFilterEnum.Ignore };
            column.AddChild(stripe);
            strips.Add(option.Id, stripe);
            void Figure(string caption, string value, string field, bool large = false)
            {
                var line = Columns(column, compact ? 5 : 10);
                var legend = OverviewLabel(line, caption, compact ? 17 : 19, Ink);
                legend.VerticalAlignment = VerticalAlignment.Center;
                legend.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                var figure = BoldLabel(line, value, large ? 42 : compact ? 19 : 21, large || fare.BalanceAfter < 0 && field == "balance" ? Burgundy : Ink);
                figure.Name = "travel-" + field + "-" + option.Id;
                figure.AutowrapMode = TextServer.AutowrapMode.Off;
                figure.AddThemeFontOverride("font", large ? TerraceDesign.BoldCondensed(_displayFont) : _figureFont);
                figure.VerticalAlignment = VerticalAlignment.Center;
            }
            if (paused)
            {
                Figure(BiographyText("Guide fare", "Ориентир"), Money(option.Cost), "price", true);
                Figure(BiographyText("Seat limit", "Мест"), option.Capacity?.ToString(UiCulture) ?? BiographyText("No limit", "Без лимита"), "seats");
                continue;
            }
            Figure(BiographyText("Group fare", "За группу"), Money(option.Cost), "price", true);
            Figure(compact ? BiographyText("Share", "Доля") : BiographyText("Average share", "В среднем"), fare.ProjectedAttendance > 0
                ? "≈ " + Money(decimal.Round(option.Cost / fare.ProjectedAttendance, 2)) : "—", "unit");
            Figure(fare.BalanceAfter < 0 ? BiographyText("Short", "Не хватает") : BiographyText("Cash left", "Останется"),
                Money(Math.Abs(fare.BalanceAfter)), "balance");
            Rule(column, RuleInk, 1);
            Figure(compact ? BiographyText("Party", "Едут") : BiographyText("Expected", "По прогнозу"), $"{fare.ProjectedAttendance} / {fare.EligibleRoster}", "count");
            Figure(BiographyText("Seat limit", "Мест"), option.Capacity?.ToString(UiCulture) ?? BiographyText("No limit", "Без лимита"), "seats");
            if (option.Id is MatchdayPlanCatalog.AwayFleet or MatchdayPlanCatalog.InternationalFleet)
                Figure(BiographyText("Coaches", "Автобусы"), $"{option.Capacity / MatchdayPlanCatalog.CoachSeats} × {MatchdayPlanCatalog.CoachSeats}", "fleet");
            else if (allocation is { } package)
                Figure(BiographyText("Split", "Блоки"), TravelAllocation(package, true), "blocks");
            if (differentDeadlines)
                Figure(BiographyText("Book through", "Бронь по"), OverviewDate(fixture.Date.AddDays(-fare.BookingDays)), "deadline");
            if (fare.UnavailableReason != null)
                BoldLabel(column, BiographyText("Unavailable", "Недоступно"), 17, Burgundy).TooltipText =
                    MatchdayBookingReason(fare.UnavailableReason, fixture, fare);
        }
        Choose(selected);
        var links = new HFlowContainer { Name = "travel-file-links" };
        links.AddThemeConstantOverride("h_separation", 28);
        board.AddChild(links);
        if (!paused && fares.Any(f => fixture.Date.AddDays(-f.BookingDays) >= _world.CurrentDate))
            RoomLink(links, Ui("matchday-compare"), () => OpenRoomFor(fixture.Id)).Name = "ticket-compare";
        RoomLink(links, Ui("matchday-bookings-link"), FocusLegacyMatchday).TooltipText = Ui("matchday-bookings-tip");
        if (_simulator.InternationalProgramsOf(group.Id).FirstOrDefault(x => x.FixtureId == fixture.Id) is { } exchange)
        {
            if (exchange.OrganizerId == group.Id && _simulator.ExchangeStatement(group.Id,fixture.Id) is {} bill)
            {
                var line=Ui("matchday-exchange-arrangement")+"   "+MatchDate(exchange.AgreedOn);
                if (bill.Entry>0 || bill.Room>0)
                {
                    line+=" · "+Money(bill.Agreement);
                    if (bill.Entry>0) line+=BiographyText(" + shield "," + суперкубок ")+Money(bill.Entry);
                    if (bill.Room>0) line+=BiographyText(" + room "," + зал ")+Money(bill.Room);
                }
                OverviewLabel(links,line,18,TerraceDesign.Text).AutowrapMode=TextServer.AutowrapMode.Off;
                var paid = BoldLabel(links, Money(bill.Net), 20, TerraceDesign.Focus);
                paid.AutowrapMode = TextServer.AutowrapMode.Off;
                paid.Name = "matchday-net-paid";
            }
            if (ExchangeCounterpart(group.Id, exchange) is { } partner)
                RoomLink(links, Ui("matchday-partner-link", OrganizationName(partner)), () => OpenRelationshipsFor(partner))
                    .Name = "matchday-open-partner";
        }
        if (_world.StadiumIdentificationOn(fixture) != null)
        {
            var without = group.Members.Where(entry => WorldState.IsCurrentMember(entry.Value)).Select(entry => entry.Key)
                .Where(id => _world.RequiresIdentification(fixture, id)).ToList();
            OverviewLabel(board, Ui("matchday-fan-id") + (without.Count == 0 ? Ui("matchday-id-held")
                : BiographyText($"Without one: {Names(without)}.", $"Без Fan ID: {Names(without)}.")), 18, TerraceDesign.Text);
        }
        BuildEarlierAwayVisits(board, group, fixture);
        return board;
    }

    // Two single-ink transport signs. Drawing on the selector keeps the entire face clickable.
    private static void DrawTravelMark(Button key, bool rail, Color ink, float offset = 0)
    {
        var at = new Vector2(26, Mathf.Round(key.Size.Y * .5f) + offset);
        void Stroke(float x, float y, float toX, float toY) =>
            key.DrawLine(at + new Vector2(x, y), at + new Vector2(toX, toY), ink, 2, true);
        if (rail)
        {
            key.DrawRect(new Rect2(at + new Vector2(-10, -13), new Vector2(20, 20)), ink, false, 2);
            Stroke(-10, -1, 10, -1);
            Stroke(0, -13, 0, -1);
            foreach (var side in new[] { -1, 1 })
            {
                key.DrawCircle(at + new Vector2(side * 6, 3), 1.65f, ink);
                Stroke(side * 6, 7, side * 12, 14);
            }
            Stroke(-9, 11, 9, 11);
        }
        else
        {
            Stroke(-15, -9, 11, -9);
            Stroke(11, -9, 15, 0);
            Stroke(15, 0, 15, 6);
            Stroke(15, 6, -15, 6);
            Stroke(-15, 6, -15, -9);
            Stroke(-15, 0, 15, 0);
            for (var x = -8; x <= 6; x += 7) Stroke(x, -9, x, 0);
            key.DrawCircle(at + new Vector2(-9, 8), 3.2f, ink);
            key.DrawCircle(at + new Vector2(9, 8), 3.2f, ink);
        }
    }

    private string JourneyLegend(RegionalAwayJourney journey)
    {
        var path = AtlasCityLabel(journey.Origin) + " → " + AtlasCityLabel(journey.Destination);
        return path + "   /   " + BiographyText($"{journey.Kilometres} km · {TravelDuration(journey.Minutes)} each way",
            $"{journey.Kilometres} км · {TravelDuration(journey.Minutes)} в одну сторону");
    }

    // Only the architectural study used by the game plan may stand in for
    // an unassigned venue. It is never a photograph of an actual away day.
    private (Texture2D Print, string Label, string Key) TravelStudy(Fixture fixture)
    {
        if (StadiumPlan.At(_world, _world.GroundIdOf(fixture)) is { } plan &&
            StandSectionProof.CameraFor(plan) is { EmptyBank: true } view &&
            StandSectionProof.GroundPhoto(view) is { } image)
            return (image, BiographyText($"STUDY  /  TIERS {plan.Decks}", $"ЭСКИЗ  /  ЯРУСОВ {plan.Decks}"), view.Key);
        return (null, BiographyText("ARRIVAL", "ПРИБЫТИЕ"), "");
    }

    private Action<MatchdayPlanPreview> BuildTravelHeading(VBoxContainer board, Organization group, Fixture fixture, MatchdayPlanPreview[] fares)
    {
        var venue = _world.VenueOf(fixture);
        var journey = _simulator.RegionalJourneyFor(group.Id, fixture.Id);
        var club = _world.Clubs[group.ClubId];
        var header = Columns(board, 4);
        header.Name = "fixture-poster";
        var photos = Columns(header, 3);
        photos.Name = "travel-contact-sheet";
        photos.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        photos.SizeFlagsStretchRatio = 3.35f;
        Control departure = null;
        Label departureCaption = null;
        var study = TravelStudy(fixture);
        var coach = CoachPrint();
        var station = TerraceKitArt.Photo("world_station_platform") ?? TerraceKitArt.Photo("world_station_hall");
        Texture2D departurePhoto = null;
        bool byTrain = true;
        void City(string name, string city, string legend, Texture2D photo, FootballClub team, bool origin)
        {
            var mount = Panel(photos, TerraceDesign.FlatStyle(TerraceDesign.Base, Ink, 15, 11), 1f);
            var frame = mount.GetParent<PanelContainer>();
            frame.Name = origin ? "travel-dispatch-print" : "travel-arrival-print";
            frame.CustomMinimumSize = new Vector2(0, 119);
            if (origin)
            {
                departure = frame;
                frame.ClipContents = true;
                frame.Resized += frame.QueueRedraw;
                frame.Draw += () =>
                {
                    if (departurePhoto == null)
                        DrawWorldLinocut(frame, byTrain ? "world_station_hall" : "world_ground_gate");
                    else
                        DrawBleed(frame, departurePhoto, new Rect2(Vector2.Zero, frame.Size), 1f);
                    frame.DrawRect(new Rect2(Vector2.Zero, frame.Size), new Color("0d0f15a0"));
                };
            }
            else if (photo != null) PrintPhoto(frame, photo, .46f, .46f);
            else
            {
                frame.ClipContents = true;
                frame.Resized += frame.QueueRedraw;
                frame.Draw += () =>
                {
                    DrawWorldLinocut(frame, origin ? "world_station_hall" : "world_ground_gate");
                    frame.DrawRect(new Rect2(Vector2.Zero, frame.Size), new Color("10131699"));
                };
            }
            mount.AddThemeConstantOverride("separation", 6);
            mount.Alignment = BoxContainer.AlignmentMode.End;
            var line = Columns(mount, 12);
            line.Name = origin ? "travel-itinerary" : "travel-grounds";
            if (team != null) ClubPrint(line, team, 59);
            var block = ColumnBody(line);
            block.AddThemeConstantOverride("separation", 0);
            var tag = BoldLabel(block, legend, 16, new Color("ffdb9a"));
            tag.AddThemeFontOverride("font", _figureFont);
            if (origin) departureCaption = tag;
            else
            {
                tag.Name = "travel-study-legend";
                frame.SetMeta("arrival_plate", study.Key);
            }
            var title = BoldLabel(block, AtlasCityLabel(city).ToUpper(UiCulture), 36, Sheet);
            title.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
            title.AddThemeColorOverride("font_shadow_color", Ink);
            title.AddThemeConstantOverride("shadow_offset_y", 2);
            if (origin)
            {
                var route = new Control { CustomMinimumSize = new Vector2(70, 24),
                    SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
                line.AddChild(route);
                route.Draw += () =>
                {
                    var gold = new Color("ffdb9a");
                    route.DrawCircle(new Vector2(6, 12), 4, gold);
                    route.DrawDashedLine(new Vector2(12, 12), new Vector2(60, 12), gold, 2, 6);
                    route.DrawLine(new Vector2(53, 4), new Vector2(65, 12), gold, 2, true);
                    route.DrawLine(new Vector2(53, 20), new Vector2(65, 12), gold, 2, true);
                };
            }
            var text = BoldLabel(mount, name, 19, Sheet);
            text.Name = origin ? "matchday-ticket-title" : "matchday-ground-name";
        }
        City(FixtureLabel(fixture), journey?.Origin ?? club.City, BiographyText("DEPARTURE", "ОТПРАВЛЕНИЕ"),
            null, club, true);
        _world.Clubs.TryGetValue(fixture.HomeClubId, out var host);
        City(GroundName(fixture), journey?.Destination ?? venue.City, study.Label,
            study.Print, fixture.Kind == FootballFixtureKind.NationalFriendly ? null : host, false);
        var stub = DocumentSurface(header, "ticket", new Color("dbceb4"), 1, 16, 8);
        stub.GetParent<PanelContainer>().Name = "matchday-ticket-paper";
        stub.AddThemeConstantOverride("separation", 2);
        var heading = BoldLabel(stub, BiographyText("VISITING END", "ГОСТЕВОЙ СЕКТОР"), 16, Burgundy);
        heading.Name = "matchday-ground-allocation";
        var date = BoldLabel(stub, MatchDate(fixture.Date), 31, Ink);
        date.Name = "matchday-fixture-date";
        date.SetMeta("fixture_date", fixture.Date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        date.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        var closed = fixture.Date.AddDays(-fares.Min(q => q.BookingDays)) < _world.CurrentDate;
        Rule(stub, Burgundy, 1);
        var band = Columns(stub, 6);
        band.Name = "matchday-ticket-status";
        var state = BoldLabel(band, closed ? BiographyText("BOOKING CLOSED", "БРОНЬ ЗАКРЫТА")
            : BiographyText("NOT BOOKED", "БЕЗ БРОНИ"), 17, Burgundy);
        state.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        state.Name = "travel-manifest-state";
        var weave = new Control { Name = "ticket-woven-binding", CustomMinimumSize = new Vector2(0, 8), MouseFilter = MouseFilterEnum.Ignore };
        board.AddChild(weave);
        weave.Resized += weave.QueueRedraw;
        weave.Draw += () =>
        {
            var width = weave.Size.X;
            if (host == null || fixture.Kind == FootballFixtureKind.NationalFriendly)
            {
                DrawClubBinding(weave, club, new Rect2(Vector2.Zero, weave.Size));
                return;
            }
            var edge = photos.GetChild<Control>(0).Size.X;
            DrawClubBinding(weave, club, new Rect2(0, 0, edge, weave.Size.Y));
            DrawClubBinding(weave, host, new Rect2(edge + 3, 0, width - edge - 3, weave.Size.Y));
        };
        if (journey is not null)
        {
            OverviewLabel(board, JourneyLegend(journey), 18, TerraceDesign.Text).Name = "serrandia-journey";
        }
        return quote =>
        {
            byTrain = quote.Option.Id is MatchdayPlanCatalog.AwayRail or RailPair.Id or MatchdayPlanCatalog.InternationalRail;
            departurePhoto = byTrain ? station : coach;
            departureCaption.Text = BiographyText("FROM", "ОТПРАВЛЕНИЕ") + "   /   "
                + TravelOrStandName(quote.Option.Id).ToUpper(UiCulture);
            departure.SetMeta("transport", quote.Option.Id);
            departure.QueueRedraw();
        };
    }

    // Only the night coach photograph from the supplied plate, without its UI.
    private static Texture2D CoachPrint() => TerraceKitArt.Crop("ref16", new Rect2(903, 735, 181, 162));

    private string TravelContract(string id, int? seats) => CombinedTravel.FromReceipt(id, seats) is { } package
        ? TravelAllocation(package) : OptionLabel(id);

    private string TravelAllocation(CombinedTravel package, bool compact = false)
    {
        var parts = new List<string>();
        if (package.Coaches > 0)
            parts.Add((compact ? "" : BiographyText("Coach ", "Автобус ")) + $"{package.Coaches}×{CombinedTravel.CoachSeats}");
        if (package.SmallCharter)
            parts.Add((compact ? "" : BiographyText("Minibus ", "Микроавтобус ")) + CombinedTravel.SmallSeats);
        if (package.RailSeats > 0)
            parts.Add((compact ? "" : BiographyText("Rail ", "Поезд ")) + package.RailSeats);
        return string.Join(compact ? "+" : " + ", parts.Select(piece => piece.Replace(' ', '\u00A0')));
    }

    private string TravelDuration(int minutes) => TerracePresentation.TravelDuration(minutes,_russian);

    private string TravelOrStandName(string optionId) => optionId switch
    {
        LeagueCalendar.PlayoffSeat => BiographyText("1 bus seat", "1 место"),
        LeagueCalendar.LocalBus => BiographyText("Local bus", "Рейсовый автобус"),
        RailPair.Id => OptionLabel(optionId),
        MatchdayPlanCatalog.AwayRail or MatchdayPlanCatalog.InternationalRail => BiographyText("Train", "Поезд"),
        CombinedTravel.Domestic or CombinedTravel.International => BiographyText("Combined fare", "Сборный тариф"),
        MatchdayPlanCatalog.AwayCharter or MatchdayPlanCatalog.InternationalCoach or MatchdayPlanCatalog.AwayFleet or MatchdayPlanCatalog.InternationalFleet => BiographyText("Coach", "Автобус"),
        MatchdayPlanCatalog.HomeBanner => BiographyText("Banner", "Баннер"),
        MatchdayPlanCatalog.NationalStand => BiographyText("Stand", "Сектор"),
        _ => OptionLabel(optionId)
    };

    private string TravelShortfall(MatchdayPlanPreview offer)
    {
        if (offer.EligibleRoster == 0)
            return BiographyText("No eligible passengers","Нет участников с допуском");
        var lines = new List<string>(3);
        if (offer.WithoutTransport > 0) lines.Add(BiographyText(
            $"Without seats · {offer.WithoutTransport}", $"Без мест · {offer.WithoutTransport}"));
        if (offer.WaitingForTicket > 0) lines.Add(BiographyText(
            $"Guest tickets · {offer.GuestLimit} · waiting {offer.WaitingForTicket}",
            $"Гостевых билетов · {offer.GuestLimit} · в очереди {offer.WaitingForTicket}"));
        if (offer.Unconfirmed > 0) lines.Add(BiographyText(
            $"Unconfirmed · {offer.Unconfirmed} · Council → Membership",
            $"Не подтверждено · {offer.Unconfirmed} · Совет → Состав"));
        return lines.Count == 0 ? BiographyText("Seats for everyone", "Мест хватит всем") : string.Join("   /   ", lines);
    }

    private string TravelNames(IEnumerable<CharacterId> attending, IEnumerable<CharacterId> absent, bool estimate)
    {
        var first = string.Join(", ", attending.Select(CharacterName));
        var rest = string.Join(", ", absent.Select(CharacterName));
        var text = first.Length == 0 ? "" : (estimate ? BiographyText("Expected today · ", "По текущему составу · ")
            : BiographyText("Travelled · ", "Поехали · ")) + first;
        if (rest.Length > 0)
            text += (text.Length == 0 ? "" : "\n") + (estimate
                ? BiographyText("Outside the list · ", "Вне списка · ")
                : BiographyText("Stayed home · ", "Остались дома · ")) + rest;
        return text;
    }

    private void BuildTravelParty(Container sheet, Organization group, Fixture fixture, MatchdayPlan booking)
    {
        if (fixture.Result != null && booking.Outcome == null) return;
        var actual = booking.Outcome;
        var people = actual?.Attendees ?? _simulator.ProjectedMatchdayMembers(group.Id, fixture.Id);
        var held = Math.Min(people.Count, booking.Capacity ?? people.Count);
        var size = actual?.Attendance ?? Math.Min(held, _simulator.TravelCapacity(group.Id, fixture.Id));
        var text = TravelNames(people.Take(size), actual != null ? actual.LeftBehind : people.Skip(size), actual == null);
        if (text.Length == 0) return;
        if (actual == null && size < held)
            text += BiographyText($"\nPassenger list · {size} of {held} eligible travellers. Review the list in Council.",
                $"\nВ списке выезда — {size} из {held} участников. Список можно изменить в совете.");
        var party = Columns(sheet, 10);
        var faces = new HBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        party.AddChild(faces);
        foreach (var id in people.Take(Math.Min(3, size))) AddHolderPrint(faces, id);
        var label = OverviewLabel(party, text, 19, TerraceDesign.Text);
        label.Name = "travel-party";
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        label.VerticalAlignment = VerticalAlignment.Center;
    }

    // Match terms are always expressed by real controls. The kit print supplies only the surrounding place.
    private void BuildAwayDepartureBoard(VBoxContainer parent, Organization group, Fixture fixture, GroundReading reading)
    {
        var booking = _simulator.CancelledMatchdayPlanFor(group.Id, fixture.Id) ?? _simulator.MatchdayPlanFor(group.Id, fixture.Id);
        var cancelled = booking?.Cancellation;
        var rail = booking?.OptionId is MatchdayPlanCatalog.AwayRail or RailPair.Id or MatchdayPlanCatalog.InternationalRail;
        var key = cancelled is not null ? "world_station_hall"
            : fixture.Result is not null || booking is not null && !rail ? "world_ground_gate"
            : booking is not null ? "world_station_platform" : "world_station_hall";
        var sheet = Panel(parent, (StyleBox)TerraceKitArt.Skin("panel_inset", 10) ?? PlanSpreadStyle(), 1);
        sheet.GetParent<PanelContainer>().SizeFlagsVertical = SizeFlags.ExpandFill;
        sheet.Name = "travel-departure-board";
        sheet.SetMeta("phase", reading.Phase.ToString());
        var cities = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        cities.AddThemeConstantOverride("separation", 13);
        sheet.AddChild(cities);
        void Stop(string heading, string city)
        {
            var stop = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            cities.AddChild(stop);
            var label = BoldLabel(stop, heading, 16, TerracePlanView.Pencil);
            label.AddThemeFontOverride("font", _figureFont);
            var station = EditorialLabel(stop, city.ToUpper(UiCulture), 34, TerracePlanView.Stock);
            station.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        }
        var journey = _simulator.RegionalJourneyFor(group.Id, fixture.Id);
        ClubPrint(cities, _world.Clubs[group.ClubId], 53);
        Stop(BiographyText("GROUP BASE", "ГОРОД ГРУППЫ"), AtlasCityLabel(journey?.Origin ?? _world.Clubs[group.ClubId].City));
        var railLine = new Control { Name = "travel-itinerary", CustomMinimumSize = new Vector2(102, 30),
            SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        cities.AddChild(railLine);
        railLine.Draw += () =>
        {
            var route = cancelled == null ? new Color("e6c287") : new Color("dd8478");
            var start = new Vector2(8, 15);
            var end = new Vector2(railLine.Size.X - 8, 15);
            if (booking == null || cancelled != null) railLine.DrawDashedLine(start,end,route,2,6);
            else railLine.DrawLine(start,end,route,2);
            railLine.DrawCircle(start, 5, route);
            railLine.DrawCircle(end, 5, route, false, 2);
            railLine.DrawPolyline(new[] { new Vector2(47,9), new Vector2(55,15), new Vector2(47,21) }, route, 2);
        };
        Stop(BiographyText("AWAY GROUND", "ГОРОД МАТЧА"), AtlasCityLabel(journey?.Destination ?? _world.VenueOf(fixture).City));

        if (fixture.Kind != FootballFixtureKind.NationalFriendly && _world.Clubs.TryGetValue(fixture.HomeClubId, out var host))
            ClubPrint(cities, host.Id == group.ClubId ? _world.Clubs[fixture.AwayClubId] : host, 53);
        var road = booking == null ? CityJourneyRegistry.RegularBus(_world,group.ClubId,fixture) : !rail && cancelled == null;
        var photograph = road ? CoachPrint() ?? TerraceKitArt.Photo("world_ground_gate") : null;
        photograph ??= TerraceKitArt.Photo(key);
        if (photograph is not null)
        {
            var contact = new HBoxContainer { Name = "travel-contact-sheet", SizeFlagsVertical = SizeFlags.ExpandFill };
            contact.AddThemeConstantOverride("separation", 5);
            sheet.AddChild(contact);
            contact.AddChild(new TextureRect { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.4f, Name = "travel-dispatch-print", Texture = photograph,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                CustomMinimumSize = new Vector2(0, 213), MouseFilter = MouseFilterEnum.Pass,
                SelfModulate = cancelled is null ? Colors.White : new Color(.73f, .75f, .74f),
                TooltipText = BiographyText("Away travel illustration", "Иллюстрация к выезду") });
            void Caption(Control frame, string caption)
            {
                var label = new Label { Text = caption, MouseFilter = MouseFilterEnum.Ignore, ClipText = true,
                    TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, VerticalAlignment = VerticalAlignment.Center };
                frame.AddChild(label);
                label.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
                label.OffsetTop = -40;
                label.AddThemeFontOverride("font", _displayFont);
                label.AddThemeFontSizeOverride("font_size", 21);
                label.AddThemeColorOverride("font_color", Sheet);
                TerracePresentation.UseStyle(label, "normal", TerraceDesign.FlatStyle(new Color("101316d9"), Ink, 12, 3, 0));
            }
            var stamp = cancelled != null ? BiographyText("CANCELLED", "ОТМЕНА")
                : booking == null ? BiographyText("NO BOOKING", "БЕЗ БРОНИ")
                : TravelOrStandName(booking.OptionId).ToUpper(UiCulture) + "  ·  " + Money(booking.Cost)
                    + "   /   " + MatchDate(booking.ConfirmedOn);
            Caption(contact.GetChild<Control>(0), stamp);
            var study = TravelStudy(fixture);
            if (study.Print is { } ground)
            {
                var plate = TerraceKitArt.Plate(ground, "travel-arrival-print", 213);
                plate.SetMeta("arrival_plate", study.Key);
                plate.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
                plate.AccessibilityName = study.Label + " · " + GroundName(fixture);
                contact.AddChild(plate);
                if (fixture.Kind != FootballFixtureKind.NationalFriendly && _world.Clubs.TryGetValue(fixture.HomeClubId, out var home))
                {
                    var binding = new Control { MouseFilter = MouseFilterEnum.Ignore };
                    plate.AddChild(binding);
                    binding.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
                    binding.OffsetBottom = 8;
                    binding.Resized += binding.QueueRedraw;
                    binding.Draw += () => DrawClubBinding(binding, home, new Rect2(Vector2.Zero, binding.Size));
                }
                Caption(plate, BiographyText("Study", "Эскиз") + "   /   " + fixture.Date.ToString("dd.MM", UiCulture)
                    + "   /   " + GroundName(fixture));
            }
        }
        else
        {
            var print = new Control { Name = "travel-contact-sheet", SizeFlagsVertical = SizeFlags.ExpandFill,
                MouseFilter = MouseFilterEnum.Ignore, ClipContents = true, CustomMinimumSize = new Vector2(0, 175) };
            sheet.AddChild(print);
            print.Resized += print.QueueRedraw;
            print.Draw += () => DrawWorldLinocut(print, key);
        }
        string entry;
        if (cancelled is not null)
        {
            entry = BiographyText($"WITHDRAWN · {MatchDate(cancelled.CancelledOn)} · {Money(cancelled.Refund)} returned",
                $"БРОНЬ СНЯТА · {MatchDate(cancelled.CancelledOn)} · возвращено {Money(cancelled.Refund)}");
        }
        else if (booking?.Outcome is { } actual)
            entry = BiographyText($"ARRIVALS · {actual.Attendance} of {actual.EligibleRoster} · {MatchDate(fixture.Date)}",
                $"НА МАТЧЕ · {actual.Attendance} из {actual.EligibleRoster} · {MatchDate(fixture.Date)}");
        else if (booking is not null)
            entry = booking.Capacity is { } seats
                ? _simulator.GuestTickets(fixture.Id, group.Id) != null
                    ? BiographyText($"TRANSPORT SEATS   {seats}", $"МЕСТ В ТРАНСПОРТЕ   {seats}")
                    : BiographyText($"RESERVED SEATS   {seats}", $"МЕСТ ПО БРОНИ   {seats}")
                : BiographyText("NO SEAT LIMIT", "БЕЗ ОГРАНИЧЕНИЯ МЕСТ");
        else if (fixture.Result is not null)
            entry = BiographyText("NO GROUP BOOKING", "ГРУППОВОЙ БРОНИ НЕ БЫЛО");
        else if (journey is null)
            entry = BiographyText("NO BOOKING RECORDED", "БРОНЬ НЕ ОФОРМЛЕНА");
        else
        {
            var deadline = fixture.Date.AddDays(-journey.BookingDays);
            var bookingLine = deadline < _world.CurrentDate
                ? BiographyText($"booking closed {MatchDate(deadline)}", $"бронь закрыта {MatchDate(deadline)}")
                : BiographyText($"book by {MatchDate(deadline)}", $"бронь по {MatchDate(deadline)}");
            entry = BiographyText($"{journey.Kilometres} km · {TravelDuration(journey.Minutes)} each way", $"{journey.Kilometres} км · {TravelDuration(journey.Minutes)} в одну сторону")
                + " · " + bookingLine;
        }
        var manifest = new HBoxContainer { Name = "travel-manifest" };
        sheet.AddChild(manifest);
        var ticket = DocumentSurface(manifest, "ticket", new Color("dbceb4"), 1, 20, 12);
        var line = new HBoxContainer();
        ticket.AddChild(line);
        var terms = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 4 };
        line.AddChild(terms);
        BoldLabel(terms, BiographyText("GROUP TRAVEL", "ВЕДОМОСТЬ ВЫЕЗДА") + "   /   " + OrganizationName(group.Id), 16, MutedInk);
        SpreadLabel(terms, entry, 21, cancelled == null ? Ink : Burgundy, bold: true).Name = "travel-manifest-state";
        GuestPlaces(terms, fixture, group.Id);
        var destination = _world.VenueOf(fixture);
        var previous = _world.PassportStamps.Where(s => s.OrganizationId == group.Id && s.Venue == MatchdayVenue.Away
            && s.Date < fixture.Date && s.City == destination.City && s.Ground == destination.Ground)
            .Select(s => s.FixtureId).Distinct().Count();
        var trace = BiographyText($"Previous visits here  {previous}", $"Прежних выездов сюда  {previous}");
        OverviewLabel(terms, GroundName(fixture) + "  /  " + trace, 17, Ink).Name = "travel-grounds";
        if (booking != null)
        {
            string paid = TravelContract(booking.OptionId, booking.Capacity) + "   /   " + Money(booking.Cost);
            if (journey != null) paid += BiographyText($"   ·   {journey.Kilometres} km", $"   ·   {journey.Kilometres} км");
            OverviewLabel(terms, paid, 17, MutedInk).Name = "travel-paid-detail";
        }
        var tear = new Control { CustomMinimumSize = new Vector2(16, 0), MouseFilter = MouseFilterEnum.Ignore };
        line.AddChild(tear);
        tear.Draw += () =>
        {
            for (float y = 2; y < tear.Size.Y; y += 9) tear.DrawCircle(new Vector2(8,y), 1.65f, new Color("746751"));
        };
        var stub = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        line.AddChild(stub);
        var date = EditorialLabel(stub, fixture.Date.ToString("dd.MM", UiCulture), 32, Burgundy);
        date.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        date.HorizontalAlignment = HorizontalAlignment.Center;
        var year = BoldLabel(stub, fixture.Date.Year.ToString(UiCulture), 16, Ink);
        year.HorizontalAlignment = HorizontalAlignment.Center;
        if (booking != null) GuestRepresentation(sheet,group,fixture);
        if (booking != null && cancelled == null)
            BuildTravelParty(sheet, group, fixture, booking);
        BuildEarlierAwayVisits(sheet, group, fixture);
    }

    private void BuildEarlierAwayVisits(Container sheet, Organization group, Fixture fixture)
    {
        var destination = _world.VenueOf(fixture);
        var earlier = _world.PassportStamps.Where(s => s.OrganizationId == group.Id && s.Venue == MatchdayVenue.Away
            && s.Date < fixture.Date && s.City == destination.City && s.Ground == destination.Ground)
            .OrderByDescending(s => s.Date).DistinctBy(s => s.FixtureId).Take(3).ToArray();
        if (earlier.Length == 0) return;
        var history = new HFlowContainer { Name = "travel-previous-visits" };
        sheet.AddChild(history);
        foreach (var visit in earlier)
        {
            var link = RoomLink(history, BiographyText("Visit  ", "Выезд  ") + MatchDate(visit.Date),
                () => OpenMatchday(visit.FixtureId));
            link.TooltipText = visit.Ground;
        }
    }
}
