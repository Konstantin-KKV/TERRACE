using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(0,2026,6)]
    [InlineData(3,2026,6)]
    [InlineData(18,2026,4)]
    [InlineData(23,2026,4)]
    [InlineData(2,2030,7)]
    [InlineData(2,2031,4)]
    public void Public_reading_notice_at_the_first_annual_review(int seed,int year,int days)
    {
        var w=CivicPilot.Create(seed);
        var run=CampaignSimulator.ForLivePilot(w);
        var owner=w.SelectedOrganizationId!.Value;
        var on=new DateOnly(year,10,1);
        run.AdvanceTo(on);
        var group=w.Organizations[owner];
        const CommunityEventKind kind=CommunityEventKind.Culture;
        const CommunityEventScale open=CommunityEventScale.Open;
        var earlier=on.AddDays(4);
        var day=on.AddDays(days);
        var authority=run.ReadingAuthority(owner)!;
        Assert.Equal(on,authority.On);
        Assert.Equal(FictionalPilot,authority.Country);
        if(seed==0)
        {
            // The diary must not recommend an open house to a two-person group.
            Assert.Null(run.NextStoryEvening(owner,open));
            Assert.Equal(on.AddDays(2),run.NextStoryEvening(owner)!.Preview.Date);
            var team=Assert.IsType<PreparedMeeting>(run.FindPreparedMeeting(owner,kind,open,earlier,null));
            Assert.Equal(CommunityEventScale.Local,team.Scale);
            Assert.Equal(earlier,team.Day);
            Assert.Equal(35m,team.Fee);
            Assert.NotEqual(team.First.Worker,team.Second.Worker);
        }
        Assert.Equal(days,run.CommunityLeadDays(owner,kind,open));
        var cash=group.Cash;
        var n=w.Transactions.Count;
        if(seed==0 || seed==18 || seed==2 && year==2030) MotionSlot(w,$"reading-{seed}");
        if(days>4)
        {
            var reason=run.PreviewCommunityEvent(owner,kind,open,earlier).Funding.First().UnavailableReason;
            Assert.Equal($"Schedule it {days} to 30 days ahead.",reason);
            Assert.Equal(day,run.AlternativeCommunityDate(owner,kind,open,earlier));
            Assert.Throws<InvalidOperationException>(()=>run.ScheduleCommunityEvent(owner,kind,open,earlier,null));
            Assert.Empty(run.ProgrammeOffers(owner,kind,open,day));
        }
        Assert.Null(run.PreviewCommunityEvent(owner,kind,CommunityEventScale.Local,on.AddDays(2)).Funding.First().UnavailableReason);
        Assert.Null(run.PreviewCommunityEvent(owner,CommunityEventKind.Charity,open,on.AddDays(5)).Funding.First().UnavailableReason);
        Assert.Null(run.PreviewCommunityEvent(owner,CommunityEventKind.Tournament,open,on.AddDays(6)).Funding.First().UnavailableReason);
        Assert.Equal(n,w.Transactions.Count);
        Assert.Equal(cash,w.Organizations[owner].Cash);
        var paid=run.ScheduleCommunityEvent(owner,kind,open,day,null);
        Assert.Equal(52.5m,paid.Cost);
        Assert.Equal(cash-paid.Cost,w.Organizations[owner].Cash);
        Assert.Equal(n+1,w.Transactions.Count);
        var restored=CivicSave(w);
        CampaignSimulator.ForLivePilot(restored).AdvanceTo(day);
        var record=CivicSave(restored).CommunityEvents.Single(e=>e.Id==paid.Id);
        Assert.Equal(day,record.Outcome!.Date);
        Assert.Equal(paid.TransactionId,record.TransactionId);
    }

    [Fact]
    public void Public_reading_notice_does_not_move_or_charge_a_paid_evening_again()
    {
        var w=CivicPilot.Create(0);
        var run=CampaignSimulator.ForLivePilot(w);
        var owner=w.SelectedOrganizationId!.Value;
        var on=new DateOnly(2026,9,30);
        run.AdvanceTo(on);
        Assert.Null(run.ReadingAuthority(owner));
        var night=run.ScheduleCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Open,on.AddDays(4),null);
        run.AdvanceTo(on.AddDays(1));
        var restored=CivicSave(w);
        var cash=restored.Organizations[owner].Cash;
        CampaignSimulator.ForLivePilot(restored).AdvanceTo(night.EventDate);
        var settled=CivicSave(restored).CommunityEvents.Single(e=>e.Id==night.Id);
        Assert.Equal(night.EventDate,settled.Outcome!.Date);
        Assert.Equal(night.TransactionId,settled.TransactionId);
        Assert.Equal(cash,restored.Organizations[owner].Cash);
    }
}
