namespace Terrace.Core;

/// <summary>One long regional return ticket. Stay at the destination before
/// and after kickoff. The ticket's ordinary Hours field is the middle day.</summary>
public sealed record AwayStay(DateOnly Match, DateOnly Deadline, GroupTravelHours Schedule,
    int Kilometres, decimal Fare, decimal Rooms)
{
    public const string Evidence = "PrivateAwayStay";
    public const string ShiftConflict = "This schedule conflicts with a paid overnight trip. Change it after returning or refund the ticket before departure.";
    public static int LeadDays(CityJourney journey) => Math.Max(2,journey.BookingDays);
    public DateOnly Departure() => Match.AddDays(-1);
    public DateOnly ReturnOn() => Match.AddDays(1);
    public decimal Total() => Fare + Rooms;

    public static AwayStay? For(WorldState world, ClubId club, Fixture fixture, PersonalTravel travel,
        DateOnly booked, bool experienced)
    {
        if (world.CircuitOrigin == null || fixture.Date.DayNumber < 4 || fixture.Date == DateOnly.MaxValue ||
            travel is not (PersonalTravel.AwayRail or PersonalTravel.AwayBus or PersonalTravel.AwayExpress) ||
            CityJourneyRegistry.ForVisitor(world,club,fixture) is not { } route ||
            route.Origin.CountryId != route.Destination.CountryId ||
            travel != PersonalTravel.AwayExpress &&
                (travel == PersonalTravel.AwayBus) != CityJourneyRegistry.RegularBus(world,club,fixture))
            return null;
        int km = route.Journey.Kilometres;
        int total = AwayShift.TicketHours(travel,km,experienced);
        if (total <= 10) return null;
        // A fixed service has the same timetable for everybody. Keep all
        // travel time, including the remainder after a Sunday connection.
        static int Window(DateOnly day) => day.DayOfWeek switch
        {
            DayOfWeek.Saturday => 10, DayOfWeek.Sunday => 4, _ => 7
        };
        var match = fixture.Date;
        var before = match.AddDays(-1);
        int transit = total - 3;
        int outward = Math.Min((transit+1)/2,Window(before));
        int back = Math.Min(transit/2,Window(match.AddDays(1)));
        int middle = total - outward - back;
        if (middle > Window(match)) return null;
        var deadline = match.AddDays(-LeadDays(route.Journey));
        var rates = world.EconomyAt(club,booked);
        return new(match,deadline,new(route.Origin.Id,route.Destination.Id,outward,middle,back),km,
            rates.Quote(AwayShift.TicketPrice(travel,km),true),
            MorningReturn.Room(rates,before) + MorningReturn.Room(rates,match));
    }

    public HistoricalEvent Entry(CharacterId who, PersonalTrip ticket)
    {
        var key = FormattableString.Invariant($"terrace/stay/1/{who.Value:N}/{ticket.Id.Value:N}/{ticket.FixtureId.Value:N}/{ticket.BookedOn.DayNumber}/{ticket.Travel}/{ticket.TransactionId:N}/{ticket.BookedId.Value:N}");
        var summary = FormattableString.Invariant($"{Match:yyyy-MM-dd} · {Kilometres} km · {Schedule.Outward}/{Schedule.Matchday}/{Schedule.Return} · {Fare:0.00} + {Rooms:0.00}");
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))),ticket.BookedOn,Evidence,summary,
            [who.Value,ticket.Id.Value,ticket.FixtureId.Value,ticket.TransactionId,ticket.BookedId.Value,
                Schedule.Origin.Value,Schedule.Destination.Value]) { RestrictedTo = [], Provenance = DataProvenance.Simulated };
    }
}
