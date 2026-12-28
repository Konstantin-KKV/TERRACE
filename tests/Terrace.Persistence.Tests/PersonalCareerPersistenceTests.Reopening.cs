using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState BeforeSecondDecision()
    {
        const int seed=18;
        var w=CampaignFactory.CreateNewCampaign(seed);
        var id=w.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(w);
        var first=sim.UpcomingMatchdays(id).First();
        var transfer=sim.FollowClubTransition(id,AccessClimate.Volatile);
        sim.AdvanceTo(transfer.TransferOn);
        sim.RequestSupporterCredentials(id);
        sim.ConfirmMatchdayPlan(id,first.Id,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(first.Date);
        sim.RecruitMember(id,new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000007")));
        sim.RequestSupporterCredentials(id);
        ClubTransition Law()=>sim.DomesticInstitutionOf(id)!;
        sim.AdvanceTo(Law().AccessReviews!.Single().DecisionOn);
        var ruling=Law().AccessReviews!.Single().Decision!;
        Assert.False(ruling.After is AccessScope.Repealed or AccessScope.Suspended);
        sim.AdvanceTo(ruling.EffectiveOn);
        for(int i=0;i<2;i++)
        {
            var game=sim.NextBoycottFixture(id)!;
            sim.ConfirmMatchdayPlan(id,game.Id,MatchdayPlanCatalog.HomeBanner);
            Assert.True(sim.ProposeBoycott(id).Approved);
            sim.AdvanceTo(game.Date);
            Assert.Equal(2,Law().Boycotts.Last().Result!.Participation.Count);
        }
        return w;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(2,true,false)]
    [InlineData(2,true,true)]
    public void Recovery_from_repeated_boycotts_needs_real_shared_nights(int meetings,bool departed=false,bool intake=false)
    {
        const int seed=18;
        var w=BeforeSecondDecision();
        var sim=CampaignSimulator.ForLivePilot(w);
        var id=w.SelectedOrganizationId!.Value;
        ClubTransition Law()=>sim.DomesticInstitutionOf(id)!;
        var ruling=Law().AccessReviews!.First().Decision!;
        sim.AdvanceTo(ruling.RevisitOn!.Value.AddDays(AccessInquiry.CommentDays+AccessInquiry.TransitionDays));
        var later=Law().AccessReviews!.Last().Decision!;
        Assert.Equal(AccessScope.Repealed,later.After);
        Assert.Equal(new DateOnly(2027,8,13),w.CurrentDate);
        var home=sim.UpcomingMatchdays(id).FirstOrDefault(f=>f.HomeClubId==w.Organizations[id].ClubId &&
            f.Date>w.CurrentDate.AddDays(17) && f.Date<w.CurrentDate.AddDays(88) && f.Kind==FootballFixtureKind.Club);
        Assert.NotNull(home);
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        if(departed)
        {
            var witness=Assert.Single(w.MatchdayPlans.First(p=>p.OrganizationId==id &&
                p.FixtureId==Law().Boycotts[0].FixtureId).Outcome!.Attendees);
            sim.ChangeMembershipStatus(id,witness,MembershipStatus.FormerMember);
            if(intake) sim.RecruitMember(id,SupporterIntake.CharacterIdFor(2027,1));
        }
        int Expected(int nights)=>departed ? intake ? nights==2 ? 3 : 1 : 0 : 1+nights;
        if(meetings==2) SavePriorities(w,!departed ? "recover" : intake ? "return-intake" : "return-broken");
        Console.WriteLine($"RETURN seed={seed} at={w.CurrentDate} fixture {home.Date} attendance {sim.ProjectedMatchdayMembers(id,home.Id).Count}");
        Assert.Equal(Expected(0),sim.ProjectedMatchdayMembers(id,home.Id).Count);
        Assert.Equal(4,w.Memories.Count(m=>Law().Boycotts.Any(b=>b.Result!.RecordId==m.HistoricalEventId)));
        var old=w.History.Select(e=>e.Id).ToArray();
        var initial=w.Organizations[id].Cash;
        for(var i=1;i<=meetings;i++)
        {
            var desk=sim.StandReturnAfterVote(id)!;
            Assert.Equal(departed ? 2 : 3-i,desk.Waiting);
            Assert.Equal(departed && !intake,desk.MissingContact);
            var draft=Assert.IsType<EveningDraft>(sim.NextStoryEvening(id));
            if(departed && !intake)
            {
                Assert.Null(desk.Offer);
                Assert.Throws<InvalidOperationException>(()=>sim.ArrangeReturnEvening(draft));
                sim.ScheduleCommunityEvent(id,CommunityEventKind.Culture,draft.Scale,draft.Preview.Date,null);
            }
            else sim.ArrangeReturnEvening(Assert.IsType<EveningDraft>(desk.Offer));
            Assert.Throws<InvalidOperationException>(()=>sim.ArrangeReturnEvening(draft));
            Assert.Equal(initial-i*35,w.Organizations[id].Cash);
            Assert.Equal(Expected(i-1),sim.ProjectedMatchdayMembers(id,home.Id).Count);
            sim.AdvanceTo(draft.Preview.Date);
            w=CoastsLoad(w);
            sim=CampaignSimulator.ForLivePilot(w);
            Console.WriteLine($"RETURN {w.CurrentDate} waiting={sim.StandReturnAfterVote(id)!.Waiting}");
            Assert.Equal(Expected(i),sim.ProjectedMatchdayMembers(id,home.Id).Count);
        }
        if(meetings==2 && (!departed || intake)) Assert.Null(sim.StandReturnAfterVote(id)!.Offer);
        sim.ConfirmMatchdayPlan(id,home.Id,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(home.Date);
        var reloaded=CoastsLoad(w);
        Assert.Equal(Expected(meetings),reloaded.MatchdayPlans.Single(p=>p.FixtureId==home.Id && p.OrganizationId==id).Outcome!.Attendance);
        Assert.Equal(old,reloaded.History.Take(old.Length).Select(h=>h.Id));
    }
}
