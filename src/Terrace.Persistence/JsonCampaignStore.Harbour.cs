using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void RestoreHarbour(WorldState world, CampaignSnapshot save)
    {
        if (save.Harbour is not { } file)
        {
            if (save.FormatVersion == HarbourVersion || world.History.Any(h => h.Type == HarbourCharter.Evidence))
                throw new InvalidDataException("A city record has lost its source.");
            return;
        }
        var original=world.Choreographies.FirstOrDefault(c=>c.Outcome?.HistoryId==file.Show);
        if (save.FormatVersion < HarbourVersion || file.Filed>world.CurrentDate || original==null ||
            HarbourCharter.From(world,original,file.Filed)!=file)
            throw new InvalidDataException("The city filing needs its completed signed print.");
        var papers=world.History.Where(h=>h.Type==HarbourCharter.Evidence).ToArray();
        DateOnly[] dates=[file.Filed,file.MunicipalDay(),file.FootballDay(),file.ReviewDay()];
        var index=world.History.Select((h,i)=>(h.Id,i)).ToLookup(t=>t.Id,t=>t.i);
        if (papers.Length!=dates.Count(d=>d<=world.CurrentDate) || index[file.Show].Count()!=1)
            throw new InvalidDataException("Missing municipal or association stage.");
        int previous=index[file.Show].Single();
        for (int i=0;i<papers.Length;++i)
        {
            var paper=papers[i];
            var expected=file.Paper(world,dates[i]);
            if (paper.Id!=expected.Id || paper.Date!=expected.Date || paper.Description!=expected.Description ||
                paper.Provenance!=DataProvenance.Simulated || !paper.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds) ||
                paper.RestrictedTo is not { Count:1 } || paper.RestrictedTo.Single()!=file.Owner ||
                index[paper.Id].Count()!=1 || index[paper.Id].Single()<=previous)
                throw new InvalidDataException("Incorrect city record or filing order.");
            previous=index[paper.Id].Single();
            if (i==0 && file.SupporterSeat && !AllowsCivicPrint(world,file.Owner,previous,file.Filed,index))
                throw new InvalidDataException("The stand lacked authority to submit this appeal.");
        }

        // Recheck the historical deadline against the same physical print, never the rule today.
        int production=original.Design!.PreparationDays-1;
        if (production<1) throw new InvalidDataException("The original programme needed a preparation day.");
        foreach (var order in world.Choreographies.Where(c=>c.OrganizationId==file.Owner && c.Design!=null &&
                     c.Design.DesignId==original.Design.DesignId && c.Design.Revision==original.Design.Revision &&
                     c.ConfirmedOn>=file.Filed))
        {
            if (world.LastReview(file.Owner,order.FixtureId,file.Artwork) is not { Verdict:MotifVerdict.Accepted } vote ||
                order.Design!.PreparationDays!=production+(vote.Caption && !file.Covers(world,vote,order.ConfirmedOn) ? 1 : 0))
                throw new InvalidDataException("Unjustified local programme deadline.");
        }
        world.Harbour=file;
    }

    private static void RestoreDistricts(WorldState world, CampaignSnapshot save)
    {
        var papers=world.History.Where(h=>h.Type==PortDistrict.Evidence).ToArray();
        if (save.PortDistricts==null)
        {
            if (papers.Length!=0 || save.FormatVersion==DistrictVersion)
                throw new InvalidDataException("A district review is missing.");
            return; // Old campaigns join on the next anniversary, with no backdated credits.
        }
        var roll=save.PortDistricts;
        if (world.Harbour is not { } file || save.FormatVersion<DistrictVersion ||
            roll.Length==0 || papers.Length!=roll.Length || roll[0]==null)
            throw new InvalidDataException("Invalid district register.");
        var start=roll[0].Effective;
        var index=world.History.Select((h,i)=>(h.Id,i)).ToLookup(t=>t.Id,t=>t.i);
        for (int i=0;i<roll.Length;i++)
        {
            var item=roll[i];
            var note=papers[i];
            if (item==null || item.Effective>world.CurrentDate || item.Effective.Year-start.Year!=5*i ||
                PortDistrict.Review(world,file,item.Effective)!=item)
                throw new InvalidDataException("The district grant lacks a valid predecessor or a qualifying print.");
            var expected=item.Paper(file);
            if (note.Id!=expected.Id || note.Date!=expected.Date || note.Description!=expected.Description ||
                note.Provenance!=DataProvenance.Simulated || !note.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds) ||
                note.RestrictedTo is not {Count:1} || note.RestrictedTo.Single()!=file.Owner ||
                index[note.Id].Count()!=1 || index[item.Predecessor].Count()!=1 ||
                index[item.Predecessor].Single()>=index[note.Id].Single() ||
                item.Display is { } display && (index[display].Count()!=1 || index[display].Single()>=index[note.Id].Single()))
                throw new InvalidDataException("Unverified port district minutes.");
            world.PortDistricts.Add(item);
        }
        var origin=file.FootballDay();
        int elapsed=roll[^1].Effective.Year-origin.Year+5;
        if (elapsed<=9999-origin.Year && origin.AddYears(elapsed)<=world.CurrentDate &&
            PortDistrict.Due(file,origin.AddYears(elapsed)))
            throw new InvalidDataException("The port district has missed a renewal.");

        // Do not infer the lead time of a past order from the active authority.
        var project=world.StandDesigns.Single(d=>d.Revisions.Any(r=>r.HistoryId==file.Artwork));
        foreach (var order in world.Choreographies.Where(c=>c.OrganizationId==file.Owner &&
            c.Design?.DesignId==project.Id && c.ConfirmedOn>=start))
        {
            var cut=project.Revisions.Single(r=>r.Number==order.Design!.Revision);
            if (world.LastReview(file.Owner,order.FixtureId,cut.HistoryId) is not {Verdict:MotifVerdict.Accepted} vote) continue;
            if (order.Design!.PreparationDays!=StandDesignGeometry.ProductionDays(cut.Layers)+world.ProgrammeDays(vote,order.ConfirmedOn))
                throw new InvalidDataException("The recorded programme deadline differs from the dated union ruling.");
        }
    }
}
