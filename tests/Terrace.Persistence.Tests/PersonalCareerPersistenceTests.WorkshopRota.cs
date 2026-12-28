using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,StandRelief Break,FixtureId Away) CoverToDesk(bool cover=true)
    {
        var w=StandReliefTests.Start();
        var sim=CampaignSimulator.ForLivePilot(w);
        var duty=Assert.Single(w.StandBreaks);
        var next=w.MatchdayPlans.Single(p=>p.OrganizationId==duty.Group && p.Venue==MatchdayVenue.Away);
        var mate=w.StandDebates.Single().Latest().People[0];
        sim.BeginPersonalCareer(mate);
        if(cover) sim.TakeWorkshopCover(duty.Notice);
        else sim.DoPersonalActivity(PersonalActionKind.Volunteer);
        sim.AdvanceTo(w.CurrentDate.AddDays(1));
        Assert.DoesNotContain(sim.EarnedPostings(),p=>p.Post.Job==CivilJob.CommunityDesk);
        sim.DoPersonalActivity(PersonalActionKind.Volunteer);
        Assert.Equal(PostBlock.Portfolio,sim.PreviewCivilPost(CivilJob.CommunityDesk).Block);
        sim.AdvanceTo(w.CurrentDate.AddDays(1));
        return (ReopenMotion(w),w.StandBreaks.Single(),next.FixtureId);
    }

    [Theory]
    [InlineData(true,true)]
    [InlineData(true,false)]
    [InlineData(false,false)]
    public void WorkshopRota_prior_cover_makes_a_Friday_trip_possible_for_the_same_earned_pay(bool help,bool swap)
    {
        var (w,duty,away)=CoverToDesk(help);
        var sim=CampaignSimulator.ForLivePilot(w);
        var offers=sim.EarnedPostings().Where(o=>o.Post.Job==CivilJob.CommunityDesk).ToArray();
        Assert.Equal(help ? 2 : 1,offers.Length);
        var quote=offers.Single(o=>(o.Post.CoverProof!=null)==swap);
        Assert.Null(quote.Block);
        Assert.Equal(34m,quote.Pay);
        Assert.Equal(swap ? (5,7) : (6,6),(quote.HoursWed,quote.HoursFri));
        Assert.Throws<InvalidOperationException>(()=>sim.SignCivilPost(quote with
            {Post=quote.Post with {CoverProof=duty.Notice}}));
        MotionSlot(w,!help ? "ordinary" : swap ? "combined" : "regular");
        var count=w.Transactions.Count;
        var post=sim.SignCivilPost(quote);
        Assert.Equal(count,w.Transactions.Count);
        Assert.Empty(Assert.Single(w.History,h=>h.Id==post.Entry(w.Career!).Id).RestrictedTo!);
        if(swap) Assert.Equal(duty.Cover!.Proof,post.CoverProof);
        var saved=ReopenMotion(w);
        var play=CampaignSimulator.ForLivePilot(saved);
        var option=play.PersonalAwayOffers(away).Single(o=>o.Choice==AwayDayChoice.WithGroup && o.Group==duty.Group);
        Assert.Equal(swap ? (AwayDayBlock?)null : AwayDayBlock.Hours,option.Block);
        if(swap) play.CommitPersonalAwayDay(away,AwayDayChoice.WithGroup,duty.Group);
        else Assert.Throws<InvalidOperationException>(()=>play.CommitPersonalAwayDay(away,AwayDayChoice.WithGroup,duty.Group));
        play.AdvanceTo(post.End);
        var loaded=ReopenMotion(saved);
        Assert.Equal(4,loaded.Transactions.Count(t=>t.Date>post.First && t.Date<=post.End &&
            t.Category=="Personal: Weekly pay" && t.Amount==34));
        var result=loaded.MatchdayPlans.Single(p=>p.FixtureId==away && p.OrganizationId==duty.Group).Outcome!;
        Assert.Equal(swap,result.Attendees.Contains(loaded.Career!.CharacterId));
        Assert.Equal(help,result.Attendees.Contains(duty.Member));
        Assert.Null(loaded.Career!.PostingOn(post.End));
        Assert.DoesNotContain(play.EarnedPostings(),p=>p.Post.Job==CivilJob.CommunityDesk);
        if(swap)
        {
            Assert.Equal(AwayDayResult.Travelled,Assert.Single(loaded.Career.AwayDays!).Result);
            play.AdvanceTo(post.End.AddYears(5));
            Assert.Equal(post,Assert.Single(ReopenMotion(saved).Career!.Postings!));
        }
    }

    [Fact]
    public void WorkshopRota_requires_private_proof_and_respects_existing_travel_in_both_booking_orders()
    {
        var (w,duty,away)=CoverToDesk();
        var sim=CampaignSimulator.ForLivePilot(w);
        var prior=sim.PreviewCivilPost(CivilJob.CommunityDesk);
        sim.CommitPersonalAwayDay(away,AwayDayChoice.WithGroup,duty.Group);
        Assert.Throws<InvalidOperationException>(()=>sim.SignCivilPost(prior));
        Assert.Equal(PostBlock.Hours,sim.PreviewCivilPost(CivilJob.CommunityDesk).Block);
        var alternate=Assert.Single(sim.EarnedPostings(),p=>p.Post.CoverProof!=null);
        sim.SignCivilPost(alternate);
        var copy=ReopenMotion(w);
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(copy,j=>j["FormatVersion"]=285,286));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(copy,j=>
            j["PersonalCareer"]!["Postings"]![0]!["CoverProof"]!["Value"]=duty.Notice.Value,286));
    }
}
