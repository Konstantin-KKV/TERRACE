using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GroundHeritageTests
{
    private static (WorldState World,CampaignSimulator Play,OrganizationId Group,Fixture Next,StandDesignId Original)
        QuayDesk(bool repeat,bool arrival,bool pass=false)
    {
        var (world,sim,owner,_,original)=Origin(pass);
        var move=sim.FileEnd(sim.ReviewEnd(owner,HeritageGoal.PreserveGate,true)!);
        if(arrival) sim.ConfirmMatchdayPlan(owner,move.Farewell,MatchdayPlanCatalog.HomeBanner);
        if(repeat) sim.ConfirmChoreography(owner,move.Farewell,StandDesignCatalog.LayoutIdFor(original,1));
        if(pass)
        {
            sim.SetPersonalMode(true);
            sim.BookPersonalTrip(move.Farewell,PersonalTravel.HomeTicket);
            sim.SetPersonalMode(false);
        }
        sim.AdvanceTo(move.ClosedOn());
        return (world,sim,owner,WharfHearing.Opening(world,move)!,original);
    }

    [Theory]
    [InlineData(true,true,WharfPreference.Gallery,WharfPlan.Gallery)]
    [InlineData(true,true,WharfPreference.Ramp,WharfPlan.Ramp)]
    [InlineData(false,true,WharfPreference.Gallery,WharfPlan.Original)]
    public void Wharf_hearing_controls_the_actual_aisle_and_preserves_old_prints(bool repeat,bool arrival,
        WharfPreference preference,WharfPlan decision)
    {
        var (world,sim,owner,next,original)=QuayDesk(repeat,arrival);
        var day=sim.ConsultWharf(owner,preference)!;
        Assert.Equal(next.Id,day.Match);
        if (preference==WharfPreference.Gallery) EndSlot(world,repeat?"layout":"refusal");
        var cash=world.Organizations[owner].Cash;
        var paper=sim.FileWharf(day);
        Assert.Equal(decision,paper.Verdict);
        Assert.Throws<InvalidOperationException>(()=>sim.FileWharf(day));
        Assert.Equal(cash,world.Organizations[owner].Cash);
        var before=Assert.Single(world.StandDesigns).Latest;
        var strip=Assert.Single(before.Layers);
        var bottom=sim.SaveStandDesign(owner,null,"Bottom",StandSurface.LowerId,
            [strip with {Row=3,Width=5}]);
        string? Limit(StandDesignId key)=>sim.ChoreographyUnavailableReason(owner,next.Id,StandDesignCatalog.LayoutIdFor(key,1));
        Assert.Equal(decision==WharfPlan.Gallery?WharfHearing.Row:null,Limit(bottom.Id));
        Assert.Equal(decision==WharfPlan.Ramp?WharfHearing.Edge:null,Limit(original));
        Assert.Null(paper.Refusal([strip with {Hidden=true,Row=3}],4,12));
        Assert.Equal(paper.Inventory(),HomeExchange.For(world,next));
        Assert.Equal(6,paper.Inventory().Public+paper.Inventory().Gallery+paper.Inventory().Level);
        Assert.Equal(decision==WharfPlan.Gallery?1:decision==WharfPlan.Ramp?3:2,paper.Inventory().Level);
        if (decision==WharfPlan.Ramp)
        {
            Assert.Null(sim.CarryEnd(owner,StandSurface.LowerId));
            Assert.Throws<InvalidOperationException>(()=>sim.ConfirmChoreography(owner,next.Id,
                StandDesignCatalog.LayoutIdFor(original,1)));
        }
        var proper=sim.SaveStandDesign(owner,null,"Upstairs",StandSurface.CentreId,[strip with {Width=4}]);
        sim.ConfirmChoreography(owner,next.Id,StandDesignCatalog.LayoutIdFor(proper.Id,1));
        var sheet=new SectorAssignment(proper.Id,1,StandSurface.LowerId,3,8,0,1);
        Assert.Equal(decision switch {WharfPlan.Gallery=>SectorLimit.Gallery,WharfPlan.Ramp=>SectorLimit.Ramp,_=>SectorLimit.None},
            sim.QuoteSecondSector(owner,next.Id,sheet).Limit);
        var good=sim.QuoteSecondSector(owner,next.Id,sheet with { Row=0,Column=0 });
        sim.OrderSecondSector(owner,next.Id,good);
        sim.AdvanceTo(next.Date);
        Saved(world,(path,store)=>
        {
            var restored=store.Load(path);
            Assert.Equal(paper,restored.OldEnd!.Hearing);
            Assert.Equal(before.HistoryId,restored.StandDesigns.Single(d=>d.Id==original).Latest.HistoryId);
            Assert.Equal(1,restored.Choreographies.Single(c=>c.FixtureId==next.Id).SecondSector!.Issued);
            store.Save(restored,path,compress:false);
            var json=JsonNode.Parse(File.ReadAllText(path))!;
            void Reject(Action<JsonNode> edit)
            {
                var j=json.DeepClone();
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject(j=>j["FormatVersion"]=237);
            Reject(j=>j["OldEnd"]!["Hearing"]!["Verdict"]=((int)decision+1)%3);
            Reject(j=>j["OldEnd"]!["Hearing"]!["Closure"]!["Value"]=world.OldEnd!.Notice.Value);
            Reject(j=>j["OldEnd"]!["Hearing"]=null);
            Reject(j=>j["History"]!.AsArray().Single(h=>(string?)h!["Type"]==WharfHearing.Decision)!["RestrictedTo"]=null);
        });
    }

    [Fact]
    public void Wharf_hearing_closes_on_earlier_orders_or_at_the_deadline()
    {
        var (w,sim,owner,next,print)=QuayDesk(true,true);
        var proposal=sim.ConsultWharf(owner,WharfPreference.Ramp)!;
        sim.ConfirmChoreography(owner,next.Id,StandDesignCatalog.LayoutIdFor(print,1));
        Assert.Throws<InvalidOperationException>(()=>sim.FileWharf(proposal));
        Assert.Null(w.OldEnd!.Hearing);
        var (_,play,g,other,_)=QuayDesk(false,true);
        play.AdvanceTo(other.Date.AddDays(-7));
        var expiring=play.ConsultWharf(g,WharfPreference.Gallery)!;
        Assert.NotNull(expiring);
        play.AdvanceTo(other.Date.AddDays(-6));
        Assert.Null(play.ConsultWharf(g,WharfPreference.Gallery));
        Assert.Throws<InvalidOperationException>(()=>play.FileWharf(expiring));
    }
}
