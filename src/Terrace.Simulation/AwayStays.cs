using Terrace.Core;

namespace Terrace.Simulation;

public enum StayBlock { Deadline, LocalCommitment, Time, Health, Money, Admission }

public sealed record AwayStayOffer(FixtureId Fixture, PersonalTravel Travel, DateOnly Reviewed, AwayStay Stay,
    decimal Funds, int Before, int During, int After, StayBlock? Block, DateOnly? ConflictDay);

public sealed partial class CampaignSimulator
{
    // Quoted separately from the day ticket. Inspecting a long journey can
    // never turn a one-day purchase into a more expensive overnight booking.
    public AwayStayOffer? PreviewAwayStay(FixtureId id, PersonalTravel travel)
    {
        var career = ActiveCareer();
        var who = career.CharacterId;
        var club = _world.PrimaryClub(who);
        var fixture = GetFixture(id);
        var day = fixture.Date;
        var now = _world.CurrentDate;
        if (day <= now || fixture.Result != null || career.Trips.Any(t => t.FixtureId == id) ||
            club != GetCharacter(who).ClubAffinity || GetCharacter(who).Age(now)<18 ||
            AwayStay.For(_world,club,fixture,travel,now,CareerPractice().KnowsAwayRoutine) is not { } stay)
            return null;
        var offer = QuotePersonalTrip(career,fixture,travel,stay:stay);
        if (offer.Passage != null || offer.Kilometres != stay.Kilometres) return null;
        int before = PersonalHoursBalance(stay.Departure());
        int during = PersonalHoursBalance(day);
        int after = PersonalHoursBalance(stay.ReturnOn());
        var balance = _world.PersonalBalance(who);
        AwayStayOffer Row(StayBlock? block,DateOnly? conflict=null) =>
            new(id,travel,now,stay,balance,before,during,after,block,conflict);
        if (now > stay.Deadline) return Row(StayBlock.Deadline,stay.Deadline);
        foreach (var (date,hours) in stay.Schedule.Stages(day))
        {
            if (InTransit(career,date) || ItineraryAt(career,date) != null ||
                career.SundayBooking(date) != null || SportingCommitment(career,date) ||
                career.OtherSportDay(date) || career.ReservedAtHomeOrCollege(date)>0 ||
                career.AwayDays?.Exists(d => d.Day == date) == true ||
                career.Trips.Any(t => !PersonalRefund.Closed(t) && GetFixture(t.FixtureId).Date == date) ||
                date != day && _world.FootballOn(club,date))
                return Row(StayBlock.LocalCommitment,date);
            if (PersonalHoursBalance(date)<hours) return Row(StayBlock.Time,date);
        }
        if (career.Health < MinimumTripHealth(travel)) return Row(StayBlock.Health);
        if (balance < stay.Total()) return Row(StayBlock.Money);
        return Row(offer.UnavailableReason == null ? null : StayBlock.Admission);
    }

    public void BookAwayStay(AwayStayOffer quote)
    {
        if (quote == null || quote.Block != null || PreviewAwayStay(quote.Fixture,quote.Travel) != quote)
            throw new InvalidOperationException("Recheck this fare, both nights and the dates away.");
        BookPersonalTrip(quote.Fixture,quote.Travel,false,stay:quote.Stay);
    }
}
