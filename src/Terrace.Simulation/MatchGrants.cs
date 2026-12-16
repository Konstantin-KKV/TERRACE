using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<MatchGrant> MatchGrants(OrganizationId owner)
    {
        if (!IsPlayerControlled(owner) || !MatchGrant.LocalProjects(_world,GetOrganization(owner))) return [];
        var funds=_world.RestrictedFunds.Where(f=>f.HolderId==owner && f.Source==FundSource.Fundraising &&
            f.IsOpen && f.Balance>0 && f.PurposeId is BranchPolicy.LocalBanner or BranchPolicy.AwayTravel).ToArray();
        if (funds.Length==0) return [];
        var paid=_world.RestrictedFunds.Where(f=>f.HolderId==owner).SelectMany(f=>f.Movements)
            .Where(m=>m.Kind==FundMovementKind.Released).Select(m=>m.ExpenseId).ToHashSet();
        List<MatchGrant> offers=[];
        foreach (var booking in _world.MatchdayPlans.Where(p=>p.OrganizationId==owner && p.Outcome is {Attendance:>0} o
            && _world.CurrentDate.DayNumber-o.ResolvedOn.DayNumber<MatchGrant.Days).OrderByDescending(p=>p.Outcome!.ResolvedOn))
            foreach (var gifts in funds)
                if (MatchGrant.Quote(_world,gifts,gifts.Balance,booking,_world.CurrentDate) is { } offer &&
                    !paid.Contains(offer.Expense)) offers.Add(offer);
        return offers;
    }

    public EventId SettleMatchGrant(MatchGrant offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        if (!MatchGrants(offer.Owner).Contains(offer))
            throw new InvalidOperationException("Recheck this group's receipt, attendance and remaining donations.");
        var fund=_world.RestrictedFunds.Single(f=>f.Id==offer.Fund);
        var plan=_world.MatchdayPlans.Single(p=>p.Id==offer.Plan);
        var owner=GetOrganization(offer.Owner);
        var payment=_world.NextDeterministicGuid();
        var minute=AddRestrictedHistory(MatchGrant.Evidence,offer.Text,[offer.Owner],offer.References(plan,payment));
        var release=new FundMovement(offer.On,FundMovementKind.Released,offer.Amount,offer.Source,payment,minute.Id)
            {ExpenseId=offer.Expense,FundingPurposeId=offer.Purpose};
        var changed=fund with {Movements=fund.Movements.Append(release).ToArray()};
        ReplaceFund(fund,changed.Balance==0 ? changed with {ClosedOn=offer.On} : changed);
        _world.Transactions.Add(new FinancialTransaction(payment,offer.On,offer.Amount,offer.Source,
            offer.Owner.Value.ToString(),MatchGrant.Account));
        _world.Organizations[offer.Owner]=owner with {Cash=owner.Cash+offer.Amount};
        return minute.Id;
    }
}
