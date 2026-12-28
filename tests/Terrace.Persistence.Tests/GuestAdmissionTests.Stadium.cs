using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GuestAdmissionTests
{
    private static void SaveGround(WorldState w, string name)
    {
        if (Environment.GetEnvironmentVariable("TERRACE_QA_GROUNDS_OUT") is not { Length: >0 } folder) return;
        var path = Path.Combine(folder, name+".json");
        Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
        new JsonCampaignStore().Save(w,path,compress:false);
    }

    [Fact]
    public void Stadium_sections_cover_the_plan_once_and_keep_display_positions_inside()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var grounds = world.Venues.Values.Select(v => StadiumPlan.At(world,v.Id)).OfType<StadiumPlan>().ToArray();
        Assert.Equal(6,grounds.Select(g=>g.Plate).Distinct().Count());
        Assert.Equal(6,grounds.Select(g=>g.Capacity).Distinct().Count());
        Assert.Equal(new[]{1,2,3},grounds.Select(g=>g.Decks).Distinct().Order().ToArray());
        foreach (var plan in grounds)
        {
            Assert.True(plan.Lower.Fits(StandSurface.Lower));
            Assert.True(plan.Centre.Fits(StandSurface.Centre));
            Assert.False(plan.Centre.Fits(StandSurface.Centre with { Rows=plan.Centre.Rows+1 }));
            Assert.False(plan.Lower.Fits(StandSurface.Lower with { Capacity=plan.Lower.Seats+1 }));
            Assert.Equal(0,plan.Lower.FirstRow);
            Assert.Equal(plan.Lower.Rows,plan.Centre.FirstRow);
            Assert.Equal(plan.Lower.Seats+plan.Centre.Seats+plan.Visiting.Seats+2*plan.Side.Seats,plan.Capacity);
            foreach(var sector in new[]{plan.Lower,plan.Centre,plan.Side,plan.Visiting})
            {
                Assert.False(sector.Contains(sector.FirstRow-1,0));
                Assert.False(sector.Contains(sector.FirstRow,-1));
                Assert.True(sector.Contains(sector.FirstRow,0));
                Assert.True(sector.Contains(sector.FirstRow+sector.Rows-1,sector.Columns-1));
                Assert.False(sector.Contains(sector.FirstRow+sector.Rows,0));
                Assert.False(sector.Contains(sector.FirstRow,sector.Columns));
            }
        }
        Assert.Null(StadiumPlan.At(world,default));
        var pending = new VenueId(Guid.Parse("aabb0000-0000-0000-0000-000000000033"));
        var venue = new WorldVenue(pending, GroundTransfer.City, "Unlisted", DataProvenance.Unverified);
        world.Venues.Add(pending,venue);
        Assert.Null(StadiumPlan.At(world,pending));
        world.Venues[pending]=venue with {Provenance=DataProvenance.Fictional};
        var chosen=StadiumPlan.At(world,pending);
        Assert.NotNull(chosen);
        world.Venues[pending]=world.Venues[pending] with {Name="Перевод"};
        Assert.Same(chosen,StadiumPlan.At(world,pending));
    }

    [Fact]
    public void Stadium_time_camera_and_exchange_follow_the_ground_before_and_after_a_paid_home_game()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        var owner=world.SelectedOrganizationId!.Value;
        var game=sim.UpcomingMatchdays(owner).First();
        var bank=StadiumPlan.At(world,world.GroundIdOf(game));
        Assert.NotNull(bank);
        Assert.Equal("compact-english",bank.Plate);
        Assert.Equal(12720,bank.Capacity);
        var light=StandConditions.For(world,game);
        Assert.Equal(GroundTransfer.Bank,light.Ground);
        Assert.Equal(4,sim.HomePlaces(game.Id,owner)!.Inventory.Sum(i=>i.Places));
        var programme=sim.ArrangeInternationalProgram(owner,InternationalProgramKind.NationalMatch);
        var national=world.Fixtures.Single(f=>f.Id==programme.FixtureId);
        Assert.Equal("south-american",StadiumPlan.At(world,world.GroundIdOf(national))!.Plate);
        Assert.Null(HomeExchange.For(world,national));
        SaveGround(world,"before");
        sim.ConfirmMatchdayPlan(owner,game.Id,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(game.Date);
        var copy=Reload(world);
        var played=copy.Fixtures.Single(f=>f.Id==game.Id);
        Assert.NotNull(played.Result);
        Assert.Equal(light,StandConditions.For(copy,played));
        Assert.Same(bank,StadiumPlan.At(copy,copy.GroundIdOf(played)));
        Assert.Equal(4,CampaignSimulator.ForLivePilot(copy).HomePlaces(game.Id,owner)!.Inventory.Sum(i=>i.Places));
        SaveGround(copy,"played");
    }

    [Fact]
    public void Stadium_inventory_and_real_visitor_orders_do_not_grow_with_the_illustrated_end()
    {
        var (world, sim, a, b, game, _) = Start();
        var ground = world.GroundIdOf(game);
        var plan = StadiumPlan.At(world,ground);
        Assert.NotNull(plan);
        Assert.True(plan.Visiting.Seats>1000);
        Pay(world,sim,a,game);
        Pay(world,sim,b,game);
        var window=sim.GuestTickets(game.Id,b)!;
        Assert.Equal((6,1,0,6),(window.Capacity,window.Remaining,window.ForGroups,window.Waiting));
        sim.BookPersonalTrip(game.Id,PersonalTravel.AwayRail);
        Assert.Equal(0,sim.GuestTickets(game.Id,b)!.Remaining);
        sim.SetPersonalMode(false);
        var sold=Reload(world);
        SaveGround(sold,"sold");
        var live=CampaignSimulator.ForLivePilot(sold);
        Assert.Same(plan,StadiumPlan.At(sold,ground));
        live.AdvanceTo(game.Date);
        var end=Reload(sold);
        Assert.Equal(6,end.PassportStamps.Count(p=>p.FixtureId==game.Id));
        Assert.Same(plan,StadiumPlan.At(end,ground));
        SaveGround(end,"away");
    }
}
