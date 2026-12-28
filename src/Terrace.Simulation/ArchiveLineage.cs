using Terrace.Core;

namespace Terrace.Simulation;

public enum LineageRole { Predecessor, Claimant, Parent, Branch, Continuity, Receiver }
public sealed record LineageLink(LineageRole Role,OrganizationId Group,EventId Anchor,string? FormerName=null);

public sealed partial class CampaignSimulator
{
    // Organizational identity is stable through a branch split. A new
    // registration at the port is a separate identity with a cultural claim.
    public IEnumerable<LineageLink> ArchiveLineage(OrganizationId observer,EventId source)
    {
        if(_world.History.FirstOrDefault(e=>e.Id==source) is not { } entry || !IsHistoryVisibleTo(entry,observer))
            yield break;
        bool PublicToViewer(EventId id)=>_world.History.Any(e=>e.Id==id && IsHistoryVisibleTo(e,observer));
        if(entry.Type is OrganizationLifecycle.DissolvedHistoryType or OrganizationLifecycle.RevivedHistoryType or AssociationUnion.Accepted or AssociationUnion.Refused)
        {
            var owner=new OrganizationId(entry.RelatedEntityIds.First());
            var closure=entry.Type==OrganizationLifecycle.DissolvedHistoryType ? source : new EventId(entry.RelatedEntityIds.ElementAt(1));
            if(PublicToViewer(closure)) yield return new(LineageRole.Continuity,owner,closure);
            if(source==closure)
                foreach(var union in _world.Unions.Where(m=>m.Terms.Closure==closure && m.Terms.Accepted()))
                    if(PublicToViewer(union.Paper().Id))
                        yield return new(LineageRole.Receiver,union.Terms.Host,union.Paper().Id);
        }
        if(PortReview.IsRecord(entry.Type) && _world.NorthportLease?.Review is {} balance)
        {
            foreach(var party in new[]{balance.Terms.Short,balance.Terms.Host})
                if(PublicToViewer(party.Registration))
                    yield return new(LineageRole.Claimant,party.End,party.Registration);
        }
        if(entry.Type is HarbourLease.Closed or PortRegistration.Registered &&
            _world.NorthportLease is {Ruling:{Renewed:false} ruling} lease && PublicToViewer(ruling.Id) && PublicToViewer(lease.Opening))
        {
            var filings=_world.PortRegistrations.Where(c=>c.Ruling==ruling.Id && c.Predecessor==lease.Club);
            if(source!=ruling.Id && !filings.Any(c=>c.Record==source)) yield break;
            yield return new(LineageRole.Predecessor,lease.Host,lease.Opening);
            foreach(var filing in filings.Where(c=>PublicToViewer(c.Record)))
                yield return new(LineageRole.Claimant,filing.Group,filing.Record);
        }
        if(entry.Type is "BranchFounded" or "OrganizationSplit" &&
            _world.RegionalBranches.FirstOrDefault(b=>b.FoundingHistoryId==source || b.Split?.HistoryId==source) is { } branch
            && branch.Split is { } split && PublicToViewer(split.HistoryId) && PublicToViewer(branch.FoundingHistoryId))
        {
            yield return new(LineageRole.Parent,branch.ParentId,branch.FoundingHistoryId);
            yield return new(LineageRole.Branch,branch.BranchOrganizationId,branch.FoundingHistoryId,split.FormerName);
        }
    }
}

public sealed partial class ArchiveTimeline
{
    public TimelineSubject? GroupById(OrganizationId id)=>Subjects.SingleOrDefault(s=>
        s.Domain==TimelineDomain.Group && s.Id==id.Value);
}
