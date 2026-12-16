using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateHeadquartersCases(WorldState world, int version)
    {
        if (!world.History.Any(h => HeadquartersCase.IsRecord(h.Type)))
        {
            if (version == HeadquartersCaseFormatVersion)
                throw new InvalidDataException("A headquarters case has no custody records.");
            return;
        }
        if (version < HeadquartersCaseFormatVersion)
            throw new InvalidDataException("This format does not protect headquarters display locations.");

        var index = IndexFor(world);
        var endings = world.HeadquartersDecisions.Where(d => d.EndsTenancyId != null).ToDictionary(d => d.HistoryId);
        var seen = new HashSet<EventId>();
        var lost = new HashSet<HeadquartersDecisionId>();
        var closed = new HashSet<OrganizationId>();
        var placed = new Dictionary<OrganizationId,HeadquartersCase>();
        var exhibitions = new Dictionary<EventId,(OrganizationId Owner,Guid[] Items)>();
        var lastDay = new Dictionary<OrganizationId,DateOnly>();
        // History order decides same-day moves, including a return on the day the lease ends.
        foreach (var h in world.History)
        {
            if (endings.TryGetValue(h.Id,out var decision))
            {
                lost.Add(decision.TenancyId);
                placed.Remove(decision.OrganizationId);
            }
            if (h.Type is "CommunityCollectibleAcquired" or MuseumTicket.Received or HeadquartersCatalog.FitOutStartedHistoryType)
                seen.Add(h.Id);
            if (!HeadquartersCase.IsRecord(h.Type) &&
                h.Type is not ("MuseumExhibitionOpened" or "MuseumExhibitionClosed" or
                    OrganizationLifecycle.DissolvedHistoryType or OrganizationLifecycle.RevivedHistoryType)) continue;
            var ids = h.RelatedEntityIds.ToArray();
            var owner = new OrganizationId(ids.FirstOrDefault());
            if (h.Type == OrganizationLifecycle.DissolvedHistoryType)
            {
                placed.Remove(owner);
                closed.Add(owner);
                continue;
            }
            if (h.Type == OrganizationLifecycle.RevivedHistoryType) { closed.Remove(owner); continue; }
            bool local = h.RestrictedTo is { Count: 1 } && h.RestrictedTo.Contains(owner);
            if (h.Type == "MuseumExhibitionOpened")
            {
                if (placed.TryGetValue(owner,out var card) && ids.Skip(1).Contains(card.Item))
                    throw new InvalidDataException("An object is being shown simultaneously at two sites.");
                if (local && ids.Length > 1) exhibitions[h.Id] = (owner,ids[1..]);
                continue;
            }
            if (h.Type == "MuseumExhibitionClosed")
            {
                if (local && ids.Length == 2 && exhibitions.TryGetValue(new(ids[1]),out var open) && open.Owner == owner)
                    exhibitions.Remove(new(ids[1]));
                continue;
            }

            var installing = h.Type == HeadquartersCase.Placed;
            if (ids.Length != (installing ? 5 : 6) || !local || h.Id.Value == Guid.Empty || closed.Contains(owner) ||
                h.Date > world.CurrentDate || lastDay.GetValueOrDefault(owner) > h.Date || index.History[h.Id].Count != 1 ||
                h.Description != HeadquartersCase.Description(installing) ||
                world.HeadquartersImprovementOf(new(ids[1])) is not { } work ||
                work.OrganizationId != owner || work.ReadyOn > h.Date || work.HistoryId.Value != ids[2] ||
                !seen.Contains(work.HistoryId) || lost.Contains(work.TenancyId) ||
                endings.Values.Any(d => d.TenancyId == work.TenancyId && d.EffectiveOn < h.Date) ||
                world.CabinetSource(owner,ids[3]) is not { } original || original.Acquired > h.Date ||
                original.Source.Value != ids[4] || !seen.Contains(original.Source) || index.History[original.Source].Count != 1 ||
                exhibitions.Values.Any(e => e.Items.Contains(ids[3])))
                throw new InvalidDataException("Invalid case access, tenure, source or display period.");
            lastDay[owner] = h.Date;
            if (installing)
            {
                if (!placed.TryAdd(owner,new(owner,work.TenancyId,work.HistoryId,ids[3],original.Source,h.Id,h.Date)))
                    throw new InvalidDataException("The headquarters case is occupied.");
            }
            else if (!placed.Remove(owner,out var previous) || !previous.References(false).SequenceEqual(ids))
                throw new InvalidDataException("This item was never in the case or has already returned.");
        }
    }
}
