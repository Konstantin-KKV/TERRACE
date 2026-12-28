using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,OrganizationId Owner,Fixture Trip) PauseAtDesk(int seed)
    {
        var w=ReopenMotion(CampaignStories.Create(seed,OpeningKind.Pause));
        var owner=w.Opening!.Group;
        var away=Assert.Single(w.MatchdayPlans,p=>p.OrganizationId==owner);
        Assert.Equal(90m,away.Cost);
        Assert.Equal(StandReply.Invite,w.PauseCase()!.Latest().Reply);
        var trip=w.Fixtures.Single(f=>f.Id==away.FixtureId);
        Assert.True(w.SitsOut(owner,trip,Mikhail));
        Assert.False(w.SitsOut(w.PauseCase()!.Other,trip,Mikhail));
        Assert.Single(CampaignSimulator.ForLivePilot(w).BannerCrew(owner,trip.Id));
        return (w,owner,trip);
    }

    [Theory]
    [InlineData(2026,StandReply.Decline,true)]
    [InlineData(99,StandReply.Discuss,true)]
    [InlineData(18,StandReply.Sport,true)]
    [InlineData(99,StandReply.Decline,false)]
    public void StandPause_paid_activity_and_a_real_reply_can_restore_one_seat_without_a_second_fare(
        int seed,StandReply answer,bool file)
    {
        var (w,owner,trip)=PauseAtDesk(seed);
        var other=w.PauseCase()!.Other;
        var sim=CampaignSimulator.ForLivePilot(w);
        var original=w.Organizations[owner].Cash;
        sim.ReplyToProgramme(sim.ProgrammeReplies(owner,other).Single(r=>r.Reply==answer));
        Assert.Null(sim.ReviewTrip(owner));
        if(answer!=StandReply.Sport)
            sim.ScheduleCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,w.CurrentDate.AddDays(4),null);
        sim.AdvanceTo(w.CurrentDate.AddDays(7));
        var quote=Assert.IsType<DeskReturn>(sim.ReviewTrip(owner));
        Assert.Equal(original-(answer==StandReply.Sport ? 65 : 35),w.Organizations[owner].Cash);
        var cash=w.Organizations[owner].Cash;
        if(seed==99 && file || seed==18) MotionSlot(w,answer.ToString());
        if(file)
        {
            var paper=sim.FileTripReview(owner,quote);
            Assert.Equal(quote.Paper(owner).Id,paper.Id);
            Assert.Null(sim.HistoryTextFor(paper.Id,other));
            Assert.Throws<InvalidOperationException>(()=>sim.FileTripReview(owner,quote));
        }
        Assert.Equal(cash,w.Organizations[owner].Cash);
        var saved=ReopenMotion(w);
        var resumed=CampaignSimulator.ForLivePilot(saved);
        Assert.Equal(file?2:1,resumed.BannerCrew(owner,trip.Id).Count);
        resumed.AdvanceTo(trip.Date);
        var day=ReopenMotion(saved);
        var outcome=day.MatchdayPlans.Single(p=>p.FixtureId==trip.Id && p.OrganizationId==owner).Outcome!;
        Assert.Equal(file,outcome.Attendees.Contains(Mikhail));
        Assert.Equal(file?2:1,outcome.Attendees.Count);
        Assert.Null(resumed.ReviewTrip(owner));
        Assert.DoesNotContain(day.Fixtures.Where(f=>f.Id!=trip.Id),f=>day.SitsOut(owner,f,Mikhail));
        resumed.AdvanceTo(trip.Date.AddYears(5));
        Assert.Equal(file ? quote : null,ReopenMotion(saved).PauseCase()!.ReturnDesk);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StandPause_cancellation_and_signature_are_ordered_even_on_the_same_day(bool signedFirst)
    {
        var (w,owner,trip)=PauseAtDesk(99);
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.ReplyToProgramme(sim.ProgrammeReplies(owner,w.PauseCase()!.Other).Single(r=>r.Reply==StandReply.Decline));
        sim.ScheduleCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,w.CurrentDate.AddDays(4),null);
        sim.AdvanceTo(w.CurrentDate.AddDays(7));
        var review=Assert.IsType<DeskReturn>(sim.ReviewTrip(owner));
        if(signedFirst) sim.FileTripReview(owner,review);
        var cash=w.Organizations[owner].Cash;
        var cancelled=sim.CancelAwayTravel(owner,trip.Id).Cancellation!;
        Assert.Equal(45m,cancelled.Refund);
        Assert.Equal(cash+45m,w.Organizations[owner].Cash);
        Assert.Null(sim.ReviewTrip(owner));
        Assert.Throws<InvalidOperationException>(()=>sim.FileTripReview(owner,review));
        var saved=ReopenMotion(w);
        if(signedFirst)
            Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,j=>
            {
                var history=j["History"]!.AsArray();
                var i=w.History.FindIndex(h=>h.Id==review.Paper(owner).Id);
                var later=w.History.FindIndex(h=>h.Id==cancelled.HistoryId);
                var paper=history[i]!.DeepClone();
                history[i]=history[later]!.DeepClone();
                history[later]=paper;
            },287));
        var resumed=CampaignSimulator.ForLivePilot(saved);
        resumed.AdvanceTo(trip.Date.AddYears(1));
        var end=ReopenMotion(saved);
        Assert.Equal(signedFirst ? review : null,end.PauseCase()!.ReturnDesk);
        var plan=end.MatchdayPlans.Single(p=>p.FixtureId==trip.Id && p.OrganizationId==owner);
        Assert.Equal(cancelled,plan.Cancellation);
        Assert.Null(plan.Outcome);
    }

    [Fact]
    public void StandPause_succession_keeps_the_original_participant_and_requires_a_new_mandate()
    {
        var (w,owner,trip)=PauseAtDesk(99);
        var sim=CampaignSimulator.ForLivePilot(w);
        var second=w.Organizations[owner].Members.Keys.Single(k=>k!=Mikhail);
        sim.ReplyToProgramme(sim.ProgrammeReplies(owner,w.PauseCase()!.Other).Single(r=>r.Reply==StandReply.Decline));
        sim.ScheduleCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,w.CurrentDate.AddDays(4),null);
        sim.AdvanceTo(w.CurrentDate.AddDays(5));
        var earlier=Assert.IsType<DeskReturn>(sim.ReviewTrip(owner));
        var original=ReopenMotion(w);
        var unchanged=CampaignSimulator.ForLivePilot(original);
        unchanged.FileTripReview(owner,unchanged.ReviewTrip(owner)!);
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(original,j=>j["FormatVersion"]=286,287));
        sim.DecideGovernance(owner,GovernanceKind.SingleLeader);
        sim.CallLeadershipReview(owner);
        Assert.Null(sim.ReviewTrip(owner));
        sim.DecideLeadershipByOffice(owner,second);
        var after=ReopenMotion(w);
        Assert.True(after.SitsOut(owner,trip,Mikhail));
        Assert.Equal(second,after.Organizations[owner].LeaderId);
        var live=CampaignSimulator.ForLivePilot(after);
        Assert.Throws<InvalidOperationException>(()=>live.FileTripReview(owner,earlier));
        var approved=Assert.IsType<DeskReturn>(live.ReviewTrip(owner));
        Assert.Equal(second,approved.Signer);
        Assert.Equal(Mikhail,approved.Returning);
        MotionSlot(after,"successor");
        live.FileTripReview(owner,approved);
        var copy=ReopenMotion(after);
        Assert.Equal(approved,copy.PauseCase()!.ReturnDesk);
        // This continuation includes the leadership charter ballot as well as the original return.
        Assert.Single(copy.CharterMotions);
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(copy,j=>j["FormatVersion"]=286,293));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(copy,j=>
            j["StandDebates"]![0]!["ReturnDesk"]!["Service"]!["Value"]=approved.Booking.Value,293));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(copy,j=>j["StandDebates"]![0]!["ReturnDesk"]=null,293));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StandPause_no_credit_for_prior_bookings_or_ignoring_the_invitation(bool answer)
    {
        var (w,owner,trip)=PauseAtDesk(18);
        var live=CampaignSimulator.ForLivePilot(w);
        live.ScheduleCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,w.CurrentDate.AddDays(4),null);
        if(answer) live.ReplyToProgramme(live.ProgrammeReplies(owner,w.PauseCase()!.Other).Single(r=>r.Reply==StandReply.Decline));
        live.AdvanceTo(w.CurrentDate.AddDays(7));
        Assert.Null(live.ReviewTrip(owner));
        if(answer)
        {
            live.ScheduleCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,w.CurrentDate.AddDays(5),null);
            live.AdvanceTo(new DateOnly(2026,7,17));
            Assert.NotNull(live.ReviewTrip(owner));
            live.AdvanceTo(new DateOnly(2026,7,18));
            Assert.Null(live.ReviewTrip(owner));
        }
        Assert.Single(live.BannerCrew(owner,trip.Id));
        Assert.Null(ReopenMotion(w).PauseCase()!.ReturnDesk);
    }
}
