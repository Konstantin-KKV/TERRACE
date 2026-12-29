using Terrace.Core;

namespace Terrace.Simulation;

public sealed record ContributionForecast(DateOnly Day, decimal Assessed, decimal Paid)
{
    public bool AllPaused { get; init; }
}

public sealed partial class CampaignSimulator
{
    // Debit this member's contribution to the clearing account. The group still
    // receives exactly one combined transfer, reduced by any waived share.
    private decimal CollectMemberDues(Organization group, DateOnly day)
    {
        var total = _world.MonthlyDues(group, day);
        if (total == 0 || _world.Career is not { Opening: not null } career ||
            !WorldState.OwesDues(group.Members.GetValueOrDefault(career.CharacterId))) return total;
        var other = group.Members.Count(m => WorldState.OwesDues(m.Value)) - 1;
        var without = _world.DuesForHeadcount(group, day, other);
        var share = total - without;
        var paid = _world.PersonalBalance(career.CharacterId) >= career.ProtectedSavings(day) + share ? share : 0;
        var statement = new MemberContribution(day, group.Id, other + 1, paid);
        (career.Contributions ??= []).Add(statement);
        if (paid > 0) _world.Transactions.Add(new FinancialTransaction(statement.DebitId(career), day,
            -paid, career.CharacterId.Value.ToString(), "Members", MemberContribution.Ledger));
        return without + paid;
    }

    // Assume the current roster, shifts and commitments continue. The actual
    // assessment follows payroll, household and match settlement on the first.
    public ContributionForecast? PreviewMemberDues()
    {
        var career = ActiveCareer();
        return ForecastMemberDues(career, _world.PersonalBalance(career.CharacterId));
    }

    private ContributionForecast? ForecastMemberDues(PersonalCareer career, decimal cash)
    {
        if (career.Opening == null) return null;
        var today = _world.CurrentDate;
        var day = new DateOnly(today.Year, today.Month, 1).AddMonths(1);
        var groups = _world.Organizations.Values.Where(g =>
            !_world.IsDissolved(g.Id) && WorldState.OwesDues(g.Members.GetValueOrDefault(career.CharacterId))).OrderBy(g => g.Id.Value).ToArray();
        if (groups.Length == 0) return null;
        for (var monday = PersonalCareer.NextPayDay(today); monday <= day; monday = monday.AddDays(7))
        {
            var rate = _world.EconomyAt(GetCharacter(career.CharacterId).ClubAffinity, monday).HouseholdIncome;
            cash += career.PayWeek(monday, rate).Amount;
            if (HouseholdDue(career, monday))
                cash = Math.Max(0, cash - career.WeeklyCost(monday, career.HasHousework(monday), forecast: true)
                    - (career.NeedsCover(monday) ? PersonalCareer.CoverCost : 0m));
        }
        decimal assessed = 0, paid = 0;
        var allPaused = true;
        foreach (var group in groups)
        {
            if (DuesCovered(group.Id, day)) continue;
            allPaused = false;
            var count = group.Members.Count(m => WorldState.OwesDues(m.Value));
            var amount = _world.MonthlyDues(group, day) - _world.DuesForHeadcount(group, day, count - 1);
            assessed += amount;
            if (cash - paid >= career.ProtectedSavings(day) + amount) paid += amount;
        }
        return new(day, assessed, paid) { AllPaused = allPaused };
    }
}
