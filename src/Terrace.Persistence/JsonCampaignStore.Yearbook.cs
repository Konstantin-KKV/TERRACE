using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void RestoreImprints(CampaignSnapshot snapshot,WorldState world)
    {
        var papers=world.History.Where(h=>h.Type==YearbookImprint.Evidence).ToArray();
        var charges=world.Transactions.Where(t=>t.Category==YearbookImprint.Account).ToArray();
        if(snapshot.Imprints is not {Count:>0} votes)
        {
            if(papers.Length!=0 || charges.Length!=0 || snapshot.FormatVersion==ImprintVersion || snapshot.Imprints!=null)
                throw new InvalidDataException("A yearbook hearing is missing.");
            return;
        }
        if(snapshot.FormatVersion<ImprintVersion || votes.Count!=papers.Length)
            throw new InvalidDataException("Yearbook hearings and statements disagree.");
        var index=IndexFor(world);
        var opened=new HashSet<(OrganizationId,int,IndexStyle)>();
        var printed=new HashSet<(OrganizationId,int)>();
        var paid=new HashSet<Guid>();
        var previous=StandCompact.Epoch;
        for(var i=0;i<votes.Count;i++)
        {
            var v=votes[i];
            if(v==null || !Enum.IsDefined(v.Rule) || !Enum.IsDefined(v.Style) || v.Day<previous ||
                v.Day>world.CurrentDate || world.Compact(v.Owner)==null ||
                !opened.Add((v.Owner,v.Day.Year,v.Style)) || printed.Contains((v.Owner,v.Day.Year)) ||
                v.Total<1 || v.Support<0 || v.Support>v.Total || v.Style==IndexStyle.Type && v.Support!=v.Total ||
                v.Accepted()!=v.Payment.HasValue ||
                world.CommunityEvents.Where(e=>e.Id==v.Source).ToArray() is not [var meeting] ||
                !YearbookImprint.SourceValid(meeting,v.Owner,v.Day) ||
                !world.Collectibles.Any(c=>c.SourceEventId==meeting.Id && c.Id==meeting.Outcome!.CollectibleId &&
                    c.OwnerId==v.Owner))
                throw new InvalidDataException("Invalid yearbook issue, date, earlier edition or decision.");
            var threshold=v.Rule switch
            {
                GovernanceKind.Democratic=>v.Total/2+1,
                GovernanceKind.CollectiveCouncil=>(2L*v.Total+2)/3,
                _=>(v.Total+1L)/2
            };
            var note=papers[i];
            var expected=v.Entry();
            if(v.Required!=threshold || note.Id!=expected.Id || note.Date!=v.Day ||
                index.History[note.Id].Count!=1 || note.Provenance!=expected.Provenance ||
                !note.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds) ||
                note.Description!=expected.Description || note.RestrictedTo?.SequenceEqual([v.Owner])!=true)
                throw new InvalidDataException("The yearbook minutes changed.");
            if(v.Payment is { } key && (key==Guid.Empty || !paid.Add(key) ||
                index.Transactions[key] is not [var debit] || debit!=v.Invoice(key) || !printed.Add((v.Owner,v.Day.Year))))
                throw new InvalidDataException("Missing or repeated yearbook payment.");
            world.Imprints.Add(v);
            previous=v.Day;
        }
        if(paid.Count!=charges.Length) throw new InvalidDataException("An extra yearbook debit was filed.");
    }
}
