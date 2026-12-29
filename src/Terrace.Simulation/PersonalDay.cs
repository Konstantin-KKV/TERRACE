using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>A current offer to inspect. The activity or host checks the price and calendar again at acceptance.</summary>
public sealed record PersonalDayOption(CitySession? Visit, PersonalActionKind? Activity, int Hours, decimal Cost)
{
    public DailyReserve? Reserve { get; init; }
}

public sealed record DailyReserve(DateOnly Due, decimal Margin, decimal Price, PersonalActionKind? Activity,
    CityActivity? Meeting, decimal BillReduction);

public sealed partial class CampaignSimulator
{
    private static bool InterestFits(CareerAim aim,CityActivity activity) => aim switch
    {
        CareerAim.Press or CareerAim.Artwork => activity is CityActivity.PrintTable or CityActivity.Square,
        CareerAim.LocalSport => activity == CityActivity.Training,
        CareerAim.Archive or CareerAim.Collecting => activity is CityActivity.Exhibition or CityActivity.ClubShop,
        CareerAim.Community or CareerAim.Mentor => true,
        _ => false
    };

    private IEnumerable<CitySession> LocalChoices(PersonalCareer career,CareerAim aim,int days) =>
        LocalHosts(LocalityOf(GetCharacter(career.CharacterId))).SelectMany(o => CityCalendar(o.Id,days,true))
            .Where(s => s.Block == null && s.Host.HasValue)
            .OrderByDescending(s => InterestFits(aim,s.Activity)).ThenBy(s => s.Cost)
            .ThenBy(s => s.Group.Value).ThenBy(s => s.Activity);

    public PersonalDayOption? PersonalDayAlternative()
    {
        var career = ActiveCareer();
        var today = _world.CurrentDate;
        if (InTransit(career,today) || PersonalFreeHours(today) <= 0) return null;
        var aim = career.Aims?.LastOrDefault()?.Aim ?? CareerAim.None;
        PersonalDayOption? Offer(PersonalActionKind kind)
        {
            if (PersonalActivityUnavailableReason(kind) != null) return null;
            var (hours,cost) = ActivityTerms(kind);
            return new(null,kind,hours,cost);
        }

        // Only the suggested shortcut protects the current household estimate.
        // Leave the full calendar and every individually affordable action available.
        var budget = PreviewHousehold();
        if (budget != null && (budget.Shortfall > 0 || aim == CareerAim.Home && career.NeedsCover(budget.Due))
            && Offer(PersonalActionKind.Housework) is { } help) return help;
        if (career.Health < 50 && Offer(PersonalActionKind.Rest) is { } rest) return rest;

        var sessions = LocalChoices(career, aim, 1).ToArray();
        PersonalDayOption Meeting(CitySession meeting) => new(meeting, null, CityVisit.Hours, meeting.Cost);
        var preferred = aim switch
        {
            CareerAim.Specialist => Offer(PersonalActionKind.Study),
            CareerAim.Home when career.FamilySupport < 100 => Offer(PersonalActionKind.Family),
            CareerAim.Artwork or CareerAim.Press when !sessions.Any(s => InterestFits(aim, s.Activity)) =>
                Offer(PersonalActionKind.Volunteer),
            _ => null
        };
        var first = preferred ?? (sessions.Length == 0 ? null : Meeting(sessions[0]));
        if (first == null && career.Health < 100) first = Offer(PersonalActionKind.Rest);
        if (first == null && career.FamilySupport < 100) first = Offer(PersonalActionKind.Family);
        if (first == null || budget == null || first.Cost <= budget.Remaining) return first;

        // A bill may be covered today, yet a paid course or meeting would
        // consume more than the current margin. Do not promise future income,
        // relief, or a place at this meeting after another action.
        var alternative = Offer(PersonalActionKind.Housework);
        if (alternative == null && sessions.FirstOrDefault(s => s.Cost <= budget.Remaining) is { } local)
            alternative = Meeting(local);
        if (alternative == null && career.Health < 100) alternative = Offer(PersonalActionKind.Rest);
        return alternative == null ? null : alternative with
        {
            Reserve = new(budget.Due, budget.Remaining, first.Cost, first.Activity, first.Visit?.Activity,
                alternative.Activity == PersonalActionKind.Housework ? budget.CookingSaving(career) : 0m)
        };
    }
}
