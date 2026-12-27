using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidatePictureLoans(WorldState w)
    {
        if(!w.History.Any(e=>e.Type is ArchivePrint.Lent or ArchivePrint.Recalled)) return;
        if(w.Career?.Press?.Film is not { } film) throw new InvalidDataException("Display without original film.");
        var shots=film.ToLookup(n=>n.Print.Moment.Source.Value);
        var used=new HashSet<EventId>();
        var loans=new Dictionary<EventId,ArchivePrint>();
        foreach(var paper in w.History.Where(e=>e.Type is ArchivePrint.Lent or ArchivePrint.Recalled))
        {
            var ids=paper.RelatedEntityIds.ToArray();
            if(paper.Date>w.CurrentDate || paper.Provenance!=DataProvenance.Simulated ||
                paper.RestrictedTo is not {Count:1}) throw new InvalidDataException("Incorrect photo archive scope.");
            HistoricalEvent proof;
            if(paper.Type==ArchivePrint.Lent)
            {
                if(ids.Length!=3 || shots[ids[2]].Take(2).ToArray() is not [{ } shot] ||
                    !used.Add(shot.Id) || paper.Date<shot.Developed ||
                    paper.Date.DayNumber>DateOnly.MaxValue.DayNumber-ArchivePrint.Days+1)
                    throw new InvalidDataException("An archive print has no unique dated original.");
                var loan=ArchivePrint.Grant(shot,paper.Date);
                proof=loan.OpeningPaper(shot.Fixture);
                if(!loans.TryAdd(loan.Opening,loan)) throw new InvalidDataException("Duplicate archive print.");
            }
            else
            {
                if(ids.Length!=2 || !loans.Remove(new(ids[1]),out var prior) || !prior.Active(paper.Date))
                    throw new InvalidDataException("No matching active display for return.");
                proof=prior.ReturnPaper(paper.Date);
            }
            if(paper.Id!=proof.Id || paper.Description!=proof.Description ||
                !paper.RestrictedTo.SequenceEqual(proof.RestrictedTo!) || !ids.SequenceEqual(proof.RelatedEntityIds))
                throw new InvalidDataException("Photographer, group, performance or term changed.");
        }
    }
}
