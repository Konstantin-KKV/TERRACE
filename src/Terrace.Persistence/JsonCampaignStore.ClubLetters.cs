using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateClubLetters(WorldState world,int version)
    {
        var posted=world.History.Where(h=>h.Type==ClubLetter.Posted).ToArray();
        var replies=world.History.Count(h=>h.Type==ClubLetter.Answered);
        if (world.Career is not {ClubLetters:{} letters} career)
        {
            if (version==ClubLetterVersion || posted.Length!=0 || replies!=0)
                throw new InvalidDataException("A club letter lost its sender.");
            return;
        }
        if (version<ClubLetterVersion || letters.Count==0 || posted.Length!=letters.Count ||
            career.Conversations==null || career.OtherClubs==null)
            throw new InvalidDataException("A club letter needs a private conversation.");
        var order=world.History.Select((h,i)=>(h.Id,i)).ToLookup(t=>t.Id,t=>t.i);
        int At(EventId id)=>order[id].Count()==1 ? order[id].First() : -1;
        var seen=new HashSet<EventId>();
        var actor=career.CharacterId;
        var primary=world.Characters[actor].ClubAffinity;
        var games=world.Fixtures.Where(f=>f.Kind==FootballFixtureKind.Club && f.Result!=null)
            .OrderBy(f=>f.Date).ToArray();
        for (int i=0;i<letters.Count;i++)
        {
            var l=letters[i];
            var note=posted[i];
            if (l==null || !seen.Add(l.Meeting) || l.Sent>world.CurrentDate || i>0 && letters[i-1].Sent>l.Sent ||
                l.Record.Value==Guid.Empty || At(l.Record)<0 || At(l.Meeting)<0 || At(l.Record)<=At(l.Meeting) ||
                note.Id!=l.Record || note.Description!=ClubLetter.Caption || note.Date!=l.Sent ||
                note.RestrictedTo is not {Count:0} || note.Provenance!=DataProvenance.Simulated ||
                !note.RelatedEntityIds.SequenceEqual(l.Links(actor)) ||
                career.Conversations.SingleOrDefault(c=>c.Record==l.Meeting) is not {} compare ||
                compare.Friend!=l.Reader || compare.Team!=l.Team ||
                !ClubLetter.Eligible(compare,career.OtherClubs.LastOrDefault(c=>c.Other==l.Team && At(c.Record)<At(note.Id)),l.Sent))
                throw new InvalidDataException("A letter must follow a kept invitation and active interest.");
            var game=games.FirstOrDefault(g=>l.Covers(g,primary));
            if (game==null && l.Cutting==null) continue;
            if (game==null || l.Cutting is not {} cut || cut.Match!=game.Id || cut.On!=game.Date ||
                At(cut.Report)<=At(note.Id) || At(cut.Record)<=At(cut.Report) ||
                world.History[At(cut.Report)] is not {Type:"FixtureResult"} report ||
                report.Date!=game.Date || !report.RelatedEntityIds.SequenceEqual(
                    new[]{game.Id.Value,game.HomeClubId.Value,game.AwayClubId.Value}))
                throw new InvalidDataException("A club reply must use the next eligible result.");
            var actual=world.History[At(cut.Record)];
            var expected=l.Reply(actor,game,cut);
            if (actual.Id!=expected.Id || actual.Type!=expected.Type || actual.Date!=expected.Date ||
                actual.RestrictedTo is not {Count:0} || actual.Provenance!=expected.Provenance ||
                actual.Description!=expected.Description || !actual.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                throw new InvalidDataException("Wrong private reply or score.");
            replies--;
        }
        if (replies!=0) throw new InvalidDataException("Orphan club cutting.");
    }
}
