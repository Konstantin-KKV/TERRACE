using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>
/// Ordinary monthly operating costs for supporter groups in a two-division (PilotPyramid) campaign. The first eight
/// dues-paying members' dues stay with the group; 90% of every further member's dues goes to running the group.
/// Live classic groups renew excess member cards each July. Only ordinary cash is eligible, never debt.
/// </summary>
public sealed partial class CampaignSimulator
{
    public const string OperatingCostLedgerCategory = "Organization operations";
    public const string OperatingCostHistoryType = "OrganizationOperatingCostPaid";
    private const int OperatingCostFreeMembers = 8;
    private const decimal OperatingCostShare = 0.9m;

    /// <summary>
    /// A live classic group buys its stand supplies with the home order. The
    /// starter pack covers eight places. Each additional place uses one more
    /// share of materials at the current local price. Two-division groups
    /// already pay recurring costs, and exchange programmes keep their quotes.
    /// </summary>
    private decimal QuoteHomeMaterials(Organization group, Fixture fixture, MatchdayPlanOption option, EconomyRates rates)
    {
        // Opening a paid plan never reorders materials for a later roster or
        // reprices an old order after a change in local costs or campaign rules.
        if (MatchdayPlanRecord(group.Id, fixture.Id) is { } filed && filed.OptionId == option.Id)
            return filed.Cost;

        var amount = option.Cost;
        if (_recurringPilotSeasons && group.Members.Count > OperatingCostFreeMembers
            && fixture.Kind == FootballFixtureKind.Club && !PilotPyramid.IsEnrolled(_world)
            && _world.Seasons.Any(s => s.CompetitionId == PilotLeagueCalendar.CompetitionId && s.FixtureIds.Contains(fixture.Id)))
        {
            var places = SeatsFor(option.Capacity, FixtureRoster(group, fixture).Count);
            if (places > OperatingCostFreeMembers) amount = amount * places / OperatingCostFreeMembers;
        }
        return rates.Quote(amount, transport: false);
    }

    /// <summary>
    /// The uncapped operating cost <paramref name="owner"/> owes for the month containing <paramref name="on"/>, computed
    /// from its current dues-paying members and that month's dues rate. Zero for unknown groups,
    /// and for groups of eight or fewer dues-paying members. Side-effect free; suitable for UI previews.
    /// </summary>
    public decimal MonthlyOperatingCost(OrganizationId owner, DateOnly on)
    {
        if (!_world.Organizations.TryGetValue(owner, out var organization)) return 0m;
        var pyramid = PilotPyramid.IsEnrolled(_world);
        // Classic groups replace additional member cards and registers once at
        // the new season. Starter stock covers eight. No duplicate pyramid fee.
        if (!pyramid && (on.Month != PilotLeagueCalendar.WindowMonth || !ClassicAssembly(organization, 1))) return 0m;
        var dues = _world.MonthlyDues(organization, on);
        if (dues <= 0) return 0m;
        var retained = _world.MonthlyDues(organization, on, OperatingCostFreeMembers);
        var additional = dues - retained;
        if (additional <= 0) return 0m;
        return decimal.Floor(additional * (pyramid ? OperatingCostShare : 0.5m) * 100m) / 100m;
    }

    /// <summary>
    /// Pays this month's operating cost from ordinary cash, capped at the cash available. Call after dues are collected.
    /// At most one payment per group per calendar month; draws identifiers only when something is actually paid.
    /// </summary>
    private void PayMonthlyOperatingCosts(OrganizationId owner, DateOnly on)
    {
        if (!_world.Organizations.TryGetValue(owner, out var organization)) return;
        var cost = MonthlyOperatingCost(owner, on);
        if (cost <= 0) return;

        var ownerKey = owner.Value.ToString();
        if (_world.Transactions.Any(transaction => transaction.Category == OperatingCostLedgerCategory
                && transaction.Source == ownerKey && transaction.Date.Year == on.Year && transaction.Date.Month == on.Month)) return;

        var amount = Math.Min(cost, Math.Max(0m, organization.Cash));
        if (amount <= 0) return;

        _world.Organizations[owner] = organization with { Cash = organization.Cash - amount };
        var transactionId = _world.NextDeterministicGuid();
        var purpose = PilotPyramid.IsEnrolled(_world) ? "Monthly running costs" : "Season register and member cards";
        _world.Transactions.Add(new FinancialTransaction(transactionId, on, -amount, ownerKey, purpose, OperatingCostLedgerCategory));
        var shortfall = amount < cost ? $" It could only cover {amount:0.00} of the {cost:0.00} units due; the rest was not carried forward." : string.Empty;
        AddRestrictedHistory(OperatingCostHistoryType,
            $"{organization.Name} paid {amount:0.00} units from its ordinary cash for {purpose.ToLowerInvariant()}.{shortfall}",
            new[] { owner }, owner.Value, transactionId);
    }
}
