using Terrace.Core;

namespace Terrace.Application;

/// <summary>Presentation-only estimate. The record has no individual seat locations or whole-ground attendance.</summary>
public readonly record struct StandProjection(int People, float Extent)
{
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
