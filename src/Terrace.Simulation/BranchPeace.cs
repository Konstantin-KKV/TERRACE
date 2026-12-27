using Terrace.Core;

namespace Terrace.Simulation;

public enum PeaceStep { Inactive, Meeting, JointDisplay, Reflection, Council, Trust, Cash, Ready, Settled }

public sealed record PeaceTerms(PeaceStep Step,OrganizationId Parent,decimal Cost,
    EventId? Talk=null,EventId? Display=null,EventId? Signed=null);

public sealed partial class CampaignSimulator
{
    // One objection belongs to one separation. Any other claim, missed
    // payment or obligation between these two groups remains in force.
    public PeaceTerms? RedressTerms(OrganizationId branch,bool compromise)
    {
        if (BranchLinkOf(branch) is not { Split:{Kind:SplitKind.Contested} split } link ||
            (compromise && (split.Settlement!=AllocationSettlement.KeepAsFinalGrant || split.SettledAmount<=0))) return null;
        var parent=link.ParentId;
        var claim=_world.RelationshipFacts.SingleOrDefault(f=>f.SourceHistoryId==split.HistoryId &&
            f.Kind==RelationshipFactKind.Grievance && f.From==parent && f.To==branch);
        if (claim==null) return null;
        var cost=split.Settlement==AllocationSettlement.KeepAsFinalGrant ? BranchRedress.Payment(split,compromise) : 0m;
        if(!claim.IsOpen)
        {
            var receipt=_world.History.FirstOrDefault(e=>BranchRedress.Signed(e) && e.RelatedEntityIds.Contains(claim.Id.Value));
            if(receipt==null || (receipt.Type==BranchRedress.Half)!=compromise) return null;
            var ids=receipt.RelatedEntityIds.ToArray();
            return new(PeaceStep.Settled,parent,cost,new(ids[4]),new(ids[5]),receipt.Id);
        }
        if (!IsPlayerControlled(branch) || _world.IsDissolved(parent) || _world.CollectivePaused(parent) ||
            _world.CollectivePaused(branch)) return new(PeaceStep.Inactive,parent,cost);
        var since=_world.History.FindIndex(h=>h.Id==split.HistoryId);
        var talks=_world.History.Skip(since+1).Where(h=>BranchRedress.Discussion(h,link) &&
            _world.CurrentDate.DayNumber-h.Date.DayNumber<=BranchRedress.ReviewDays).ToArray();
        if(talks.Length==0) return new(PeaceStep.Meeting,parent,cost);
        var start=_world.History.IndexOf(talks[0]);
        var work=_world.Choreographies.LastOrDefault(c=>BranchRedress.JointWork(c,link) &&
            c.ConfirmedOn>=talks[0].Date && _world.History.FindIndex(h=>h.Id==c.ConfirmationHistoryId)>start);
        if(work?.Outcome is not { } result) return new(PeaceStep.JointDisplay,parent,cost,talks[^1].Id);
        var order=_world.History.FindIndex(h=>h.Id==work.ConfirmationHistoryId);
        var talk=talks.Last(t=>_world.History.IndexOf(t)<order);
        PeaceTerms Quote(PeaceStep step)=>new(step,parent,cost,talk.Id,result.HistoryId);
        if(_world.CurrentDate.DayNumber-result.ResolvedOn.DayNumber<BranchRedress.DaysAfterMatch)
            return Quote(PeaceStep.Reflection);
        if(GetOrganization(parent).LeaderId==null || GetOrganization(branch).LeaderId==null ||
            OpenLeadershipDecision(branch)!=null || OpenLeadershipDecision(parent)!=null)
            return Quote(PeaceStep.Council);
        // Leaders at the founding group can accept a partial payment only
        // after trust has recovered and no repayment is overdue to them.
        var trust=_world.OrganizationRelationships.FirstOrDefault(r=>r.From==parent && r.To==branch)?.Trust??0;
        if(trust < (compromise?-5:-15) || compromise && _world.RelationshipFacts.Any(f=>f.Kind==RelationshipFactKind.Obligation &&
            f.From==branch && f.To==parent && f.IsOpen && f.DefaultedOn!=null)) return Quote(PeaceStep.Trust);
        return Quote(GetOrganization(branch).Cash<cost ? PeaceStep.Cash : PeaceStep.Ready);
    }

    public HistoricalEvent SettleSeparation(OrganizationId branch,bool compromise)
    {
        if(RedressTerms(branch,compromise) is not {Step:PeaceStep.Ready} offer)
            throw new InvalidOperationException("The separation terms have not been accepted.");
        var link=BranchLinkOf(branch)!;
        var local=GetOrganization(branch);
        var parent=GetOrganization(link.ParentId);
        var index=_world.RelationshipFacts.FindIndex(f=>f.SourceHistoryId==link.Split!.HistoryId &&
            f.Kind==RelationshipFactKind.Grievance && f.From==parent.Id && f.To==branch);
        var claim=_world.RelationshipFacts[index];
        Guid? paid=null,received=null;
        if(offer.Cost>0)
        {
            Transfer(local,parent,offer.Cost,BranchRedress.Category);
            paid=_world.Transactions[^2].Id;
            received=_world.Transactions[^1].Id;
        }
        var entry=BranchRedress.Receipt(link,claim,offer.Talk!.Value,offer.Display!.Value,
            _world.CurrentDate,compromise,paid,received);
        _world.History.Add(entry);
        _world.RelationshipFacts[index]=claim with {ResolvedOn=entry.Date};
        ShiftOrganizationRelationship(parent,local,compromise?3:6,2,compromise?2:5,entry.Id);
        ShiftOrganizationRelationship(local,parent,3,2,1,entry.Id);
        return entry;
    }
}
