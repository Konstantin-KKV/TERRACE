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

    public FlagRotation(Choreography? display, int forecast, IReadOnlyList<CharacterId> bearers)
    {
        // Match the projected primary holder line first, then any additional paid sector.
        // Before the fixture the projection has only a count, not a confirmed roster.
        var ranks = new Dictionary<CharacterId,int>();
        if (display is { Cancellation: null, Outcome: { } result })
        {
            foreach (var member in result.OrganizerParticipants.Concat(result.PartnerParticipants))
                ranks.TryAdd(member, ranks.Count);
            if (display.SecondSector?.Deployment is { } side)
                foreach (var member in side.Holders) ranks.TryAdd(member, ranks.Count);
        }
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
