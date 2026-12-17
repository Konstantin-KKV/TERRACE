using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateOfficeAnswers(WorldState w,int version)
    {
        var evidence=w.History.Where(h=>h.Type==OfficePreference.Evidence).ToArray();
        if(w.Career?.OfficeChoices is not {Count:>0} replies)
        {
            if(version==OfficePreferenceVersion || w.Career?.OfficeChoices!=null || evidence.Length!=0)
                throw new InvalidDataException("A leadership preference is missing its reply.");
            return;
        }
        if(version<OfficePreferenceVersion || replies.Count!=evidence.Length)
            throw new InvalidDataException("Incomplete leadership preference history.");
        var declined=new HashSet<OrganizationId>();
        var last=w.Career.StartedOn;
        for(int i=0;i<replies.Count;i++)
        {
            var r=replies[i];
            if(r==null || r.Order!=i || r.Day<last || r.Day>w.CurrentDate || !w.Organizations.ContainsKey(r.Group) ||
                !(r.Decline?declined.Add(r.Group):declined.Remove(r.Group)))
                throw new InvalidDataException("Unexpected change to the list of willing successors.");
            var note=r.Entry(w.Career);
            var row=evidence[i];
            if(note.Id!=row.Id || note.Date!=row.Date || note.Description!=row.Description ||
                note.Provenance!=row.Provenance || row.RestrictedTo is not {Count:0} ||
                !note.RelatedEntityIds.SequenceEqual(row.RelatedEntityIds))
                throw new InvalidDataException("Leadership reply differs from its private receipt.");
            last=r.Day;
        }
        if(declined.Any(group=>w.Organizations[group].LeaderId==w.Career.CharacterId))
            throw new InvalidDataException("A declined office cannot be held.");
    }
}
