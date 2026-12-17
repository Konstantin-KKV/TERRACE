using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void RestoreArchiveLetters(CampaignSnapshot snapshot,WorldState world)
    {
        var papers=world.History.Where(h=>h.Type==ArchiveLetter.Evidence).ToArray();
        var residents=new[]{ArchiveLetter.Curator,ArchiveLetter.Printer,ArchiveLetter.Reader};
        var branches=world.RegionalBranches.Where(b=>b.SiteId==ArchiveLetter.Site ||
            b.ParentId==ArchiveLetter.Home.Group && b.Locality=="Berlin").ToArray();
        if(snapshot.ArchiveLetters is not { } letters)
        {
            if(papers.Length!=0 || branches.Length!=0 || residents.Any(world.Characters.ContainsKey) ||
                snapshot.FormatVersion==ArchiveLetterVersion)
                throw new InvalidDataException("A Berlin register is missing.");
            return;
        }
        var parent=ArchiveLetter.Home.Group;
        if(snapshot.FormatVersion<ArchiveLetterVersion || world.Compact(parent)==null ||
            letters.Count is <1 or >3 || letters.Count!=papers.Length || branches.Length>1 ||
            residents.Count(world.Characters.ContainsKey)!=(letters.Count==1 ? 1 : 3))
            throw new InvalidDataException("Overseas correspondence does not match the campaign.");
        var index=IndexFor(world);
        var link=branches.FirstOrDefault();
        var history=world.History.Select((h,i)=>(h.Id,i)).ToLookup(x=>x.Id,x=>x.i);
        ArchiveLetter? previous=null;
        for(int i=0;i<letters.Count;i++)
        {
            var next=letters[i];
            var paper=papers[i];
            if(next==null || next.Edition!=(LetterEdition)i || next.On>world.CurrentDate ||
                next.Prior!=(i==0 ? (EventId?)null : papers[i-1].Id) ||
                world.CommunityEvents.Where(e=>e.Id==next.Source).ToArray() is not [var meeting] ||
                meeting.ScheduledOn<StandCompact.Epoch || !ArchiveLetter.Qualifies(meeting,next.On,previous,link) ||
                index.Transactions[meeting.TransactionId] is not [var fee] || fee.Amount!=-meeting.Cost ||
                fee.Date!=meeting.ScheduledOn || fee.Source!=meeting.OrganizationId.Value.ToString() ||
                index.History[meeting.Outcome!.HistoryId] is not [{Type:"CommunityEventResolved"} held] ||
                held.Date!=meeting.EventDate || !held.RelatedEntityIds.Contains(meeting.Id.Value) ||
                !world.Collectibles.Any(c=>c.SourceEventId==meeting.Id && c.Id==meeting.Outcome.CollectibleId &&
                    c.OwnerId==meeting.OrganizationId))
                throw new InvalidDataException("A programme, payment or reply date is inconsistent.");
            var proof=next.Paper(meeting);
            if(paper.Id!=proof.Id || history[paper.Id].Count()!=1 || history[held.Id].Single()>=history[paper.Id].Single() ||
                paper.Date!=next.On || paper.Provenance!=proof.Provenance || paper.Description!=proof.Description ||
                paper.RestrictedTo?.SequenceEqual(proof.RestrictedTo!)!=true ||
                !paper.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds))
                throw new InvalidDataException("An overseas archive entry changed or became public.");
            foreach(var id in ArchiveLetter.Introduced(next.Edition))
            {
                var person=ArchiveLetter.Resident(id);
                if(!world.Characters.TryGetValue(id,out var actual) || actual.ClubAffinity!=person.ClubAffinity ||
                    actual.Name!=person.Name || actual.BirthDate!=person.BirthDate || actual.Provenance!=person.Provenance ||
                    actual.Locality!=person.Locality || !world.Relationships.Any(r=>r.From==id && r.To==ArchiveLetter.Editor && r.IsKnown) ||
                    !world.Relationships.Any(r=>r.To==id && r.From==ArchiveLetter.Editor && r.IsKnown))
                    throw new InvalidDataException("The readers or the address book disagree.");
            }
            world.ArchiveLetters.Add(next);
            previous=next;
        }
        if(link!=null && (letters.Count<2 || link.SiteId!=ArchiveLetter.Site || link.ParentId!=parent ||
            link.Locality!="Berlin" || link.Venue!=ArchiveLetter.Room || link.FoundedOn<letters[1].On ||
            link.FoundedOn>world.CurrentDate || !world.Organizations.TryGetValue(link.BranchOrganizationId,out var room) ||
            room.ClubId!=ArchiveLetter.Club || room.Locality!=link.Locality ||
            index.History[link.FoundingHistoryId] is not [{Type:"BranchFounded",RestrictedTo:null} foundation] ||
            foundation.Date!=link.FoundedOn || history[foundation.Id].Single()<=history[papers[1].Id].Single() ||
            !foundation.RelatedEntityIds.Contains(parent.Value) || !foundation.RelatedEntityIds.Contains(room.Id.Value) ||
            !residents.All(id=>foundation.RelatedEntityIds.Contains(id.Value)) ||
            world.MatchdayPlans.Any(p=>p.OrganizationId==room.Id) ||
            world.Choreographies.Any(p=>p.OrganizationId==room.Id || p.Partner?.OrganizationId==room.Id)))
            throw new InvalidDataException("The reading room lacks its original mandate.");
    }
}
