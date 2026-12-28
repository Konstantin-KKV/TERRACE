using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateWharfPlan(WorldState w,int version)
    {
        var papers=w.History.Where(h=>h.Type==WharfHearing.Decision).ToArray();
        if (w.OldEnd is not {Hearing:{} plan} site)
        {
            if (version==WharfPlanVersion || papers.Length>0) throw new InvalidDataException("Missing first match decision.");
            return;
        }
        var owner=site.First.Group;
        var source=plan.Paper(owner);
        if (version<WharfPlanVersion || plan.Filed>w.CurrentDate || plan!=WharfHearing.Read(w,site,plan.Request,plan.Filed) ||
            papers is not [var record] || record.Id!=source.Id || record.Date!=source.Date ||
            record.Provenance!=source.Provenance || record.Description!=source.Description ||
            record.RestrictedTo is not {Count:1} || !record.RestrictedTo.Contains(owner) ||
            !record.RelatedEntityIds.SequenceEqual(source.RelatedEntityIds))
            throw new InvalidDataException("Invalid opening layout or decision.");
        var ids=w.History.Select((h,i)=>(h.Id,i)).ToLookup(t=>t.Id,t=>t.i);
        int At(EventId id)=>ids[id].Count()==1 ? ids[id].First() :
            throw new InvalidDataException("Missing original venue receipt.");
        int day=At(record.Id);
        if (day<=At(plan.Closure)) throw new InvalidDataException("A hearing preceded the closure.");
        foreach(var c in w.Choreographies.Where(c=>c.FixtureId==plan.Match))
        {
            if(At(c.ConfirmationHistoryId)<=day) throw new InvalidDataException("A paid design locked the layout.");
            if(c.Design is {} print)
            {
                var art=w.StandDesigns.Single(d=>d.Id==print.DesignId).Revisions.Single(r=>r.Number==print.Revision);
                if(plan.Refusal(art.Layers,art.Rows,art.Columns)!=null)
                    throw new InvalidDataException("The original design blocks the aisle.");
            }
            if(c.SecondSector?.Assignment is {} cut)
            {
                var art=w.StandDesigns.Single(d=>d.Id==cut.DesignId).Revisions.Single(r=>r.Number==cut.Revision);
                if(StandSurface.Find(cut.SectorId) is not {} destination || cut.Place(art) is not {} layers ||
                    plan.Refusal(layers,destination.Rows,destination.Columns)!=null)
                    throw new InvalidDataException("The second design blocks the aisle.");
            }
        }
        if (w.ChoreographyProposals.Any(p=>p.FixtureId==plan.Match && At(p.HistoryId)<=day) ||
            w.History.Take(day).Any(h=>h.Type==SectionSwap.Taken && h.RelatedEntityIds.FirstOrDefault()==plan.Match.Value))
            throw new InvalidDataException("The opening plan had already been locked.");
    }
}
