using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true,99)]
    [InlineData(false,99)]
    [InlineData(true,2026)]
    [InlineData(false,2026)]
    public void DirectStep_warns_for_the_current_actor_and_preserves_a_last_day_to_act(bool privateTicket, int seed)
    {
        var world = CampaignFactory.CreateNewCampaign(seed);
        var sim = CampaignSimulator.ForLivePilot(world);
        var owner = world.SelectedOrganizationId!.Value;
        var match = sim.UpcomingMatchdays(owner).First();
        if (privateTicket) sim.BeginPersonalCareer(Nikita);
        var start = world.CurrentDate;
        var cash = world.Organizations[owner].Cash;
        var sequence = world.IdentifierSequence;
        var journal = sim.DecisionJournal();
        for (int step=0; step<=CampaignSimulator.DecisionWindowDays + 2; step++)
        {
            var target = start.AddDays(step);
            Assert.Equal(journal.Where(e=>e.Priority==DecisionPriority.Deadline && e.On<target),
                sim.DeadlinesBefore(target));
        }
        var stop = Assert.Single(sim.DeadlinesBefore(match.Date));
        Assert.Equal(privateTicket ? DecisionTopic.PersonalTicket : DecisionTopic.GroupBooking,stop.Topic);
        Assert.Equal(match.Date.AddDays(-1),stop.On);
        Assert.Equal(match.Id,stop.Fixture);
        Assert.Empty(sim.DeadlinesBefore(stop.On));
        Assert.Equal(sequence,world.IdentifierSequence);
        Assert.Equal(start,world.CurrentDate);
        Assert.Equal(cash,world.Organizations[owner].Cash);
        Assert.Equal(stop.On,sim.AdvanceToDecision(match.Date).FinalDate);
        Assert.Equal(stop,Assert.Single(sim.DeadlinesBefore(match.Date)));
        if (privateTicket) sim.BookPersonalTrip(match.Id,PersonalTravel.HomeTicket);
        else sim.ConfirmMatchdayPlan(owner,match.Id,MatchdayPlanCatalog.HomeBanner);
        Assert.Empty(sim.DeadlinesBefore(match.Date));
        var reloaded = ReopenMotion(world);
        var resumed = CampaignSimulator.ForLivePilot(reloaded);
        Assert.Empty(resumed.DeadlinesBefore(match.Date));
        Assert.Equal(match.Date,resumed.AdvanceToDecision(match.Date).FinalDate);
    }

    [Theory]
    [InlineData(ChoreographyCatalog.CoordinatedFlags, 2, 60)]
    [InlineData(ChoreographyCatalog.CardStripes, 4, 140)]
    public void DirectStep_home_crew_quote_predicts_the_actual_unchanged_roster(string choice,int needed,int cost)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var owner = world.SelectedOrganizationId!.Value;
        var match = sim.UpcomingMatchdays(owner).First();
        var offer = Assert.Single(sim.PreviewChoreographyOptions(owner,match.Id),
            q=>q.Layout.Id==choice && q.PartnerId==null);
        Assert.Equal(needed,offer.Layout.MinimumParticipants);
        Assert.Equal(2,offer.ProjectedParticipants);
        var start = world.Organizations[owner].Cash;
        var order = sim.ConfirmChoreography(owner,match.Id,choice);
        Assert.Equal(start-cost,world.Organizations[owner].Cash);
        Assert.Equal(offer.BalanceAfter,world.Organizations[owner].Cash);
        var saved = ReopenMotion(world);
        CampaignSimulator.ForLivePilot(saved).AdvanceTo(match.Date);
        var outcome = Assert.Single(saved.Choreographies,c=>c.Id==order.Id).Outcome!;
        Assert.Equal(offer.ProjectedResult,outcome.Result);
        Assert.Equal(offer.ProjectedParticipants,outcome.Participants);
    }
}
