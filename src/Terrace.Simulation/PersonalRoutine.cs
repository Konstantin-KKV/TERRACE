using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>A one-use preview of ordinary activities from the same weekday.
/// No stored order, rebooking of a meeting, or automatic debit on advance.</summary>
public sealed record PersonalRoutine(CharacterId Actor, DateOnly Today, IReadOnlyList<PersonalActivity> Sources,
    int Hours, decimal Cost, int FreeBefore, decimal CashBefore, int Health, int Support,
    int Classes, int HealthAfter, int SupportAfter, HouseholdForecast? Household, string? Blocked);

public sealed partial class CampaignSimulator
{
    // Identical limits and ordering when previewing and doing the work.
    private (int Health,int Support) ActivityEffects(PersonalActionKind kind,int health,int support) => kind switch
    {
        PersonalActionKind.Rest => (PlannedRest.Recover(health), support),
        PersonalActionKind.Family => (health, Math.Min(100,support+PersonalCareer.VisitSupport)),
        PersonalActionKind.Housework => (health, Math.Min(100,support+5)),
        PersonalActionKind.Volunteer => (Math.Max(0,health-WorkshopShiftHealth()), support),
        _ => (health,support)
    };

    /// <summary>Immediate effects before the next simulation tick. The quote is never saved
    /// and never grants permission to bypass the checks at the time of the command.</summary>
    public (int Health, int Support) PreviewActivityEffects(PersonalActionKind kind)
    {
        var career = ActiveCareer();
        return ActivityEffects(kind, career.Health, career.FamilySupport);
    }

    public PersonalRoutine? PreviewPersonalRoutine()
    {
        var career=ActiveCareer();
        var today=_world.CurrentDate;
        if (today.DayNumber<7 || InTransit(career,today)) return null;
        var last=today.AddDays(-7);
        // Only ordinary dated work. Never renew a four-Sunday arrangement,
        // bill a visit that was prepaid, or repeat a specific match report.
        var candidates=career.Activities.Where(a=>a.On==last && a.ReportNumber==null &&
            (a.Kind is PersonalActionKind.Rest or PersonalActionKind.Family or PersonalActionKind.Study
                or PersonalActionKind.Housework or PersonalActionKind.Volunteer) &&
            (a.Kind!=PersonalActionKind.Family || a.TransactionId.HasValue)).ToArray();
        if (candidates.Length==0) return null;
        // An answer to a host, a commissioned shift or work for a specific
        // issue is a separate choice. Only offer independent journal lines.
        var history=_world.History.Where(h=>h.Date==last).ToArray();
        var sources=candidates.Where(a=>history.Any(h=>h.Id==a.RecordId && h.Type=="PersonalActivity" &&
                h.RelatedEntityIds.Count==(a.TransactionId.HasValue ? 2 : 1)) &&
            !history.Any(h=>h.RelatedEntityIds.Contains(a.RecordId.Value))).ToArray();
        if (sources.Length==0 || sources.DistinctBy(a=>a.Kind).Count()!=sources.Length) return null;
        var hours=sources.Sum(a=>ActivityTerms(a.Kind).Hours);
        var cost=sources.Sum(a=>ActivityTerms(a.Kind).Cost);
        int free=PersonalFreeHours(today);
        var money=_world.PersonalBalance(career.CharacterId);
        var reason=sources.Select(a=>PersonalActivityUnavailableReason(a.Kind)).FirstOrDefault(r=>r!=null);
        if (free<hours) reason=$"This takes {hours} free hours.";
        else if (money<cost) reason=$"This costs {cost:0.00} units from your personal funds.";
        int health=career.Health, support=career.FamilySupport;
        foreach (var a in sources) (health,support)=ActivityEffects(a.Kind,health,support);
        return new(career.CharacterId,today,Array.AsReadOnly(sources),hours,cost,free,money,career.Health,
            career.FamilySupport,career.EducationSessions,health,support,PreviewHousehold(),reason);
    }

    public void RepeatPersonalRoutine(PersonalRoutine expected)
    {
        var live=PreviewPersonalRoutine();
        if (live==null || (expected with {Sources=live.Sources})!=live ||
            !live.Sources.SequenceEqual(expected.Sources))
            throw new InvalidOperationException("Review today's routine again.");
        if (live.Blocked!=null) throw new InvalidOperationException(live.Blocked);
        // Each kind occurs at most once and has fixed terms. Both aggregate
        // resources and all per-kind conditions passed before the first write.
        foreach (var item in live.Sources) DoPersonalActivity(item.Kind);
    }
}
