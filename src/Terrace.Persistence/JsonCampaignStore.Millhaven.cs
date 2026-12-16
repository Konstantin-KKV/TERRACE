using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadMillhavenArchive(CampaignSnapshot snapshot,WorldState world)
    {
        var papers=world.History.Where(h=>h.Type==MillhavenArchive.Evidence).ToArray();
        var resident=MillhavenArchive.Resident();
        if (snapshot.ArchiveRequest is not { } entry)
        {
            if (papers.Length!=0 || world.Characters.ContainsKey(resident.Id) || snapshot.FormatVersion==ReaderVersion)
                throw new InvalidDataException("A Millhaven archive request is missing.");
            return;
        }
        var branch=world.RegionalBranches.FirstOrDefault(b=>b.BranchOrganizationId==entry.Branch);
        if (snapshot.FormatVersion<ReaderVersion || world.MillhavenLetters.Count!=2 ||
            branch?.SiteId!=MillhavenLetter.Site || branch.FoundedOn>entry.Filed || branch.Split?.On<entry.Filed ||
            entry.Filed<MillhavenArchive.Anniversary(world) || entry.Filed>=MillhavenArchive.Anniversary(world).AddYears(5) ||
            entry.Filed>world.CurrentDate || !world.Characters.TryGetValue(resident.Id,out var reader) ||
            reader.Name!=resident.Name || reader.BirthDate!=resident.BirthDate || reader.ClubAffinity!=resident.ClubAffinity ||
            reader.Locality!=resident.Locality || reader.Provenance!=resident.Provenance ||
            world.MembershipCandidacies.Count(c=>c.CharacterId==reader.Id && c.OrganizationId==entry.Branch &&
                c.NominatedOn==entry.Filed && c.NominationHistoryId==entry.Nomination && !c.NominatedByNpc)!=1 ||
            IndexFor(world).History[entry.Nomination] is not [{Type:"CandidateNominated"} nomination] ||
            nomination.Date!=entry.Filed || !nomination.RelatedEntityIds.Contains(reader.Id.Value) ||
            !nomination.RelatedEntityIds.Contains(branch.BranchOrganizationId.Value))
            throw new InvalidDataException("An archive applicant has no valid dated nomination.");
        var proof=entry.Paper(world,branch);
        if (papers is not [var report] || report.Id!=entry.Record || report.Id==default ||
            IndexFor(world).History[report.Id].Count!=1 || report.Date!=entry.Filed ||
            report.RestrictedTo is not { Count:1 } || !report.RestrictedTo.Contains(entry.Branch) ||
            report.Description!=proof.Description || report.Provenance!=proof.Provenance ||
            !report.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds))
            throw new InvalidDataException("The readers' request or its audience was altered.");
        world.ArchiveRequest=entry;
    }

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
