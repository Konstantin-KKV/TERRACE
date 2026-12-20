using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateDisplayRevisions(WorldState w,int version)
    {
        var count=w.Choreographies.Count(c=>c.FollowUp!=null);
        if(count==0 && version==FollowUpVersion || count>0 && version<FollowUpVersion ||
           w.History.Count(h=>h.Type==DisplayRevision.EvidenceType)!=count)
            throw new InvalidDataException("Incomplete follow-up records.");
        if(count==0) return;
        var index=IndexFor(w);
        var used=new HashSet<ChoreographyId>();
        var orders=new Dictionary<ChoreographyId,Choreography>();
        foreach(var order in w.Choreographies)
        {
            if(order.FollowUp is { } link)
            {
                var slip=link.Evidence(order);
                if(!used.Add(link.Original) || !orders.TryGetValue(link.Original,out var old) ||
                    DisplayShortfall.Read(old) is not { } shortfall || shortfall.Record!=link.Record ||
                    order.OrganizationId!=old.OrganizationId || order.Partner!=null || order.Cost<=0 ||
                    order.MinimumParticipants>link.Forecast || link.Forecast>w.Characters.Count ||
                    index.Fixtures[old.FixtureId].Single().Date>=index.Fixtures[order.FixtureId].Single().Date ||
                    index.History[link.Record] is not [{ } report] || report.Date>order.ConfirmedOn ||
                    index.History[slip.Id] is not [{ } h] || h.Type!=slip.Type || h.Date!=slip.Date ||
                    h.Provenance!=slip.Provenance || h.Description!=slip.Description ||
                    h.RestrictedTo is not {Count:1} || h.RestrictedTo.Single()!=order.OrganizationId ||
                    !h.RelatedEntityIds.SequenceEqual(slip.RelatedEntityIds))
                    throw new InvalidDataException("Invalid follow-up order or source performance.");
                int booked=w.History.FindIndex(e=>e.Id==order.ConfirmationHistoryId);
                int start=w.History.FindIndex(e=>e.Id==link.Record);
                if(start<0 || booked<=start || w.History.FindIndex(e=>e.Id==slip.Id)<=booked)
                    throw new InvalidDataException("A follow-up order predates its supporting records.");
            }
            if(!orders.TryAdd(order.Id,order)) throw new InvalidDataException("Duplicate performance record.");
        }
    }
}
