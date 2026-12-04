using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadHeadquarters(CampaignSnapshot snapshot, WorldState world)
    {
        var improved = snapshot.HeadquartersImprovements is { Count: > 0 };
        if (snapshot.HeadquartersDecisions is not { Count: > 0 } && snapshot.HeadquartersCharges is not { Count: > 0 } && !improved) return;
        if (snapshot.FormatVersion < HeadquartersFormatVersion)
            throw new InvalidDataException("This save format does not support headquarters leases.");
        // Older saves get no improvement: no fit-out, payment or extra capacity is invented or accepted for them.
        if (snapshot.FormatVersion < HeadquartersImprovementFormatVersion
            && (improved || snapshot.HeadquartersCharges?.Any(item => item?.Kind == HeadquartersChargeKind.FitOut) == true))
            throw new InvalidDataException("This save format does not support headquarters improvements.");

        // Indexed by payment first, so each fit-out charge can be checked against the project it paid for.
        var fitOuts = new Dictionary<HeadquartersChargeId, HeadquartersImprovement>();
        foreach (var improvement in snapshot.HeadquartersImprovements ?? new())
        {
            if (improvement is null || !fitOuts.TryAdd(improvement.ChargeId, improvement))
                throw new InvalidDataException("Invalid headquarters improvement.");
        }
        var fitOutPayments = new Dictionary<HeadquartersChargeId, HeadquartersCharge>();

        var decisions = new Dictionary<HeadquartersDecisionId, HeadquartersDecision>();
        var endings = new Dictionary<HeadquartersDecisionId, HeadquartersDecision>();
        var latest = new Dictionary<OrganizationId, HeadquartersDecision>();
        var history = world.History.ToLookup(item => item.Id);
        foreach (var decision in snapshot.HeadquartersDecisions ?? new())
        {
            if (decision is null || decision.Id.Value == Guid.Empty || !world.Organizations.ContainsKey(decision.OrganizationId)
                || !Enum.IsDefined(decision.Kind) || !Enum.IsDefined(decision.Premises)
                || decision.EffectiveOn == default || decision.EffectiveOn > decision.RecordedOn || decision.RecordedOn > world.CurrentDate
                || decision.Deposit <= 0 || decision.WeeklyRent <= 0 || decision.IndoorCapacity <= 0
                || decision.Place?.Length > HeadquartersCatalog.MaximumPlaceLength
                || !decisions.TryAdd(decision.Id, decision)
                || !OwnHeadquartersRecord(history, decision.HistoryId, decision.OrganizationId, decision.RecordedOn))
                throw new InvalidDataException("Invalid headquarters decision.");

            latest.TryGetValue(decision.OrganizationId, out var previous);
            if (previous is not null && previous.EffectiveOn > decision.EffectiveOn)
                throw new InvalidDataException("Headquarters decisions are out of sequence.");

            if (decision.Kind == HeadquartersDecisionKind.RentRoom)
            {
                if (previous?.Kind == HeadquartersDecisionKind.RentRoom || decision.EndsTenancyId is not null
                    || decision.Premises != HeadquartersPremisesKind.RentedRoom || string.IsNullOrWhiteSpace(decision.Place))
                    throw new InvalidDataException("Invalid start of a headquarters lease.");
            }
            else if (previous?.Kind != HeadquartersDecisionKind.RentRoom || decision.EndsTenancyId != previous.Id
                || decision.Premises != HeadquartersPremisesKind.Informal || !endings.TryAdd(previous.Id, decision)
                || decision.Deposit != previous.Deposit || decision.WeeklyRent != previous.WeeklyRent)
                throw new InvalidDataException("Invalid end of a headquarters lease.");

            latest[decision.OrganizationId] = decision;
            world.HeadquartersDecisions.Add(decision);
        }

        var charges = new HashSet<HeadquartersChargeId>();
        var cashEntries = new HashSet<Guid>();
        var chargeDates = new HashSet<(HeadquartersDecisionId, HeadquartersChargeKind, DateOnly)>();
        var ledger = world.Transactions.Where(item => item.Category == HeadquartersCatalog.LedgerCategory).ToLookup(item => item.Id);
        foreach (var charge in snapshot.HeadquartersCharges ?? new())
        {
            if (charge is null || charge.Id.Value == Guid.Empty || !charges.Add(charge.Id) || !cashEntries.Add(charge.TransactionId)
                || !decisions.TryGetValue(charge.TenancyId, out var lease) || lease.Kind != HeadquartersDecisionKind.RentRoom
                || charge.OrganizationId != lease.OrganizationId || charge.DueOn < lease.EffectiveOn
                || charge.PaidOn < charge.DueOn || charge.PaidOn > world.CurrentDate
                || !chargeDates.Add((charge.TenancyId, charge.Kind, charge.DueOn))
                || !OwnHeadquartersRecord(history, charge.HistoryId, charge.OrganizationId, charge.PaidOn))
                throw new InvalidDataException("Invalid headquarters charge.");

            endings.TryGetValue(charge.TenancyId, out var ended);
            var expected = charge.Kind switch
            {
                HeadquartersChargeKind.Deposit when charge.DueOn == lease.EffectiveOn => -lease.Deposit,
                HeadquartersChargeKind.WeeklyRent when (charge.DueOn.DayNumber - lease.EffectiveOn.DayNumber) % HeadquartersCatalog.RentPeriodDays == 0
                    && (ended is null || charge.DueOn <= ended.EffectiveOn) => -lease.WeeklyRent,
                HeadquartersChargeKind.DepositRefund when ended?.Kind == HeadquartersDecisionKind.ReturnToInformal
                    && charge.DueOn == ended.EffectiveOn => lease.Deposit,
                HeadquartersChargeKind.FitOut when fitOuts.TryGetValue(charge.Id, out var paidFor)
                    && paidFor.TenancyId == charge.TenancyId && paidFor.StartedOn == charge.DueOn && charge.PaidOn == charge.DueOn
                    && paidFor.HistoryId == charge.HistoryId && fitOutPayments.TryAdd(charge.Id, charge) => -paidFor.Cost,
                _ => 0
            };
            var owner = charge.OrganizationId.Value.ToString();
            if (expected == 0 || charge.Amount != Math.Abs(expected)
                || ledger[charge.TransactionId].Count() != 1
                || !ledger[charge.TransactionId].Any(item => item.Date == charge.PaidOn && item.Amount == expected
                    && (expected < 0 ? item.Source == owner : item.Destination == owner)))
                throw new InvalidDataException("A headquarters charge is missing its matching payment.");

            world.HeadquartersCharges.Add(charge);
        }

        foreach (var lease in decisions.Values.Where(item => item.Kind == HeadquartersDecisionKind.RentRoom))
        {
            if (!chargeDates.Contains((lease.Id, HeadquartersChargeKind.Deposit, lease.EffectiveOn))
                || !chargeDates.Contains((lease.Id, HeadquartersChargeKind.WeeklyRent, lease.EffectiveOn)))
                throw new InvalidDataException("A headquarters lease is missing its initial payments.");
            if (endings.TryGetValue(lease.Id, out var end) && end.Kind == HeadquartersDecisionKind.ReturnToInformal
                && !chargeDates.Contains((lease.Id, HeadquartersChargeKind.DepositRefund, end.EffectiveOn)))
                throw new InvalidDataException("A headquarters lease is missing its deposit refund.");
        }

        // An improvement belongs to one lease of its own organization, was paid for in full on the day it started while that
        // lease was still held, and carries the organization's own receipt. One per lease: nothing follows a group to a new room.
        var improvements = new HashSet<HeadquartersImprovementId>();
        var improvedLeases = new HashSet<HeadquartersDecisionId>();
        foreach (var improvement in snapshot.HeadquartersImprovements ?? new())
        {
            if (improvement.Id.Value == Guid.Empty || !improvements.Add(improvement.Id) || !Enum.IsDefined(improvement.Kind)
                || !decisions.TryGetValue(improvement.TenancyId, out var lease) || lease.Kind != HeadquartersDecisionKind.RentRoom
                || improvement.OrganizationId != lease.OrganizationId || !improvedLeases.Add(lease.Id)
                || improvement.StartedOn < lease.EffectiveOn || improvement.StartedOn > world.CurrentDate
                || (endings.TryGetValue(lease.Id, out var ended) && improvement.StartedOn > ended.EffectiveOn)
                || improvement.ReadyOn <= improvement.StartedOn || improvement.Cost <= 0 || improvement.IndoorCapacityBonus <= 0
                || improvement.IndoorCapacityBonus > int.MaxValue - lease.IndoorCapacity
                || !fitOutPayments.TryGetValue(improvement.ChargeId, out var payment) || payment.Amount != improvement.Cost
                || !OwnHeadquartersRecord(history, improvement.HistoryId, improvement.OrganizationId, improvement.StartedOn)
                || !history[improvement.HistoryId].Any(item => item.Type == HeadquartersCatalog.FitOutStartedHistoryType
                    && item.RelatedEntityIds is { } references && references.Contains(improvement.Id.Value)
                    && references.Contains(improvement.TenancyId.Value) && references.Contains(improvement.OrganizationId.Value)))
                throw new InvalidDataException("Invalid headquarters improvement.");

            world.HeadquartersImprovements.Add(improvement);
        }
    }

    private static bool OwnHeadquartersRecord(ILookup<EventId, HistoricalEvent> history, EventId id, OrganizationId owner, DateOnly date) =>
        history[id].Count() == 1 && history[id].Any(item => item.Date == date
            && item.RestrictedTo is { Count: 1 } audience && audience.Contains(owner));
}
