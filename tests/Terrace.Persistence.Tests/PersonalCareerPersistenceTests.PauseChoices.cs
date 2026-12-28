using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    // One opening and ledger. Vary only the editorial response, the paid work
    // and attendance. Even the no-reply control pays for the same second meeting.
    [Theory]
    [InlineData(18)]
    [InlineData(99)]
    [InlineData(2026)]
    public void StandPause_choice_changes_the_trip_and_the_audience_without_a_free_rank(int seed)
    {
        foreach (var route in new[]{"idle","refuse","cancel","story","short","sport","food"})
        {
            var (w,owner,trip)=PauseAtDesk(seed);
            var first=w.CurrentDate;
            var guest=w.PauseCase()!.Other;
            var sim=CampaignSimulator.ForLivePilot(w);
            var cash=w.Organizations[owner].Cash;
            var active=route is "sport" or "food" or "story";
            if(seed==99 && route=="idle") MotionSlot(w,"opening");
            if(route!="idle")
            {
                var choice=route switch
                {
                    "sport"=>StandReply.Sport,
                    "food"=>StandReply.Drive,
                    _=>StandReply.Decline
                };
                sim.ReplyToProgramme(sim.ProgrammeReplies(owner,guest).Single(r=>r.Reply==choice));
            }
            if(route is "story" or "short")
                sim.ScheduleCommunityEvent(owner,CommunityEventKind.Culture,
                    route=="short"?CommunityEventScale.Open:CommunityEventScale.Local,first.AddDays(4),null);
            if(route=="cancel") sim.CancelAwayTravel(owner,trip.Id);
            sim.AdvanceTo(first.AddDays(7));
            var review=sim.ReviewTrip(owner);
            Assert.Equal(active,review!=null);
            var standing=sim.CommunityStanding(owner);
            var collected=sim.CollectiblesOf(owner).Count;
            if(active)
            {
                var escrow=w.Organizations[owner].Cash;
                sim.FileTripReview(owner,review!);
                Assert.Throws<InvalidOperationException>(()=>sim.FileTripReview(owner,review!));
                Assert.Equal(escrow,w.Organizations[owner].Cash);
                Assert.Equal(standing,sim.CommunityStanding(owner));
                Assert.Equal(collected,sim.CollectiblesOf(owner).Count);
            }
            Assert.Equal(route is "story" or "food",standing>0);
            Assert.Equal(active?1:0,collected);
            var firstDebate=w.PauseCase()!;
            var expected=route switch
            {
                "idle"=>StandReply.Expired,"sport"=>StandReply.Played,
                "food"=>StandReply.Distributed,_=>StandReply.Decline
            };
            Assert.Equal(expected,firstDebate.Latest().Reply);
            var cost=route switch
            {
                "sport"=>65m,"food"=>CommunityEventCatalog.Find(CommunityEventKind.Charity).Cost,
                "story"=>35m,"short"=>52.5m,"cancel"=>-45m,_=>0m
            };
            Assert.Equal(cash-cost,w.Organizations[owner].Cash);
            var saved=ReopenMotion(w);
            var resume=CampaignSimulator.ForLivePilot(saved);
            resume.AdvanceTo(first.AddDays(14));
            var response=resume.HoldOpenMeeting(owner,guest);
            Assert.Empty(resume.ProgrammeReplies(owner,guest));
            var relation=saved.OrganizationRelationships.Single(r=>r.From==guest && r.To==owner);
            var expectedChange=route switch
            {
                "idle"=>-1,"sport"=>3,"food"=>4,"short"=>-2,"story"=>2,_=>0
            };
            Assert.Equal(expectedChange,relation.Reliability);
            resume.AdvanceTo(trip.Date);
            var paper=saved.MatchdayPlans.Single(p=>p.FixtureId==trip.Id && p.OrganizationId==owner);
            var attendance=paper.Outcome?.Attendees.Count??0;
            Assert.Equal(route=="cancel"?0:active?2:1,attendance);
            Assert.Equal(route=="cancel",paper.Cancellation!=null);
            Assert.Equal(cash-cost-50,saved.Organizations[owner].Cash);
            var july=saved.Organizations[owner].Cash;
            var old=saved.History.Select(h=>h.Id).ToArray();
            resume.AdvanceTo(first.AddYears(5));
            var end=ReopenMotion(saved);
            Assert.Equal(response.Response,end.History.Single(h=>h.Id==response.Id).Response);
            Assert.Equal(firstDebate.Latest().Record,end.PauseCase()!.Latest().Record);
            Assert.Equal(review,end.PauseCase()!.ReturnDesk);
            Assert.Equal(old,end.History.Take(old.Length).Select(h=>h.Id));
            Assert.Equal(attendance,end.MatchdayPlans.Single(p=>p.FixtureId==trip.Id && p.OrganizationId==owner).Outcome?.Attendees.Count??0);
            Console.WriteLine($"PAUSE_BRANCH {seed} {route} day24={july} attended={attendance} community={standing} keepsakes={collected} reliability={relation.Reliability} year5={end.Organizations[owner].Cash}");
        }
    }
}
