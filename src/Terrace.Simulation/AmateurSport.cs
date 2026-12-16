using Terrace.Core;

namespace Terrace.Simulation;

public enum CourtBlock { Adults, Location, Staff, Full, Fixture, Busy, Booked, Closed, Time, Health, Fatigue, Money }
public sealed record CourtOffer(CourtSlot Slot, decimal Rate, CourtBlock? Block)
{
    public decimal Fee => Slot.Fee(Rate);
}

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<CourtOffer> CourtCalendar()
    {
        var career = ActiveCareer();
        var person = GetCharacter(career.CharacterId);
        if (_world.Clubs[person.ClubAffinity].HomeVenueId is not { } site || !_world.Venues.ContainsKey(site))
            return [];
        var rate = _world.EconomyAt(person.ClubAffinity, _world.CurrentDate).Materials;
        var list = new List<CourtOffer>();
        for (int i = 0; i < CourtSlot.Window && _world.CurrentDate.DayNumber + i <= DateOnly.MaxValue.DayNumber; ++i)
        {
            if (CourtSlot.At(site, _world.CurrentDate.AddDays(i)) is { } slot)
                list.Add(new(slot, rate, CourtBlocked(career, slot, rate, false)));
        }
        return list;
    }

    private CourtBlock? CourtBlocked(PersonalCareer career, CourtSlot slot, decimal rate, bool settling)
    {
        var player = GetCharacter(career.CharacterId);
        var day = slot.Day;
        if (!settling)
        {
            if (career.Sport?.Any(s => s.Day == day) == true) return CourtBlock.Closed;
            if (career.Sport?.LastOrDefault() is { Result: null }) return CourtBlock.Booked;
        }
        if (player.Age(day) < CourtSlot.MinimumAge) return CourtBlock.Adults;
        var club = _world.Clubs[player.ClubAffinity];
        if (club.HomeVenueId != slot.Venue || !_world.Venues.ContainsKey(slot.Venue) || LocalityOf(player) != club.City)
            return CourtBlock.Location;
        if (!slot.Instructor.Present) return CourtBlock.Staff;
        if (slot.Taken >= slot.Places) return CourtBlock.Full;
        if (_world.Fixtures.Any(f => f.Date == day && (_world.GroundIdOf(f) == slot.Venue ||
            _world.SupporterVenueOf(player.ClubAffinity, f) != null))) return CourtBlock.Fixture;
        if (_world.CommunityEvents.Any(e => e.EventDate == day &&
            _world.Organizations[e.OrganizationId].Members.TryGetValue(player.Id, out var role) && WorldState.IsCurrentMember(role)))
            return CourtBlock.Busy;
        // A reservation already occupies the hours on the day of settlement.
        if (PersonalHoursBalance(day) < (settling ? 0 : slot.Hours)) return CourtBlock.Time;
        if (career.Health < CourtSlot.MinimumCondition) return CourtBlock.Health;
        if (career.Conditioning(player, day).Fatigue > 0) return CourtBlock.Fatigue;
        return _world.PersonalBalance(player.Id) < slot.Fee(rate) ? CourtBlock.Money : null;
    }

    public CourtSession RegisterForCourt(CourtOffer offer)
    {
        var career = ActiveCareer();
        if (offer.Block != null || !CourtCalendar().Contains(offer))
            throw new InvalidOperationException("The selected court session is unavailable.");
        var day = _world.CurrentDate;
        var slot = offer.Slot;
        var receipt = AddPersonalHistory(CourtSession.Booked, slot.Summary(offer.Rate),
            career.CharacterId.Value, slot.Venue.Value);
        var session = new CourtSession(slot.Venue, slot.Day, day, offer.Rate, receipt.Id);
        (career.Sport ??= []).Add(session);
        return slot.Day == day ? SettleCourt(career, session) : session;
    }

    public CourtSession WithdrawFromCourt(EventId reservation)
    {
        var career = ActiveCareer();
        if (career.Sport?.LastOrDefault() is not { Result: null } booking ||
            booking.Reservation != reservation || booking.Day <= _world.CurrentDate)
            throw new InvalidOperationException("This court booking is already closed.");
        return CloseCourt(career, booking, CourtResult.Withdrawn);
    }

    private CourtSession SettleCourt(PersonalCareer career, CourtSession session)
    {
        var slot = session.Slot();
        var result = CourtBlocked(career, slot, session.Rate, true) switch
        {
            null => CourtResult.Completed,
            CourtBlock.Time => CourtResult.NoTime,
            CourtBlock.Health or CourtBlock.Fatigue => CourtResult.RestNeeded,
            CourtBlock.Money => CourtResult.InsufficientFunds,
            _ => CourtResult.VenueClosed
        };
        return CloseCourt(career, session, result);
    }

    private CourtSession CloseCourt(PersonalCareer career, CourtSession session, CourtResult result)
    {
        // The player pays the locked local price only on participation. Withdrawals and
        // cancellations release hours even if the player advanced a week in group mode.
        if (result == CourtResult.Completed)
        {
            var slot = session.Slot();
            session = session with { Charge = PersonalPayment(career.CharacterId, -slot.Fee(session.Rate), CourtSession.Payment) };
            career.Health -= slot.HealthCost;
        }
        var record = AddPersonalHistory(CourtSession.Settled, result.ToString(), session.References(career.CharacterId));
        session = session with { Record = record.Id, Result = result, ClosedOn = _world.CurrentDate };
        career.Sport![^1] = session;
        return session;
    }
}
