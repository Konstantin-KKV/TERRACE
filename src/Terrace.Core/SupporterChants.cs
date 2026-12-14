namespace Terrace.Core;

public readonly record struct ChantPlanId(Guid Value);

/// <summary>Booking terms shared by command previews and the save reader. Historic fees are part of the receipt.</summary>
public readonly record struct ChantTerms(decimal Cost, int Days, int Voices)
{
    public const string Pulse = "north-bank-pulse";
    public const string Echo = "two-ends-echo";
    public const string Category = "Chant rehearsal";
    public static ChantTerms StandardPulse => new(20m, 1, 2);
    public static ChantTerms StandardEcho => new(45m, 3, 4);
    public static ChantTerms PairEcho => new(60m, 5, 2);

    public static bool Valid(string motif, decimal cost, int days, int voices, bool familiar)
    {
        if (motif == Echo && new ChantTerms(cost, days, voices) == PairEcho) return true;
        if (motif is not (Pulse or Echo)) return false;
        var standard = motif == Pulse ? StandardPulse : StandardEcho;
        return cost == standard.Cost && days == standard.Days && voices == standard.Voices - (familiar ? 1 : 0);
    }
}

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
    public bool PairPractice => MotifId == ChantTerms.Echo && RehearsalDays == ChantTerms.PairEcho.Days;
    public ChantOutcome? Outcome { get; init; }
}

public sealed record ChantOutcome(
    DateOnly PerformedOn,
    ChantPerformance Performance,
    IReadOnlyList<CharacterId> Voices,
    int CrowdIntensity,
    EventId HistoryId,
    EventId? TraditionHistoryId);
