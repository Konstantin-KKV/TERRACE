using Terrace.Core;

namespace Terrace.Simulation;

public enum CourtBlock { Adults, Location, Staff, Full, Fixture, Busy, Booked, Closed, Time, Health, Fatigue, Money, Qualify, NoSemi, Team, Weather, HostExperience, CoachExperience, Volunteers, HallExperience, Recovering, Border, Departure, CityVisit, Travelling }
public sealed record CourtOffer(CourtSlot Slot, decimal Rate, CourtBlock? Block, CupPartners? Partners = null, CourtShift? Shift = null, HallAgreement? Hall = null)
{
    public decimal Fee => Slot.Fee(Rate);
}

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<CourtOffer> CourtCalendar(bool shifts = false, DateOnly? selected = null, CharacterId? preferred = null, bool hall = false)
    {
        var career = ActiveCareer();
        var person = GetCharacter(career.CharacterId);
        if (_world.Clubs[person.ClubAffinity].HomeVenueId is not { } site || !_world.Venues.ContainsKey(site))
            return [];
        var rate = _world.EconomyAt(person.ClubAffinity, _world.CurrentDate).Materials;
        var list = new List<CourtOffer>();
        for (int i = 0; i < CourtSlot.Window && _world.CurrentDate.DayNumber + i <= DateOnly.MaxValue.DayNumber; ++i)
        {
            var day = _world.CurrentDate.AddDays(i);
            if ((hall ? CourtSlot.HallAt(site, day) : CourtSlot.At(site, day)) is { } slot && shifts == slot.IsShift)
            {
                if (shifts)
                {
                    list.Add(VolunteerOffer(career, slot, rate, slot.Day == selected ? preferred : null));
                    continue;
                }
                var team = slot.IsCup ? CourtVolunteers(person, slot.Day, career.Qualifier(slot.Day)?.Round?.Partners) : null;
                var terms = slot.IsHall ? career.HallRecord(slot.Class, _world.CurrentDate).TermsFor(slot) : null;
                list.Add(new(slot, rate, CourtBlocked(career, slot, rate, false, team), team, Hall: terms));
            }
        }
        return list;
    }

    private CupPartners? CourtVolunteers(Character player, DateOnly day, CupPartners? prior)
    {
        // Only local adults who opted in to this date and are free on the day. Keep returning
        // players where possible and fill vacancies from the same volunteer register.
        var returning = _world.Career!.CourtAlumni(day).Distinct().Take(8).ToList();
        var crew = _world.Characters.Values.Where(p => p.Id != player.Id && p.ClubAffinity == player.ClubAffinity &&
                LocalityOf(p) == LocalityOf(player) && CupPartners.Available(p, day) && !_world.SectionDuty(p.Id,day) &&
                !_world.CommunityEvents.Any(e => e.EventDate == day &&
                    _world.Organizations[e.OrganizationId].Members.TryGetValue(p.Id, out var role) && WorldState.IsCurrentMember(role)))
            .OrderBy(p => p.Id == prior?.First ? 0 : p.Id == prior?.Second ? 1 : 2)
            .ThenBy(p => returning.IndexOf(p.Id) is var rank && rank >= 0 ? rank : int.MaxValue)
            .ThenBy(p => p.Id.Value).Take(2).ToList();
        return crew.Count < 2 ? null : new(crew[0].Id, crew[1].Id);
    }

    private CourtBlock? CourtBlocked(PersonalCareer career, CourtSlot slot, decimal rate, bool settling, CupPartners? team)
    {
        var player = GetCharacter(career.CharacterId);
        var day = slot.Day;
        if (!settling)
        {
            if (career.Sport?.Any(s => s.Day == day) == true) return CourtBlock.Closed;
            if (career.Sport?.LastOrDefault() is { Result: null }) return CourtBlock.Booked;
        }
        if (career.SportsReturn(day) != null) return CourtBlock.Recovering;
        if (career.SocietyDay(day)!=null) return CourtBlock.Busy;
        if (player.Age(day) < CourtSlot.MinimumAge) return CourtBlock.Adults;
        var club = _world.Clubs[player.ClubAffinity];
        if ((slot.Meet == null && club.HomeVenueId != slot.Venue) || !_world.Venues.ContainsKey(slot.Venue) || LocalityOf(player) != club.City)
            return CourtBlock.Location;
        if (slot.Meet is { } meet)
        {
            if (settling ? meet.ClosedOnArrival(_world, day) : meet.BlockedCrossing(_world,_world.CurrentDate,day))
                return CourtBlock.Border;
            if (!settling && day.DayNumber - _world.CurrentDate.DayNumber < meet.LeadDays) return CourtBlock.Departure;
        }
        if (slot.IsShift && !settling && career.CourtGrade(slot.Class, _world.CurrentDate) == 0)
            return slot.Class == CourtClass.Organize ? CourtBlock.HostExperience : CourtBlock.CoachExperience;
        if (!slot.Instructor.Present || slot.IsHall && (slot.Instructor.Specialty != slot.Class || slot.Instructor.Grade < 2))
            return CourtBlock.Staff;
        if (slot.ReturningOnly && career.HallRecord(slot.Class, day).Visits < HallAgreement.RequiredVisits)
            return CourtBlock.HallExperience;
        if (slot.Taken + career.GrantSeats(day) >= slot.Places) return CourtBlock.Full;
        if (_world.Fixtures.Any(f => f.Date == day && (_world.GroundIdOf(f) == slot.Venue ||
            _world.SupporterVenueOf(player.ClubAffinity, f) != null))) return CourtBlock.Fixture;
        if (InTransit(career,day)) return CourtBlock.Travelling;
        if (career.CityVisits?.Any(v => v.On == day && v.Activity == CityActivity.Training) == true)
            return CourtBlock.CityVisit;
        if (_world.CommunityEvents.Any(e => e.EventDate == day &&
            _world.Organizations[e.OrganizationId].Members.TryGetValue(player.Id, out var role) && WorldState.IsCurrentMember(role)))
            return CourtBlock.Busy;
        // A reservation already occupies the hours on the day of settlement.
        if (PersonalHoursBalance(day) < (settling ? 0 : slot.Hours)) return CourtBlock.Time;
        if (career.Health < CourtSlot.MinimumCondition) return CourtBlock.Health;
        var form = career.Conditioning(player, day);
        if (form.Fatigue > 0) return CourtBlock.Fatigue;
        if (slot.IsCup)
        {
            if (slot.Class == CourtClass.CupPlaces && career.Qualifier(day) == null) return CourtBlock.NoSemi;
            if (form.FootballClasses < LocalCupRound.RequiredClasses || form.FootballSkill < LocalCupRound.RequiredSkill)
                return CourtBlock.Qualify;
            if (team == null) return CourtBlock.Team;
            if (day == _world.CurrentDate && LocalCupRound.ClosedByWeather(_world.RandomSeed, slot)) return CourtBlock.Weather;
        }
        return _world.PersonalBalance(player.Id) < slot.Fee(rate) ? CourtBlock.Money : null;
    }

    public IReadOnlyList<CourtOffer> HallInvitations()
    {
        var career = ActiveCareer();
        if (career.Sport == null) return [];
        var person = GetCharacter(career.CharacterId);
        var today = _world.CurrentDate;
        var rate = _world.EconomyAt(person.ClubAffinity, today).Materials;
        var list = new List<CourtOffer>();
        foreach (var sport in career.Sport.Where(s => s.Assessment?.Decision == AssessmentResult.Qualified)
                     .Select(s => s.Hall!.Sport).Distinct().Order())
        {
            for (int i = 0; i < CourtSlot.Window && today.DayNumber + i <= DateOnly.MaxValue.DayNumber; ++i)
            {
                var day = today.AddDays(i);
                if (HallInvitation.Offer(_world,person,today,day,sport,career.Sport,career.Sport.Count) is not { } entry) continue;
                var slot = entry.Slot(day);
                list.Add(new(slot,rate,CourtBlocked(career,slot,rate,false,null)));
            }
        }
        return list;
    }

    public HallAssessment? AssessmentFor(CourtOffer offer)
    {
        if (offer.Block != null || !offer.Slot.IsHall ||
            PersonalHoursBalance(offer.Slot.Day) < offer.Slot.Hours + HallAssessment.ExtraHours) return null;
        var career = ActiveCareer();
        if (career.CityVisits?.Any(v => v.On == offer.Slot.Day && v.Activity == CityActivity.Training) == true) return null;
        var history = career.Sport;
        return HallAssessment.Quote(offer.Slot, history ?? [], history?.Count ?? 0);
    }

    public CourtSession RegisterForCourt(CourtOffer offer, bool acceptHallRules = false, HallAssessment? assessment = null)
    {
        var career = ActiveCareer();
        if ((offer.Slot.IsHall || offer.Slot.Meet != null) && !acceptHallRules)
            throw new InvalidOperationException("Review and accept the hall rules for this date.");
        var current = offer.Slot.Meet != null ? HallInvitations() : CourtCalendar(offer.Slot.IsShift,
            offer.Slot.Day, offer.Shift?.Volunteers?.First, offer.Slot.IsHall);
        if (offer.Block != null || !current.Contains(offer) ||
            assessment != null && assessment != AssessmentFor(offer))
            throw new InvalidOperationException("The selected court session is unavailable.");
        var day = _world.CurrentDate;
        var slot = offer.Slot;
        var receipt = AddPersonalHistory(CourtSession.Booked, CourtSession.BookingText(slot, offer.Rate, offer.Shift, offer.Hall, assessment),
            CourtSession.BookingLinks(career.CharacterId, slot.Venue, offer.Partners, offer.Shift, slot.Meet));
        var session = new CourtSession(slot.Venue, slot.Day, day, offer.Rate, receipt.Id)
            { Entered = offer.Partners, Shift = offer.Shift, Hall = offer.Hall, Assessment = assessment, Meet = slot.Meet };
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
        var player = GetCharacter(career.CharacterId);
        var team = slot.IsCup ? CourtVolunteers(player, slot.Day, session.Entered) : null;
        var result = CourtBlocked(career, slot, session.Rate, true, team) switch
        {
            null => CourtResult.Completed,
            CourtBlock.Time or CourtBlock.CityVisit or CourtBlock.Travelling => CourtResult.NoTime,
            CourtBlock.Health or CourtBlock.Fatigue => CourtResult.RestNeeded,
            CourtBlock.Money => CourtResult.InsufficientFunds,
            CourtBlock.Border => CourtResult.BorderClosed,
            CourtBlock.Team => CourtResult.TeamUnavailable,
            CourtBlock.Weather => CourtResult.Weather,
            _ => CourtResult.VenueClosed
        };
        if (result == CourtResult.Completed && !SubmittedRosterAvailable(player, session))
            result = CourtResult.ParticipantUnavailable;
        if (result == CourtResult.Completed && slot.IsCup)
        {
            var form = career.Conditioning(player, slot.Day.AddDays(-1));
            var round = LocalCupRound.Play(_world.RandomSeed, slot, form, team!, career.Qualifier(slot.Day)?.Round);
            session = session with { Round = round };
        }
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
            if (session.Meet is { } entry)
                session = session with { Placement = entry.Judge(_world.RandomSeed, slot.Day) };
            if (session.Assessment is { } test)
                session = session with { Assessment = test with { Decision = test.Resolve(_world.RandomSeed, slot) } };
        }
        session = session with { Result = result, ClosedOn = _world.CurrentDate };
        var record = AddPersonalHistory(CourtSession.Settled, session.OutcomeText(), session.References(career.CharacterId));
        session = session with { Record = record.Id };
        career.Sport![^1] = session;
        return session;
    }
}
