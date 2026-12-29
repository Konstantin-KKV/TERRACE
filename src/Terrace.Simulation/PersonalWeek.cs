using Terrace.Core;

namespace Terrace.Simulation;

public sealed record PersonalDatePlan(DateOnly Day, int HoursLeft, int Reserved, int HomeOrClass,
    bool FamilyVisit, bool Travelling, PersonalEmployment Work, CitySession? Local,
    IReadOnlyList<DecisionEntry> Decisions);

public sealed record PersonalWeek(CareerAim Aim, PersonalPayWeek Pay, HouseholdForecast? Household,
    ContributionForecast? Dues, IReadOnlyList<PersonalDatePlan> Dates);

public sealed partial class CampaignSimulator
{
    // One immutable view of the current seven days. No simulated future world,
    // extra booking or invented credit. The city still checks at the door.
    public PersonalWeek PreviewPersonalWeek()
    {
        var career = ActiveCareer();
        var person = GetCharacter(career.CharacterId);
        var aim = career.Aims?.LastOrDefault()?.Aim ?? CareerAim.None;
        var start = _world.CurrentDate;
        var end = start.AddDays(6);
        var monday = PersonalCareer.NextPayDay(start);
        var pay = career.PayWeek(monday,_world.EconomyAt(person.ClubAffinity,monday).HouseholdIncome);
        var decisions = JournalThrough(end).ToLookup(d=>d.On);
        var local = LocalChoices(career,aim,7).ToLookup(s=>s.Day);
        var dates = Enumerable.Range(0,7).Select(offset =>
        {
            var day = start.AddDays(offset);
            var remaining = PersonalHoursBalance(day);
            var reserved = PersonalDayHours(career,day) - remaining;
            var travelling = InTransit(career,day);
            return new PersonalDatePlan(day,remaining,reserved,career.ReservedAtHomeOrCollege(day),
                career.SundayBooking(day) != null,travelling,career.EmploymentOn(day),
                travelling ? null : local[day].FirstOrDefault(),decisions[day].ToArray());
        }).ToArray();
        return new(aim,pay,PreviewHousehold(),PreviewMemberDues(),dates);
    }
}
