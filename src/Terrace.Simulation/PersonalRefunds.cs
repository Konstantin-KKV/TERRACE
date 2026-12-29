using Terrace.Core;

namespace Terrace.Simulation;

public sealed record TicketReturn(DateOnly Departure, IReadOnlyList<PersonalRefund> Tickets)
{
    public decimal Refund => Tickets.Sum(item => item.Amount(Departure));
    public decimal Loss => Tickets.Sum(item => item.Paid) - Refund;
    public bool OnRoad => Tickets[0].OnRoad;
}

public sealed partial class CampaignSimulator
{
    public int JourneyHomeHours(DateOnly day)
    {
        if (_world.Career is not { } career) return 0;
        foreach (var ticket in career.Trips)
            if (ticket.Stay is { } stay && !PersonalRefund.Closed(ticket))
            {
                if (stay.Departure() == day) return stay.Schedule.Outward;
                if (stay.ReturnOn() == day) return stay.Schedule.Return;
            }
        if(career.Trips.Find(t=>t.Morning?.TravelOn==day)?.Morning is {} later) return later.Moved;
        var leg = career.Trips.FindIndex(t => t.Travel == PersonalTravel.AwayReturn &&
            t.Result == PersonalTripResult.Cancelled && GetFixture(t.FixtureId).Date == day);
        return leg > 0 && !PersonalRefund.Closed(career.Trips[leg - 1]) ? PersonalRefund.ReturnHours(career.Trips[leg]) : 0;
    }

    public TicketReturn? PreviewTicketReturn(FixtureId id)
    {
        var career = ActiveCareer();
        int i = career.Trips.FindIndex(t => t.FixtureId == id);
        var day = _world.CurrentDate;
        if (i < 0 || career.Trips[i] is not { Result: null } trip
            || GetFixture(id).Date <= day || GetFixture(id).Result != null) return null;
        if(trip.Venue==MatchdayVenue.Home)
        {
            var game=GetFixture(id);
            return _world.HomeAccessReturn(trip,game,day) is { } changed ? new(game.Date,[changed]) : null;
        }
        if (trip.Stay is { } stay)
            return day >= stay.Departure() ? null : new(stay.Departure(),[new(trip,day,false,false)]);
        if (!PersonalItinerary.IsLinked(trip.Travel))
            return new(GetFixture(id).Date, [new(trip, day, false, false)]);
        if (trip.Travel == PersonalTravel.AwayReturn) i--;
        var first = career.Trips[i];
        var last = career.Trips[i + 1];
        var start = GetFixture(first.FixtureId).Date;
        if (first.Result != null)
            return new(start, [new(last, day, true, false)]);
        if (day >= start || last.Result != null) return null;
        return new(start, [new(first, day, false, false), new(last, day, false, false)]);
    }

    // The total shown by the confirmation button must still be achievable, including the same tickets.
    public void ReturnPersonalTicket(FixtureId id, TicketReturn expected)
    {
        if (PreviewTicketReturn(id) is not { } current || expected == null || expected.Departure != current.Departure
            || !current.Tickets.SequenceEqual(expected.Tickets))
            throw new InvalidOperationException("The ticket return terms have changed.");
        foreach (var item in current.Tickets) SettleReturn(item, current.Departure);
    }

    private void SettleReturn(PersonalRefund item, DateOnly departure)
    {
        var career = _world.Career!;
        var owner = career.CharacterId;
        var ticket = item.Ticket;
        var credit = item.Amount(departure);
        var i = career.Trips.FindIndex(t => t.Id == ticket.Id);
        if (ticket.Venue==MatchdayVenue.Away && _world.GuestSectors.TryGetValue(ticket.FixtureId, out var pool))
        {
            int at = pool.Orders.FindIndex(order => order.Payment == ticket.TransactionId);
            pool.Orders[at] = pool.Orders[at] with { ReturnedOn = item.Day };
        }
        var result = item.Missed ? PersonalTripResult.MissedDeparture : PersonalTripResult.Cancelled;
        _world.Transactions.Add(new FinancialTransaction(item.Credit, item.Day, credit, "Personal income",
            owner.Value.ToString(), PersonalRefund.Category));
        _world.History.Add(new HistoricalEvent(item.Receipt, item.Day, PersonalRefund.Evidence,
            $"{result} · {FixtureLabel(GetFixture(ticket.FixtureId))} · {credit:0.00} returned.", item.References(owner))
            { RestrictedTo = [], Provenance = DataProvenance.Simulated });
        career.Trips[i] = ticket with { Result = result, OutcomeId = item.Receipt };
        if (ticket.Welcome is { End:null })
            FinishWelcome(career, i, WelcomeResult.Returned, item.Receipt, item.Day);
        if (ticket.Interval is { End:null })
            FinishInterval(career,i,new(item.Day,IntervalResult.Cancelled,null,null,item.Receipt,null));
        if (ticket.Scarf is { End:null } scarf)
            FinishScarf(career,i,new(item.Day,ScarfResult.Returned,item.Receipt,null,scarf.Before));
    }
}
