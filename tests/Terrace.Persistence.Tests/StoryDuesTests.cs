using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GroundHeritageTests
{
    [Theory]
    [InlineData(OpeningKind.Drummers,18)]
    [InlineData(OpeningKind.Drummers,99)]
    [InlineData(OpeningKind.Drummers,2026)]
    [InlineData(OpeningKind.Tidegate,18)]
    [InlineData(OpeningKind.Tidegate,99)]
    [InlineData(OpeningKind.Tidegate,2026)]
    public void StoryDues_real_bills_survive_the_pause_and_a_return_to_work(OpeningKind kind,int seed)
    {
        var world=CampaignStories.Create(seed,kind);
        var owner=world.Opening!.Group;
        var sim=CampaignSimulator.ForLivePilot(world);
        Assert.False(sim.StoryDuesReview(owner));
        Evening(world,sim);
        var turn=kind==OpeningKind.Drummers ? new DateOnly(2028,10,1) : new DateOnly(2030,3,1);
        sim.AdvanceTo(turn.AddDays(-1));
        Assert.True(sim.StoryDuesReview(owner));
        var reserve=sim.DuesPlan(owner,turn);
        var monthly=sim.MonthlyOperatingCost(owner,turn);
        Assert.Equal(monthly*12,reserve.Bills);
        Assert.True(reserve.PauseAt>reserve.Floor);
        Assert.True(sim.DuesCovered(owner,turn));
        var cash=world.Organizations[owner].Cash;
        if(seed==99) EndSlot(world,kind+"-pause");
        sim.AdvanceTo(turn);
        Assert.Equal(cash-monthly,world.Organizations[owner].Cash);
        Assert.DoesNotContain(world.Transactions,t=>t.Date==turn && t.Category=="Membership dues" &&
            t.Destination==owner.Value.ToString());
        var pause=Assert.Single(world.History.Where(h=>h.Type==AssociationMinute.DuesBreak && h.RelatedEntityIds.Contains(owner.Value)));
        Assert.True(pause.Date<=turn);
        Saved(world,(p,store)=>
        {
            var a=store.Load(p);
            var b=store.Load(p);
            var keep=CampaignSimulator.ForLivePilot(a);
            var work=CampaignSimulator.ForLivePilot(b);
            var end=world.Opening.Day.AddYears(10);
            keep.AdvanceTo(end);
            for(int year=turn.Year+(turn.Month>6?1:0);year<=2035;year++)
            {
                work.AdvanceTo(new DateOnly(year,7,1));
                foreach(var f in work.UpcomingMatchdays(owner).Where(f=>f.Date.Year==year).ToArray())
                {
                    if(f.Date<=b.CurrentDate) continue;
                    var offer=work.PreviewMatchdayOptions(owner,f.Id)
                        .Where(x=>x.ProjectedAttendance>=2 && x.UnavailableReason==null && x.BalanceAfter>=monthly)
                        .OrderBy(x=>x.Option.Cost).FirstOrDefault();
                    if(offer!=null) work.ConfirmMatchdayPlan(owner,f.Id,offer.Option.Id);
                    work.AdvanceTo(f.Date);
                }
            }
            work.AdvanceTo(end);
            int Returns(WorldState w)=>w.History.Count(e=>e.Type==AssociationMinute.DuesReturn && e.RelatedEntityIds.Contains(owner.Value));
            var visits=b.MatchdayPlans.Count(x=>x.OrganizationId==owner && x.Outcome?.Attendance>0);
            Assert.True(visits>0);
            Assert.True(Returns(b)>0);
            // The first review may inherit more than its threshold. A pause
            // never removes earned money. Without monthly bills nothing
            // should be taken or received until a real expense is made.
            if(monthly==0)
            {
                Assert.Equal(cash,a.Organizations[owner].Cash);
                Assert.Equal(0,Returns(a));
            }
            else Assert.True(a.Organizations[owner].Cash<=reserve.PauseAt+world.MonthlyDues(world.Organizations[owner],turn));
            Assert.True(b.Organizations[owner].Cash>=0);
            Assert.DoesNotContain(a.MatchdayPlans,x=>x.OrganizationId==owner);
            foreach(var sample in new[]{a,b})
            {
                store.Save(sample,p);
                var reloaded=store.Load(p);
                Assert.Equal(sample.Organizations[owner].Cash,reloaded.Organizations[owner].Cash);
                Assert.Equal(sample.History.Select(h=>h.Id),reloaded.History.Select(h=>h.Id));
                Assert.Equal(Returns(sample),Returns(reloaded));
            }
            Console.WriteLine($"DUES {kind} {seed} pause={pause.Date:yyyy-MM-dd} bills={monthly} start={cash} floor={reserve.Floor} limit={reserve.PauseAt} idle={a.Organizations[owner].Cash} resumes={Returns(a)} active={b.Organizations[owner].Cash} resumes={Returns(b)} outings={visits}");
        });
    }

    [Fact]
    public void StoryDues_do_not_change_unrelated_pyramid_clubs_or_follow_the_active_desk()
    {
        var world=CampaignFactory.CreateTwoDivisionCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2030,7,1));
        Assert.All(world.Organizations.Keys,id=>Assert.False(sim.StoryDuesReview(id)));
        var story=CampaignStories.Create(99,OpeningKind.Tidegate);
        var owner=story.Opening!.Group;
        var run=CampaignSimulator.ForLivePilot(story);
        run.AdvanceTo(new DateOnly(2030,2,28));
        var other=story.Organizations.Keys.First(id=>id!=owner);
        story.SelectOrganization(other);
        Assert.True(run.StoryDuesReview(owner));
        Assert.False(run.StoryDuesReview(other));
        Assert.True(run.DuesCovered(owner,new DateOnly(2030,3,1)));
    }
}
