using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    // Asked only for a currently blocked trip. Keep the original route,
    // its actual stage hours and every existing obligation on both dates.
    private AwayShift? PreviewAwayShift(PersonalCareer career,Fixture fixture,int matchHours,
        int minimumHealth,GroupTravelHours? route = null)
    {
        var day = fixture.Date;
        var today = _world.CurrentDate;
        if (career.Employment != PersonalEmployment.FullTime || GetCharacter(career.CharacterId).Age(today) < 18 ||
            career.Health < minimumHealth || career.AwayShifts().Any(s => s.Match.DayNumber / 7 == day.DayNumber / 7) ||
            AwayShift.Plan(today,day,matchHours,route?.Outward > 0,career.ContractOn(today)) is not { } swap ||
            ItineraryAt(career,swap.WorkOn) != null || PersonalHoursBalance(swap.WorkOn) < swap.Hours ||
            PersonalHoursBalance(day) + swap.Hours != matchHours) return null;
        if (route != null)
            foreach (var (date,hours) in route.Stages(day))
                if (ItineraryAt(career,date) != null || date != day && PersonalHoursBalance(date) < hours)
                    return null;
        return swap;
    }

    public void CommitPersonalAwayShift(FixtureId id,OrganizationId group) =>
        CommitAwayDay(id,AwayDayChoice.WithGroup,group,true);

    public void BookPersonalTripWithShift(FixtureId id,PersonalTravel travel) => BookPersonalTrip(id,travel,true);

    // This is a forecast at today's prices, never a promise of future transport.
    private bool GroupTravelShortfall(OrganizationId owner,Fixture fixture)
    {
        var group = GetOrganization(owner);
        var budget = _autonomousMatchdayPlanning && !IsPlayerControlled(owner)
            ? NpcMatchBudget(group,fixture,MatchdayVenue.Away) : group.Cash;
        return !AvailableMatchdayOptions(group,fixture,MatchdayVenue.Away)
            .Any(o => QuoteMatchdayOption(group,o,fixture).Cost <= budget);
    }
}
