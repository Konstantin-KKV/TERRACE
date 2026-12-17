using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidatePromisedAccounts(WorldState world,int version)
    {
        var proof=world.History.Where(r=>r.Type==PromisedAccount.Evidence).ToArray();
        if(world.Career?.LettersHome is not {Count:>0} letters)
        {
            if(version==PersonalLetterVersion || world.Career?.LettersHome!=null || proof.Length!=0)
                throw new InvalidDataException("A private request needs both its parties and its evidence.");
            return;
        }
        if(version<PersonalLetterVersion) throw new InvalidDataException("Incompatible personal note format.");
        var person=world.Career;
        var contacts=person.Commitments.Where(c=>c.Kind==CareerCommitmentKind.MeetSupporter).ToLookup(c=>c.RecordId);
        var games=world.Fixtures.ToLookup(f=>f.Id);
        var stamps=world.PassportStamps.ToLookup(s=>s.FixtureId);
        var used=new HashSet<FixtureId>();
        var asked=new HashSet<EventId>();
        var breaches=new Dictionary<CharacterId,int>();
        int i=0;
        var earliest=person.StartedOn;
        foreach(var letter in letters)
        {
            if(letter?.Request is not { } q || q.Asked<earliest || q.Asked>world.CurrentDate ||
                !used.Add(q.Game) || !asked.Add(q.Contact) || breaches.GetValueOrDefault(q.Reader)>=2 ||
                contacts[q.Contact].ToArray() is not [var meeting] || meeting.Counterpart!=q.Reader ||
                games[q.Game].ToArray() is not [var game] || game.Result==null || game.Date<=meeting.On ||
                game.Date>=q.Asked || q.Asked.DayNumber-game.Date.DayNumber>14 ||
                !stamps[q.Game].Any(s=>s.CharacterId==person.CharacterId && s.HistoryId==q.Stamp) ||
                stamps[q.Game].FirstOrDefault(s=>s.CharacterId==q.Reader)?.HistoryId!=q.ReaderStamp || world.Characters[q.Reader].Age(q.Asked)<18 ||
                games[q.Next].ToArray() is not [var next] || next.Kind!=FootballFixtureKind.Club ||
                next.Date.DayNumber!=q.Due.DayNumber+1 || q.Due<=q.Asked || next.Date.DayNumber-game.Date.DayNumber>28 ||
                !letter.Accepted && (letter.Missed!=null || letter.Sent!=null) ||
                letter.Draft is { } draft && (!letter.Accepted || draft.Length==0 || letter.Sent!=null || !PromisedAccount.ValidDraft(draft)) ||
                (letter.Sent!=null)!=(letter.Copy!=null) || letter.Sent<q.Asked || letter.Sent>world.CurrentDate ||
                letter.Sent?.DayNumber>q.Due.DayNumber+7 || letter.Sent!=null && !PromisedAccount.ValidCopy(letter.Copy))
                throw new InvalidDataException("Invalid match account, recipient, contact or calendar.");
            var missed=letter.Accepted && world.CurrentDate>q.Due && (letter.Sent==null || letter.Sent>q.Due);
            if(letter.Missed!=(missed?next.Date:(DateOnly?)null))
                throw new InvalidDataException("A private promise lost its actual deadline.");
            if(missed) breaches[q.Reader]=breaches.GetValueOrDefault(q.Reader)+1;
            earliest=!letter.Accepted?q.Asked:letter.Sent ?? DateOnly.FromDayNumber(Math.Min(
                DateOnly.MaxValue.DayNumber,q.Due.DayNumber+8));
            foreach(var note in letter.Entries(person))
            {
                if(i>=proof.Length) throw new InvalidDataException("Missing private correspondence.");
                var row=proof[i++];
                if(row.Id!=note.Id || row.Date!=note.Date || row.Description!=note.Description ||
                   row.Provenance!=note.Provenance || row.RestrictedTo is not {Count:0} ||
                   !row.RelatedEntityIds.SequenceEqual(note.RelatedEntityIds))
                    throw new InvalidDataException("An account no longer matches the original personal record.");
            }
        }
        if(i!=proof.Length) throw new InvalidDataException("Orphaned correspondence.");
    }
}
