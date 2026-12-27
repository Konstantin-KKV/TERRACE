using Terrace.Core;

namespace Terrace.Simulation;

public sealed record IndependenceForecast(int Local,int Required,int Parent,int Consent,decimal Outstanding,
    PolicyPosition? Divergence,int Undeclared);
public sealed record RetainedObject(Guid Id,string Name,EventId Source);
public sealed record BranchContinuity(RegionalBranch Link,EventId? Refusal,PolicyPosition? Divergence,
    IReadOnlyList<RetainedObject> Retained);

public sealed partial class CampaignSimulator
{
    // Here the disagreement is about the procedure for signing. Neither a
    // favourable vote nor a neutral charter implies any particular design.
    private PolicyPosition? RuleDifference(RegionalBranch link)
    {
        PolicyPosition? Position(OrganizationId id) => (link.Split is { } split
            ? _world.DecisionBefore(id,split.HistoryId) : _world.Decision(id))?.SettledPosition;
        var local = Position(link.BranchOrganizationId);
        return local != null && Position(link.ParentId) is { } parent && parent != local ? local : null;
    }

    // The branch keeps its legal identity. A former affiliation does not grant
    // access to the other side's stock, or to receipts from after the settlement.
    public BranchContinuity? SeparationBook(OrganizationId viewer, EventId source)
    {
        var link = _world.RegionalBranches.FirstOrDefault(b=>b.Split?.HistoryId==source || b.FoundingHistoryId==source);
        if (link?.Split is not { } split || (viewer!=link.ParentId && viewer!=link.BranchOrganizationId)) return null;
        var earlier = _world.History.TakeWhile(h=>h.Id!=split.HistoryId).Select(h=>h.Id).ToHashSet();
        if (!earlier.Contains(link.FoundingHistoryId) || HistoryTextFor(split.HistoryId,viewer)==null) return null;
        var refusal = link.Requests.LastOrDefault(r=>!r.Granted && earlier.Contains(r.HistoryId) &&
            HistoryTextFor(r.HistoryId,viewer)!=null);
        var objects = _world.Banners.Where(b=>b.OwnerId==viewer && earlier.Contains(b.CreationHistoryId))
            .Select(b=>new RetainedObject(b.Id.Value,b.Name,b.CreationHistoryId))
            .Concat(_world.Collectibles.Where(c=>c.OwnerId==viewer && earlier.Contains(c.HistoryId))
                .Select(c=>new RetainedObject(c.Id.Value,c.Name,c.HistoryId)))
            .Where(item=>HistoryTextFor(item.Source,viewer)!=null).ToArray();
        return new(link,refusal?.HistoryId,RuleDifference(link),objects);
    }
}
