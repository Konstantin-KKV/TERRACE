using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateStandEditions(WorldState world, int version)
    {
        var orders = world.Choreographies.Where(c => c.Edition != null).ToList();
        if (version == EditionFormatVersion && orders.Count == 0 || version < EditionFormatVersion && orders.Count != 0
            || world.Transactions.Count(t => t.Category == StandEdition.Category) != orders.Count
            || world.History.Count(e => e.Type == StandEdition.Ordered) != orders.Count
            || orders.Select(c => c.Edition!.Payment).Distinct().Count() != orders.Count
            || orders.Select(c => c.Edition!.Receipt).Distinct().Count() != orders.Count)
            throw new InvalidDataException("Stand programme orders must each have one expense and one receipt.");
        if (orders.Count == 0) return;
        var index = IndexFor(world);
        var outcomes = orders.Where(o => o.Outcome != null).Select(o => o.Outcome!.HistoryId).ToHashSet();
        var witnesses = world.Memories.Where(m => outcomes.Contains(m.HistoricalEventId)).ToLookup(m => m.HistoricalEventId);
        foreach (var order in orders)
        {
            var edition = order.Edition!;
            var fixture = world.Fixtures.Single(f => f.Id == order.FixtureId);
            var paid = index.Transactions[edition.Payment];
            var receipt = index.History[new EventId(edition.Receipt)];
            var print = index.Transactions[order.TransactionId];
            var approval = index.History[order.ConfirmationHistoryId];
            if (order.Partner != null || fixture.Kind == FootballFixtureKind.NationalFriendly ||
                !Enum.IsDefined(edition.Programme) || edition.Cost != StandEdition.Price(edition.Programme)
                || edition.OrderedOn < order.ConfirmedOn || edition.OrderedOn >= fixture.Date
                || edition.OrderedOn > world.CurrentDate || edition.OrderedOn > order.Cancellation?.CancelledOn
                || print.Count != 1 || print[0].Amount != -order.Cost || print[0].Date != order.ConfirmedOn
                || print[0].Source != order.OrganizationId.Value.ToString() || print[0].Category != "Choreography"
                || approval.Count != 1 || approval[0].Type != "ChoreographyConfirmed" || approval[0].Date != order.ConfirmedOn
                || approval[0].RelatedEntityIds is not { } proof ||
                !proof.ToHashSet().SetEquals([order.Id.Value, order.OrganizationId.Value, order.FixtureId.Value, order.TransactionId])
                || paid.Count != 1 || paid[0].Category != StandEdition.Category || paid[0].Amount != -edition.Cost
                || paid[0].Source != order.OrganizationId.Value.ToString() || paid[0].Date != edition.OrderedOn
                || paid[0].Destination != edition.Programme.ToString()
                || receipt.Count != 1 || receipt[0].Type != StandEdition.Ordered || receipt[0].Date != edition.OrderedOn
                || receipt[0].RelatedEntityIds is not { } ids || !ids.ToHashSet().SetEquals(
                    [order.Id.Value, order.OrganizationId.Value, order.FixtureId.Value, order.TransactionId, edition.Payment])
                || (order.Outcome == null) != (edition.Result == null)
                || order.Cancellation == null && (order.Outcome == null) != (fixture.Result == null))
                throw new InvalidDataException("The stand programme does not match the print, payment or fixture.");

            var permission = world.ProgrammePolicy(world.Organizations[order.OrganizationId], fixture, edition.Programme);
            if (permission is StandPermission.Venue or StandPermission.Competition)
                throw new InvalidDataException("This programme is incompatible with the venue or competition.");
            if (order.Outcome is not { } outcome) continue;
            var reports = index.History[outcome.HistoryId];
            var expected = outcome.Participants == 0 ? ChoreographyResult.NotDisplayed :
                outcome.Participants < order.MinimumParticipants ? ChoreographyResult.Partial : ChoreographyResult.Complete;
            var memories = witnesses[outcome.HistoryId];
            if (outcome.ResolvedOn != fixture.Date || outcome.OrganizerParticipants.Any(id => !world.Characters.ContainsKey(id))
                || memories.Any(m => m.Date != fixture.Date)
                || !memories.Select(m => m.CharacterId).ToHashSet().SetEquals(outcome.OrganizerParticipants)
                || outcome.Result != expected || edition.Result != StandEdition.Resolve(expected, permission != StandPermission.Approved)
                || reports.Count != 1 || reports[0].Type != "ChoreographyOutcome" || reports[0].Date != fixture.Date
                || reports[0].RelatedEntityIds is not { } facts || !facts.Contains(edition.Receipt) || !facts.Contains(edition.Payment)
                || !facts.Contains(order.Id.Value) || !facts.Contains(order.FixtureId.Value))
                throw new InvalidDataException("The stand programme disagrees with the historical outcome.");
        }
    }
}
