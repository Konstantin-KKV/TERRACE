using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateWitnessPages(WorldState world,int version)
    {
        var proof=world.History.Where(r=>r.Type==WitnessPage.Evidence).ToArray();
        if(world.Career?.WitnessPages is not {Count:>0} pages)
        {
            if(version==WitnessPageVersion || world.Career?.WitnessPages!=null || proof.Length!=0)
                throw new InvalidDataException("A passport decision lost its witness.");
            return;
        }
        var c=world.Career;
        if(version<WitnessPageVersion || c.Keepsakes==null || c.LettersHome==null || pages.Count!=proof.Length)
            throw new InvalidDataException("A witness page requires an account and a passport.");
        var used=new HashSet<FixtureId>();
        var last=c.StartedOn;
        var posts=c.LettersHome.ToDictionary(x=>x.Request.Game);
        var album=c.Keepsakes.ToLookup(k=>k.HistoryId);
        var attendance=world.PassportStamps.ToLookup(s=>s.CharacterId);
        for(int i=0;i<pages.Count;i++)
        {
            var w=pages[i];
            if(w==null || w.Day<=last || w.Day>world.CurrentDate || !used.Add(w.Game) ||
                !posts.TryGetValue(w.Game,out var letter) || letter.State!=AccountStep.Kept ||
                letter.Request.Reader!=w.Reader || letter.Request.ReaderStamp==null ||
                letter.Entries(c).Last().Id!=w.Letter || letter.Sent is not { } sent ||
                w.Day.DayNumber-sent.DayNumber is <1 or >WitnessPage.Window ||
                attendance[w.Reader].FirstOrDefault(s=>s.FixtureId==w.Game && s.HistoryId==letter.Request.ReaderStamp) is not { } stamp ||
                w.Proposal!=WitnessPage.Theme(stamp,!attendance[w.Reader].Any(s=>s.Date<stamp.Date &&
                    s.HostClubId==stamp.HostClubId && s.Ground==stamp.Ground)) ||
                album[w.Page].ToArray() is not [var file] || file.FixtureId!=w.Game || file.Kind!=w.Kind || file.FiledOn!=w.Day)
                throw new InvalidDataException("A witness page needs the actual game, theme, letter and date.");
            // The caption is the historical text at filing. A later change of name never rewrites it.
            var expected=w.Entry(c,file.Caption);
            var row=proof[i];
            if(expected.Id!=row.Id || expected.Date!=row.Date || row.RestrictedTo is not {Count:0} ||
                expected.Description!=row.Description || expected.Provenance!=row.Provenance ||
                !expected.RelatedEntityIds.SequenceEqual(row.RelatedEntityIds))
                throw new InvalidDataException("The private passport decision changed.");
            last=w.Day;
        }
    }

    private static void ValidateRepairs(WorldState world,int version)
    {
        var proof=world.History.Where(r=>r.Type==ContactRepair.Evidence).ToArray();
        if(world.Career?.ContactRepairs is not {Count:>0} talks)
        {
            if(version==RepairVersion || world.Career?.ContactRepairs!=null || proof.Length!=0)
                throw new InvalidDataException("A private discussion lost its participants.");
            return;
        }
        var c=world.Career;
        if(version<RepairVersion || c.LettersHome==null || proof.Length!=talks.Count)
            throw new InvalidDataException("Contact repair has no original correspondence.");
        var used=new HashSet<EventId>();
        var last=c.StartedOn;
        for(int i=0;i<talks.Count;i++)
        {
            var talk=talks[i];
            if(talk==null || talk.Day<=last || talk.Day>world.CurrentDate || !used.Add(talk.Breach) ||
                !world.Characters.ContainsKey(talk.Reader))
                throw new InvalidDataException("Invalid day or participant in a reconciliation.");
            var earlier=c.LettersHome.Where(l=>l.Request.Reader==talk.Reader && l.Missed<=talk.Day).ToArray();
            if(earlier.LastOrDefault() is not { } broken || broken.Missed>=talk.Day ||
                PersonalCareer.BreachId(c,broken)!=talk.Breach || broken.Sent>=talk.Day ||
                broken.Sent==null && talk.Day.DayNumber-broken.Request.Due.DayNumber<=7 ||
                talk.Reunion==null && (broken.Sent==null || earlier.Length>1) ||
                talk.Reunion is { } game && !new[]{c.CharacterId,talk.Reader}.All(id=>world.PassportStamps.Any(
                    s=>s.FixtureId==game && s.CharacterId==id && s.Date>broken.Missed && s.Date<talk.Day)))
                throw new InvalidDataException("The private discussion has no prior reply or shared return.");
            var row=proof[i];
            var note=talk.Entry(c);
            if(note.Id!=row.Id || note.Date!=row.Date || note.Description!=row.Description ||
                note.Provenance!=row.Provenance || row.RestrictedTo is not {Count:0} ||
                !note.RelatedEntityIds.SequenceEqual(row.RelatedEntityIds))
                throw new InvalidDataException("The private discussion has changed.");
            last=talk.Day;
        }
    }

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
