using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateSecondSectors(WorldState world, int version)
    {
        var orders = world.Choreographies.Where(c => c.SecondSector != null).ToArray();
        if (version == SecondSectorFormatVersion && orders.Length == 0 ||
            version < SecondSectorFormatVersion && orders.Length != 0 ||
            world.Transactions.Count(t => t.Category == SecondSectorPrint.Category) != orders.Length ||
            world.History.Count(e => e.Type == SecondSectorPrint.Ordered) != orders.Length ||
            world.History.Count(e => e.Type == SecondSectorPrint.Played) != orders.Count(c => c.Outcome != null))
            throw new InvalidDataException("A sector assignment is missing its order or report.");
        if (orders.Length == 0) return;
        var index = IndexFor(world);
        var copies = new HashSet<Guid>();
        var matches = orders.Select(o => o.FixtureId).ToHashSet();
        var people = world.Choreographies.Where(o => matches.Contains(o.FixtureId) && o.Outcome != null)
            .SelectMany(o => o.Outcome!.OrganizerParticipants.Concat(o.Outcome.PartnerParticipants)
                .Select(p => (o.FixtureId, p))).ToHashSet();
        var reports = orders.Select(o => o.SecondSector!.Deployment?.HistoryId).OfType<EventId>().ToHashSet();
        var memories = world.Memories.Where(m => reports.Contains(m.HistoricalEventId)).ToLookup(m => m.HistoricalEventId);
        foreach (var order in orders)
        {
            var side = order.SecondSector!;
            var fixture = world.Fixtures.Single(f => f.Id == order.FixtureId);
            if (order.Partner != null || order.Design is not { } main ||
                fixture.Kind == FootballFixtureKind.NationalFriendly || side.Assignment is not { } terms ||
                StandSurface.Other(main.SectorId) is not { } target || target.Id != terms.SectorId ||
                side.ItemIds == null || side.ItemIds.Count != terms.Copies || side.HandsPerCopy < 1 ||
                side.HandsPerCopy > target.Capacity || terms.Copies is < 1 or > SectorAssignment.CopyLimit ||
                side.HandsPerCopy * terms.Copies > target.Capacity || side.Cost <= 0 ||
                side.OrderedOn < order.ConfirmedOn || side.OrderedOn > world.CurrentDate ||
                side.OrderedOn > order.Cancellation?.CancelledOn || side.ReadyOn <= side.OrderedOn || side.ReadyOn > fixture.Date ||
                (order.Outcome == null) != (side.Deployment == null) ||
                order.Cancellation == null && (order.Outcome == null) != (fixture.Result == null) ||
                side.ItemIds.Any(id => id == Guid.Empty || !copies.Add(id) || id == order.Id.Value ||
                    index.Transactions[id].Count != 0 || index.History[new EventId(id)].Count != 0))
                throw new InvalidDataException("Invalid sector, print quantity, capacity or preparation dates.");
            var source = world.StandDesigns.SingleOrDefault(d => d.Id == terms.DesignId && d.OwnerId == order.OrganizationId)
                ?.Revisions.SingleOrDefault(r => r.Number == terms.Revision);
            var paid = index.Transactions[side.Payment];
            var debit = index.Transactions[order.TransactionId];
            var first = index.History[order.ConfirmationHistoryId];
            var receipt = index.History[side.Receipt];
            if (source == null || source.SavedOn > side.OrderedOn || terms.Place(source) == null ||
                debit.Count != 1 || debit[0].Amount != -order.Cost || debit[0].Date != order.ConfirmedOn ||
                debit[0].Category != "Choreography" || debit[0].Source != order.OrganizationId.Value.ToString() ||
                first.Count != 1 || first[0].Type != "ChoreographyConfirmed" || first[0].Date != order.ConfirmedOn ||
                first[0].RelatedEntityIds is not { } linked || !linked.ToHashSet().SetEquals(
                    [order.Id.Value, order.OrganizationId.Value, order.FixtureId.Value, order.TransactionId]) ||
                order.LayoutId != $"{ChoreographyDesignTerms.LayoutPrefix}{main.DesignId.Value:D}@{main.Revision}" ||
                paid.Count != 1 || paid[0].Category != SecondSectorPrint.Category || paid[0].Date != side.OrderedOn ||
                paid[0].Source != order.OrganizationId.Value.ToString() || paid[0].Destination != side.Dispatch ||
                paid[0].Amount != -side.Cost || receipt.Count != 1 || receipt[0].Type != SecondSectorPrint.Ordered ||
                receipt[0].Date != side.OrderedOn || receipt[0].RelatedEntityIds is not { } ids ||
                !ids.SequenceEqual(side.ReceiptLinks(order, source)))
                throw new InvalidDataException("The secondary artwork, placement or payment does not match the original receipt.");

            if (side.Deployment is not { } used) continue;
            var entry = index.History[used.HistoryId];
            var witnesses = memories[used.HistoryId];
            var outcome = order.Outcome!;
            var mainEntry = index.History[outcome.HistoryId];
            if (used.Holders is not { } holders || holders.Count > terms.Copies * side.HandsPerCopy ||
                holders.Count % side.HandsPerCopy != 0 || holders.Count > 0 && outcome.Participants < order.MinimumParticipants ||
                holders.Any(h => !world.Characters.ContainsKey(h) || !people.Add((fixture.Id, h))) ||
                outcome.ResolvedOn != fixture.Date || mainEntry.Count != 1 || mainEntry[0].Type != "ChoreographyOutcome" ||
                mainEntry[0].Date != fixture.Date || mainEntry[0].RelatedEntityIds is not { } mainLinks || !mainLinks.Contains(order.Id.Value) ||
                entry.Count != 1 || entry[0].Type != SecondSectorPrint.Played || entry[0].Date != fixture.Date ||
                entry[0].RelatedEntityIds is not { } shown || !shown.SequenceEqual(side.ReportLinks(order, outcome.HistoryId)) ||
                witnesses.Any(w => w.Date != fixture.Date) || !witnesses.Select(m => m.CharacterId).ToHashSet().SetEquals(holders))
                throw new InvalidDataException("The secondary deployment disagrees with the fixture, holders or issued copies.");
        }
    }
}
