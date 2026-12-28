using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static void HomeVoice(WorldState w,OrganizationId id,int value)
    {
        foreach(var member in w.Organizations[id].Members.Keys)
        {
            w.CharacterBeliefs.RemoveAll(b=>b.CharacterId==member &&
                b.Dimension is BeliefDimension.SupporterIndependence or BeliefDimension.InstitutionalTrust);
            w.CharacterBeliefs.Add(new(member,BeliefDimension.SupporterIndependence,value,true));
            w.CharacterBeliefs.Add(new(member,BeliefDimension.InstitutionalTrust,0,true));
        }
    }

    [Theory]
    [InlineData(StandCause.Admission,HomeTerm.SixWeeks,45)]
    [InlineData(StandCause.Admission,HomeTerm.UntilReview,45)]
    [InlineData(StandCause.Ownership,HomeTerm.UntilReview,-45)]
    [InlineData(StandCause.Federation,HomeTerm.SixWeeks,25)]
    public void Home_mandate_has_real_grounds_and_leaves_individual_entitlement_intact(StandCause cause,HomeTerm term,int view)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var game=CampaignSimulator.ForLivePilot(world);
        var id=world.SelectedOrganizationId!.Value;
        var transfer=game.FollowClubTransition(id);
        Assert.Empty(game.HomeQuestions(id));
        game.AdvanceTo(transfer.TransferOn);
        game.RequestSupporterCredentials(id);
        HomeVoice(world,id,view);
        var first=game.UpcomingMatchdays(id).First();
        var away=game.UpcomingMatchdays(id).First(f=>f.AwayClubId==transfer.ClubId);
        var questions=game.HomeQuestions(id).ToArray();
        Assert.Equal(6,questions.Length);
        Assert.Equal(view>=35,questions.First(q=>q.Term==HomeTerm.UntilReview).Passed());
        var ballot=questions.Single(q=>q.Grounds.Cause==cause && q.Term==term);
        Assert.Equal(view>0,ballot.Passed());
        MotionSlot(world,"cause-"+cause+"-"+term);
        var cash=world.Organizations[id].Cash;
        var answer=game.DecideHomeMandate(ballot);
        Assert.Throws<InvalidOperationException>(()=>game.DecideHomeMandate(ballot));
        var after=ReopenMotion(world);
        var resumed=CampaignSimulator.ForLivePilot(after);
        Assert.Equal(cash,after.Organizations[id].Cash);
        Assert.Equal(answer.Paper().Id,Assert.Single(after.HomeMandates).Paper().Id);
        Assert.False(after.HomeOrderPaused(id,away));
        Assert.Equal(answer.Passed(),after.HomeOrderPaused(id,first));
        if(!answer.Passed())
        {
            resumed.ConfirmMatchdayPlan(id,first.Id,MatchdayPlanCatalog.HomeBanner);
            return;
        }
        Assert.All(resumed.PreviewMatchdayOptions(id,first.Id),offer=>Assert.Equal(HomeMandate.Block,offer.UnavailableReason));
        Assert.Equal(HomeMandate.Block,resumed.ChoreographyUnavailableReason(id,first.Id,ChoreographyCatalog.CoordinatedFlags));
        Assert.Throws<InvalidOperationException>(()=>resumed.ConfirmMatchdayPlan(id,first.Id,MatchdayPlanCatalog.HomeBanner));
        Assert.Equal(cash,after.Organizations[id].Cash);
        resumed.BeginPersonalCareer(Mikhail);
        resumed.BookPersonalTrip(first.Id,PersonalTravel.HomeTicket);
        resumed.AdvanceTo(first.Date);
        Assert.Equal(PersonalTripResult.Attended,Assert.Single(after.Career!.Trips).Result);
        Assert.Null(resumed.MatchdayPlanFor(id,first.Id));
        var gate=resumed.StandSequence(id,first.Id).Gate!.Value;
        Assert.Null(gate.Group);
        Assert.Equal(1,gate.Independent);
        Assert.Equal(0,gate.Protest);
        resumed.SetPersonalMode(false);
        var later=ReopenMotion(after);
        var play=CampaignSimulator.ForLivePilot(later);
        play.AdvanceTo(answer.On.AddDays(41));
        Assert.NotNull(later.HomePause(id,later.CurrentDate));
        play.AdvanceTo(answer.On.AddDays(42));
        Assert.Equal(term==HomeTerm.UntilReview,later.HomePause(id,later.CurrentDate)!=null);
        play.AdvanceTo(answer.On.AddYears(5));
        var old=ReopenMotion(later);
        Assert.Equal(term==HomeTerm.UntilReview,old.HomePause(id,old.CurrentDate)!=null);
        Assert.Equal(answer.Paper().Id,Assert.Single(old.HomeMandates).Paper().Id);
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(old,j=>j["FormatVersion"]=297,298));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(old,j=>j["HomeMandates"]![0]!["Ballot"]![0]!["Supports"]=false,298));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(old,j=>j["HomeMandates"]![0]!["On"]="2026-07-01",298));
        if(term==HomeTerm.UntilReview) MotionSlot(old,"held-five");
    }

    [Fact]
    public void Home_mandate_a_move_becomes_actionable_at_the_actual_change_of_ground()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var first=sim.UpcomingMatchdays(owner).First();
        var stripe=new DesignElement(DesignElementKind.Cards,0,0,1,12,DesignColour.Red,DesignMaterial.Card)
        {
            SecondaryColour=DesignColour.White,LayerId=Guid.Parse("93010000-0000-0000-0000-000000000001")
        };
        var design=sim.SaveStandDesign(owner,null,"North",StandSurface.LowerId,[stripe]);
        sim.ConfirmChoreography(owner,first.Id,StandDesignCatalog.LayoutIdFor(design.Id,1));
        sim.ConfirmMatchdayPlan(owner,first.Id,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(first.Date);
        var end=sim.FileEnd(sim.ReviewEnd(owner,HeritageGoal.MuseumPlate,true)!);
        sim.AdvanceTo(end.LastMatch);
        Assert.Empty(sim.HomeQuestions(owner));
        sim.AdvanceTo(end.ClosedOn());
        HomeVoice(world,owner,95);
        var proposal=sim.HomeQuestions(owner).Single(q=>q.Term==HomeTerm.UntilReview);
        Assert.Equal(StandCause.GroundMove,proposal.Grounds.Cause);
        Assert.Equal(world.OldEnd!.Settlement!.Record,proposal.Grounds.Source);
        MotionSlot(world,"move");
        Assert.True(sim.DecideHomeMandate(proposal).Passed());
        var copy=ReopenMotion(world);
        Assert.True(copy.HomeOrderPaused(owner,copy.Fixtures.First(f=>GroundTransfer.Home(f) && f.Date>end.LastMatch)));
        Assert.Equal(world.OldEnd.Settlement,copy.OldEnd!.Settlement);
    }

    [Theory]
    [InlineData(-2)]
    [InlineData(2)]
    public void Home_mandate_a_personal_vote_is_explicit_and_never_comes_from_a_private_view(int view)
    {
        var w=CampaignFactory.CreateNewCampaign(99);
        var play=CampaignSimulator.ForLivePilot(w);
        var id=w.SelectedOrganizationId!.Value;
        var sale=play.FollowClubTransition(id);
        play.AdvanceTo(sale.TransferOn);
        HomeVoice(w,id,45);
        play.BeginPersonalCareer(Mikhail);
        play.ReflectOn(new(CivicTopic.Boycotts,view,Importance.High,Importance.High,Disclosure.Private));
        play.SetPersonalMode(false);
        var first=play.HomeQuestions(id).Single(m=>m.Term==HomeTerm.UntilReview && m.Grounds.Cause==StandCause.Ownership);
        Assert.False(first.Passed());
        var signed=play.HomeQuestions(id,true).Single(m=>m.Term==HomeTerm.UntilReview && m.Grounds==first.Grounds);
        Assert.True(signed.Passed());
        Assert.Throws<InvalidOperationException>(()=>play.DecideHomeMandate(signed));
        MotionSlot(w,"private"+(view+2));
        play.DecideHomeMandate(signed,true);
        var file=ReopenMotion(w);
        Assert.Null(new CivicProfile(file,Mikhail).Introduction(CivicTopic.Boycotts));
        Assert.Equal(2,Assert.Single(file.HomeMandates).Support());
    }

    [Theory]
    [InlineData(0,0,false)]
    [InlineData(0,1,false)]
    [InlineData(0,2,true)]
    [InlineData(20,1,true)]
    [InlineData(-40,0,false)]
    public void Home_return_requires_an_actual_invitation_before_the_minority_rejoins(int trust,int nights,bool returns)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var game=CampaignSimulator.ForLivePilot(world);
        var id=world.SelectedOrganizationId!.Value;
        var sale=game.FollowClubTransition(id);
        game.AdvanceTo(sale.TransferOn);
        var reader=new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000007"));
        game.RecruitMember(id,reader);
        game.RequestSupporterCredentials(id);
        HomeVoice(world,id,45);
        world.CharacterBeliefs.RemoveAll(b=>b.CharacterId==reader && b.Dimension==BeliefDimension.SupporterIndependence);
        world.CharacterBeliefs.Add(new(reader,BeliefDimension.SupporterIndependence,75,true));
        var first=game.DecideHomeMandate(game.HomeQuestions(id).Single(v=>v.Term==HomeTerm.UntilReview &&
            v.Grounds.Cause==StandCause.Ownership));
        Assert.Equal(3,first.Support());
        game.AdvanceTo(first.On.AddDays(28));
        var draft=game.NextStoryEvening(id)!;
        var hearing=game.ScheduleCommunityEvent(id,CommunityEventKind.Culture,CommunityEventScale.Local,draft.Preview.Date,null);
        game.AdvanceTo(hearing.EventDate.AddDays(1));
        var again=game.DecideHomeMandate(Assert.Single(game.HomeQuestions(id)));
        Assert.True(again.Passed());
        Assert.Equal(2,again.Support());
        foreach(var supporter in again.Ballot.Where(b=>b.Supports))
            game.SetRelationship(new(reader,supporter.Person,trust,0,true));
        var group=ReopenMotion(world);
        var live=CampaignSimulator.ForLivePilot(group);
        var home=live.UpcomingMatchdays(id).First(f=>f.Kind==FootballFixtureKind.Club &&
            f.HomeClubId==sale.ClubId && f.Date>group.CurrentDate.AddDays(16));
        int Capacity()=>live.PreviewMatchdayOptions(id,home.Id).First().EligibleRoster;
        Assert.Equal(2,Capacity());
        var intro=live.HomeInvitation(id)!;
        Assert.Equal((1,0),(intro.Waiting,intro.Ready));
        Assert.Equal(trust>=0,intro.Offer!=null);
        if(nights==0 || trust>0) MotionSlot(group,trust<0?"absent":trust>0?"familiar":"invitation");
        var cash=group.Organizations[id].Cash;
        for(int i=0;i<nights;i++)
        {
            var offer=live.HomeInvitation(id)!.Offer!;
            Assert.NotNull(offer);
            live.InviteAfterMandate(offer);
            Assert.Throws<InvalidOperationException>(()=>live.InviteAfterMandate(offer));
            Assert.Equal(2,Capacity());
            Assert.Equal(offer.Preview.Date,live.HomeInvitation(id)!.Booked);
            live.AdvanceTo(offer.Preview.Date);
            group=ReopenMotion(group);
            live=CampaignSimulator.ForLivePilot(group);
        }
        var result=live.HomeInvitation(id)!;
        Assert.Equal(returns?1:0,result.Ready);
        Assert.Equal(returns?0:1,result.Waiting);
        Assert.Equal(returns?3:2,Capacity());
        Assert.Equal(cash-35*nights,group.Organizations[id].Cash);
        if(nights>0) MotionSlot(group,trust>0?"one-friend":"nights"+nights);
        live.ConfirmMatchdayPlan(id,home.Id,MatchdayPlanCatalog.HomeBanner);
        live.AdvanceTo(home.Date);
        var entry=live.MatchdayPlanFor(id,home.Id)!.Outcome!;
        Assert.Equal(returns,entry.Attendees.Contains(reader));
        Assert.DoesNotContain(reader,entry.LeftBehind);
        Assert.Equal(returns?3:2,entry.Attendance);
        var gate=live.StandSequence(id,home.Id).Gate!.Value;
        Assert.Equal(entry.Attendance,gate.Group);
        Assert.Equal(0,gate.Independent);
        Console.WriteLine($"HOME INVITE trust={trust} nights={nights} date={home.Date:yyyy-MM-dd} paid={35*nights} attendance={entry.Attendance}");
        live.AdvanceTo(home.Date.AddYears(5));
        var future=ReopenMotion(group);
        Assert.Equal(2,future.HomeMandates.Count);
        Assert.Equal(again.Paper().Id,future.HomeMandates.Last().Paper().Id);
        Assert.Equal(entry.HistoryId,CampaignSimulator.ForLivePilot(future).MatchdayPlanFor(id,home.Id)!.Outcome!.HistoryId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_gate_trial_belongs_to_the_ground_in_the_announcement(bool moved)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var first=sim.UpcomingMatchdays(owner).First();
        var stripe=new DesignElement(DesignElementKind.Cards,0,0,1,12,DesignColour.Red,DesignMaterial.Card)
        {
            SecondaryColour=DesignColour.White,LayerId=Guid.Parse("93010000-0000-0000-0000-000000000001")
        };
        var design=sim.SaveStandDesign(owner,null,"North",StandSurface.LowerId,[stripe]);
        sim.ConfirmChoreography(owner,first.Id,StandDesignCatalog.LayoutIdFor(design.Id,1));
        sim.ConfirmMatchdayPlan(owner,first.Id,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(first.Date);
        var end=sim.FileEnd(sim.ReviewEnd(owner,HeritageGoal.MuseumPlate,true)!);
        if(moved) sim.AdvanceTo(end.ClosedOn());
        var forecast=sim.FollowClubTransition(owner,AccessClimate.Deliberate);
        sim.AdvanceTo(forecast.TransferOn);
        var policy=sim.DomesticInstitutionOf(owner)!;
        Assert.True(world.RegistrationRelevant(policy));
        if(!moved) sim.AdvanceTo(end.ClosedOn());
        var next=sim.UpcomingMatchdays(owner).First(f=>GroundTransfer.Home(f) && f.Date>world.CurrentDate.AddDays(4));
        Assert.Equal(GroundTransfer.Wharf.Id,world.GroundIdOf(next));
        Assert.Equal(AccessScope.Ground,world.AccessOn(policy,world.CurrentDate));
        Assert.Equal(moved,world.RegistrationRelevant(policy));
        Assert.Equal(moved,world.StadiumIdentificationOn(next)!=null);
        Assert.Equal(moved,sim.HomeQuestions(owner).Any(q=>q.Grounds.Cause==StandCause.Admission));
        Assert.Equal(moved,sim.RequestCredentialsUnavailableReason(owner)==null);
        Assert.NotNull(sim.PublishedNewsItem(owner,forecast.AnnouncementId));
        var old=world.Fixtures.Single(f=>f.Id==end.Farewell);
        Assert.Equal(!moved,world.StadiumIdentificationOn(old)!=null);
        Assert.Equal(GroundTransfer.Bank,world.GroundIdOf(old));
        var restored=ReopenMotion(world);
        var play=CampaignSimulator.ForLivePilot(restored);
        MotionSlot(restored,moved?"new-gate":"old-gate");
        if(moved)
        {
            Assert.Equal(GroundTransfer.Wharf.Id,restored.ClubTransitions.Single().TrialSite);
            Assert.Throws<InvalidDataException>(()=>ReopenMotion(restored,j=>j["FormatVersion"]=298,299));
            Assert.Throws<InvalidDataException>(()=>ReopenMotion(restored,j=>j["ClubTransitions"]![0]!["TrialSite"]=null,299));
            Assert.Throws<InvalidDataException>(()=>ReopenMotion(restored,j=>j["ClubTransitions"]![0]!["TrialSite"]!["Value"]=GroundTransfer.Bank.Value,299));
        }
        var amount=restored.Organizations[owner].Cash;
        if(moved)
        {
            Assert.True(play.PreviewMatchdayOptions(owner,next.Id).All(o=>o.EligibleRoster==0));
            Assert.Equal(2,play.RequestSupporterCredentials(owner));
        }
        else Assert.Throws<InvalidOperationException>(()=>play.RequestSupporterCredentials(owner));
        Assert.Equal(amount-(moved?16:0),restored.Organizations[owner].Cash);
        play.ConfirmMatchdayPlan(owner,next.Id,MatchdayPlanCatalog.HomeBanner);
        play.AdvanceTo(next.Date);
        var gate=play.StandSequence(owner,next.Id).Gate!.Value;
        Assert.Equal(2,gate.Group);
        var later=ReopenMotion(restored);
        Assert.Equal(2,CampaignSimulator.ForLivePilot(later).StandSequence(owner,next.Id).Gate!.Value.Group);
        Console.WriteLine($"GROUND TRIAL moved={moved} old={old.Date:yyyy-MM-dd} next={next.Date:yyyy-MM-dd} entered={gate.Group} cards={later.ClubTransitions.Single().Credentials.Count}");
    }

    [Theory]
    [InlineData(6,true)]
    [InlineData(2,false)]
    public void Home_mandate_a_price_refusal_is_specific_to_the_order_and_keeps_that_paid_party(int cut,bool refused)
    {
        var (w,game,first,id)=PriceStart();
        var vote=game.SubmitHomePrice(game.HomePriceBallot(id,first.Id,cut)!);
        game.AdvanceTo(vote.Due);
        HomeVoice(w,id,45);
        var motion=game.HomeQuestions(id).SingleOrDefault(m=>m.Term==HomeTerm.UntilReview && m.Grounds.Cause==StandCause.TicketPrice);
        Assert.Equal(refused,motion!=null);
        if(motion==null) return;
        MotionSlot(w,"price");
        var paid=game.MatchdayPlanFor(id,first.Id);
        Assert.True(game.DecideHomeMandate(motion).Passed());
        var file=ReopenMotion(w);
        var play=CampaignSimulator.ForLivePilot(file);
        Assert.Equal(paid!.TransactionId,play.MatchdayPlanFor(id,first.Id)!.TransactionId);
        play.AdvanceTo(first.Date);
        Assert.True(play.MatchdayPlanFor(id,first.Id)!.Outcome!.Attendance>0);
        Assert.NotNull(ReopenMotion(file).HomePause(id,first.Date));
    }

    [Theory]
    [InlineData(45,true)]
    [InlineData(75,false)]
    public void Home_mandate_a_paid_hearing_can_reopen_or_retain_the_stand(int view,bool pass)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var game=CampaignSimulator.ForLivePilot(world);
        var id=world.SelectedOrganizationId!.Value;
        var change=game.FollowClubTransition(id);
        game.AdvanceTo(change.TransferOn);
        HomeVoice(world,id,view);
        var first=game.UpcomingMatchdays(id).First();
        game.RequestSupporterCredentials(id);
        game.ConfirmMatchdayPlan(id,first.Id,MatchdayPlanCatalog.HomeBanner);
        var old=game.DecideHomeMandate(game.HomeQuestions(id).Single(v=>v.Term==HomeTerm.UntilReview &&
            v.Grounds.Cause==StandCause.Ownership));
        var copy=ReopenMotion(world);
        var live=CampaignSimulator.ForLivePilot(copy);
        live.AdvanceTo(old.On.AddDays(28));
        Assert.Empty(live.HomeQuestions(id));
        var offered=live.NextStoryEvening(id)!;
        var e=live.ScheduleCommunityEvent(id,CommunityEventKind.Culture,CommunityEventScale.Local,offered.Preview.Date,null);
        live.AdvanceTo(e.EventDate);
        Assert.Empty(live.HomeQuestions(id));
        live.AdvanceTo(e.EventDate.AddDays(1));
        var renewal=Assert.Single(live.HomeQuestions(id));
        Assert.Equal(HomeTerm.Reopen,renewal.Term);
        Assert.Equal(pass,renewal.Passed());
        MotionSlot(copy,pass?"return":"hold");
        var cash=copy.Organizations[id].Cash;
        live.DecideHomeMandate(renewal);
        Assert.Equal(cash,copy.Organizations[id].Cash);
        var again=ReopenMotion(copy);
        Assert.Equal(!pass,again.HomePause(id,again.CurrentDate)!=null);
        var now=CampaignSimulator.ForLivePilot(again);
        now.AdvanceTo(again.CurrentDate.AddDays(7));
        Assert.DoesNotContain(now.HomeQuestions(id),q=>q.Term==HomeTerm.Reopen || q.Grounds==old.Grounds);
        var next=now.UpcomingMatchdays(id).First(f=>f.HomeClubId==change.ClubId && f.Date>again.CurrentDate.AddDays(4));
        if(pass) now.ConfirmMatchdayPlan(id,next.Id,MatchdayPlanCatalog.HomeBanner);
        else Assert.Throws<InvalidOperationException>(()=>now.ConfirmMatchdayPlan(id,next.Id,MatchdayPlanCatalog.HomeBanner));
        Assert.Equal(2,ReopenMotion(again).HomeMandates.Count);
    }
}
