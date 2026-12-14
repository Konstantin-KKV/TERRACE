using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    // A route quote changes only the preview and keyboard focus. Payment stays on the dated booking action.
    private void BuildTravelFares(Container sheet, Organization group, Fixture fixture)
    {
        var fares = _simulator.PreviewMatchdayOptions(group.Id, fixture.Id).Where(q => q.Option.Venue == MatchdayVenue.Away).ToArray();
        if (fares.Length == 0) return;
        var roster = _simulator.ProjectedMatchdayMembers(group.Id, fixture.Id);
        var book = DocumentSurface(sheet, "document", Sheet, 1, 16, 11);
        book.Name = "travel-fare-book";
        var mast = Columns(book, 10);
        var label = BoldLabel(mast, BiographyText("GROUP FARES", "ТАРИФЫ ДЛЯ ГРУППЫ"), 23, Ink);
        label.AddThemeFontOverride("font", _displayFont);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        var balance = BoldLabel(mast, BiographyText("Cash  ", "Касса  ") + Money(group.Cash), 19, Burgundy);
        balance.Name = "travel-cash";
        balance.AutowrapMode = TextServer.AutowrapMode.Off;
        balance.AddThemeFontOverride("font", _figureFont);
        balance.VerticalAlignment = VerticalAlignment.Center;
        var row = Columns(book, 8);
        var groupKeys = new ButtonGroup();
        var dates = OverviewLabel(book, "", 18, Burgundy);
        dates.Name = "travel-booking-date";
        var detail = OverviewLabel(book, "", 19, Ink);
        detail.Name = "travel-fare-detail";
        var names = OverviewLabel(book, "", 18, Ink);
        names.Name = "travel-party-forecast";
        var note = OverviewLabel(book, "", 18, Burgundy);
        note.Name = "travel-fare-warning";
        var selected = fares.Where(q => q.UnavailableReason == null).OrderBy(q => q.Option.Cost).FirstOrDefault() ?? fares[0];
        var review = RoomLink(book, BiographyText("Review before paying", "Проверить перед оплатой"),
            () => FocusBookingTerms(selected.Option.Id));
        review.Name = "travel-focus-fare";
        void Choose(MatchdayPlanPreview quote)
        {
            selected = quote;
            book.SetMeta("option", quote.Option.Id);
            var cost = quote.Option.Cost;
            var count = quote.ProjectedAttendance;
            var capacity = quote.Option.Capacity is { } seats
                ? BiographyText($"{seats} seats  ·  ", $"Мест: {seats}  ·  ") : "";
            var deadline = fixture.Date.AddDays(-quote.BookingDays);
            dates.Text = (deadline < _world.CurrentDate ? BiographyText("Closed ", "Закрыта ")
                : BiographyText("Book through ", "Бронь по ")) + MatchDate(deadline) + "   /   " + ProductionBalance(quote.BalanceAfter);
            detail.Text = capacity + BiographyText($"Forecast {count} of {quote.EligibleRoster}", $"Прогноз: {count} из {quote.EligibleRoster}");
            if (count > 0) detail.Text += BiographyText($"   ·   Per traveller ≈ {Money(decimal.Round(cost / count, 2))}",
                $"   ·   На человека ≈ {Money(decimal.Round(cost / count, 2))}");
            names.Text = TravelNames(roster.Take(count), roster.Skip(count), true);
            names.Visible = names.Text.Length > 0;
            var limitation = MatchdayBookingReason(quote.UnavailableReason, fixture, quote);
            var simpler = fares.Where(q => q.UnavailableReason == null && q.ProjectedAttendance == count && q.Option.Cost < cost)
                .OrderBy(q => q.Option.Cost).FirstOrDefault();
            note.Text = limitation ?? (simpler != null
                ? BiographyText($"{OptionLabel(simpler.Option.Id)} · save {Money(cost - simpler.Option.Cost)} with the same forecast.",
                    $"{OptionLabel(simpler.Option.Id)} дешевле на {Money(cost - simpler.Option.Cost)} при той же явке по прогнозу.")
                : string.Empty);
            note.Visible = !string.IsNullOrEmpty(note.Text);
            review.Visible = quote.UnavailableReason == null;
        }
        foreach (var fare in fares)
        {
            var key = AddButton(row, $"{OptionLabel(fare.Option.Id)}   /   {Money(fare.Option.Cost)}", () => Choose(fare));
            key.Name = "travel-preview-" + fare.Option.Id;
            key.ButtonGroup = groupKeys;
            key.ToggleMode = true;
            key.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            key.AccessibilityName = OptionLabel(fare.Option.Id) + "   /   " + Money(fare.Option.Cost);
            key.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            key.TooltipText = key.AccessibilityName + "\n" + BiographyText("Compare route and forecast. No payment.", "Сравнить условия и прогноз без оплаты.");
            key.SetPressedNoSignal(fare == selected);
        }
        Choose(selected);
    }

    private string TravelNames(IEnumerable<CharacterId> attending, IEnumerable<CharacterId> absent, bool estimate)
    {
        var first = string.Join(", ", attending.Select(CharacterName));
        var rest = string.Join(", ", absent.Select(CharacterName));
        var text = first.Length == 0 ? "" : (estimate ? BiographyText("Expected today · ", "По текущему составу · ")
            : BiographyText("Travelled · ", "Поехали · ")) + first;
        if (rest.Length > 0)
            text += (text.Length == 0 ? "" : "\n") + BiographyText("Without seats · ", "Без мест · ") + rest;
        return text;
    }

    private void BuildTravelParty(Container sheet, Organization group, Fixture fixture, MatchdayPlan booking)
    {
        if (fixture.Result != null && booking.Outcome == null) return;
        var actual = booking.Outcome;
        var people = actual?.Attendees ?? _simulator.ProjectedMatchdayMembers(group.Id, fixture.Id);
        var size = actual?.Attendance ?? Math.Min(people.Count, booking.Capacity ?? people.Count);
        var text = TravelNames(people.Take(size), actual != null ? actual.LeftBehind : people.Skip(size), actual == null);
        if (text.Length == 0) return;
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
        var rail = booking?.OptionId is MatchdayPlanCatalog.AwayRail or MatchdayPlanCatalog.InternationalRail;
        var key = cancelled is not null ? "world_station_hall"
            : fixture.Result is not null || booking is not null && !rail ? "world_ground_gate"
            : booking is not null ? "world_station_platform" : "world_station_hall";
        var sheet = Panel(parent, (StyleBox)TerraceKitArt.Skin("panel_inset", 10) ?? PlanSpreadStyle(), 1);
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
            ClubPrint(cities, host, 53);
        var photograph = TerraceKitArt.Photo(key);
        if (photograph is not null)
        {
            var contact = new HBoxContainer { Name = "travel-contact-sheet" };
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
                : OptionLabel(booking.OptionId).ToUpper(UiCulture) + "   /   " + MatchDate(booking.ConfirmedOn);
            Caption(contact.GetChild<Control>(0), stamp);
            if (StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(_world.GroundIdOf(fixture)?.Value)) is { } ground)
            {
                var plate = TerraceKitArt.Plate(ground, "travel-arrival-print", 213);
                plate.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
                plate.AccessibilityName = _world.VenueOf(fixture).Ground;
                contact.AddChild(plate);
                Caption(plate, fixture.Date.ToString("dd.MM", UiCulture) + "   /   " + _world.VenueOf(fixture).Ground);
            }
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
            entry = OptionLabel(booking.OptionId) + "   ·   " + MatchDate(booking.ConfirmedOn);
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
            entry = BiographyText($"{journey.Kilometres} km · {journey.Minutes} min each way", $"{journey.Kilometres} км · {journey.Minutes} мин в одну сторону")
                + " · " + bookingLine;
        }
        var manifest = new HBoxContainer { Name = "travel-manifest" };
        sheet.AddChild(manifest);
        var ticket = DocumentSurface(manifest, "ticket", new Color("dbceb4"), 1, 20, 12);
        var line = new HBoxContainer();
        ticket.AddChild(line);
        var terms = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 4 };
        line.AddChild(terms);
        BoldLabel(terms, BiographyText("GROUP TRAVEL", "ВЕДОМОСТЬ ВЫЕЗДА") + "   /   " + group.Name, 16, MutedInk);
        SpreadLabel(terms, entry, 21, cancelled == null ? Ink : Burgundy, bold: true).Name = "travel-manifest-state";
        var destination = _world.VenueOf(fixture);
        var previous = _world.PassportStamps.Where(s => s.OrganizationId == group.Id && s.Venue == MatchdayVenue.Away
            && s.Date < fixture.Date && s.City == destination.City && s.Ground == destination.Ground)
            .Select(s => s.FixtureId).Distinct().Count();
        var trace = BiographyText($"Previous visits here  {previous}", $"Прежних выездов сюда  {previous}");
        OverviewLabel(terms, destination.Ground + "  /  " + trace, 17, Ink).Name = "travel-grounds";
        if (booking != null)
        {
            string paid = OptionLabel(booking.OptionId) + "   /   " + Money(booking.Cost);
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
        if (booking == null && fixture.Result == null)
            BuildTravelFares(sheet, group, fixture);
        else if (booking != null && cancelled == null)
            BuildTravelParty(sheet, group, fixture, booking);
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
