using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData("coach", MatchdayPlanCatalog.AwayCharter, 280)]
    [InlineData("rail", MatchdayPlanCatalog.AwayRail, 90)]
    [InlineData("cancelled", MatchdayPlanCatalog.AwayRail, 90)]
    [InlineData("unpaid", null, 0)]
    public void Travel_bed_reads_the_same_dated_commitment_after_loading(string slot, string? option, int fare)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var group = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var home = sim.UpcomingMatchdays(group).First();
        var trip = sim.UpcomingMatchdays(group).First(f => sim.MatchdayVenueFor(group, f.Id) == MatchdayVenue.Away);
        sim.AdvanceTo(home.Date);
        Assert.Equal(trip.Id, sim.UpcomingMatchdays(group).First().Id);
        var cash = world.Organizations[group].Cash;
        if (option != null) sim.ConfirmMatchdayPlan(group, trip.Id, option);
        var paid = sim.MatchdayPlanFor(group, trip.Id);
        Assert.Equal(cash - fare, world.Organizations[group].Cash);
        var cancelled = slot == "cancelled";
        if (cancelled) sim.CancelAwayTravel(group, trip.Id);
        var loaded = CoastsLoad(world);
        var restored = CampaignSimulator.ForLivePilot(loaded);
        var standing = restored.MatchdayPlanFor(group, trip.Id);
        var withdrawn = restored.CancelledMatchdayPlanFor(group, trip.Id);
        Assert.Equal(option, (standing ?? withdrawn)?.OptionId);
        Assert.Equal(paid?.TransactionId, (standing ?? withdrawn)?.TransactionId);
        Assert.Equal(loaded.Organizations[group].Cash, world.Organizations[group].Cash);
        Assert.Equal(cancelled, withdrawn != null);
        Assert.Equal(!cancelled && option != null, standing != null);
        var expected = slot switch
        {
            "coach" => ProgrammeVehicle.Coach,
            "rail" => ProgrammeVehicle.Rail,
            _ => ProgrammeVehicle.None
        };
        Assert.Equal(expected, JourneyProgramme.Sound(standing ?? withdrawn, played: false));
        Assert.Equal(ProgrammeVehicle.None, JourneyProgramme.Sound(standing ?? withdrawn, played: true));
        Assert.Equal(ProgrammeVehicle.None,
            JourneyProgramme.Sound(restored.MatchdayPlanFor(group, home.Id), played: false));
        SavePriorities(loaded, slot);
        restored.AdvanceTo(trip.Date);
        Assert.Equal(ProgrammeVehicle.None,
            JourneyProgramme.Sound(restored.MatchdayPlanFor(group, trip.Id), played: false));
    }
}
