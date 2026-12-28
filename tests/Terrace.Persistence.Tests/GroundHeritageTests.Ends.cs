using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GroundHeritageTests
{
    private static void EndSlot(WorldState world,string name)
    {
        if(Environment.GetEnvironmentVariable("TERRACE_QA_ENDS_OUT") is not {Length:>0} folder) return;
        var path=Path.Combine(folder,name+".json");
        Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
        new JsonCampaignStore().Save(world,path,compress:false);
    }

    [Theory]
    [InlineData(true,HeritageDecision.Protected)]
    [InlineData(false,HeritageDecision.NoSectorDisplay)]
    public void HomeEnds_choose_the_ground_story_and_keep_the_actual_witness(bool centre,HeritageDecision expected)
    {
        var (world,sim,owner,first,north)=Origin();
        var upper=sim.SaveStandDesign(owner,null,"Crossbar",StandSurface.CentreId,
            sim.GetStandDesign(north).Latest.Layers);
        var second=sim.UpcomingMatchdays(owner).First(GroundTransfer.Home);
        var print=StandDesignCatalog.LayoutIdFor(upper.Id,1);
        sim.ConfirmChoreography(owner,second.Id,print);
        sim.AdvanceTo(second.Date);
        var low=sim.ReviewEnd(owner,HeritageGoal.PreserveGate,true)!;
        var high=sim.ReviewEnd(owner,HeritageGoal.PreserveGate,true,StandSurface.CentreId)!;
        Assert.Equal(first.Id,low.First!.Fixture);
        Assert.Equal(second.Id,high.First!.Fixture);
        Assert.Equal(EndBlock.NoWitness,sim.ReviewEnd(owner,HeritageGoal.PreserveGate,true,"visitor")!.Block);
        Assert.Null(high.Block);
        Assert.NotEqual(low.First.Report,high.First.Report);
        if(centre) EndSlot(world,"choice");
        var plan=sim.FileEnd(centre?high:low);
        Assert.Throws<InvalidOperationException>(()=>sim.FileEnd(low));
        sim.ConfirmMatchdayPlan(owner,plan.Farewell,MatchdayPlanCatalog.HomeBanner);
        sim.ConfirmChoreography(owner,plan.Farewell,print);
        sim.AdvanceTo(plan.ClosedOn());
        Saved(world,(path,store)=>
        {
            var restored=store.Load(path);
            Assert.Equal(expected,restored.OldEnd!.Settlement!.Review.Decision);
            var active=CampaignSimulator.ForLivePilot(restored);
            var old=active.HomeEnds(owner).Single(x=>x.Address.Venue==GroundTransfer.Bank &&
                x.Surface.Id==StandSurface.CentreId);
            Assert.Equal(2,old.Shows.Length);
            Assert.Equal(upper.Id,old.Tradition()!.Design);
            Assert.Equal(plan.LastMatch,old.LastDay);
            Assert.Equal(20,old.Surface.Capacity);
        });
    }

    [Fact]
    public void HomeEnds_transfer_needs_a_repeat_holder_of_this_cut_not_a_bystander_at_the_first_show()
    {
        var (_,game,group,first,_)=Origin();
        var original=game.HomeEnds(group).Single(s=>s.Surface.Id==StandSurface.LowerId);
        var opening=Assert.Single(original.Shows);
        var roster=opening.Holders;
        Assert.Equal(2,roster.Count);
        CharacterId veteran=roster[0], guest=roster[1];
        var repeat=opening with {Match=new FixtureId(Guid.NewGuid()),Day=first.Date.AddDays(28),Holders=[veteran]};
        var old=original with {Shows=[opening,repeat]};
        var visit=repeat with {Match=new FixtureId(Guid.NewGuid()),Day=first.Date.AddDays(56),Holders=[guest]};
        var successor=original with {Predecessor=old.Address,
            Address=old.Address with {Venue=GroundTransfer.Wharf.Id},Shows=[visit]};
        Assert.NotNull(old.Tradition());
        Assert.Null(successor.CarriedFrom(old));
        Assert.Null(successor.CarriedFrom(old with {Shows=[opening,repeat,repeat with {Holders=[guest],Auxiliary=true}]}));
        Assert.Null(successor.CarriedFrom(old with {Shows=[opening,repeat,repeat with {Holders=[guest],Revision=2}]}));
        var transferred=successor with {Shows=[visit with {Holders=[veteran]}]};
        Assert.Equal(visit.Match,transferred.CarriedFrom(old)!.Match);
        // Joining after the first visit and returning twice is also valid.
        var late=repeat with {Match=new FixtureId(Guid.NewGuid()),Day=first.Date.AddDays(42),Holders=[guest]};
        var newcomers=old with {Shows=[opening with {Holders=[veteran]},repeat with {Holders=roster},late]};
        Assert.Equal(visit.Match,successor.CarriedFrom(newcomers)!.Match);
    }

    [Fact]
    public void HomeEnds_carry_requires_an_actual_repeat_and_keeps_the_older_edition()
    {
        var (world,sim,owner,first,id)=Origin();
        Assert.Null(sim.CarryEnd(owner,StandSurface.LowerId));
        var site=sim.FileEnd(sim.ReviewEnd(owner,HeritageGoal.PreserveGate,true)!);
        sim.ConfirmMatchdayPlan(owner,site.Farewell,MatchdayPlanCatalog.HomeBanner);
        sim.ConfirmChoreography(owner,site.Farewell,StandDesignCatalog.LayoutIdFor(id,1));
        var reserved=sim.HomeEnds(owner);
        var before=reserved.Single(x=>x.Surface.Id==StandSurface.LowerId && x.LastDay.HasValue);
        Assert.Null(before.Tradition());
        Assert.Empty(before.Returning);
        Assert.Equal(4,reserved.Length);
        Assert.Empty(reserved.Single(s=>s.Predecessor==before.Address).Shows);
        sim.AdvanceTo(site.ClosedOn());
        var cut=Assert.Single(sim.GetStandDesign(id).Latest.Layers);
        sim.SaveStandDesign(owner,id,"North",StandSurface.LowerId,[cut with {Colour=DesignColour.Blue}]);
        var cash=world.Organizations[owner].Cash;
        var proposal=Assert.IsType<ReturnProof>(sim.CarryEnd(owner,StandSurface.LowerId));
        Assert.Equal(1,proposal.Source.Revision);
        Assert.Equal(first.Id,proposal.Source.Match);
        Assert.Equal(GroundTransfer.Wharf.Id,world.GroundIdOf(proposal.Destination));
        Assert.Equal(cash,world.Organizations[owner].Cash);
        EndSlot(world,"carry");
        var game=proposal.Destination;
        sim.ConfirmChoreography(owner,game.Id,proposal.Quote.Layout.Id);
        Assert.Equal(cash-proposal.Quote.OrganizerCost,world.Organizations[owner].Cash);
        Assert.Null(sim.HomeEnds(owner).Single(s=>s.Predecessor==before.Address).CarriedFrom(before));
        sim.AdvanceTo(game.Date);
        Saved(world,(path,store)=>
        {
            var replay=CampaignSimulator.ForLivePilot(store.Load(path));
            var all=replay.HomeEnds(owner);
            var bank=all.Single(s=>s.Address==before.Address);
            var wharf=all.Single(s=>s.Predecessor==before.Address);
            Assert.Equal(8,bank.Surface.Capacity);
            Assert.Equal(2,bank.Shows.Length);
            Assert.Contains(site.First.Witness,bank.Returning);
            Assert.Equal(site.ClosedOn(),wharf.Opens);
            Assert.Equal(game.Id,wharf.CarriedFrom(bank)!.Match);
            Assert.Single(wharf.Shows);
            Assert.Empty(wharf.Returning);
            Assert.Null(replay.CarryEnd(owner,StandSurface.LowerId));
        });
    }
}
