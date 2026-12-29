using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Atlas_visits_follow_the_stamps_and_only_the_selected_groups_original_plan()
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        var owner=world.SelectedOrganizationId!.Value;
        var match=sim.UpcomingMatchdays(owner).First();
        var plan=sim.ConfirmMatchdayPlan(owner,match.Id,MatchdayPlanCatalog.HomeBanner);
        Assert.Empty(sim.AtlasVisits(owner));
        sim.BeginPersonalCareer(Mikhail);
        sim.BookPersonalTrip(match.Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(match.Date);
        Assert.Empty(sim.AtlasVisits(owner));
        sim.SetPersonalMode(false);
        world=ReopenMotion(world);
        sim=CampaignSimulator.ForLivePilot(world);
        var count=world.IdentifierSequence;
        var visit=Assert.Single(sim.AtlasVisits(owner));
        var original=world.PassportStamps.Where(s=>s.PlanId==plan.Id).ToArray();
        Assert.Equal(2,original.Length);
        Assert.Equal(original.Length,visit.People);
        Assert.Equal(plan.TransactionId,visit.Payment);
        Assert.NotEqual(world.Career!.Trips[0].TransactionId,visit.Payment);
        Assert.Equal(plan.Cost,visit.Cost);
        Assert.Equal(original[0].HistoryId,visit.Attendance);
        Assert.Equal(original[0].Ground,visit.Ground);
        Assert.Equal(original[0].Date,visit.Date);
        Assert.Empty(sim.AtlasVisits(world.Organizations.Keys.First(id=>id!=owner)));
        Assert.Equal(count,world.IdentifierSequence);
    }
}
