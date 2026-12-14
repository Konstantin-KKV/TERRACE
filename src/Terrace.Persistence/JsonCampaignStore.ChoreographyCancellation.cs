using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Never infer a withdrawal from a missing result. Prior formats did not support
    // this decision and paid orders in them still resolve normally on matchday.
    private static ChoreographyCancellation? ReadChoreographyCancellation(
        ChoreographySnapshot order, Fixture fixture, WorldState world, int version)
    {
        if (order.Cancellation is not { } saved) return null;
        if (version < ChoreographyCancellationFormatVersion)
            throw new InvalidDataException($"Format version {version} cannot contain a cancelled display.");

        if (order.Partner is not null || order.Outcome is not null || fixture.Kind == FootballFixtureKind.NationalFriendly
            || order.Cost <= 0 || saved.CancelledOn < order.ConfirmedOn || saved.CancelledOn >= fixture.Date
            || saved.CancelledOn > world.CurrentDate || !ChoreographyCancellation.IsValidReason(saved.Reason)
            || world.ChoreographyProposals.Any(p => p.FixtureId == fixture.Id && p.Response == ProposalResponse.Accepted
                && (p.ProposerId.Value == order.OrganizationId || p.PartnerId.Value == order.OrganizationId)))
            throw new InvalidDataException($"Choreography {order.Id} does not permit this cancellation.");

        if (order.Design is { } design && order.LayoutId != FormattableString.Invariant(
            $"{ChoreographyDesignTerms.LayoutPrefix}{design.DesignId:D}@{design.Revision}"))
            throw new InvalidDataException($"Choreography {order.Id} lost its original print revision.");

        var index = IndexFor(world);
        var payments = index.Transactions[order.TransactionId];
        var confirmations = index.History[new EventId(order.ConfirmationHistoryId)];
        var historyId = new EventId(saved.HistoryId);
        var cancellations = index.History[historyId];
        var links = new[] { order.Id, order.OrganizationId, order.FixtureId, order.TransactionId };

        if (payments.Count != 1 || payments[0].Amount != -order.Cost || payments[0].Date != order.ConfirmedOn
            || payments[0].Source != order.OrganizationId.ToString() || payments[0].Category != "Choreography"
            || confirmations.Count != 1 || confirmations[0].Type != "ChoreographyConfirmed" || confirmations[0].Date != order.ConfirmedOn
            || confirmations[0].RelatedEntityIds is not { } confirmed || !confirmed.ToHashSet().SetEquals(links))
            throw new InvalidDataException($"Cancelled choreography {order.Id} has no matching solo payment and confirmation.");

        if (cancellations.Count != 1 || cancellations[0].Type != ChoreographyCancellation.HistoryType
            || cancellations[0].Date != saved.CancelledOn || cancellations[0].RestrictedTo is not null
            || cancellations[0].RelatedEntityIds is not { } related || !related.ToHashSet().SetEquals(links.Append(order.ConfirmationHistoryId))
            || cancellations[0].Description?.EndsWith($"Reason: {saved.Reason}", StringComparison.Ordinal) != true)
            throw new InvalidDataException($"Cancelled choreography {order.Id} has no matching dated record and reason.");

        return new ChoreographyCancellation(saved.CancelledOn, saved.Reason, historyId);
    }

    private static void ValidateChoreographyCancellations(WorldState world, int version)
    {
        var orders = world.Choreographies.Where(item => item.Cancellation is not null).ToList();
        if (version == ChoreographyCancellationFormatVersion && orders.Count == 0
            || world.History.Count(item => item.Type == ChoreographyCancellation.HistoryType) != orders.Count
            || orders.Select(item => item.Cancellation!.HistoryId).Distinct().Count() != orders.Count
            || orders.Select(item => item.TransactionId).Distinct().Count() != orders.Count)
            throw new InvalidDataException("A withdrawn display must have one unique payment and cancellation record.");
    }
}
