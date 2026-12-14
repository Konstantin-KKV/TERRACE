using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public class FleetQuoteTests
{
    private static readonly FixtureId Trip = new(Guid.Parse("40000000-0000-0000-0000-000000000002"));

    private static (WorldState World, OrganizationId Player, CampaignSimulator Sim) Roster(int members)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var group = world.Organizations[player];
        for (int i = 2; i < members; ++i)
        {
            var id = new CharacterId(Guid.NewGuid());
            world.Characters.Add(id, new Character(id, $"Traveller {i}", new DateOnly(1992,1,1), group.ClubId));
            group.Members[id] = MembershipStatus.RegularMember;
        }
        return (world, player, new CampaignSimulator(world));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(8, 0)]
    [InlineData(9, 20)]
    [InlineData(20, 20)]
    [InlineData(21, 40)]
    [InlineData(50, 60)]
    [InlineData(200, 200)]
    public void CoachBlocksScaleAndDoNotDisplaceAffordableLegacyOptions(int members, int seats)
    {
        var (world, player, sim) = Roster(members);
        var offers = sim.PreviewMatchdayOptions(player, Trip);
        Assert.Equal(90m, offers.Single(o => o.Option.Id == MatchdayPlanCatalog.AwayRail).Option.Cost);
        Assert.Equal(280m, offers.Single(o => o.Option.Id == MatchdayPlanCatalog.AwayCharter).Option.Cost);
        if (seats == 0)
        {
            Assert.Equal(2, offers.Count);
            Assert.Throws<InvalidOperationException>(() => sim.ConfirmMatchdayPlan(player, Trip, MatchdayPlanCatalog.AwayFleet));
            return;
        }
        var quote = offers.Single(o => o.Option.Id == MatchdayPlanCatalog.AwayFleet);
        Assert.Equal(seats, quote.Option.Capacity);
        Assert.Equal(500m * seats / 20, quote.Option.Cost);
        Assert.Equal(members, quote.ProjectedAttendance);
        Assert.Equal(quote.BalanceAfter < 0, quote.UnavailableReason != null);
        if (quote.BalanceAfter < 0)
        {
            var cash = world.Organizations[player].Cash;
            Assert.Throws<InvalidOperationException>(() => sim.ConfirmMatchdayPlan(player, Trip, quote.Option.Id));
            Assert.Equal(cash, world.Organizations[player].Cash);
            Assert.Empty(world.MatchdayPlans);
        }
    }

    [Fact]
    public void QuoteLocksAtConfirmationAndCancellationDoesNotRewriteHistory()
    {
        var (world, player, sim) = Roster(14);
        var start = world.Organizations[player].Cash;
        var paid = sim.ConfirmMatchdayPlan(player, Trip, MatchdayPlanCatalog.AwayFleet);
        Assert.Equal(start - 500m, world.Organizations[player].Cash);
        var roster = world.Organizations[player].Members;
        foreach (var id in roster.Keys.Skip(2).ToList()) roster[id] = MembershipStatus.InactiveMember;
        var offer = sim.PreviewMatchdayOptions(player,Trip).Single(o => o.Option.Id == paid.OptionId);
        Assert.Equal(paid.Capacity,offer.Option.Capacity);
        Assert.Equal(paid.Cost,offer.Option.Cost);
        Assert.True(offer.ProjectedAttendance < 8);
        var cancelled = sim.CancelAwayTravel(player,Trip);
        Assert.Equal(250m, cancelled.Cancellation!.Refund);
        Assert.Equal(start - 250m, world.Organizations[player].Cash);
        Assert.Throws<InvalidOperationException>(() => sim.ConfirmMatchdayPlan(player,Trip,MatchdayPlanCatalog.AwayRail));
        Assert.Empty(sim.OrganizationPassport(player).Entries);
    }
}
