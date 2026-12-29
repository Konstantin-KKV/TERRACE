using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateReaderCopies(WorldState world, int version)
    {
        var career = world.Career;
        var visits = career?.Commitments.Where(c => c.Copy != null).ToArray() ?? [];
        var entries = world.History.Where(h => h.Type == "CareerCommitment" &&
            h.Description?.StartsWith(ReaderCopy.Prefix, StringComparison.Ordinal) == true).ToArray();
        if (entries.Length != visits.Length || version < ReaderCopyVersion && visits.Length != 0 ||
            version == ReaderCopyVersion && visits.Length == 0)
            throw new InvalidDataException("A private edition visit requires both receipts and its save version.");
        if (career == null || visits.Length == 0) return;
        var order = world.History.Select((h,i) => (h.Id,i)).ToLookup(a => a.Id, a => a.i);
        int At(EventId id) => order[id].Count() == 1 ? order[id].First() : -1;
        var spent = new HashSet<FanzineIssueId>();
        var earlier = new List<CareerCommitment>();
        DateOnly? last = null;
        foreach (var (visit, entry) in visits.Zip(entries))
        {
            var copy = visit.Copy!;
            if (visit.Counterpart is not { } reader || reader == career.CharacterId ||
                visit.OrganizationId is not { } group || last >= visit.On || !spent.Add(copy.Issue) ||
                !world.Characters.TryGetValue(reader, out var person) || person.Age(visit.On) < 18 ||
                world.Characters[career.CharacterId].Age(visit.On) < 18 ||
                world.FanzineIssues.Find(i => i.Id == copy.Issue) is not { } issue ||
                issue.OrganizationId != group || issue.EditorId != career.CharacterId ||
                career.Duties?.Find(d => d.Record == copy.Duty) is not {Kind:CareerDutyKind.EditIssue} duty ||
                duty.Group != group || duty.Day != issue.PublishedOn || duty.Subject != issue.Id.Value ||
                At(issue.HistoryId) < 0 || At(issue.HistoryId) >= At(copy.Duty) || At(copy.Duty) >= At(entry.Id) ||
                ReaderCopy.Stock(world, issue, visit.On, reader) == null ||
                ReaderCopy.From(world, issue, duty.Record, copy.Interest, earlier, reader, visit.On) != copy ||
                visit != new CareerCommitment(CareerCommitmentKind.MeetSupporter, visit.On,
                    ReaderCopy.Hours, entry.Id, group, reader) { Copy = copy })
                throw new InvalidDataException("Invalid private edition visit, signed issue or reader.");
            var proof = copy.Entry(career, visit.On, group, reader);
            if (entry.Id != proof.Id || entry.Date != proof.Date || entry.Description != proof.Description ||
                entry.Provenance != proof.Provenance || entry.RestrictedTo is not {Count:0})
                throw new InvalidDataException("The private edition receipt changed.");
            last = visit.On;
            earlier.Add(visit);
        }
    }
}
