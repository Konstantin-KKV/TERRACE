using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class AutonomousMatchdayPlanTests
{
    [Fact]
    public void Npc_commitment_charges_once_and_settles_without_committing_the_player()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var npc = world.Organizations.Values.Single(item => item.Id != player);
        var simulator = new CampaignSimulator(world, autonomousMatchdayPlanning: true);
        var fixture = simulator.UpcomingMatchdays(player)[0];

        simulator.AdvanceTo(fixture.Date.AddDays(-1));
        var plan = Assert.Single(world.MatchdayPlans);
        Assert.Equal(npc.Id, plan.OrganizationId);
        Assert.Equal(fixture.Id, plan.FixtureId);
        Assert.Equal(MatchdayPlanCatalog.HomeBanner, plan.OptionId);
        Assert.Equal(npc.Cash - plan.Cost, world.Organizations[npc.Id].Cash);
        Assert.Null(plan.Outcome);
        Assert.Null(simulator.MatchdayPlanFor(player, fixture.Id));

        simulator.AdvanceTo(fixture.Date);
        var outcome = Assert.IsType<MatchdayOutcome>(Assert.Single(world.MatchdayPlans).Outcome);
        Assert.Equal(2, outcome.Attendance);
        Assert.Equal(-plan.Cost, Assert.Single(world.Transactions).Amount);
        Assert.Equal(plan.TransactionId, world.Transactions.Single().Id);
        Assert.Null(simulator.HistoryTextFor(plan.ConfirmationHistoryId, player));
    }

    [Fact]
    public void Npc_leaves_a_dues_reserve_and_does_not_spend_on_an_empty_roster()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var npc = world.Organizations.Values.Single(item => item.Id != player);
        world.Organizations[npc.Id] = npc with { Cash = 90m };
        var simulator = new CampaignSimulator(world, autonomousMatchdayPlanning: true);
        var fixture = simulator.UpcomingMatchdays(player)[0];

        simulator.AdvanceTo(fixture.Date);
        Assert.Empty(world.MatchdayPlans);
        Assert.Empty(world.Transactions);
        Assert.Equal(90m, world.Organizations[npc.Id].Cash);

        npc = world.Organizations[npc.Id];
        foreach (var member in npc.Members.Keys.ToArray())
            npc.Members[member] = MembershipStatus.InactiveMember;
        world.Organizations[npc.Id] = npc with { Cash = 1000m };
        simulator.AdvanceTo(new DateOnly(2026, 7, 24));
        Assert.Empty(world.MatchdayPlans);
        Assert.Empty(world.Transactions);
    }

    [Fact]
    public void Simulated_cash_reconciles_with_the_npc_ledger_across_two_seasons()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var npc = world.Organizations.Values.Single(item => item.Id != player);
        var simulator = new CampaignSimulator(world, recurringPilotSeasons: true, autonomousMatchdayPlanning: true);

        simulator.AdvanceTo(new DateOnly(2027, 10, 1));
        Assert.NotEmpty(world.MatchdayPlans);
        Assert.All(world.MatchdayPlans, item =>
        {
            Assert.Equal(npc.Id, item.OrganizationId);
            Assert.NotNull(item.Outcome);
            Assert.Single(world.Transactions, payment => payment.Id == item.TransactionId && payment.Amount == -item.Cost);
        });
        var account = npc.Id.Value.ToString();
        var net = world.Transactions.Where(item => item.Source == account || item.Destination == account).Sum(item => item.Amount);
        Assert.Equal(npc.Cash + net, world.Organizations[npc.Id].Cash);
        Assert.InRange(world.Organizations[npc.Id].Cash, 0m, npc.Cash);
    }
}
