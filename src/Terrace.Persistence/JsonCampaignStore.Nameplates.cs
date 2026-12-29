using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateSignatures(WorldState world, int version)
    {
        var credited = world.FanzineIssues.Where(issue => issue.Byline != null).ToDictionary(issue => issue.HistoryId);
        if (credited.Count != 0 && (version < PrintedBylineVersion || world.Career?.Names == null) ||
            credited.Count == 0 && version == PrintedBylineVersion)
            throw new InvalidDataException("A printed byline needs its original name register.");
        if (world.Career is not { Names: { } changes } career)
        {
            if (version == NameplateVersion || world.History.Any(e => e.Type == Nameplate.Evidence))
                throw new InvalidDataException("A name change needs its register.");
            return;
        }
        if (version < NameplateVersion || changes.Count == 0)
            throw new InvalidDataException("Invalid name register version or size.");
        var earned = Nameplate.Earned(world,career);
        var drafts = (career.Press?.Reports ?? []).ToDictionary(r => r.DraftId);
        var edits = (career.Duties ?? []).Where(d => d.Kind == CareerDutyKind.EditIssue)
            .Select(d => d.Subject).ToHashSet();
        var sources = earned.Select(s => s.Source).ToHashSet();
        var seen = new HashSet<EventId>();
        Nameplate? last = null;
        int n = 0;
        // The serialized event order distinguishes selecting a name before or after a draft on the same day.
        foreach (var e in world.History)
        {
            if (sources.Contains(e.Id)) seen.Add(e.Id);
            if (credited.TryGetValue(e.Id, out var issue) &&
                (last is not { Public: true } || issue.PublishedOn < last.From ||
                 !edits.Contains(issue.Id.Value) || issue.EditorId != career.CharacterId ||
                 issue.Byline != new PrintedByline(last.Nickname, last.Entry(career).Id)))
                throw new InvalidDataException("The byline did not belong to this editor at press time.");
            if (drafts.TryGetValue(e.Id,out var note) && last != null)
            {
                if (note.Filed < last.From || note.Byline != (last.Public ? last.Nickname : world.Characters[career.CharacterId].Name))
                    throw new InvalidDataException("The byline differs from the signature in force when drafted.");
            }
            if (e.Type != Nameplate.Evidence) continue;
            if (n >= changes.Count || changes[n++] is not { } card || !card.Permitted(earned) ||
                card.Source is { } source && !seen.Contains(source) ||
                card.From < career.StartedOn || card.From > world.CurrentDate || card.Sequence != n-1 || card.From < last?.From ||
                card.Nickname == (last?.Nickname ?? "") && card.Public == (last?.Public ?? false))
                throw new InvalidDataException("Name source or sequence is not supported by this career.");
            var expected = card.Entry(career);
            if (e.Id != expected.Id || e.Date != expected.Date || e.Description != expected.Description ||
                e.RestrictedTo is not { Count: 0 } || e.Provenance != expected.Provenance ||
                !e.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                throw new InvalidDataException("A private signature record has changed.");
            last = card;
        }
        if (n != changes.Count) throw new InvalidDataException("Missing name history.");
    }
}
