using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // City visits and the volunteer shift have already been validated. Preserve
    // their ordering and bind a second copy to a real visitor at that table.
    private static void ValidateOralHistory(WorldState world,int version)
    {
        if(version==ParallelTextVersion && world.Career?.OralHistory?.Exists(p=>p?.Edition==OralEdition.Parallel)!=true)
            throw new InvalidDataException("Missing parallel transcript.");
        var records=world.History.Where(h=>h.Type==OralLeaf.Evidence).ToArray();
        var payments=world.Transactions.Where(t=>t.Category=="Personal: "+OralLeaf.Fee).ToArray();
        if(world.Career?.OralHistory is not {Count:>0} pages)
        {
            if(version==OralHistoryVersion || records.Length+payments.Length!=0 || world.Career?.OralHistory!=null)
                throw new InvalidDataException("The city interviews are missing.");
            return;
        }
        if(version<OralHistoryVersion || pages.Count!=records.Length || world.Career.CityVisits==null)
            throw new InvalidDataException("Missing local workshop visits or interviews.");
        var visits=world.Career.CityVisits.ToDictionary(v=>v.Receipt);
        var index=IndexFor(world);
        var orders=new HashSet<(OrganizationId,int)>();
        var charges=new HashSet<Guid>();
        var last=DateOnly.MinValue;
        for(int i=0;i<pages.Count;i++)
        {
            var p=pages[i];
            var note=records[i];
            if(p==null || p.Editor!=world.Career.CharacterId || p.Day<=last || p.Day>world.CurrentDate ||
                !orders.Add((p.Group,p.Day.Year)) || !Enum.IsDefined(p.Edition) ||
                !visits.TryGetValue(p.Visit,out var visit) || visit.On!=p.Day || visit.Host!=p.Host ||
                visit.Group!=p.Group || visit.Activity!=CityActivity.PrintTable ||
                NeighbourhoodVoices.Subject(world,p.Group)==null || NeighbourhoodVoices.Public(world,p.Host)?.Memory==null ||
                index.History[p.Shift] is not [{Type:CityVisit.FollowUp} reply] ||
                reply.RelatedEntityIds.ElementAt(2)!=p.Visit.Value || world.History.IndexOf(reply)>=world.History.IndexOf(note))
                throw new InvalidDataException("The local proof does not match the visit and shift.");
            var proof=p.Entry();
            if(proof.Id!=note.Id || note.Date!=p.Day || note.Provenance!=proof.Provenance || note.Description!=proof.Description ||
                note.RestrictedTo is not {Count:0} || !proof.RelatedEntityIds.SequenceEqual(note.RelatedEntityIds) ||
                index.History[note.Id].Count!=1) throw new InvalidDataException("The private interview record changed.");
            if(p.Edition is OralEdition.Shared or OralEdition.Parallel)
            {
                if(p.Partner is not { } speaker || NeighbourhoodVoices.Second(world,visit)!=speaker ||
                    (p.Edition==OralEdition.Parallel && (version<ParallelTextVersion ||
                        NeighbourhoodVoices.JointLanguage(world,p.Host,speaker)==null)) || p.Payment is not { } key ||
                    key==Guid.Empty || !charges.Add(key) || index.Transactions[key] is not [var debit] ||
                    debit!=new FinancialTransaction(key,p.Day,-OralLeaf.Charge(p.Edition),p.Editor.Value.ToString(),
                        OralLeaf.Fee,"Personal: "+OralLeaf.Fee))
                    throw new InvalidDataException("The second caption lacks permission or payment.");
            }
            else if(p.Partner!=null || p.Payment!=null) throw new InvalidDataException("Private notes cannot charge for a second copy.");
            last=p.Day;
        }
        if(payments.Length!=charges.Count) throw new InvalidDataException("Unexpected charge for an interview.");
    }
}
