using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // A grant is a typed release in the existing fund book. Rebuild the quote at the
    // movement's position, not at today's balance or with today's membership.
    private static void ValidateMatchGrants(WorldState world, int version)
    {
        var minutes=world.History.Where(h=>h.Type==MatchGrant.Evidence).ToList();
        var payments=world.Transactions.Where(t=>t.Category==MatchGrant.Account).ToList();
        var used=new HashSet<MatchdayPlanId>();
        foreach (var fund in world.RestrictedFunds)
        {
            decimal held=0;
            DateOnly prior=fund.CreatedOn;
            foreach (var move in fund.Movements)
            {
                if (move.ExpenseId?.StartsWith(MatchGrant.Prefix,StringComparison.Ordinal)==true)
                {
                    if (version<MatchGrantVersion || move.Kind!=FundMovementKind.Released ||
                        move.On<prior || move.On>world.CurrentDate || move.On>fund.ClosedOn ||
                        !Guid.TryParseExact(move.ExpenseId[MatchGrant.Prefix.Length..],"N",out var key) ||
                        world.MatchdayPlans.FirstOrDefault(b=>b.Id.Value==key) is not { } booking ||
                        !used.Add(booking.Id) ||
                        MatchGrant.Quote(world,fund,held,booking,move.On) is not { } claim ||
                        claim.Amount!=move.Amount || move.Description!=claim.Source ||
                        move.FundingPurposeId!=claim.Purpose || claim.Expense!=move.ExpenseId ||
                        payments.FirstOrDefault(t=>t.Id==move.TransactionId) is not { } payment ||
                        payment.Source!=claim.Source || payment.Destination!=claim.Owner.Value.ToString() ||
                        payment.Amount!=claim.Amount || payment.Date!=claim.On ||
                        minutes.FirstOrDefault(h=>h.Id==move.HistoryId) is not { } record ||
                        record.Date!=claim.On || record.RestrictedTo is not {Count:1} viewers || viewers.First()!=claim.Owner ||
                        record.Description!=claim.Text || record.Provenance!=DataProvenance.Simulated ||
                        !record.RelatedEntityIds.SequenceEqual(claim.References(booking,payment.Id)))
                        throw new InvalidDataException("A match reimbursement needs its original invoice, attendees, donors and private receipt.");
                    payments.Remove(payment);
                    minutes.Remove(record);
                }
                held+=move.Kind==FundMovementKind.Credit ? move.Amount : -move.Amount;
                prior=move.On;
            }
        }
        if (minutes.Count!=0 || payments.Count!=0 || version==MatchGrantVersion && used.Count==0)
            throw new InvalidDataException("Matchday reimbursement records must reconcile with the restricted book.");
    }
}
