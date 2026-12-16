using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadMillhaven(CampaignSnapshot snapshot,WorldState world)
    {
        var papers=world.History.Where(h=>h.Type==MillhavenLetter.Evidence).ToArray();
        var people=new[]{MillhavenLetter.Librarian,MillhavenLetter.Singer};
        var branches=world.RegionalBranches.Where(b=>b.SiteId==MillhavenLetter.Site ||
            b.ParentId==HarbourLease.Assembly && b.Locality==InterruptedSeason.Town.Name).ToArray();
        if (snapshot.MillhavenLetters is not { } letters)
        {
            if (papers.Length+branches.Length!=0 || people.Any(world.Characters.ContainsKey) ||
                snapshot.FormatVersion==MillhavenVersion)
                throw new InvalidDataException("A Millhaven programme has no receipt.");
            return;
        }
        if (snapshot.FormatVersion<MillhavenVersion || world.Interruption is not { } pause ||
            letters.Count is <1 or >2 || papers.Length!=letters.Count || branches.Length>1 ||
            people.Count(world.Characters.ContainsKey)!=letters.Count)
            throw new InvalidDataException("The readers do not match the Millhaven register.");
        var index=IndexFor(world);
        var erik=PrintResidency.Guest;
        for (var i=0;i<letters.Count;i++)
        {
            var letter=letters[i];
            var paper=papers[i];
            var local=MillhavenLetter.Resident(people[i]);
            if (letter==null || letter.Reader!=local.Id || letter.On<pause.On ||
                letter.On.DayNumber-pause.On.DayNumber>730 || letter.On>world.CurrentDate ||
                letter.On>world.Homecoming?.Filed ||
                !world.Characters.TryGetValue(local.Id,out var reader) ||
                reader.Locality!=local.Locality || reader.Name!=local.Name || reader.BirthDate!=local.BirthDate ||
                reader.Provenance!=local.Provenance || reader.ClubAffinity!=local.ClubAffinity ||
                world.CommunityEvents.Where(e=>e.Id==letter.Evening).ToArray() is not [var meeting] ||
                !MillhavenLetter.Qualifies(meeting,letter.On) || meeting.ScheduledOn<pause.On ||
                i>0 && meeting.EventDate.DayNumber-letters[i-1].On.DayNumber<7 ||
                index.Transactions[meeting.TransactionId] is not [var fee] || fee.Amount!=-meeting.Cost ||
                fee.Date!=meeting.ScheduledOn || fee.Source!=HarbourLease.Assembly.Value.ToString() ||
                index.History[meeting.Outcome!.HistoryId] is not [{Type:"CommunityEventResolved"} attended] ||
                attended.Date!=meeting.EventDate || !attended.RelatedEntityIds.Contains(meeting.Id.Value) ||
                !world.Collectibles.Any(c=>c.SourceEventId==meeting.Id && c.Id==meeting.Outcome.CollectibleId &&
                    c.OwnerId==HarbourLease.Assembly) ||
                !world.Relationships.Any(r=>r.From==erik && r.To==local.Id && r.IsKnown) ||
                !world.Relationships.Any(r=>r.To==erik && r.From==local.Id && r.IsKnown))
                throw new InvalidDataException("A reader, conversation or paid Millhaven programme is inconsistent.");
            var expected=letter.Paper(meeting);
            if (paper.Id!=letter.Record || letter.Record==default || index.History[letter.Record].Count!=1 ||
                paper.Date!=letter.On || paper.Description!=expected.Description || paper.RestrictedTo!=null ||
                paper.Provenance!=expected.Provenance || !paper.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                throw new InvalidDataException("A Millhaven programme reply was rewritten.");
            world.MillhavenLetters.Add(letter);
        }
        if (branches is [var link] && (letters.Count!=2 || world.Homecoming is not { } signed ||
            link.FoundedOn<signed.Filed || link.FoundedOn>world.CurrentDate ||
            link.ParentId!=HarbourLease.Assembly || link.SiteId!=MillhavenLetter.Site ||
            link.Locality!=InterruptedSeason.Town.Name || link.Venue!=InterruptedSeason.Room ||
            index.History[link.FoundingHistoryId] is not [{ Type:"BranchFounded",RestrictedTo:null } record] ||
            record.Date!=link.FoundedOn || !new[]{link.ParentId.Value,link.BranchOrganizationId.Value,erik.Value,
                people[0].Value,people[1].Value}.All(record.RelatedEntityIds.Contains)))
            throw new InvalidDataException("The Millhaven branch is missing its original mandate.");
    }
}
