using Terrace.Core;

namespace Terrace.Simulation;

public enum ItineraryBlock { Dates, Committed, Access, Deadline, Hours, Funds, Health, Home, SoldOut }
public sealed record ItineraryOffer(PersonalItinerary Journey, decimal First, decimal Last, decimal Stay,
    ItineraryBlock? Block, DateOnly? ConflictDay)
{
    public decimal Total => First + Last;
}

public sealed partial class CampaignSimulator
{
    // Rebuild only the two linked bookings on demand. No cache or mutable copy of a schedule survives a load.
    public PersonalItinerary? BookedItinerary(FixtureId id)
    {
        if (_world.Career is not { } career) return null;
        var index = career.Trips.FindIndex(t => t.FixtureId == id && PersonalItinerary.IsLinked(t.Travel));
        if (index < 0) return null;
        if (career.Trips[index].Travel == PersonalTravel.AwayReturn) index--;
        return PersonalItinerary.Between(_world, GetCharacter(career.CharacterId).ClubAffinity,
            GetFixture(career.Trips[index].FixtureId), GetFixture(career.Trips[index + 1].FixtureId));
    }

    private PersonalItinerary? ItineraryAt(PersonalCareer career, DateOnly date)
    {
        for (int i = career.Trips.Count - 1; i > 0; --i)
        {
            var ticket = career.Trips[i];
            if (ticket.Travel != PersonalTravel.AwayReturn || ticket.BookedOn >= date ||
                ticket.Result == PersonalTripResult.MissedDeparture || PersonalRefund.Closed(career.Trips[i - 1]) ||
                date >= _world.CurrentDate && ticket.Result is not (null or PersonalTripResult.Cancelled)) continue;
            var last = GetFixture(career.Trips[i].FixtureId);
            if (last.Date < date || last.Date.DayNumber - date.DayNumber > PersonalItinerary.MaximumNights) continue;
            var first = GetFixture(career.Trips[i - 1].FixtureId);
            if (date >= first.Date) return PersonalItinerary.Between(_world, GetCharacter(career.CharacterId).ClubAffinity, first, last);
        }
        return null;
    }

    public int StopoverHours(DateOnly day)
    {
        if (_world.Career is not { } career || ItineraryAt(career, day) is not { } journey
            || day == journey.First.Date || day == journey.Last.Date) return 0;
        // A day away from home cannot also be spent volunteering, attending a local event or taking a shift.
        return Math.Max(journey.RequiredHours(day), PersonalDayHours(career, day));
    }

    // The diary and the clock share the same ordered set. The diary can
    // explain a closed connection. Only an actionable one stops the clock.
    public IEnumerable<ItineraryOffer> ItineraryConnections(FixtureId from)
    {
        var career = ActiveCareer();
        var club = _world.PrimaryClub(career.CharacterId);
        var first = GetFixture(from);
        if (first.Date <= _world.CurrentDate || first.Result != null ||
            _world.PersonalTravelSide(career,first,club) != MatchdayVenue.Away) yield break;
        foreach (var next in _world.Fixtures.Where(m => m.Result == null && m.Date > first.Date
                     && m.Date.DayNumber - first.Date.DayNumber <= PersonalItinerary.MaximumNights
                     && m.AwayClubId == first.AwayClubId && _world.PersonalTravelSide(career,m,club) == MatchdayVenue.Away)
                 .OrderBy(m => m.Date).ThenBy(m => m.Id.Value))
            if (PreviewItinerary(first.Id,next.Id) is { } offer) yield return offer;
    }

    public ItineraryOffer? PreviewItinerary(FixtureId from, FixtureId to)
    {
        var career = ActiveCareer();
        var club = GetCharacter(career.CharacterId).ClubAffinity;
        var first = GetFixture(from);
        var last = GetFixture(to);
        if (PersonalItinerary.Between(_world, club, first, last) is not { } route) return null;
        var fare = route.Fare(_world.EconomyAt(club, _world.CurrentDate));
        ItineraryOffer Quote(ItineraryBlock? block = null, DateOnly? date = null) =>
            new(route, fare.First, fare.Last, fare.Stay, block, date);
        if (_world.CurrentDate >= first.Date || first.Result != null || last.Result != null)
            return Quote(ItineraryBlock.Dates);
        if (_world.CurrentDate > route.Deadline) return Quote(ItineraryBlock.Deadline, route.Deadline);
        foreach (var fixture in new[] { first, last })
        {
            if (career.Trips.Any(t => t.FixtureId == fixture.Id)) return Quote(ItineraryBlock.Committed, fixture.Date);
            if (!PersonalAccess(career, fixture)) return Quote(ItineraryBlock.Access, fixture.Date);
            if (GuestWindow(fixture)?.Availability(_world.CurrentDate).Remaining == 0)
                return Quote(ItineraryBlock.SoldOut, fixture.Date);
        }
        for (int i = 0; i <= route.Nights; ++i)
        {
            var day = first.Date.AddDays(i);
            if (JourneyHomeHours(day)>0 || career.OtherSportDay(day) || career.Trips.Any(t => t.Result == null && GetFixture(t.FixtureId).Date == day) || ItineraryAt(career, day) != null
                || career.MovedHours(day) < 0 || career.AwayDays?.Any(d => d.Day == day || d.ReservedOn(day) > 0) == true)
                return Quote(ItineraryBlock.Committed, day);
            if (i > 0 && i < route.Nights && (career.ReservedAtHomeOrCollege(day) > 0 ||
                career.SundayBooking(day) != null || PersonalNonTripHours(career, day) > 0))
                return Quote(ItineraryBlock.Home, day);
            if (PersonalFreeHours(day) < route.RequiredHours(day)) return Quote(ItineraryBlock.Hours, day);
        }
        if (career.Health < MinimumTripHealth(PersonalTravel.AwayFirst) + 12) return Quote(ItineraryBlock.Health);
        if (_world.PersonalBalance(career.CharacterId) < fare.First + fare.Last) return Quote(ItineraryBlock.Funds);
        return Quote();
    }

    // One command checks the whole route before consuming either money or IDs.
    public void BookItinerary(FixtureId from, FixtureId to)
    {
        if (PreviewItinerary(from, to) is not { Block: null } offer)
            throw new InvalidOperationException("The selected itinerary is no longer available.");
        var route = offer.Journey;
        var career = ActiveCareer();
        var owner = career.CharacterId;
        var a = new PersonalTripId(_world.NextDeterministicGuid());
        var b = new PersonalTripId(_world.NextDeterministicGuid());
        void Record(PersonalTripId key, PersonalTripId other, Fixture match, PersonalTravel kind, decimal cost, string label)
        {
            var sector = GuestWindow(match);
            var payment = PersonalPayment(owner, -cost, label);
            var entry = AddPersonalHistory("PersonalTripBooked",
                $"{Name(owner)} booked {label} for {FixtureLabel(match)} ({cost:0.00} units).",
                key.Value, owner.Value, match.Id.Value, payment, other.Value,
                route.Home.Id.Value, route.Stop.Id.Value, route.End.Id.Value);
            career.Trips.Add(new PersonalTrip(key, match.Id, kind, _world.CurrentDate, cost, route.RequiredHours(match.Date),
                MatchdayVenue.Away, payment, entry.Id));
            IssueGuestTicket(sector, payment, owner.Value, null, 1);
        }
        Record(a, b, route.First, PersonalTravel.AwayFirst, offer.First, PersonalItinerary.FirstLabel);
        Record(b, a, route.Last, PersonalTravel.AwayReturn, offer.Last, PersonalItinerary.LastLabel);
    }
}
