using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static ChantPlanSnapshot ToChantSnapshot(ChantPlan plan) => new(plan.Id.Value, plan.OrganizationId.Value, plan.FixtureId.Value,
        plan.AttendancePlanId.Value, plan.MotifId, plan.MotifName, plan.ConfirmedOn, plan.Cost, plan.RehearsalDays, plan.RequiredVoices,
        plan.EstablishedTradition, plan.TransactionId, plan.ConfirmationHistoryId.Value,
        plan.Outcome is { } outcome ? new ChantOutcomeSnapshot(outcome.PerformedOn, outcome.Performance,
            outcome.Voices.Select(id => id.Value).ToList(), outcome.CrowdIntensity, outcome.HistoryId.Value, outcome.TraditionHistoryId?.Value) : null);

    private static void LoadChantPlans(CampaignSnapshot snapshot, WorldState world)
    {
        if (snapshot.FormatVersion < 10 && snapshot.ChantPlans is { Count: > 0 })
            throw new InvalidDataException($"Format version {snapshot.FormatVersion} cannot contain chant plans.");
        foreach (var plan in snapshot.ChantPlans ?? [])
            world.ChantPlans.Add(FromChantSnapshot(plan, world));

        var traditions = world.ChantPlans.Where(plan => plan.Outcome?.TraditionHistoryId is not null)
            .GroupBy(plan => (plan.OrganizationId, plan.MotifId)).ToList();
        if (traditions.Any(group => group.Count() > 1 || world.ChantPlans.Count(candidate => candidate.OrganizationId == group.Key.OrganizationId
                && candidate.MotifId == group.Key.MotifId && candidate.Outcome?.Performance == ChantPerformance.Coordinated
                && candidate.Outcome.PerformedOn <= group.First().Outcome!.PerformedOn) < 2))
            throw new InvalidDataException("A chant tradition has duplicate records or lacks the performances that established it.");
    }

    private static ChantPlan FromChantSnapshot(ChantPlanSnapshot plan, WorldState world)
    {
        var organizationId = new OrganizationId(plan.OrganizationId);
        var fixtureId = new FixtureId(plan.FixtureId);
        var fixture = world.Fixtures.SingleOrDefault(item => item.Id == fixtureId);
        var attendance = world.MatchdayPlans.SingleOrDefault(item => item.Id.Value == plan.AttendancePlanId);
        if (!world.Organizations.ContainsKey(organizationId) || fixture is null || attendance is null
            || attendance.OrganizationId != organizationId || attendance.FixtureId != fixtureId)
            throw new InvalidDataException($"Chant {plan.Id} has no matching organization, fixture, or attendance plan.");
        if (world.ChantPlans.Any(item => item.Id.Value == plan.Id || item.TransactionId == plan.TransactionId
                || (item.OrganizationId == organizationId && item.FixtureId == fixtureId))
            || string.IsNullOrWhiteSpace(plan.MotifId) || string.IsNullOrWhiteSpace(plan.MotifName) || plan.Cost <= 0
            || plan.RequiredVoices < 1 || plan.RehearsalDays < 1 || fixture.Date.DayNumber - plan.ConfirmedOn.DayNumber < plan.RehearsalDays
            || !world.Transactions.Any(item => item.Id == plan.TransactionId && item.Amount == -plan.Cost
                && item.Date == plan.ConfirmedOn && item.Source == plan.OrganizationId.ToString())
            || !world.History.Any(item => item.Id.Value == plan.ConfirmationHistoryId && item.Type == "ChantRehearsalConfirmed"))
            throw new InvalidDataException($"Chant {plan.Id} has duplicate or invalid terms, payment, or confirmation.");

        if (attendance.Cancellation is not null)
            throw new InvalidDataException($"Chant {plan.Id} cannot refer to cancelled away travel.");

        ChantOutcome? outcome = null;
        if ((attendance.Outcome is null) != (plan.Outcome is null))
            throw new InvalidDataException($"Chant {plan.Id} must resolve with its matching matchday plan.");
        if (plan.Outcome is { } saved)
        {
            if (saved.Voices is null || !attendance.Outcome!.Attendees.Select(id => id.Value).SequenceEqual(saved.Voices)
                || saved.PerformedOn != attendance.Outcome.ResolvedOn || saved.CrowdIntensity is < 0 or > 100)
                throw new InvalidDataException($"Chant {plan.Id} has an outcome inconsistent with actual attendance.");
            var expected = saved.Voices.Count == 0 ? ChantPerformance.NotPerformed
                : saved.Voices.Count < plan.RequiredVoices ? ChantPerformance.Fragmented : ChantPerformance.Coordinated;
            if (saved.Performance != expected || (saved.CrowdIntensity == 0) != (expected == ChantPerformance.NotPerformed)
                || !world.History.Any(item => item.Id.Value == saved.HistoryId && item.Type == "ChantPerformance")
                || (saved.TraditionHistoryId is { } record && (expected != ChantPerformance.Coordinated
                    || !world.History.Any(item => item.Id.Value == record && item.Type == "ChantTraditionEstablished"))))
                throw new InvalidDataException($"Chant {plan.Id} has invalid performance or tradition history.");
            outcome = new ChantOutcome(saved.PerformedOn, saved.Performance, saved.Voices.Select(id => new CharacterId(id)).ToList(),
                saved.CrowdIntensity, new EventId(saved.HistoryId),
                saved.TraditionHistoryId is { } tradition ? new EventId(tradition) : null);
        }

        return new ChantPlan(new ChantPlanId(plan.Id), organizationId, fixtureId, attendance.Id, plan.MotifId,
            plan.MotifName, plan.ConfirmedOn, plan.Cost, plan.RehearsalDays, plan.RequiredVoices, plan.EstablishedTradition,
            plan.TransactionId, new EventId(plan.ConfirmationHistoryId)) { Outcome = outcome };
    }

    private sealed record ChantPlanSnapshot(Guid Id, Guid OrganizationId, Guid FixtureId, Guid AttendancePlanId,
        string MotifId, string MotifName, DateOnly ConfirmedOn, decimal Cost, int RehearsalDays, int RequiredVoices,
        bool EstablishedTradition, Guid TransactionId, Guid ConfirmationHistoryId, ChantOutcomeSnapshot? Outcome);
    private sealed record ChantOutcomeSnapshot(DateOnly PerformedOn, ChantPerformance Performance, List<Guid> Voices,
        int CrowdIntensity, Guid HistoryId, Guid? TraditionHistoryId);
}
