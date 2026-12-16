namespace Terrace.Core;

/// <summary>One mixed home and away record for a group with documented attendance
/// in fifty different years. Presence is evidence, never volunteered labour.</summary>
public sealed record MatchChronicle(CharacterId Witness,CharacterId Newcomer,int HomeYears,int AwayYears,
    EventId[] Records)
{
    public const int Threshold = 50;
    public const string Link = "ServiceAcrossGenerations";
    public const string Caption = "The opening and closing attendance sheets link two generations.";
    public Guid[] References(OrganizationId owner,EventId source) =>
        [owner.Value,source.Value,Records[0].Value,Records[^1].Value,Witness.Value,Newcomer.Value];

    public static MatchChronicle? At(WorldState world,OrganizationId owner,DateOnly day)
    {
        if (world.MatchdayPlans.Count < Threshold || !world.Organizations.TryGetValue(owner,out var group)) return null;
        var paid = world.MatchdayPlans.Where(p => p.OrganizationId == owner && p.Cancellation == null && p.Cost > 0 &&
            p.Outcome is {Attendance: > 0} visit && visit.ResolvedOn <= day).ToArray();
        if (paid.Length < Threshold || !paid.Any(p => p.Outcome!.ResolvedOn == day)) return null;
        var annual = paid.OrderBy(p => p.Outcome!.ResolvedOn).ThenBy(p => p.Id.Value)
            .DistinctBy(p => p.Outcome!.ResolvedOn.Year).Select(p => p.Outcome!).ToArray();
        if (annual.Length != Threshold || annual[^1].ResolvedOn != day) return null;
        int Years(MatchdayVenue venue) => paid.Where(p => p.Venue == venue).Select(p => p.Outcome!.ResolvedOn.Year).Distinct().Count();
        int home = Years(MatchdayVenue.Home), away = Years(MatchdayVenue.Away);
        if (home >= Threshold || away >= Threshold) return null;
        var first = annual[0];
        var closing = annual[^1].Attendees.Where(world.Characters.ContainsKey).Select(id => world.Characters[id])
            .Where(c => c.ClubAffinity == group.ClubId && c.Age(day) >= 18).ToArray();
        var witness = closing.Where(c => first.Attendees.Contains(c.Id) && c.Age(first.ResolvedOn) >= 18)
            .OrderBy(c => c.BirthDate).ThenBy(c => c.Id.Value).FirstOrDefault();
        var newcomer = closing.Where(c => c.BirthDate > first.ResolvedOn && !first.Attendees.Contains(c.Id))
            .OrderByDescending(c => c.BirthDate).ThenBy(c => c.Id.Value).FirstOrDefault();
        return witness == null || newcomer == null ? null :
            new(witness.Id,newcomer.Id,home,away,annual.Select(v => v.HistoryId).ToArray());
    }
}
