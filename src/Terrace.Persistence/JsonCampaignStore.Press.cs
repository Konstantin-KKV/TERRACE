using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Run after the displays have been reconstructed. Witness interests can
    // change later, but their actual participation and citation cannot.
    private static void ValidateQuestions(WorldState world,int version)
    {
        if (world.Career?.Press is not { } book || !book.Reports.Any(a=>a.Post?.Reply?.Question!=null))
        {
            if (version==QuestionVersion) throw new InvalidDataException("A witness question is missing.");
            return;
        }
        if (version<QuestionVersion) throw new InvalidDataException("Unsupported witness question.");
        var file=new OfficialPressFile(world);
        var order=world.History.Select((h,i)=>(h.Id,i)).ToDictionary(h=>h.Id,h=>h.i);
        var displays=world.Choreographies.Where(c=>c.Outcome!=null).ToDictionary(c=>c.Outcome!.HistoryId);
        var silence=new Dictionary<CharacterId,List<StandQuestion>>();
        foreach (var article in book.Reports.Where(a=>a.Post?.Reply!=null).OrderBy(a=>a.Post!.Reply!.Day))
        {
            var reply=article.Post!.Reply!;
            if (silence.TryGetValue(reply.Reader,out var prior) && prior.Any(q=>q.Paused(reply.Day)))
                throw new InvalidDataException("An unresolved question still affects this witness.");
            if (reply.Question is not { } ask) continue;
            if (article.Desk!=PressDesk.InTheEnd || !Enum.IsDefined(ask.Focus) ||
                ask.Deadline!=PressBook.Close(article.Published!.Day,PressDesk.InTheEnd) || reply.Day>ask.Deadline ||
                ask.Source is not {Question:true,Subject:PressSubject.Display} subject ||
                file.Find(subject.Source)!=subject || subject.Participants>=subject.Needed ||
                article.Post.Photo is { } frame && frame.Moment==subject && frame.Shows(ask.Focus) ||
                !displays.TryGetValue(subject.Source,out var performance) || performance.FixtureId!=article.Fixture ||
                performance.Outcome is not {Result:ChoreographyResult.Partial} show ||
                !show.OrganizerParticipants.Contains(reply.Reader) && !show.PartnerParticipants.Contains(reply.Reader) ||
                order[subject.Source]>=order[reply.Id] ||
                article.Correction is { } edit && (edit.Day<reply.Day || order[edit.Id]<=order[reply.Id]))
                throw new InvalidDataException("The questioned display needs its original participant, outcome and correction order.");
            if (article.Correction!=null) continue;
            if (prior==null) silence[reply.Reader]=prior=[];
            prior.RemoveAll(q=>reply.Day.DayNumber-q.Deadline.DayNumber>StandQuestion.WaitDays);
            prior.Add(ask);
        }
    }

    private static void ValidatePress(WorldState world,int version)
    {
        bool restricted=world.Career?.Press?.Reports?.Any(r=>r?.Circle!=null)==true;
        if (restricted ? version<StandCopyVersion : version==StandCopyVersion)
            throw new InvalidDataException("Missing or incompatible stand circulation.");
        const string fee = "Personal: " + PressBook.FeeCategory;
        var receipts = world.History.Count(e => PressBook.IsRecord(e.Type));
        var paid = world.Transactions.Count(t => t.Category == fee);
        if (world.Career is not { Press: { } book } career)
        {
            if (version == PressFormatVersion || receipts != 0 || paid != 0)
                throw new InvalidDataException("A reporter record requires its press book.");
            return;
        }
        if (version < PressFormatVersion || book.Reports == null)
            throw new InvalidDataException("Incompatible personal press book.");
        var ids = new HashSet<FixtureId>();
        var replies = new HashSet<(DateOnly,CharacterId)>();
        var stamps = world.PassportStamps.ToLookup(s => (s.FixtureId,s.CharacterId));
        var index = IndexFor(world);
        var last = career.StartedOn;
        foreach (var r in book.Reports)
        {
            if (r == null || !ids.Add(r.Fixture) || r.Reporter != career.CharacterId ||
                !Enum.IsDefined(r.Desk) || !PressBook.ValidCopy(r.Copy) || !PressBook.ValidCopy(r.Byline) ||
                string.IsNullOrWhiteSpace(r.Home) || string.IsNullOrWhiteSpace(r.Away) ||
                r.Filed < last || r.Played < career.StartedOn || r.Played > r.Filed || r.Filed > r.Deadline ||
                r.Filed > world.CurrentDate || index.Fixtures[r.Fixture].SingleOrDefault() is not { Result: { } score } game ||
                (r.HomeGoals,r.AwayGoals) != score || r.Played != game.Date ||
                stamps[(r.Fixture,r.Reporter)].SingleOrDefault() is not { } ticket || ticket.HistoryId != r.Stamp ||
                ticket.Ground != r.Ground || ticket.Date != r.Played ||
                index.History[r.Result] is not [{ Type: "FixtureResult", RestrictedTo: null } source] ||
                source.Date != game.Date || !source.RelatedEntityIds.SequenceEqual([game.Id.Value,game.HomeClubId.Value,game.AwayClubId.Value]))
                throw new InvalidDataException("A report needs its author's dated stamp and the original public score.");
            last = r.Filed;
            if (r.Published == null && (r.Correction != null || r.Post != null || r.Circle!=null))
                throw new InvalidDataException("A private draft cannot have a post or an erratum.");

            if (r.Published is { } print)
            {
                if (print.Day < r.Filed || print.Day > r.Deadline || print.Day > world.CurrentDate ||
                    print.Payment != PressBook.Key(career.StartedId,r.Fixture,print.Day,PressBook.FeeCategory).Value ||
                    index.Transactions[print.Payment] is not [var transfer] || transfer.Date != print.Day ||
                    transfer.Category != fee || transfer.Source != "Personal income" ||
                    transfer.Destination != career.CharacterId.Value.ToString() || transfer.Amount != PressBook.Fee(r.Desk))
                    throw new InvalidDataException("Invalid or missing personal press fee.");
                paid--;
                if (r.Correction is { } correction &&
                    (correction.Day < print.Day || correction.Day > world.CurrentDate ||
                    correction.Day.DayNumber - print.Day.DayNumber > PressBook.UpdateDays ||
                    !PressBook.ValidCopy(correction.Copy) || correction.Copy == r.Copy))
                    throw new InvalidDataException("Invalid press correction.");
                if (r.Circle is { } circle && (r.Post!=null || circle.Day<print.Day || circle.Day>world.CurrentDate ||
                    !world.MatchdayPlans.Any(p=>p.OrganizationId==circle.Group && p.Outcome?.HistoryId==circle.Attendance &&
                        StandCopy.Together(r,p)) ||
                    world.History.FindIndex(h=>h.Id==circle.Id)<=world.History.FindIndex(h=>h.Id==print.Id)))
                    throw new InvalidDataException("The private copy needs a previous issue and the actual joint visit.");
                if (r.Post is { } post)
                {
                    if (post.Photo is {Moment:null} || post.Day < print.Day || post.Day > world.CurrentDate)
                        throw new InvalidDataException("Invalid press post.");
                    if (post.Reply is { } reply)
                    {
                        if (reply.Day.DayNumber != post.Day.DayNumber + 1 || reply.Day > world.CurrentDate ||
                            reply.Reader == r.Reporter || !replies.Add((reply.Day,reply.Reader)) ||
                            !PressBook.ValidCopy(reply.Byline) || !world.Characters.ContainsKey(reply.Reader) ||
                            stamps[(r.Fixture,reply.Reader)].SingleOrDefault() is not { } reader ||
                            reply.Voice != (r.Correction?.Day < reply.Day ? ReaderVoice.Correction
                                : reader.Venue == ticket.Venue ? ReaderVoice.SharedEnd : ReaderVoice.OtherEnd))
                            throw new InvalidDataException("A published response needs an independent attendee.");
                    }
                }
            }

            foreach (var expected in PressBook.Evidence(career,r))
            {
                var id = expected.Type switch
                {
                    PressBook.Drafted => r.DraftId, PressBook.Issued => r.Published!.Id,
                    StandCopy.Evidence => r.Circle!.Id,
                    PressBook.Shared => r.Post!.Id, PressBook.Replied => r.Post!.Reply!.Id,
                    _ => r.Correction!.Id
                };
                if (id != expected.Id || index.History[id] is not [var saved] || saved.Type != expected.Type ||
                    saved.Date != expected.Date || saved.RestrictedTo is not { Count: 0 } ||
                    saved.Description != expected.Description || !saved.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                    throw new InvalidDataException("A press receipt differs from the original edition.");
                receipts--;
            }
        }
        if (receipts != 0 || paid != 0) throw new InvalidDataException("Orphan press record or fee.");
        foreach (var desk in book.Reports.Where(r => r.Published != null).GroupBy(r => r.Desk))
        {
            var days = desk.Select(r => r.Published!.Day.DayNumber).Order().ToArray();
            for (int i = PressBook.Slots; i < days.Length; ++i)
                if (days[i] - days[i - PressBook.Slots] < PressBook.Cycle)
                    throw new InvalidDataException("A newsroom overran its freelance budget.");
        }
    }
}
