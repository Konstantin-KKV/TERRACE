using Terrace.Core;

namespace Terrace.Application;

/// <summary>Presentation-only estimate. The record has no individual seat locations or whole-ground attendance.</summary>
public readonly record struct StandProjection(int People, float Extent)
{
    /// <summary>The whole end includes the second crew, even without a separate group booking.
    /// Only the first crew determines how far the primary artwork opens.</summary>
    public static StandProjection FromDisplay(Choreography display, int primary, IEnumerable<CharacterId> attendees,
        int forecastCopies = 0)
    {
        if (display is { Outcome: not null, Cancellation: null, SecondSector.Deployment: { } used })
            attendees = attendees.Concat(used.Holders);
        var frame = FromRecord(display.Outcome, display.MinimumParticipants, primary, attendees,
            withdrawn: false, cancelled: display.Cancellation != null);
        if (display is not { Outcome: null, Cancellation: null, SecondSector: { } side }) return frame;
        if (frame.People < display.MinimumParticipants)
            return frame with { Extent = frame.People / (float)display.MinimumParticipants };
        var copies = Math.Clamp(forecastCopies, 0, side.Assignment.Copies);
        return frame with { People = frame.People + copies * side.HandsPerCopy };
    }

    public static StandProjection FromRecord(ChoreographyOutcome? outcome, int required, int projected,
        IEnumerable<CharacterId> attendees, bool withdrawn, bool cancelled = false)
    {
        if (withdrawn) return new(0, 0);
        if (cancelled) return new(attendees.Distinct().Count(), 0);
        if (outcome is null) return new(Math.Max(0, projected), 1);
        int people = attendees.Union(outcome.OrganizerParticipants).Union(outcome.PartnerParticipants).Count();
        float extent = outcome.Result switch
        {
            ChoreographyResult.Complete => 1,
            ChoreographyResult.Partial when required > 0 => Math.Clamp(outcome.Participants / (float)required, 0, 1),
            _ => 0
        };
        return new(people, extent);
    }
}

/// <summary>One place per bearer, including members who change tasks during a paid display.
/// These are projection ranks, never new gate entries or alterations to the receipts.</summary>
public sealed class FlagRotation
{
    private readonly int[] _flags;
    private readonly int _holders;
    public int Shared { get; }

    internal static Dictionary<CharacterId,int> HolderRanks(Choreography? display)
    {
        var ranks = new Dictionary<CharacterId,int>();
        if (display is { Cancellation: null, Outcome: { } result })
        {
            foreach (var member in result.OrganizerParticipants.Concat(result.PartnerParticipants))
                ranks.TryAdd(member, ranks.Count);
            if (display.SecondSector?.Deployment is { } side)
                foreach (var member in side.Holders) ranks.TryAdd(member, ranks.Count);
        }
        return ranks;
    }

    public FlagRotation(Choreography? display, int forecast, IReadOnlyList<CharacterId> bearers)
    {
        // Match the projected primary holder line first, then any additional paid sector.
        // Before the fixture the projection has only a count, not a confirmed roster.
        var ranks = HolderRanks(display);
        bool preview = display is { Cancellation: null, Outcome: null };
        _holders = preview ? Math.Max(0,forecast) : ranks.Count;
        _flags = new int[_holders + bearers.Count];
        Array.Fill(_flags,-1);
        int next = _holders;
        for (int i=0;i<bearers.Count;i++)
        {
            int rank = preview ? i : ranks.TryGetValue(bearers[i],out int place) ? place : next++;
            _flags[rank] = i;
        }
        Shared = _flags.Take(_holders).Count(i=>i>=0);
    }

    public int FlagAt(int rank, bool deployed) =>
        rank < 0 || rank >= _flags.Length || deployed && rank < _holders ? -1 : _flags[rank];
}

/// <summary>Assign a real voice to its foreground place once. The opposing
/// half answers only when someone is actually available to answer.</summary>
public sealed class StandChorus
{
    private readonly int[] _voice;
    public int Count { get; }
    public bool Echo { get; }
    public bool Together { get; }
    public int Intensity { get; }

    public StandChorus(Choreography? display, IEnumerable<CharacterId> bearers, ChantPlan plan)
    {
        if (plan.Outcome is not { } result || result.Voices.Count == 0 ||
            result.Performance == ChantPerformance.NotPerformed || result.CrowdIntensity <= 0 ||
            display != null && display.FixtureId != plan.FixtureId)
            throw new ArgumentException("Expected a performed chant for this fixture.", nameof(plan));
        var places = FlagRotation.HolderRanks(display);
        foreach (var member in bearers) places.TryAdd(member,places.Count);
        foreach (var member in result.Voices) places.TryAdd(member,places.Count);
        _voice = new int[places.Count];
        Array.Fill(_voice,-1);
        for (int i = 0; i < result.Voices.Count; i++)
            _voice[places[result.Voices[i]]] = i;
        Count = result.Voices.Count;
        Echo = plan.MotifId == ChantTerms.Echo;
        Together = result.Performance == ChantPerformance.Coordinated;
        Intensity = result.CrowdIntensity;
    }

    public int VoiceAt(int rank) => (uint)rank < (uint)_voice.Length ? _voice[rank] : -1;

    // The full review and the mixer use the same source position, including
    // when an audio channel is muted. Free-running ambience has no fixture.
    public static float Rate(float intensity) => .81f + .33f * Math.Clamp(intensity, 0, 1);

    // A holder must finish lowering the cloth before the call changes sides.
    // Leave three quarters of its last beat free. A slower or absent call
    // keeps the original fold duration.
    public static float ReleaseBy(float intensity, int callBeats, double beatSeconds)
    {
        const float standard = .42f;
        if (callBeats <= 0 || beatSeconds <= 0) return standard;
        return Math.Min(standard, (float)((callBeats-.75) * beatSeconds / PlayPosition(1, intensity)));
    }

    public static double PlayPosition(float progress, float intensity) =>
        Math.Clamp(progress, 0, 1) * Terrace.Simulation.MatchdaySequence.PlaySeconds * Rate(intensity);

    public float Lift(int rank, double beat, double grain, ReadOnlySpan<double> accents)
    {
        int voice = VoiceAt(rank);
        if (voice < 0 || beat < 0 || beat >= accents.Length) return 0;
        var index = (int)beat;
        if (accents[index] <= 0 || Echo && (voice & 1) != (index < accents.Length / 2 ? 0 : 1)) return 0;
        var offset = (Together ? .10 : .38) * Math.Clamp(grain,0,1);
        var phase = (beat - index - offset) / (1 - offset);
        if (phase <= 0) return 0;
        return (float)(accents[index] * Intensity / 100 * Math.Sin(Math.PI * Math.Sqrt(phase)));
    }
}
