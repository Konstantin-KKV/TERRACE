using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>A current offer to inspect. The activity or host checks the price and calendar again at acceptance.</summary>
public sealed record PersonalDayOption(CitySession? Visit, PersonalActionKind? Activity, int Hours, decimal Cost);

public sealed partial class CampaignSimulator
{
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

        // Do not suggest spending the household reserve while the player can still reduce a shortfall.
        var budget = PreviewHousehold();
        if (budget is { Shortfall: > 0 } && Offer(PersonalActionKind.Housework) is { } help) return help;
        if (career.Health < 50 && Offer(PersonalActionKind.Rest) is { } rest) return rest;
        if (aim == CareerAim.Home && career.FamilySupport < 100 &&
            Offer(PersonalActionKind.Family) is { } family) return family;

        var local = LocalityOf(GetCharacter(career.CharacterId));
        bool Fits(CityActivity activity) => aim switch
        {
            CareerAim.Press or CareerAim.Artwork => activity is CityActivity.PrintTable or CityActivity.Square,
            CareerAim.LocalSport => activity == CityActivity.Training,
            CareerAim.Archive or CareerAim.Collecting => activity is CityActivity.Exhibition or CityActivity.ClubShop,
            CareerAim.Community or CareerAim.Mentor => true,
            _ => false
        };
        var session = LocalHosts(local).SelectMany(o => CityCalendar(o.Id,1,true))
            .Where(s => s.Block == null && s.Host != null)
            .OrderByDescending(s => Fits(s.Activity)).ThenBy(s => s.Cost)
            .ThenBy(s => s.Group.Value).ThenBy(s => s.Activity).FirstOrDefault();
        if (session != null) return new(session,null,CityVisit.Hours,session.Cost);

        if (aim == CareerAim.Specialist && Offer(PersonalActionKind.Study) is { } study) return study;
        if (aim is CareerAim.Artwork or CareerAim.Press && Offer(PersonalActionKind.Volunteer) is { } workshop)
            return workshop;
        if (career.Health < 100 && Offer(PersonalActionKind.Rest) is { } recovery) return recovery;
        if (career.FamilySupport < 100 && Offer(PersonalActionKind.Family) is { } together) return together;
        return null;
    }
}
