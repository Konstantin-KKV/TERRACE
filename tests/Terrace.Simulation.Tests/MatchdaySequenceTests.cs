using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class MatchdaySequenceTests
{
    private static readonly OrganizationId Owner = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly FixtureId Home = new(Guid.Parse("40000000-0000-0000-0000-000000000001"));

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Recap_uses_only_the_paid_order_and_actual_holders(bool full, bool cancel)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        sim.ConfirmChoreography(Owner, Home, full ? ChoreographyCatalog.CoordinatedFlags : ChoreographyCatalog.CardStripes);
        sim.OrderStandEdition(Owner, Home, StandProgramme.Panorama);
        if (cancel) sim.CancelChoreography(Owner, Home, "No display");
        var preview = sim.StandSequence(Owner, Home);
        Assert.DoesNotContain(preview.Beats, b => b.Moment >= StandMoment.Play);
        sim.AdvanceTo(new DateOnly(2026, 7, 10));
        var state = world.History.Count;
        var review = sim.StandSequence(Owner, Home);
        Assert.Equal(StandMoment.Response, review.Beats.Last().Moment);
        Assert.Equal(StandMoment.Whistle, review.Beats[^2].Moment);
        Assert.Equal(!cancel, review.Beats.Any(b => b.Moment == StandMoment.Display));
        Assert.Equal(!cancel && full, review.Beats.Any(b => b.Layers.HasFlag(StandLayers.Smoke)));
        Assert.Equal(cancel || !full ? 0 : 1, sim.StandCredit(Owner, world.CurrentDate.AddDays(1)));
        Assert.Equal(review.Beats, sim.StandSequence(Owner, Home).Beats);
        Assert.Equal(state, world.History.Count);
    }

    [Fact]
    public void Lighting_rehearsal_keeps_paid_flags_and_matches_the_confirmed_preview_without_spending()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        sim.ConfirmChoreography(Owner, Home, ChoreographyCatalog.CoordinatedFlags);
        var count = world.Transactions.Count;
        var study = sim.StandSequence(Owner, Home, StandProgramme.Lights);
        Assert.Equal(count,world.Transactions.Count);
        Assert.True(study.Beats[1].Layers.HasFlag(StandLayers.Scarves | StandLayers.Flags));
        Assert.True(study.Beats[2].Layers.HasFlag(StandLayers.Lamps | StandLayers.Flags));
        sim.OrderStandEdition(Owner,Home,StandProgramme.Lights);
        Assert.Equal(study.Beats,sim.StandSequence(Owner, Home).Beats);
        Assert.Throws<InvalidOperationException>(() => sim.StandSequence(Owner, Home, StandProgramme.Panorama));
    }

    [Fact]
    public void Home_and_away_goal_reactions_have_no_invented_breakthroughs()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var matches = sim.UpcomingMatchdays(Owner).Take(2).ToList();
        sim.AdvanceTo(matches.Last().Date);
        foreach (var target in matches)
        {
            var review = sim.StandSequence(Owner, target.Id);
            var (home, away) = world.Fixtures.Single(f => f.Id == target.Id).Result!.Value;
            Assert.Equal((home, away), review.Away ? (review.TheirGoals, review.OurGoals) : (review.OurGoals, review.TheirGoals));
            Assert.Equal(review.OurGoals > 0, review.Beats.Any(b => b.Moment == StandMoment.OurGoals));
            Assert.Equal(review.TheirGoals > 0, review.Beats.Any(b => b.Moment == StandMoment.TheirGoals));
            Assert.All(review.Beats, b => Assert.Equal(StandLayers.None, b.Layers));
        }
    }

    [Fact]
    public void Changed_access_conditions_withhold_the_extra_and_keep_print_and_payment()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        sim.ConfirmChoreography(Owner, Home, ChoreographyCatalog.CoordinatedFlags);
        var choice = sim.OrderStandEdition(Owner, Home, StandProgramme.Panorama);
        sim.FollowClubTransition(Owner);
        sim.AdvanceTo(new DateOnly(2026, 7, 5));
        sim.RequestSupporterCredentials(Owner);
        sim.AdvanceTo(new DateOnly(2026, 7, 10));
        var order = sim.ChoreographyFor(Owner, Home)!;
        Assert.Equal(ChoreographyResult.Complete, order.Outcome!.Result);
        Assert.Equal(EditionResult.PermissionWithdrawn, order.Edition!.Result);
        Assert.Single(world.Transactions.Where(t => t.Id == choice.Payment));
        Assert.DoesNotContain(sim.StandSequence(Owner, Home).Beats, b => b.Layers.HasFlag(StandLayers.Glow));
    }
}
