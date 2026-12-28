using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GroundHeritageTests
{
    [Theory]
    [InlineData(18)]
    [InlineData(99)]
    [InlineData(2026)]
    public void SeasonStatement_follows_bookings_turnout_people_and_the_correct_purse_across_June(int seed)
    {
        var world=CampaignStories.Create(seed,OpeningKind.Tidegate);
        var sim=CampaignSimulator.ForLivePilot(world);
        var owner=world.Opening!.Group;
        var game=sim.UpcomingMatchdays(owner).First(f=>f.AwayClubId==world.Opening.Club);
        var train=sim.ConfirmMatchdayPlan(owner,game.Id,MatchdayPlanCatalog.AwayRail);
        var donation=sim.HoldFundraiser(owner,DepotPantry.Appeal);
        var drive=sim.ScheduleCommunityEvent(owner,CommunityEventKind.Charity,CommunityEventScale.Local,
            world.CurrentDate.AddDays(5),donation.Id);
        SeasonStatement Read()=>SeasonStatement.Read(world,sim,owner,2026);
        var before=Read();
        Assert.Equal(train.Cost,before.Spending);
        Assert.Equal(0,before.Income);
        Assert.Equal(0,before.Count(SeasonLineKind.Away));
        Assert.Equal(0,before.Count(SeasonLineKind.Meeting));
        Assert.False(before.Closed);
        Assert.Contains(before.Lines,x=>x.Kind==SeasonLineKind.Role);
        Assert.Contains(before.Lines,x=>x.Source==train.TransactionId);
        Assert.DoesNotContain(before.Lines,x=>x.Source==drive.TransactionId);
        sim.AdvanceTo(game.Date);
        var played=Read();
        Assert.Equal(1,played.Count(SeasonLineKind.Away));
        Assert.Equal(1,played.Count(SeasonLineKind.Meeting));
        Assert.Equal(drive.Kind,played.Lines.Single(x=>x.Kind==SeasonLineKind.Meeting).Activity);
        Assert.All(played.Lines.Where(x=>!x.Financial),x=>Assert.NotNull(sim.HistoryTextFor(new EventId(x.Source),owner)));
        sim.AdvanceTo(new DateOnly(2027,6,30));
        var closed=Read();
        Assert.True(closed.Closed);
        Assert.Equal(world.Opening.Cash+closed.Income-closed.Spending,world.Organizations[owner].Cash);
        sim.AdvanceTo(new DateOnly(2027,7,1));
        Assert.Equal(closed.Lines,Read().Lines);
        var next=SeasonStatement.Read(world,sim,owner,2027);
        Assert.All(next.Lines,x=>Assert.True(x.On>closed.Through));
        Assert.NotEmpty(next.Lines);
        if(seed==99) EndSlot(world,"statement");
        sim.AdvanceTo(world.CurrentDate.AddYears(5));
        Saved(world,(p,store)=>
        {
            var restored=store.Load(p);
            var active=CampaignSimulator.ForLivePilot(restored);
            var mark=(restored.IdentifierSequence,restored.History.Count,restored.Transactions.Count);
            var old=SeasonStatement.Read(restored,active,owner,2026);
            Assert.Equal(closed.Lines,old.Lines);
            Assert.Equal(mark,(restored.IdentifierSequence,restored.History.Count,restored.Transactions.Count));
            Assert.Throws<ArgumentOutOfRangeException>(()=>SeasonStatement.Read(restored,active,owner,2034));
            var other=restored.Organizations.Keys.First(id=>id!=owner);
            Assert.Throws<InvalidOperationException>(()=>SeasonStatement.Read(restored,active,other,2026));
            restored.SelectOrganization(other);
            Assert.Throws<InvalidOperationException>(()=>SeasonStatement.Read(restored,active,owner,2026));
        });
    }

    [Fact]
    public void SeasonStatement_keeps_cancelled_plans_separate_and_the_private_journal_out()
    {
        var w=CampaignStories.Create(99,OpeningKind.NorthBank);
        var s=CampaignSimulator.ForLivePilot(w);
        var owner=w.Opening!.Group;
        var next=s.UpcomingMatchdays(owner).First(f=>f.AwayClubId==w.Opening.Club);
        var order=s.ConfirmMatchdayPlan(owner,next.Id,MatchdayPlanCatalog.AwayRail);
        s.CancelAwayTravel(owner,order.FixtureId);
        var current=SeasonStatement.Read(w,s,owner,2026);
        Assert.Equal(1,current.Count(SeasonLineKind.Cancelled));
        Assert.Equal(0,current.Count(SeasonLineKind.Away));
        Assert.Equal(1,current.Count(SeasonLineKind.Home));
        Assert.True(current.Income>0);
        s.BeginPersonalCareer(w.Opening.Recorder);
        Assert.Throws<InvalidOperationException>(()=>SeasonStatement.Read(w,s,owner,2026));
    }
}
