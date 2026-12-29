using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Application;

public enum ProgrammeVehicle { None, Coach, Rail }

/// <summary>One illustration and ambience for the lead vehicle on the booked
/// journey. Combined contracts always include a charter or a full coach. A
/// secondary rail block remains in the ticket details.</summary>
public static class JourneyProgramme
{
    public static ProgrammeVehicle Cover(string? option) => option switch
    {
        MatchdayPlanCatalog.AwayRail or RailPair.Id or MatchdayPlanCatalog.InternationalRail =>
            ProgrammeVehicle.Rail,
        LeagueCalendar.LocalBus or LeagueCalendar.PlayoffSeat or MatchdayPlanCatalog.AwayCharter or
        MatchdayPlanCatalog.InternationalCoach or MatchdayPlanCatalog.AwayFleet or MatchdayPlanCatalog.InternationalFleet or
        CombinedTravel.Domestic or CombinedTravel.International => ProgrammeVehicle.Coach,
        _ => ProgrammeVehicle.None
    };

    public static ProgrammeVehicle Sound(MatchdayPlan? plan, bool played) =>
        !played && plan is { Venue: MatchdayVenue.Away, Cancellation: null, Outcome: null }
            ? Cover(plan.OptionId) : ProgrammeVehicle.None;
}
