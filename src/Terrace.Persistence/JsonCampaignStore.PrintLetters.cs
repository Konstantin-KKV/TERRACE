using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidatePrintLetters(WorldState world,int version)
    {
        var notices=world.History.Where(h=>h.Type==PressLetter.Evidence).ToArray();
        var contests=world.InternationalPrograms.Where(p=>p.Festival is
            { Kind:FestivalKind.PrintDuel, Result.State:FestivalState.Held }).ToLookup(p=>p.Festival!.Result!.Record);
        var shifts=(world.Career?.Activities??[]).Where(a=>a.Kind==PersonalActionKind.Volunteer).ToLookup(a=>a.RecordId);
        var tagged=world.History.Where(h=>h.Type=="PersonalActivity" && h.RelatedEntityIds.Count==2 &&
                shifts.Contains(h.Id) && contests.Contains(new EventId(h.RelatedEntityIds.Last())))
            .Select(h=>h.Id).ToHashSet();
        if (world.Career is not { PrintLetters:{ } replies } career)
        {
            if (version==PrintLetterVersion || notices.Length!=0 || tagged.Count!=0)
                throw new InvalidDataException("A private print exchange has no author.");
            return;
        }
        if (version<PrintLetterVersion || replies.Count==0 || replies.Count!=notices.Length || tagged.Count!=replies.Count)
            throw new InvalidDataException("Missing print correspondence or workshop time.");
        var used=new HashSet<EventId>();
        var last=career.StartedOn;
        for (int i=0;i<replies.Count;i++)
        {
            var letter=replies[i];
            var note=notices[i];
            if (letter==null || !Enum.IsDefined(letter.Reply) || letter.On<=last || letter.On>world.CurrentDate ||
                !used.Add(letter.Contest) || !tagged.Remove(letter.Shift) ||
                contests[letter.Contest].ToArray() is not [var meeting] || meeting.FixtureId!=letter.Fixture ||
                meeting.Outcome is not { } occurred || occurred.On<career.StartedOn ||
                letter.On.DayNumber-occurred.On.DayNumber is <1 or >PressLetter.Window ||
                PressLetter.Counterpart(meeting,career.CharacterId)!=letter.Contact ||
                shifts[letter.Shift].ToArray() is not [{ Hours:3, TransactionId:null, ReportNumber:null } work] ||
                work.On!=letter.On || !PrivateActivity(world,work,career.CharacterId,letter.Contest.Value) ||
                career.SectionFriends?.Any(s=>s.Action==letter.Shift)==true ||
                world.StandBreaks.Any(b=>b.Cover?.Activity==letter.Shift) ||
                world.History.Any(h=>h.Type==CityVisit.FollowUp && h.RelatedEntityIds.LastOrDefault()==letter.Shift.Value) ||
                note.Id!=letter.Record || note.Date!=letter.On || note.RestrictedTo is not { Count:0 } ||
                note.Provenance!=DataProvenance.Simulated || note.Description!=letter.Summary() ||
                !note.RelatedEntityIds.SequenceEqual(letter.References(career.CharacterId)))
                throw new InvalidDataException("The private print letter does not match the two works, artist or shift.");
            last=letter.On;
        }
    }
}
