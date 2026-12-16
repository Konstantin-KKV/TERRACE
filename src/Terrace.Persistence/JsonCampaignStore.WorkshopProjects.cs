using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Replay in event order, even when revisions, filing, and a restoration share one date.
    private static void LoadWorkshopProjects(CampaignSnapshot snapshot, WorldState world)
    {
        var items = snapshot.WorkshopProjects ?? [];
        if (items.Count == 0)
        {
            if (snapshot.FormatVersion == WorkshopProjectFormatVersion || world.GoodsRuns.Any(g => g.Template != null) ||
                world.History.Any(h => h.Type == WorkshopEntry.HistoryType))
                throw new InvalidDataException("A workshop register is missing.");
            return;
        }
        if (snapshot.FormatVersion < WorkshopProjectFormatVersion)
            throw new InvalidDataException("This format cannot contain a workshop register.");

        var designs = new Dictionary<EventId,(StandDesign Design, StandDesignRevision Revision)>();
        foreach (var drawing in world.StandDesigns)
            foreach (var version in drawing.Revisions)
                if (!designs.TryAdd(version.HistoryId,(drawing,version)))
                    throw new InvalidDataException("Two drawings share the same receipt.");
        var ids = world.StandDesigns.Select(d => d.Id.Value).Concat(world.GoodsRuns.Select(g => g.Id)).ToHashSet();
        var versions = new Dictionary<EventId,WorkshopEntry>();
        var proofs = new Dictionary<Guid,WorkshopEntry>();
        var published = new Dictionary<Guid,EventId>();
        var filed = new HashSet<Guid>();
        var branches = new HashSet<Guid>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int next = 0;
        var orders = world.GoodsRuns.Where(g => g.Template != null).ToDictionary(g => g.Receipt);
        var index = IndexFor(world);
        foreach (var h in world.History)
        {
            if (designs.TryGetValue(h.Id,out var saved))
            {
                if (filed.Contains(saved.Design.Id.Value))
                    throw new InvalidDataException("A drawing was revised while archived.");
                published[saved.Design.Id.Value] = h.Id;
            }
            if (orders.TryGetValue(h.Id,out var run) &&
                (!versions.TryGetValue(run.Template!.Value,out var signed) || signed.Owner != run.Owner ||
                 signed.Proof != run.Proof || signed.Quantity != run.Quantity || signed.On > run.OrderedOn ||
                 proofs[signed.Project] != signed || filed.Contains(signed.Project)))
                throw new InvalidDataException("This order does not match the approved workshop proof.");
            if (h.Type != WorkshopEntry.HistoryType) continue;
            if (next >= items.Count || items[next++] is not { } entry || !Enum.IsDefined(entry.Action) ||
                entry.Project == Guid.Empty || h.Date != entry.On || h.Date == default || h.Date > world.CurrentDate ||
                h.Id != entry.Ticket || index.History[h.Id].Count != 1 || h.RestrictedTo is not { Count: 1 } audience ||
                !audience.Contains(entry.Owner) || h.RelatedEntityIds == null || entry.Proof is { Caption: null } ||
                entry.Name == null || !h.RelatedEntityIds.SequenceEqual(entry.Links()))
                throw new InvalidDataException("A workshop entry lost its private receipt.");
            var id = entry.Project;
            var prior = proofs.GetValueOrDefault(id);
            if (entry.Filing)
            {
                bool exact = entry.Goods
                    ? prior != null && prior.Ticket == entry.Source && prior.Owner == entry.Owner &&
                        prior.Number == entry.Number && prior.Name == entry.Name
                    : published.TryGetValue(id,out var ticket) && ticket == entry.Source &&
                        designs[ticket].Design.OwnerId == entry.Owner && designs[ticket].Design.Name == entry.Name &&
                        designs[ticket].Revision.Number == entry.Number;
                if (!exact || entry.Proof != null || entry.Quantity != 0 ||
                    !(entry.Action == ProjectAction.Archive ? filed.Add(id) : filed.Remove(id)))
                    throw new InvalidDataException("Invalid archive or restoration.");
            }
            else if (!WorkshopEntry.ValidName(entry.Name) || filed.Contains(id))
                throw new InvalidDataException("Invalid workshop title or archived revision.");
            else if (entry.Goods)
            {
                var parent = entry.Source is { } source ? versions.GetValueOrDefault(source) : null;
                if (entry.Proof is not { } proof || entry.Quantity is not (1 or 3 or 6 or 12) ||
                    !world.ValidGoodsSubject(entry.Owner,proof,entry.On) ||
                    !published.TryGetValue(proof.Design.Value,out var art) || designs[art].Design.OwnerId != entry.Owner ||
                    proof.Revision < 1 || proof.Revision > designs[art].Revision.Number ||
                    entry.Source != null && parent?.Owner != entry.Owner || !versions.TryAdd(entry.Ticket,entry))
                    throw new InvalidDataException("Missing local artwork, proof or adaptation credit.");
                if (entry.Action == ProjectAction.Revision)
                {
                    if (prior == null || parent != prior || prior.Name != entry.Name || prior.Number+1 != entry.Number ||
                        prior.Proof == proof && prior.Quantity == entry.Quantity)
                        throw new InvalidDataException("Stale or unchanged goods draft.");
                }
                else if (entry.Number != 1 || !ids.Add(id) || !names.Add($"{entry.Owner.Value:N}/{entry.Name}") ||
                    index.History[new EventId(id)].Count != 0 || index.Transactions[id].Count != 0 ||
                    entry.Action == ProjectAction.Duplicate && (parent?.Proof != proof || parent.Quantity != entry.Quantity))
                    throw new InvalidDataException("Invalid goods draft branch.");
                proofs[id] = entry;
            }
            else
            {
                if (entry.Action == ProjectAction.Revision || entry.Number != 1 || entry.Quantity != 0 ||
                    entry.Proof != null || !branches.Add(id) || !published.TryGetValue(id,out var ticket) ||
                    designs[ticket] is not { Revision.Number: 1 } child || child.Design.OwnerId != entry.Owner ||
                    child.Design.Name != entry.Name || child.Revision.SavedOn != entry.On ||
                    entry.Source == null && entry.Action == ProjectAction.Duplicate)
                    throw new InvalidDataException("Invalid drawing branch.");
                if (entry.Source is { } origin &&
                    (!designs.TryGetValue(origin,out var basis) || basis.Design.Id.Value == id || basis.Design.OwnerId != entry.Owner ||
                     !published.TryGetValue(basis.Design.Id.Value,out var latest) || designs[latest].Revision.Number < basis.Revision.Number ||
                     (entry.Action == ProjectAction.SaveAs ? latest != origin :
                        child.Revision.SectorId != basis.Revision.SectorId || child.Design.DesignerId != basis.Design.DesignerId ||
                        child.Revision.PrintFormat != basis.Revision.PrintFormat || !child.Revision.Layers.SequenceEqual(basis.Revision.Layers))))
                    throw new InvalidDataException("Invalid parent, credit or drawing copy.");
            }
            world.WorkshopProjects.Add(entry);
        }
        if (next != items.Count) throw new InvalidDataException("Orphaned workshop projects.");
    }
}
