using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateMatchbook(WorldState world, int version)
    {
        if (world.Career?.HasMatchbook == true ? version < MatchbookVersion : version == MatchbookVersion)
            throw new InvalidDataException("Mismatched geography register version.");
        if (world.Career is not { } career) return;
        var seen = new HashSet<int>();
        var lessons = new HashSet<EventId>();
        foreach (var action in career.Activities)
        {
            if (action.ReportNumber is not { } number) continue;
            var book = Matchbook.First;
            if (book.Sheet(number) is not { } sheet || !seen.Add(number) || !lessons.Add(action.RecordId)
                || action.Kind != PersonalActionKind.Study || action.Hours != 3 || action.On < book.Released
                || action.TransactionId is not { } invoice
                || IndexFor(world).History[action.RecordId].ToArray() is not [var note]
                || note.RestrictedTo is not { Count: 0 } || note.Provenance != DataProvenance.Simulated
                || !note.RelatedEntityIds.SequenceEqual(sheet.Links(career.CharacterId,invoice,book))
                || !world.Transactions.Any(t => t.Id == invoice && t.Destination == "Study logistics" &&
                    t.Category == "Personal: Study logistics" && t.Amount == -12m && t.Date == action.On &&
                    t.Source == career.CharacterId.Value.ToString()))
                throw new InvalidDataException("A matchbook exercise needs the dated report, a private study session and its invoice.");
        }
        foreach (var note in world.History)
            if (note.Type == "PersonalActivity" && note.RelatedEntityIds.Count > 2 && !lessons.Contains(note.Id)
                && Matchbook.First.Reports.Any(r => note.RelatedEntityIds.Contains(r.Id)))
                throw new InvalidDataException("Orphaned matchbook study record.");
    }
}
