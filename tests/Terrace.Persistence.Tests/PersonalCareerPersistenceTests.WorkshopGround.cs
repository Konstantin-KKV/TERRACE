using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Workshop_ground_tracks_the_farewell_and_the_next_home_game_using_the_dated_address()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var club = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var first = sim.UpcomingMatchdays(club).First();
        var stripe = new DesignElement(DesignElementKind.Cards, 0, 0, 1, 12, DesignColour.Red, DesignMaterial.Card)
        {
            SecondaryColour = DesignColour.White, LayerId = Guid.Parse("93010000-0000-0000-0000-000000000001")
        };
        var cut = sim.SaveStandDesign(club, null, "North", StandSurface.LowerId, [stripe]);
        sim.ConfirmChoreography(club, first.Id, StandDesignCatalog.LayoutIdFor(cut.Id, 1));
        sim.ConfirmMatchdayPlan(club, first.Id, MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(first.Date);
        var file = sim.FileEnd(sim.ReviewEnd(club, HeritageGoal.MuseumPlate, true)!);
        var dates = sim.UpcomingMatchdays(club).Where(GroundTransfer.Home).ToArray();
        var farewell = dates.Single(f => f.Id == file.Farewell);
        var next = dates.First(f => f.Date > file.LastMatch);
        var reopened = CoastsLoad(world);
        Assert.Equal(GroundTransfer.Bank, reopened.GroundIdOf(farewell));
        Assert.Equal(GroundTransfer.Wharf.Id, reopened.GroundIdOf(next));
        Assert.Equal("compact-english", StadiumPlan.At(reopened, reopened.GroundIdOf(farewell))!.Plate);
        Assert.Equal("modern-arena", StadiumPlan.At(reopened, reopened.GroundIdOf(next))!.Plate);
        SavePriorities(reopened, "farewell");
        sim.AdvanceTo(file.ClosedOn());
        Assert.Equal(next.Id, sim.UpcomingMatchdays(club).First(GroundTransfer.Home).Id);
        SavePriorities(CoastsLoad(world), "wharf");
    }
}
