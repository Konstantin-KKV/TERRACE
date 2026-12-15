namespace Terrace.Core;

/// <summary>Private receipts for a group's first full-roster away trip after a contested season.</summary>
public static class TravelMandate
{
    public const string Renewal = "NpcRenewalBallot";
    public const string Exits = "NpcTravelBallot";
    public const string Kept = "NpcTravelPledgeKept";
    public const string Missed = "NpcTravelPledgeMissed";

    public static bool Covers(MatchdayPlan plan, OrganizationId group, DateOnly after) =>
        plan.OrganizationId == group && plan.Venue == MatchdayVenue.Away && plan.Cost > 0
        && plan.ConfirmedOn > after && plan.Cancellation is null
        && plan.Outcome is { Attendance: > 0 } result && result.Attendance == result.EligibleRoster;
}
