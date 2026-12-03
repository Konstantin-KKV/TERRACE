namespace Terrace.Core;

public readonly record struct ChantPlanId(Guid Value);

public enum ChantPerformance { NotPerformed, Fragmented, Coordinated }

/// <summary>One paid preparation with the rules and familiarity that applied when it was confirmed.</summary>
public sealed record ChantPlan(
    ChantPlanId Id,
    OrganizationId OrganizationId,
    FixtureId FixtureId,
    MatchdayPlanId AttendancePlanId,
    string MotifId,
    string MotifName,
    DateOnly ConfirmedOn,
    decimal Cost,
    int RehearsalDays,
    int RequiredVoices,
    bool EstablishedTradition,
    Guid TransactionId,
    EventId ConfirmationHistoryId)
{
    public ChantOutcome? Outcome { get; init; }
}

public sealed record ChantOutcome(
    DateOnly PerformedOn,
    ChantPerformance Performance,
    IReadOnlyList<CharacterId> Voices,
    int CrowdIntensity,
    EventId HistoryId,
    EventId? TraditionHistoryId);
