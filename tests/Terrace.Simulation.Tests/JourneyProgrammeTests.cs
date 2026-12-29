using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class JourneyProgrammeTests
{
    [Theory]
    [InlineData(MatchdayPlanCatalog.AwayCharter, ProgrammeVehicle.Coach)]
    [InlineData(MatchdayPlanCatalog.AwayFleet, ProgrammeVehicle.Coach)]
    [InlineData(MatchdayPlanCatalog.InternationalCoach, ProgrammeVehicle.Coach)]
    [InlineData(MatchdayPlanCatalog.InternationalFleet, ProgrammeVehicle.Coach)]
    [InlineData(LeagueCalendar.LocalBus, ProgrammeVehicle.Coach)]
    [InlineData(LeagueCalendar.PlayoffSeat, ProgrammeVehicle.Coach)]
    [InlineData(CombinedTravel.Domestic, ProgrammeVehicle.Coach)]
    [InlineData(CombinedTravel.International, ProgrammeVehicle.Coach)]
    [InlineData(MatchdayPlanCatalog.AwayRail, ProgrammeVehicle.Rail)]
    [InlineData(MatchdayPlanCatalog.InternationalRail, ProgrammeVehicle.Rail)]
    [InlineData(RailPair.Id, ProgrammeVehicle.Rail)]
    [InlineData(MatchdayPlanCatalog.HomeBanner, ProgrammeVehicle.None)]
    [InlineData(MatchdayPlanCatalog.NationalStand, ProgrammeVehicle.None)]
    [InlineData("unknown", ProgrammeVehicle.None)]
    [InlineData(null, ProgrammeVehicle.None)]
    public void The_cover_uses_the_lead_vehicle_only(string? option, ProgrammeVehicle expected)
    {
        Assert.Equal(expected, JourneyProgramme.Cover(option));
        if (option is not (CombinedTravel.Domestic or CombinedTravel.International)) return;
        for (int size=1; size<=200; size++)
            if (CombinedTravel.ForRoster(option, size) is { } contract)
                Assert.True(contract.Coaches>0 || contract.SmallCharter);
    }
}
