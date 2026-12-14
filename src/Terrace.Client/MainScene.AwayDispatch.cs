using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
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
