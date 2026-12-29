using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static HashSet<int> ValidateTicketShifts(WorldState world,int version)
    {
        var career = world.Career;
        var moved = career?.AwayShifts().Any() == true;
        if (moved ? version < AwayShiftFormatVersion : version == AwayShiftFormatVersion)
            throw new InvalidDataException("A moved shift does not match the save format.");
        var weeks = new HashSet<int>();
        if (career == null) return weeks;
        var index = IndexFor(world);
        var club = world.Characters[career.CharacterId].ClubAffinity;
        foreach (var trip in career.Trips)
        {
            if (trip.Shift == null)
            {
                // Second-club receipts use the fifth reference for their validated declaration.
                if (trip.OtherSide == null && trip.Stay == null && trip.Travel is PersonalTravel.AwayRail or PersonalTravel.AwayBus or PersonalTravel.AwayExpress &&
                    index.History[trip.BookedId].Any(h => h.RelatedEntityIds.Count > 4))
                    throw new InvalidDataException("A private ticket is missing its work agreement.");
                continue;
            }
            var shift = trip.Shift;
            var fixture = index.Fixtures[trip.FixtureId].Single();
            if (trip.Travel is not (PersonalTravel.AwayRail or PersonalTravel.AwayBus or PersonalTravel.AwayExpress) ||
                CityJourneyRegistry.ForVisitor(world,club,fixture) is not { } route ||
                index.History[trip.BookedId] is not [{ RestrictedTo.Count: 0 } receipt] ||
                !receipt.RelatedEntityIds.SequenceEqual([trip.Id.Value,career.CharacterId.Value,fixture.Id.Value,
                    trip.TransactionId,shift.Contract.Value]))
                throw new InvalidDataException("Missing the private ticket or full-time contract.");
            int prior = career.Trips.Count(t => t.Venue == MatchdayVenue.Away &&
                t.Result is PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup &&
                index.Fixtures[t.FixtureId].Single().Date <= trip.BookedOn)
                + (career.AwayDays?.Count(d => d?.Result == AwayDayResult.Travelled && d.Day <= trip.BookedOn) ?? 0);
            int km = route.Journey.Kilometres;
            var amount = AwayShift.TicketPrice(trip.Travel,km);
            if (trip.Cost != world.EconomyAt(club,trip.BookedOn).Quote(amount,true) ||
                trip.Hours != AwayShift.TicketHours(trip.Travel,km,prior >= 2))
                throw new InvalidDataException("A moved shift changed the ticket price or its travel hours.");
            ValidateAwayShift(world,career,trip.BookedOn,trip.BookedId,fixture.Date,trip.Hours,false,shift,weeks);
        }
        return weeks;
    }

    // Payroll has already verified the dated contract changes. The history order
    // distinguishes accepting a new job before signing from changing it afterwards.
    private static void ValidateAwayShift(WorldState world,PersonalCareer career,DateOnly chosen,EventId record,
        DateOnly match,int hours,bool staged,AwayShift shift,HashSet<int> weeks)
    {
        if (world.Characters[career.CharacterId].Age(chosen) < 18 || !weeks.Add(match.DayNumber / 7) ||
            AwayShift.Plan(chosen,match,hours,staged,shift.Contract) != shift)
            throw new InvalidDataException("A moved shift needs a separate earlier weekday in the same payroll week.");
        var changes = career.WorkChanges ?? [];
        int decision = world.History.FindIndex(h => h.Id == record);
        var contract = career.StartedId;
        var job = changes.FirstOrDefault()?.Before ?? career.Employment;
        foreach (var change in changes)
        {
            if (change.Day > chosen || change.Day == chosen &&
                world.History.FindIndex(h => h.Id == change.RecordId) > decision)
            {
                if (change.Day >= shift.WorkOn && change.Day <= match)
                    throw new InvalidDataException("Employment changed during a worked shift exchange.");
                break;
            }
            contract = change.RecordId;
            job = change.After;
        }
        if (decision < 0 || job != PersonalEmployment.FullTime || shift.Contract != contract)
            throw new InvalidDataException("A moved shift requires the original full-time contract.");
    }
}
