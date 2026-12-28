using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(InterviewStage.Delivered)]
    [InlineData(InterviewStage.Missed)]
    [InlineData(InterviewStage.NoQuorum)]
    [InlineData(InterviewStage.Declined)]
    public void Interview_filing_tracks_the_actual_council_deadline_payment_and_delivery(InterviewStage expected)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var owner=world.SelectedOrganizationId!.Value;
        var mode=expected is InterviewStage.NoQuorum or InterviewStage.Missed
            ? GovernanceKind.SingleLeader : GovernanceKind.CollectiveCouncil;
        world.Organizations[owner]=world.Organizations[owner] with {Governance=mode};
        var sim=CampaignSimulator.ForLivePilot(world);
        var meeting=StoryTeam(world,sim,owner);
        var worker=meeting.Team!.Jobs.Single(j=>j.Worker!=meeting.Team.Lead).Worker;
        var open=sim.InterviewFor(owner,meeting.Id)!;
        Assert.Equal(InterviewStage.Open,open.Stage);
        Assert.Equal(world.CurrentDate,open.Opens);
        Assert.Equal(meeting.EventDate.AddDays(-1),open.Deadline);
        Assert.Equal(meeting.Team.Lead,open.Terms.Chair);
        Assert.Null(open.Minutes);
        var other=world.Organizations.Keys.First(id=>id!=owner);
        Assert.Null(sim.InterviewFor(other,meeting.Id));
        var expired=CoastsLoad(world);
        var control=CampaignSimulator.ForLivePilot(expired);
        control.AdvanceTo(meeting.EventDate);
        Assert.Null(control.InterviewFor(owner,meeting.Id));
        var terms=sim.PreviewRecording(meeting.Id,false)!;
        sim.AdvanceTo(open.Deadline);
        Assert.Throws<InvalidOperationException>(()=>sim.DecideRecording(terms));
        if(expected==InterviewStage.NoQuorum) world.Organizations[owner].Members[worker]=MembershipStatus.InactiveMember;
        var afford=world.Organizations[owner].Cash;
        if(expected!=InterviewStage.Missed) MotionSlot(world,expected.ToString());
        var motion=sim.DecideRecording(sim.PreviewRecording(meeting.Id,expected==InterviewStage.Declined)!);
        bool ordered=expected is InterviewStage.Delivered or InterviewStage.Missed;
        Assert.Equal(ordered?afford-8:afford,world.Organizations[owner].Cash);
        Assert.Equal(ordered,motion.Payment!=null);
        if(expected==InterviewStage.Missed)
        {
            world.Organizations[owner].Members[worker]=MembershipStatus.InactiveMember;
            MotionSlot(world,expected.ToString());
        }
        var pending=sim.InterviewFor(owner,meeting.Id)!;
        Assert.Equal(ordered?InterviewStage.AwaitingCrew:expected,pending.Stage);
        Assert.Null(pending.Recorded);
        Assert.Null(pending.Delivery);
        Assert.Equal(motion.Paper(pending.Evening,false).Id,pending.Minutes);
        var resume=CoastsLoad(world);
        var play=CampaignSimulator.ForLivePilot(resume);
        play.AdvanceTo(meeting.EventDate.AddYears(5));
        var later=CoastsLoad(resume);
        var game=CampaignSimulator.ForLivePilot(later);
        var result=game.InterviewFor(owner,meeting.Id)!;
        Assert.Equal(expected,result.Stage);
        Assert.Equal(pending.Minutes,result.Minutes);
        Assert.Equal(pending.Terms.Roll,result.Terms.Roll);
        Assert.Equal(ordered ? expected==InterviewStage.Delivered ? 1 : 0 : (int?)null,result.Recorded);
        Assert.Equal(ordered,result.Delivery!=null);
        Assert.Null(game.InterviewFor(other,meeting.Id));
        Assert.Null(game.HistoryTextFor(pending.Minutes!.Value,other));
        if(ordered)
        {
            Assert.Single(later.Transactions,t=>t.Id==motion.Payment && t.Amount==-8);
            Assert.Single(later.History,r=>r.Id==result.Delivery && r.Date==meeting.EventDate);
        }
    }
}
