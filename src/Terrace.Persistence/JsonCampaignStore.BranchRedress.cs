using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateBranchRedress(WorldState world,int version)
    {
        if (version<RedressVersion && world.RegionalBranches.Count==0 && !world.History.Exists(BranchRedress.Signed))
            return;
        var receipts=world.History.Where(BranchRedress.Signed).ToList();
        if (receipts.Count==0 && version==RedressVersion || receipts.Count>0 && version<RedressVersion)
            throw new InvalidDataException("A separation agreement requires its receipt format.");
        var transfers=world.Transactions.Where(t=>t.Category==BranchRedress.Category).ToList();
        foreach(var link in world.RegionalBranches)
        {
            if(link.Split is not {Kind:SplitKind.Contested} split) continue;
            var claims=world.RelationshipFacts.Where(f=>f.SourceHistoryId==split.HistoryId &&
                f.Kind==RelationshipFactKind.Grievance && f.From==link.ParentId && f.To==link.BranchOrganizationId).ToArray();
            if(claims.Length!=1)
                throw new InvalidDataException("Missing or repeated separation objection.");
            var objection=claims[0];
            if(objection.ResolvedOn is not { } day) continue;
            var receipt=receipts.FirstOrDefault(e=>e.RelatedEntityIds.Contains(objection.Id.Value));
            if(receipt==null || receipt.Date!=day || day>world.CurrentDate || day<split.On)
                throw new InvalidDataException("Missing separation settlement.");
            receipts.Remove(receipt);
            var partial=receipt.Type==BranchRedress.Half;
            var amount=split.Settlement==AllocationSettlement.KeepAsFinalGrant?BranchRedress.Payment(split,partial):0m;
            var ids=receipt.RelatedEntityIds.ToArray();
            if(ids.Length!=(amount>0?8:6) || partial && amount<=0)
                throw new InvalidDataException("Unexpected separation payments.");
            var talk=world.History.FindIndex(h=>h.Id.Value==ids[4]);
            var work=world.Choreographies.FirstOrDefault(c=>c.Outcome?.HistoryId.Value==ids[5]);
            if (talk<=world.History.FindIndex(h=>h.Id==split.HistoryId) ||
                !BranchRedress.Discussion(world.History[talk],link) ||
                day.DayNumber-world.History[talk].Date.DayNumber>BranchRedress.ReviewDays ||
                work?.Outcome is not { } outcome || !BranchRedress.JointWork(work,link) ||
                world.History[talk].Date>work.ConfirmedOn || outcome.ResolvedOn<work.ConfirmedOn ||
                day.DayNumber-outcome.ResolvedOn.DayNumber<BranchRedress.DaysAfterMatch)
                throw new InvalidDataException("Missing dialogue or joint activity.");
            var order=world.History.FindIndex(h=>h.Id==work.ConfirmationHistoryId);
            var match=world.History.FindIndex(h=>h.Id==outcome.HistoryId);
            var meeting=world.History[talk];
            if(order<=talk || match<=order || match>=world.History.IndexOf(receipt) ||
                world.History[order].Type!="ChoreographyConfirmed" || world.History[match].Type!="ChoreographyOutcome" ||
                world.History[order].Date!=work.ConfirmedOn || world.History[match].Date!=outcome.ResolvedOn ||
                !world.Transactions.Any(t=>t.Id==meeting.RelatedEntityIds.Last() && t.Date==meeting.Date &&
                    t.Amount<0 && t.Source==meeting.RelatedEntityIds.First().ToString() && t.Category=="Relations"))
                throw new InvalidDataException("Separation record out of order or meeting unpaid.");
            Guid? paid=null,received=null;
            if(amount>0)
            {
                paid=ids[6]; received=ids[7];
                if(paid==received || transfers.RemoveAll(t=>t.Id==paid && t.Amount==-amount && t.Date==day &&
                    t.Source==link.BranchOrganizationId.Value.ToString())!=1 ||
                    transfers.RemoveAll(t=>t.Id==received && t.Amount==amount && t.Date==day &&
                    t.Destination==link.ParentId.Value.ToString())!=1)
                    throw new InvalidDataException("Unbalanced separation payment.");
            }
            var expected=BranchRedress.Receipt(link,objection,meeting.Id,outcome.HistoryId,day,partial,paid,received);
            if(receipt.Id!=expected.Id || receipt.Description!=expected.Description || receipt.Provenance!=expected.Provenance ||
                !receipt.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds) ||
                receipt.RestrictedTo is not {Count:2} || !receipt.RestrictedTo.ToHashSet().SetEquals(expected.RestrictedTo!))
                throw new InvalidDataException("The private settlement has changed.");
        }
        if(receipts.Count>0 || transfers.Count>0) throw new InvalidDataException("Unlinked separation entry.");
    }
}
