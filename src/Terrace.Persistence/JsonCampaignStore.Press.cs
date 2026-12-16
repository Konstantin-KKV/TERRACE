using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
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
                    if (post.Day < print.Day || post.Day > world.CurrentDate)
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
