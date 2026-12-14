using Terrace.Core;

namespace Terrace.Application;

public enum EndPhase { Closed, Arrival, Match, Departure }

/// <summary>
/// A visual study, without writing new campaign facts. Occupancy is the fraction
/// of anonymous sprite sites, never a stadium capacity or attendance estimate in people.
/// The same event has the same background even if the group grows after the game.
/// </summary>
public readonly record struct EndAtmosphere(int Seed, int? GroupPresent, int? EligibleForVisit,
    int? Holders, int? PartnerHolders, int? GroundAttendance = null, int? OtherGroups = null)
{
    public static EndAtmosphere ForFixture(FixtureId id, MatchdayOutcome? visit,
        ChoreographyOutcome? display, bool partner)
    {
        Span<byte> bytes = stackalloc byte[16];
        id.Value.TryWriteBytes(bytes);
        uint hash = 2166136261;
        foreach (var b in bytes) hash = unchecked((hash ^ b) * 16777619);
        return new((int)(hash & 0x7fffffff), visit?.Attendance, visit?.EligibleRoster,
            partner ? display?.PartnerParticipants.Count : display?.OrganizerParticipants.Count,
            partner ? display?.OrganizerParticipants.Count : display?.PartnerParticipants.Count);
    }

    public float Density(EndPhase phase, bool visitors)
    {
        var house = visitors ? .19f + ((Seed >> 9) % 46) * .01f : .45f + (Seed % 44) * .01f;
        return phase switch
        {
            EndPhase.Arrival => house * .39f,
            EndPhase.Match => house,
            EndPhase.Departure => house * .22f,
            _ => 0
        };
    }

    // Stable across lenses and reloads. Independent channels keep the same coats
    // and posture when the stands fill, instead of re-rolling the entire bank.
    public uint Site(int row, int column, uint channel = 0)
    {
        unchecked
        {
            uint value = (uint)Seed ^ ((uint)row * 0x9e3779b9u) ^ ((uint)column * 0x85ebca6bu) ^ (channel * 0xc2b2ae35u);
            value = (value ^ value >> 16) * 0x7feb352du;
            value = (value ^ value >> 15) * 0x846ca68bu;
            return value ^ value >> 16;
        }
    }

    public bool Occupied(int row, int column, float density)
    {
        if (density <= 0) return false;
        if (density >= 1) return true;
        // Nearby spectators arrive together. Different offsets across short
        // groups keep the boundary of each occupied patch irregular.
        float block = (Site(row / 3, (column + row % 3) / 5, 1) >> 16) / 65536f;
        float pair = (Site(row, column / 2, 2) >> 16) / 65536f;
        float individual = (Site(row, column, 3) >> 16) / 65536f;
        uint grouping = Site(row, column, 4) % 10;
        return (grouping < 4 ? block : grouping < 7 ? pair : individual) < density;
    }

    public static IReadOnlyList<BannerArtifact> ClothAt(IEnumerable<BannerArtifact> register,
        OrganizationId group, FixtureId fixture, bool played) =>
        register.Where(b => b.OwnerId == group && (played
                ? b.Appearances.Any(a => a.FixtureId == fixture)
                : b.Bookings.Any(q => q.FixtureId == fixture)))
            .OrderBy(b => b.CreatedOn).ThenBy(b => b.Id.Value).ToArray();
}
