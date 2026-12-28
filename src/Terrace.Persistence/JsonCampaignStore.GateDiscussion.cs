using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static bool HasPriorProtests(WorldState world,ClubTransition policy,OrganizationId owner,
        AccessDecision ruling,HistoricalEvent receipt)
    {
        var since=policy.AccessReviews!.LastOrDefault(r=>r.Decision is {} d && d.EffectiveOn<ruling.EffectiveOn &&
            d.Before is AccessScope.Repealed or AccessScope.Suspended &&
            d.After is not (AccessScope.Repealed or AccessScope.Suspended))?.Decision?.EffectiveOn ?? policy.TransferOn;
        var earlier=world.History.TakeWhile(e=>e.Id!=receipt.Id).Where(e=>e.Date<=receipt.Date)
            .Select(e=>e.Id).ToHashSet();
        return earlier.Contains(ruling.Record) && policy.Boycotts.Where(b=>b.OrganizationId==owner &&
            b.Result is {Participation.Count:>0} protest && earlier.Contains(protest.RecordId) &&
            IndexFor(world).History[protest.RecordId].Any(e=>e.Date>=since))
            .Select(b=>b.FixtureId).Distinct().Take(2).Count()==2;
    }

    private static void ValidateGateReadings(WorldState world,int version)
    {
        var seen=new HashSet<(OrganizationId,EventId)>();
        foreach(var h in world.History.Where(h=>h.Type==GateDiscussion.Type))
        {
            if(version<GateDiscussionVersion || h.RestrictedTo?.ToArray() is not [var owner] ||
                h.Provenance!=DataProvenance.Simulated || h.Description!=GateDiscussion.Caption ||
                h.RelatedEntityIds.ToArray() is not [_,var record,var id,_,_,_] ||
                !world.Organizations.TryGetValue(owner,out var group) ||
                world.ClubTransitions.SingleOrDefault(p=>p.ClubId==group.ClubId) is not {} policy ||
                policy.AccessReviews?.SingleOrDefault(r=>r.Decision?.Record.Value==record)?.Decision is not {} ruling ||
                world.CommunityEvents.FirstOrDefault(e=>e.Id.Value==id && e.OrganizationId==owner) is not {} meeting ||
                !GateDiscussion.Fits(meeting,ruling) || meeting.ScheduledOn!=h.Date ||
                !h.RelatedEntityIds.SequenceEqual(GateDiscussion.Sources(meeting,ruling)) ||
                !seen.Add((owner,ruling.Record)) || h.Id.Value==Guid.Empty || IndexFor(world).History[h.Id].Count()!=1 ||
                !HasPriorProtests(world,policy,owner,ruling,h))
                throw new InvalidDataException("Stadium reading lacks the two protests, applicable decision or original meeting.");
        }
        if(seen.Count==0 && version==GateDiscussionVersion)
            throw new InvalidDataException("Missing stadium reading.");
    }
}
