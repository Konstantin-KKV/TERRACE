using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void PaidAccess_empty_away_list_exposes_the_last_recoverable_day()
    {
        for(int seed=0;seed<256;seed++)
        {
            var w=CampaignFactory.CreateNewCampaign(seed);
            var sim=CampaignSimulator.ForLivePilot(w);
            var group=w.SelectedOrganizationId!.Value;
            var policy=sim.FollowClubTransition(group,AccessClimate.Volatile);
            var day=policy.AccessReviews!.Single().DecisionOn;
            var club=w.Organizations[group].ClubId;
            var game=sim.UpcomingMatchdays(group).First(f=>f.AwayClubId==club && f.Date>day.AddDays(14));
            var paid=sim.ConfirmMatchdayPlan(group,game.Id,MatchdayPlanCatalog.AwayRail);
            sim.AdvanceTo(day);
            if(policy.AccessReviews!.Single().Decision!.After!=AccessScope.DomesticLeague) continue;

            var last=game.Date.AddDays(-MatchdayPlanCancellation.RefundNoticeDays);
            sim.AdvanceTo(last.AddDays(-1));
            var warning=Assert.Single(sim.PaidAccessChanges(group));
            Assert.Equal(0,warning.Ready);
            Assert.Equal(45m,warning.Return!.Refund);
            Assert.Null(sim.DecisionStop());
            SavePriorities(w,"empty");
            var snapshot=(w.IdentifierSequence,w.History.Count,w.Transactions.Count);
            var review=Assert.Single(sim.DecisionJournal().Where(e=>e.Fixture==game.Id && e.On==last));
            Assert.Equal(DecisionTopic.EmptyTravel,review.Topic);
            Assert.Equal(45m,review.Recoverable);
            Assert.Equal(snapshot,(w.IdentifierSequence,w.History.Count,w.Transactions.Count));
            Assert.Equal((DecisionPriority.Deadline,game.Date,group),(review.Priority,review.Due,review.Group));
            Assert.Equal(1,sim.AdvanceToDecision().DaysAdvanced);
            Assert.Equal(review,sim.DecisionStop());
            Assert.Equal(0,sim.AdvanceToDecision().DaysAdvanced);
            var original=CoastsLoad(w);
            var again=CampaignSimulator.ForLivePilot(original);
            Assert.Equal(review,again.DecisionStop());
            var cash=original.Organizations[group].Cash;
            Assert.Equal(45m,again.CancelAwayTravel(group,game.Id).Cancellation!.Refund);
            Assert.Null(again.DecisionStop());
            Assert.Equal(cash+45m,CoastsLoad(original).Organizations[group].Cash);
            Assert.Throws<InvalidOperationException>(()=>again.CancelAwayTravel(group,game.Id));

            var rescued=CoastsLoad(w);
            var cover=CampaignSimulator.ForLivePilot(rescued);
            Assert.Equal(2,cover.RequestSupporterCredentials(group));
            Assert.Null(cover.DecisionStop());
            Assert.DoesNotContain(cover.DecisionJournal(),e=>e.Topic==DecisionTopic.EmptyTravel);
            cover.AdvanceTo(game.Date);
            Assert.Equal(2,CoastsLoad(rescued).MatchdayPlans.Single(p=>p.Id==paid.Id).Outcome!.Attendees.Count);

            sim.AdvanceTo(last.AddDays(1));
            Assert.Null(sim.DecisionStop());
            Assert.DoesNotContain(sim.DecisionJournal(),e=>e.Topic==DecisionTopic.EmptyTravel);
            Assert.Equal(cash,w.Organizations[group].Cash);
            Assert.Equal(0m,sim.PreviewAwayTravelCancellation(group,game.Id).Refund);
            sim.AdvanceTo(game.Date);
            var missed=CoastsLoad(w).MatchdayPlans.Single(p=>p.Id==paid.Id);
            Assert.Empty(missed.Outcome!.Attendees);
            Assert.Null(missed.Cancellation);
            return;
        }
        Assert.Fail("No scoped adoption exercised.");
    }

    [Fact]
    public void PaidAccess_trial_respects_receipt_order_on_the_same_day_and_delivery()
    {
        foreach(var prior in new[]{true,false})
        {
            var w=CampaignFactory.CreateNewCampaign(99);
            var sim=CampaignSimulator.ForLivePilot(w);
            var group=w.SelectedOrganizationId!.Value;
            var game=sim.UpcomingMatchdays(group).First();
            if(!prior)
            {
                var transfer=sim.FollowClubTransition(group);
                Assert.Throws<InvalidOperationException>(()=>sim.RequestSupporterCredentials(group));
                sim.AdvanceTo(transfer.TransferOn);
                sim.RequestSupporterCredentials(group);
            }
            var plan=sim.ConfirmMatchdayPlan(group,game.Id,MatchdayPlanCatalog.HomeBanner);
            if(prior) sim.FollowClubTransition(group);
            var copy=CoastsLoad(w);
            var again=CampaignSimulator.ForLivePilot(copy);
            var results=again.PaidAccessChanges(group);
            if(prior)
            {
                var notice=Assert.Single(results);
                Assert.Equal(plan.Id,notice.Paid.Id);
                Assert.Equal(2,notice.Missing);
                Assert.Null(notice.Return);
                Assert.Equal(copy.ClubTransitions.Single().AnnouncementId,notice.Notice.Notice);
            }
            else Assert.Empty(results);
            again.AdvanceTo(game.Date);
            Assert.Empty(again.PaidAccessChanges(group));
        }
    }

    [Fact]
    public void PaidAccess_adoption_changes_a_paid_away_route_before_effective_date_and_keeps_three_responses_open()
    {
        for(int seed=0;seed<256;seed++)
        {
            var w=CampaignFactory.CreateNewCampaign(seed);
            var sim=CampaignSimulator.ForLivePilot(w);
            var group=w.SelectedOrganizationId!.Value;
            var policy=sim.FollowClubTransition(group,AccessClimate.Volatile);
            var day=policy.AccessReviews!.Single().DecisionOn;
            var club=w.Organizations[group].ClubId;
            var game=sim.UpcomingMatchdays(group).First(f=>f.AwayClubId==club && f.Date>day.AddDays(14));
            var paid=sim.ConfirmMatchdayPlan(group,game.Id,MatchdayPlanCatalog.AwayRail);
            Assert.Empty(sim.PaidAccessChanges(group));
            sim.AdvanceTo(day);
            var ruling=policy.AccessReviews!.Single().Decision!;
            if(ruling.After!=AccessScope.DomesticLeague) continue;

            var cash=w.Organizations[group].Cash;
            var state=(w.IdentifierSequence,w.History.Count,w.Transactions.Count);
            var warning=Assert.Single(sim.PaidAccessChanges(group));
            Assert.Equal(state,(w.IdentifierSequence,w.History.Count,w.Transactions.Count));
            Assert.Equal(2,warning.Missing);
            Assert.Equal(0,warning.Ready);
            Assert.Equal(day,warning.Notice.Announced);
            Assert.Equal(day.AddDays(14),warning.Notice.Effective);
            Assert.Equal(ruling.Record,warning.Notice.Notice);
            Assert.Null(w.StadiumIdentificationOn(game with {Date=day.AddDays(13)}));
            Assert.NotNull(w.StadiumIdentificationOn(game with {Date=day.AddDays(14)}));
            Assert.Equal(45m,warning.Return!.Refund);
            Assert.Equal(paid.TransactionId,warning.Paid.TransactionId);
            SavePriorities(w,"gate");
            var cancelled=CoastsLoad(w);
            var stop=CampaignSimulator.ForLivePilot(cancelled);
            var refund=stop.CancelAwayTravel(group,game.Id);
            Assert.Empty(stop.PaidAccessChanges(group));
            Assert.Equal(45m,refund.Cancellation!.Refund);
            Assert.Equal(cash+45m,CoastsLoad(cancelled).Organizations[group].Cash);
            var sponsored=CoastsLoad(w);
            var cover=CampaignSimulator.ForLivePilot(sponsored);
            Assert.Equal(2,cover.RequestSupporterCredentials(group));
            var ready=Assert.Single(cover.PaidAccessChanges(group));
            Assert.Equal(0,ready.Missing);
            Assert.Equal(2,ready.Ready);
            Assert.Equal(cash-16m,CoastsLoad(sponsored).Organizations[group].Cash);
            cover.AdvanceTo(game.Date);
            sim.AdvanceTo(game.Date);
            Assert.Equal(2,CoastsLoad(sponsored).MatchdayPlans.Single(p=>p.Id==paid.Id).Outcome!.Attendees.Count);
            Assert.Empty(CoastsLoad(w).MatchdayPlans.Single(p=>p.Id==paid.Id).Outcome!.Attendees);
            Assert.Empty(cover.PaidAccessChanges(group));
            Assert.Empty(sim.PaidAccessChanges(group));
            return;
        }
        Assert.Fail("No scoped expansion or replacement was exercised.");
    }
}
