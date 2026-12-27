using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadPrintStay(CampaignSnapshot snapshot,WorldState world)
    {
        var papers=world.History.Where(h=>PrintResidency.IsRecord(h.Type)).ToArray();
        var payments=world.Transactions.Where(t=>t.Category==PrintResidency.Account).ToArray();
        if (snapshot.PrintStay is not { } stay)
        {
            if (snapshot.FormatVersion is PrintStayVersion or ReopenedTableVersion || papers.Length>0 || payments.Length>0)
                throw new InvalidDataException("A housing agreement is missing.");
            return;
        }
        var index=IndexFor(world);
        if (snapshot.FormatVersion<PrintStayVersion || stay.Arrival>world.CurrentDate ||
            world.InternationalPrograms.FirstOrDefault(e=>e.Id==stay.Exchange) is not { } project ||
            !PrintResidency.Route(world,stay.Host,stay.Arrival,project) || project.Outcome!.HistoryId!=stay.Crossing ||
            (stay.Delayed(world) ? snapshot.FormatVersion<ReopenedTableVersion : snapshot.FormatVersion==ReopenedTableVersion) ||
            world.CoastOn(stay.Arrival,stay.Arrival)?.Record!=stay.Accord ||
            papers.Length is <1 or >2 || payments is not [var transfer] || transfer.Id!=stay.Charge ||
            transfer.Id==Guid.Empty || index.Transactions[transfer.Id].Count()!=1 || transfer.Date!=stay.Arrival ||
            transfer.Amount!=-PrintResidency.Cost || transfer.Source!=stay.Host.Value.ToString() ||
            transfer.Destination!="Print cooperative")
            throw new InvalidDataException("Missing crossing, bilateral access or print lodging charge.");
        bool Match(HistoricalEvent h,EventId id,string kind,DateOnly date,string text,Guid[] refs)=>
            h.Id==id && id.Value!=Guid.Empty && index.History[id].Count()==1 && h.Date==date && h.Type==kind &&
            h.Description==text && h.RestrictedTo==null && h.Provenance==DataProvenance.Simulated &&
            h.RelatedEntityIds.SequenceEqual(refs);
        var closed=world.CurrentDate>=stay.ReviewOn();
        var city=world.Cities[DepotPlacement.Destination].Name;
        if (!Match(papers[0],stay.Opening,PrintResidency.Began,stay.Arrival,stay.Caption(),stay.References()) ||
            papers.Length!=(closed ? 2 : 1) || closed!=(stay.Decision!=null) ||
            world.Characters[PrintResidency.Guest].Locality!=(closed && !stay.Settled ? null : city))
            throw new InvalidDataException("The artist's record and current town disagree.");

        var events=stay.Work(world);
        var original=events.Where(e=>e.EventDate<stay.ReviewOn()).ToArray();
        if (original.Length>2 || stay.Settled!=(closed && original.Length==2) ||
            events.Skip(original.Length).Any() && !stay.Settled ||
            events.Skip(original.Length).GroupBy(e=>e.EventDate.Year).Any(g=>g.Count()>1) ||
            events.Zip(events.Skip(1)).Any(pair=>pair.Second.EventDate.DayNumber-pair.First.EventDate.DayNumber<7) ||
            original.Any(e=>!e.Outcome!.Participants.Intersect(project.Outcome.Participants).Any()) ||
            events.Any(e=>e.Locality!=city || e.Outcome!.Participants.Last()!=PrintResidency.Guest ||
                !index.History[e.Outcome.HistoryId].Any(h=>h.Date==e.EventDate && h.RelatedEntityIds.Contains(e.Id.Value)) ||
                !index.Transactions[e.TransactionId].Any(t=>t.Amount==-e.Cost && t.Date==e.ScheduledOn)) ||
            stay.Decision is { } verdict && !Match(papers[1],verdict,stay.Settled ? PrintResidency.Stayed : PrintResidency.Left,
                stay.ReviewOn(),stay.OutcomeText(),stay.OutcomeLinks(world)))
            throw new InvalidDataException("A residence decision needs the correct joint evenings and witnesses.");
        world.PrintStay=stay;
    }
}
