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
            BoldLabel(stop, heading, 15, TerracePlanView.Pencil);
            EditorialLabel(stop, city, 29, TerracePlanView.Stock);
        }
        var journey = _simulator.RegionalJourneyFor(group.Id, fixture.Id);
        Stop(BiographyText("GROUP BASE", "ГОРОД ГРУППЫ"), AtlasCityLabel(journey?.Origin ?? _world.Clubs[group.ClubId].City));
        var arrow = SpreadLabel(cities, "→", 28, new Color("d8b27f"));
        arrow.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        Stop(BiographyText("AWAY GROUND", "ГОРОД МАТЧА"), AtlasCityLabel(journey?.Destination ?? _world.VenueOf(fixture).City));

        var photograph = TerraceKitArt.Photo(key);
        if (photograph is not null)
        {
            sheet.AddChild(new TextureRect { Name = "travel-dispatch-print", Texture = photograph,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                CustomMinimumSize = new Vector2(0, 213), MouseFilter = MouseFilterEnum.Pass,
                SelfModulate = cancelled is null ? Colors.White : new Color(.73f, .75f, .74f),
                TooltipText = BiographyText("Away travel illustration", "Иллюстрация к выезду") });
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
        var stub = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        line.AddChild(stub);
        var date = EditorialLabel(stub, fixture.Date.ToString("dd.MM", UiCulture), 30, Burgundy);
        date.HorizontalAlignment = HorizontalAlignment.Center;
        var year = BoldLabel(stub, fixture.Date.Year.ToString(UiCulture), 16, Ink);
        year.HorizontalAlignment = HorizontalAlignment.Center;
    }
}
