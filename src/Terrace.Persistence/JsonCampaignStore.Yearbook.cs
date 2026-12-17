using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void VerifyPressEvenings(WorldState world)
    {
        foreach(var e in world.CommunityEvents)
        {
            if(e.Kind!=CommunityEventKind.Culture || e.Scale!=CommunityEventScale.Local ||
                !FleetbogenPress.Participates(world,e.OrganizationId)) continue;
            var terms=FleetbogenPress.Terms(world,e.OrganizationId,e.Kind,e.Scale,e.ScheduledOn,e.EventDate);
            if(e.Cost!=FleetbogenPress.MeetingPrice(terms) ||
                e.Outcome?.Participants.Any(id=>!FleetbogenPress.Volunteers(world,e.OrganizationId,id,terms,e.EventDate))==true)
                throw new InvalidDataException("A story evening lost its agreed price or volunteer decision.");
        }
    }

    private static void RestoreImprints(CampaignSnapshot snapshot,WorldState world)
    {
        var papers=world.History.Where(h=>h.Type==YearbookImprint.Evidence).ToArray();
        var charges=world.Transactions.Where(t=>t.Category==YearbookImprint.Account).ToArray();
        if(snapshot.Imprints is not {Count:>0} votes)
        {
            if(papers.Length!=0 || charges.Length!=0 || snapshot.FormatVersion is ImprintVersion or FleetbogenVersion || snapshot.Imprints!=null)
                throw new InvalidDataException("A yearbook hearing is missing.");
            VerifyPressEvenings(world);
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
                v.Day>world.CurrentDate || !YearbookImprint.Available(world,v.Owner,v.Style) ||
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
        if(snapshot.FormatVersion==FleetbogenVersion && !votes.Any(v=>FleetbogenPress.Participates(world,v.Owner)) ||
            snapshot.FormatVersion<FleetbogenVersion && votes.Any(v=>FleetbogenPress.Participates(world,v.Owner)))
            throw new InvalidDataException("A local edition is inconsistent with the campaign format.");
        VerifyPressEvenings(world);
        if(paid.Count!=charges.Length) throw new InvalidDataException("An extra yearbook debit was filed.");
    }
}
