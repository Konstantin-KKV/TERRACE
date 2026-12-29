using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>A dated entry in the selected group's atlas. One fixture can
/// carry many people's stamps but only one group visit and one plan.</summary>
public sealed record AtlasVisit(FixtureId Fixture, DateOnly Date, string City, string Ground, int People,
    EventId Attendance, Guid? Payment, decimal? Cost);

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<AtlasVisit> AtlasVisits(OrganizationId owner)
    {
        if (_world.SelectedOrganizationId!=owner || _world.Career?.IsPersonalMode==true) return [];
        var plans=_world.MatchdayPlans.Where(p=>p.OrganizationId==owner && p.Outcome!=null && p.Cancellation==null)
            .ToDictionary(p=>p.Id);
        var account=owner.Value.ToString();
        var debits=_world.Transactions.Where(t=>t.Source==account && t.Amount<0).ToDictionary(t=>t.Id);
        var records = new List<AtlasVisit>();
        foreach (var party in _world.PassportStamps.Where(s=>s.OrganizationId==owner).GroupBy(s=>s.FixtureId))
        {
            var stamp=party.First();
            FinancialTransaction? payment=null;
            if (stamp.PlanId is { } id && plans.TryGetValue(id,out var plan) && plan.FixtureId==stamp.FixtureId &&
                plan.Outcome?.HistoryId==stamp.HistoryId &&
                debits.TryGetValue(plan.TransactionId,out var bill) && bill.Amount==-plan.Cost && bill.Date==plan.ConfirmedOn)
                payment=bill;
            // Keep the stamped place even if a club later moves or the city is
            // outside the available geometry. Do not reconstruct a missing bill.
            records.Add(new(stamp.FixtureId,stamp.Date,stamp.City,stamp.Ground,party.Count(),
                stamp.HistoryId,payment?.Id,-payment?.Amount));
        }
        return records.OrderByDescending(v=>v.Date).ThenBy(v=>v.Fixture.Value).ToArray();
    }
}
