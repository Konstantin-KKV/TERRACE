using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class StandRegisterTests
{
    [Theory]
    [InlineData(0, 0, 0, .4f)]
    [InlineData(40, 0, 0, .64f)]
    [InlineData(40, 20, 0, .55f)]
    [InlineData(40, 40, 0, .4f)]
    [InlineData(40, 40, 15, .3f)]
    [InlineData(100, 100, 0, 0)]
    [InlineData(100, 25, 0, 1)]
    [InlineData(106, 20, 1, 1)]
    public void Only_unaccounted_places_are_sampled(int local, int represented, int held, float expected)
    {
        var roll = new StandRegister(local, 7, false, false, 300, 100, 2, null, null, null, held);
        Assert.Equal(expected, roll.Background(.4f, represented), .00001f);
        var other = roll with { Visiting = true, HeldEmpty = 0 };
        Assert.Equal(7, other.OnSide);
        Assert.Equal(.4f, other.Background(.4f, 7), .00001f);
        Assert.Equal(.4f, (roll with { EndSeats = null }).Background(.4f, 0));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Each_supporter_counts_once_with_or_without_a_party_receipt(bool display, bool paid)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var owner = world.SelectedOrganizationId!.Value;
        var game = sim.UpcomingMatchdays(owner).First();
        if (paid) sim.ConfirmMatchdayPlan(owner, game.Id, MatchdayPlanCatalog.HomeBanner);
        if (display) sim.ConfirmChoreography(owner, game.Id, ChoreographyCatalog.CoordinatedFlags);
        Assert.Null(sim.StandSequence(owner, game.Id).Register);
        sim.AdvanceTo(game.Date);
        var plan = sim.MatchdayPlanFor(owner, game.Id)?.Outcome;
        var hands = sim.ChoreographyFor(owner, game.Id)?.Outcome?.OrganizerParticipants;
        var seats = StadiumPlan.At(world, world.GroundIdOf(game))!;
        var sequence = sim.StandSequence(owner, game.Id);
        var roll = Assert.IsType<StandRegister>(sequence.Register);
        Assert.Equal(seats.Capacity, roll.GroundSeats);
        Assert.Equal(seats.HomeSeats, roll.EndSeats);
        Assert.Equal(plan?.EligibleRoster, roll.Eligible);
        Assert.Equal(hands?.Count, roll.OwnHolders);
        Assert.True(roll.Home > 0);
        Assert.Equal((plan?.Attendees ?? []).Union(hands ?? []).Count(), roll.Home);
        Assert.Equal(roll.Home + roll.Away, roll.Recorded);
        Assert.Equal(plan?.Attendance, sequence.Gate!.Value.Group);
        Assert.Equal(roll, sim.StandSequence(owner,game.Id).Register);
    }
}
