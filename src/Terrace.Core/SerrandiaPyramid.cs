namespace Terrace.Core;

/// <summary>The founding lower season opts a campaign into the two-tier calendar and local travel market.</summary>
public static class SerrandiaPyramid
{
    public static readonly CompetitionId Upper = new(Guid.Parse("50000000-0000-0000-0000-000000000005"));
    public static readonly CompetitionId Lower = new(Guid.Parse("50000000-0000-0000-0000-000000000007"));
    public static readonly SeasonId FoundingUpper = new(Guid.Parse("51000000-0000-0004-0000-000000000001"));
    public static readonly SeasonId FoundingLower = new(Guid.Parse("51000000-0000-0006-0000-000000000001"));
    public const string DecisionHistoryType = "SerrandiaDivisionPlacesDecided";

    public static bool IsEnrolled(WorldState world) => world.Seasons.Any(season => season.CompetitionId == Lower && season.Id == FoundingLower);

    /// <summary>Paired divisions share the eight founding clubs and publish one roster per tier and year.</summary>
    public static bool HasConsistentDivisions(WorldState world)
    {
        var upper = world.Seasons.Where(season => season.CompetitionId == Upper).ToList();
        var lower = world.Seasons.Where(season => season.CompetitionId == Lower).ToList();
        if (upper.Count == 0 || upper.Count != lower.Count || upper[0].Id != FoundingUpper || lower[0].Id != FoundingLower
            || upper[0].Name != lower[0].Name) return false;
        var clubs = upper[0].Participants.Concat(lower[0].Participants).ToHashSet();
        if (clubs.Count != 8) return false;
        var years = new HashSet<string>();
        for (var index = 0; index < upper.Count; index++)
        {
            var top = upper[index];
            var bottom = lower[index];
            if (top.Name != bottom.Name || !years.Add(top.Name) || top.Participants.Count != 4 || bottom.Participants.Count != 4
                || !clubs.SetEquals(top.Participants.Concat(bottom.Participants))) return false;
        }
        return true;
    }
}
