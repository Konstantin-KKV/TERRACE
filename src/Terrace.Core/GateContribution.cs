namespace Terrace.Core;

/// <summary>Fictional domestic club terms after an unsuccessful trust bid.
/// Only paid and used admissions contribute. The club retains the rest of the
/// gate for its ground. No supporter is named on the federation submission.</summary>
public sealed record GateContribution(EventId Ruling, Guid[] Admissions, Guid Payment)
{
    public const string Category="Cooperative gate contribution";
    public const int PerAdmission=10, Limit=3;
    public decimal Amount()=>Admissions.Length*PerAdmission;
    public decimal Due()=>ClubTransition.ClearanceFee-Amount();
    public static Guid[] Eligible(WorldState world,ClubTransition change,DateOnly on)
    {
        if (world.ClubTrust is not { Ruling.Decision:TrustDecision.Shortfall or TrustDecision.NoDelegation } trust ||
            trust.Transfer!=change.Id || on<trust.Hearing() || world.Career is not { } career ||
            world.Characters[career.CharacterId].ClubAffinity!=change.ClubId) return [];
        var candidates=career.Trips.Where(t=>t.OtherSide==null && t.Travel==PersonalTravel.HomeTicket &&
            t.Venue==MatchdayVenue.Home && t.Result is PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup &&
            t.Cost>=2*PerAdmission && t.BookedOn>=change.TransferOn && t.BookedOn<=on).ToDictionary(t=>t.FixtureId);
        if (candidates.Count==0) return [];
        return world.PassportStamps.Where(s=>s.CharacterId==career.CharacterId && s.HostClubId==change.ClubId &&
                s.Date>=trust.Match && s.Date<=on && s.Venue==MatchdayVenue.Home && candidates.ContainsKey(s.FixtureId))
            .OrderBy(s=>s.Date).ThenBy(s=>s.FixtureId.Value).Select(s=>candidates[s.FixtureId].TransactionId)
            .Distinct().Take(Limit).ToArray();
    }
}
