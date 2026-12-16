using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateFeaturedColumn(WorldState world,int version)
    {
        if (world.Career?.FeaturedColumn is not { } pin)
        {
            if (version==FeaturedColumnVersion) throw new InvalidDataException("Missing featured column.");
            return;
        }
        if (version<FeaturedColumnVersion ||
            world.Career.Press?.Reports.Find(r=>r.Post?.Id==pin.Post) is not {Published:not null, Post:{ } post} article ||
            article.Reporter!=world.Career.CharacterId || post.Day>pin.Since || pin.Since>world.CurrentDate)
            throw new InvalidDataException("A profile can feature only its own previously shared article.");
    }

    private static void ValidateResponses(WorldState world,int version)
    {
        bool marks=world.Career?.Responses?.Any(r=>r?.Reaction!=null)==true;
        if (marks ? version<ReaderReactionVersion : version==ReaderReactionVersion)
            throw new InvalidDataException("A board reaction is missing or incompatible.");
        var proof=world.History.Where(h=>h.Type==ReaderResponse.Evidence).ToArray();
        if (world.Career is not { } career || career.Responses==null && career.MutedReaders==null)
        {
            if (version==ReaderResponseVersion || proof.Length!=0)
                throw new InvalidDataException("A board reply is missing.");
            return;
        }
        if (version<ReaderResponseVersion || career.Press==null ||
            career.MutedReaders is {Count:0} || career.Responses is {Count:0} ||
            (career.Responses?.Count??0)!=proof.Length)
            throw new InvalidDataException("Missing signed copy or response.");
        var articles=career.Press.Reports.Where(a=>a.Post?.Reply!=null).ToDictionary(a=>a.Post!.Reply!.Id);
        if (career.MutedReaders is { } quiet)
        {
            var known=articles.Values.Select(a=>a.Post!.Reply!.Reader).ToHashSet();
            if (quiet.Distinct().Count()!=quiet.Count || quiet.Any(id=>!known.Contains(id)))
                throw new InvalidDataException("Unknown or duplicate reader.");
        }
        if (career.Responses==null) return;
        var index=IndexFor(world);
        var order=world.History.Select((h,i)=>(h.Id,i)).ToLookup(a=>a.Id,a=>a.i);
        bool Earlier(EventId left,EventId right)=>order[left].Count()==1 && order[right].Count()==1 &&
            order[left].First()<order[right].First();
        var meetings=new HashSet<EventId>();
        var decisions=new Queue<(CharacterId Reader,ReaderResponse Choice)>();
        int line=0;
        foreach (var response in career.Responses)
        {
            var note=proof[line++];
            if (response==null || !articles.Remove(response.Letter,out var report) ||
                report.Post is not {Reply:{ } letter} post || response.Post!=post.Id ||
                response.Day.DayNumber-letter.Day.DayNumber is <0 or >ReaderResponse.Days ||
                response.Day>world.CurrentDate || response.Record!=note.Id || note.Id.Value==Guid.Empty ||
                !Earlier(letter.Id,note.Id) || response.Day!=note.Date || note.RestrictedTo is not {Count:0} ||
                note.Description!=response.Caption() || note.Provenance!=DataProvenance.Simulated ||
                !note.RelatedEntityIds.SequenceEqual(response.References(report)) ||
                response.Correction!=(report.Correction is { } edit && Earlier(edit.Id,note.Id) ? edit.Id : (EventId?)null) ||
                (response.Reaction is { } mark
                    ? !Enum.IsDefined(mark) || response.Meeting!=null || response.Copy!=null
                    : (response.Copy==null)==(response.Meeting==null) || response.Copy!=null && !PressBook.ValidCopy(response.Copy)))
                throw new InvalidDataException("The board response lost its parent, scope or correction.");
            if (response.Reaction!=null) decisions.Enqueue((letter.Reader,response));
            if (response.Meeting is not { } appointment) continue;
            var witness=world.PassportStamps.Single(s=>s.FixtureId==report.Fixture && s.CharacterId==letter.Reader);
            if (!meetings.Add(appointment) || !Earlier(appointment,note.Id) || witness.OrganizationId is not { } group ||
                index.History[appointment] is not [{ RestrictedTo.Count:0 } held] ||
                !held.RelatedEntityIds.SequenceEqual([career.CharacterId.Value,group.Value,letter.Reader.Value,letter.Id.Value]) ||
                !career.Commitments.Contains(new(CareerCommitmentKind.MeetSupporter,response.Day,2,appointment,group,letter.Reader)))
                throw new InvalidDataException("The private meeting lacks a co-attendee or appointment.");
        }
        if (decisions.Count==0) return;
        var lastChoice=new Dictionary<CharacterId,ReaderResponse>();
        foreach (var letter in career.Press.Reports.Select(r=>r.Post?.Reply).OfType<ReaderLetter>().OrderBy(l=>l.Day))
        {
            while (decisions.TryPeek(out var queued) && queued.Choice.Day<letter.Day)
            {
                lastChoice[queued.Reader]=queued.Choice;
                decisions.Dequeue();
            }
            if (lastChoice.TryGetValue(letter.Reader,out var earlier) && earlier.Reaction==ReaderReaction.OtherVoices &&
                earlier.Applies(letter.Day))
                throw new InvalidDataException("This witness was giving other readers a turn.");
        }
    }
}
