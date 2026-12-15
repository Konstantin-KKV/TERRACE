using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class PhaseSevenChairJourneyTests
{
    [Fact]
    public void The_challenger_takes_a_growing_section_on_the_road_and_retains_its_work_next_season()
    {
        var world = CampaignFactory.CreateNewCampaign(2026);
        var group = world.SelectedOrganizationId!.Value;
        var observer = world.Organizations.Keys.Single(id => id != group);
        var start = world.Organizations[group].Cash;
        CharacterId Person(string name) => world.Characters.Values.Single(c => c.Name == name).Id;
        var incumbent = world.Organizations[group].LeaderId!.Value;
        var challenger = Person("Aida Karimova");
        var nikita = Person("Nikita Lebedev");
        var sofia = Person("Sofia Volkov");
        var dmitri = Person("Dmitri Fedorov");
        var game = CampaignSimulator.ForLivePilot(world);

        game.Execute(new NominateCandidateCommand(group, nikita));
        Assert.True(game.SeekRecommendation(group, nikita, challenger));
        game.Execute(new AdmitCandidateCommand(group, nikita));
        game.Execute(new NominateCandidateCommand(group, sofia));
        Assert.True(game.SeekRecommendation(group, sofia, incumbent));
        game.Execute(new NominateCandidateCommand(group, dmitri));
        Assert.False(game.SeekRecommendation(group, dmitri, challenger));
        game.Execute(new RaisePolicyQuestionCommand(group, GovernancePolicy.ClubFundedMaterials));
        game.Execute(new ConsultMembersCommand(group));
        game.Execute(new CallLeadershipReviewCommand(group));
        Assert.False(game.NegotiateLeadership(group, new LeadershipSettlementTerms(incumbent, null, null)));

        var store = new JsonCampaignStore();
        var slot = Path.Combine(Path.GetTempPath(), $"terrace-chair-{Guid.NewGuid():N}.json");
        try
        {
            store.Save(world, slot);
            var resumed = store.Load(slot);
            foreach (var state in new[] { world, resumed })
            {
                var chair = CampaignSimulator.ForLivePilot(state);
                Assert.NotNull(chair.OpenLeadershipDecision(group));
                chair.Execute(new AdmitCandidateCommand(group, sofia));
                chair.Execute(new HoldLeadershipVoteCommand(group, new[] { incumbent, challenger }));
                var election = state.LeadershipDecisions.Single(d => d.OrganizationId == group).Outcome!;
                Assert.Equal(LeadershipApproach.Vote, election.Approach);
                Assert.Equal(challenger, state.Organizations[group].LeaderId);
                Assert.Equal(3, election.Ballots.Count(v => v.ChoiceId == challenger));
                Assert.Contains(election.Disagreements, d => d.CharacterId == incumbent);

                var home = chair.UpcomingMatchdays(group).First(f => chair.MatchdayVenueFor(group, f.Id) == MatchdayVenue.Home);
                chair.Execute(new ConfirmMatchdayPlanCommand(group, home.Id, MatchdayPlanCatalog.HomeBanner));
                chair.AdvanceTo(home.Date);
                chair.Execute(new AdmitCandidateCommand(group, dmitri));
                Assert.Equal(AdmissionRoute.TrialMatchday, state.MembershipCandidacies.Single(b => b.CharacterId == dmitri).AdmittedBy);
                var issue = chair.PublishFanzine(group, "Our first coach", "Five of us are heading to the return leg.", 20, dmitri);
                Assert.Equal(dmitri, issue.EditorId);
                var away = chair.UpcomingMatchdays(group).First(f => chair.MatchdayVenueFor(group, f.Id) == MatchdayVenue.Away);
                var quotes = chair.PreviewMatchdayOptions(group, away.Id);
                Assert.Equal(3, quotes.Single(o => o.Option.Id == MatchdayPlanCatalog.AwayRail).ProjectedAttendance);
                Assert.Equal(5, quotes.Single(o => o.Option.Id == MatchdayPlanCatalog.AwayCharter).ProjectedAttendance);
                chair.Execute(new ConfirmMatchdayPlanCommand(group, away.Id, MatchdayPlanCatalog.AwayCharter));
                chair.AdvanceTo(away.Date);
                var plan = chair.MatchdayPlanFor(group, away.Id)!;
                Assert.Equal(5, plan.Outcome!.Attendance);
                Assert.Contains(dmitri, plan.Outcome.Attendees);
                Assert.Contains(incumbent, plan.Outcome.Attendees);
                Assert.Equal(5, state.PassportStamps.Count(s => s.PlanId == plan.Id));
                Assert.Equal(start - issue.Cost - plan.Cost - chair.MatchdayPlanFor(group, home.Id)!.Cost, state.Organizations[group].Cash);
                chair.AdvanceTo(new DateOnly(2027, 7, 1));
            }

            store.Save(world, slot);
            var uninterrupted = File.ReadAllBytes(slot);
            store.Save(resumed, slot);
            Assert.Equal(uninterrupted, File.ReadAllBytes(slot));
            var next = store.Load(slot);
            var live = CampaignSimulator.ForLivePilot(next);
            Assert.Equal(challenger, next.Organizations[group].LeaderId);
            Assert.Equal(5, next.Organizations[group].Members.Values.Count(WorldState.IsCurrentMember));
            var edition = Assert.Single(live.FanzineIssuesOf(group));
            Assert.False(live.IsHistoryVisibleTo(next.History.Single(h => h.Id == edition.HistoryId), observer));
            Assert.Equal(-edition.Cost, next.Transactions.Single(t => t.Id == edition.TransactionId).Amount);
            Assert.Contains(next.PassportStamps, s => s.OrganizationId == group && s.CharacterId == dmitri && s.Venue == MatchdayVenue.Away);
            Assert.Contains(live.UpcomingMatchdays(group), f => f.Date.Year == 2027);
        }
        finally
        {
            File.Delete(slot);
        }
    }
}
