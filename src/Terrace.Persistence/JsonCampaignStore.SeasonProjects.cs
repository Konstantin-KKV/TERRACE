using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ReadSeasonNotes(WorldState world,int version,List<SeasonNote>? notes)
    {
        var papers=world.History.Where(h=>h.Type==SeasonNote.Evidence).ToArray();
        if(notes==null && papers.Length==0 && version!=SeasonNoteVersion) return;
        if(version<SeasonNoteVersion || world.Opening==null || notes is not {Count:>0} || papers.Length!=notes.Count)
            throw new InvalidDataException("Missing two-season records.");
        var positions=world.History.Select((h,i)=>(h.Id,i)).GroupBy(x=>x.Id)
            .ToDictionary(g=>g.Key,g=>g.Count()==1?g.Single().i:-1);
        int start=positions[world.Opening.Paper().Id];
        var personal=new List<SeasonNote>();
        var group=new List<SeasonNote>();
        for(int i=0;i<notes.Count;i++)
        {
            var entry=notes[i];
            var paper=papers[i];
            var at=positions[paper.Id];
            if(entry==null || entry.Receipts==null || at<=start || entry.Day<world.Opening.Day ||
                entry.Day>world.CurrentDate || i>0 && entry.Day<notes[i-1].Day ||
                !positions.TryGetValue(entry.Anchor,out var anchor) || anchor<0 || anchor>=at)
                throw new InvalidDataException("Invalid order of project records.");
            var prior=entry.Personal?personal:group;
            var expected=SeasonProject.Read(world,entry.Personal,entry.Day,at,prior,positions);
            if(expected==null || !expected.Permits(entry.Action))
                throw new InvalidDataException("Impossible project action.");
            var original=expected.Decide(entry.Action,entry.Day).Paper();
            if(original.Id!=entry.Paper().Id || original.Id!=paper.Id || original.Date!=paper.Date ||
                original.Provenance!=paper.Provenance || original.Description!=paper.Description ||
                paper.RestrictedTo==null || !paper.RestrictedTo.SequenceEqual(original.RestrictedTo!) ||
                !paper.RelatedEntityIds.SequenceEqual(original.RelatedEntityIds))
                throw new InvalidDataException("Project proof or intended audience changed.");
            prior.Add(entry);
            world.SeasonNotes.Add(entry);
        }
    }
}
