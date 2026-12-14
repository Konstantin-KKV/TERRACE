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
        AddTravellers(world, player, members - 2);
        return (world, player, new CampaignSimulator(world));
    }

    private static void AddTravellers(WorldState world, OrganizationId player, int extra)
    {
        var group = world.Organizations[player];
        for (int i = 0; i < extra; ++i)
        {
            var id = new CharacterId(Guid.NewGuid());
            world.Characters.Add(id, new Character(id, $"Traveller {i}", new DateOnly(1992,1,1), group.ClubId));
            group.Members[id] = MembershipStatus.RegularMember;
        }
    }

    [Theory]
    [InlineData(8, 0, 0)]
    [InlineData(9, 11, 370)]
    [InlineData(11, 11, 370)]
    [InlineData(12, 0, 0)]
    [InlineData(20, 0, 0)]
    [InlineData(21, 23, 590)]
    [InlineData(23, 23, 590)]
    [InlineData(24, 28, 780)]
    [InlineData(28, 28, 780)]
    [InlineData(29, 31, 870)]
    [InlineData(31, 31, 870)]
    [InlineData(32, 0, 0)]
    [InlineData(50, 51, 1370)]
    [InlineData(200, 0, 0)]
    public void MixedUsesOneOfEachLimitedBlockAndOnlyWhenCheaper(int members, int seats, int price)
    {
        var (world, owner, sim) = Roster(members);
        var offers = sim.PreviewMatchdayOptions(owner, Trip);
        var mixed = offers.SingleOrDefault(item => item.Option.Id == CombinedTravel.Domestic);
        var cash = world.Organizations[owner].Cash;
        var sequence = world.IdentifierSequence;
        Assert.DoesNotContain(offers, item => item.Option.Id == CombinedTravel.International);
        if (seats == 0) Assert.Null(mixed);
        else
        {
            Assert.NotNull(mixed);
            Assert.Equal(seats, mixed.Option.Capacity);
            Assert.Equal((decimal)price, mixed.Option.Cost);
            Assert.Equal(members, mixed.ProjectedAttendance);
            Assert.Equal(cash - price, mixed.BalanceAfter);
            Assert.Equal(1, mixed.BookingDays);
            Assert.True(mixed.Option.Cost < offers.Single(item => item.Option.Id == MatchdayPlanCatalog.AwayFleet).Option.Cost);
            Assert.Equal(price > cash, mixed.UnavailableReason != null);
            if (price <= cash) return;
        }
        Assert.Throws<InvalidOperationException>(() => sim.ConfirmMatchdayPlan(owner, Trip, CombinedTravel.Domestic));
        Assert.Equal(cash, world.Organizations[owner].Cash);
        Assert.Equal(sequence, world.IdentifierSequence);
        Assert.Empty(world.MatchdayPlans);
    }

    [Fact]
    public void WholeBlocksNeverWrapAndLegacyNamesStayStable()
    {
        Assert.Null(CombinedTravel.ForRoster(CombinedTravel.Domestic, int.MaxValue));
        Assert.Null(CombinedTravel.ForRoster(CombinedTravel.International, int.MaxValue - 1));
        Assert.Null(CombinedTravel.FromReceipt(CombinedTravel.Domestic, int.MaxValue));
        Assert.Null(CombinedTravel.FromReceipt(CombinedTravel.International, int.MinValue));
        Assert.Equal(int.MaxValue - 4, CombinedTravel.ForRoster(CombinedTravel.Domestic, int.MaxValue - 5)!.Capacity);
        var (_, owner, sim) = Roster(10);
        var original = sim.PreviewMatchdayOptions(owner, Trip)
            .Where(item => item.Option.Id != CombinedTravel.Domestic).Select(item => item.Option.Label);
        Assert.Equal(new[] { "Group rail tickets", "Chartered coach", "Full group charter" }, original);
    }

    [Fact]
    public void MoreMembersDoNotBuyAnotherCoachAndOnlyActualTravellersGetStamps()
    {
        var (world, owner, sim) = Roster(21);
        var plan = sim.ConfirmMatchdayPlan(owner, Trip, CombinedTravel.Domestic);
        AddTravellers(world, owner, 6);
        var filed = sim.PreviewMatchdayOptions(owner, Trip).Single(item => item.Option.Id == plan.OptionId);
        Assert.Equal(23, filed.ProjectedAttendance);
        Assert.Equal(27, filed.EligibleRoster);
        Assert.Equal(590m, filed.Option.Cost);
        Assert.Throws<InvalidOperationException>(() => sim.ConfirmMatchdayPlan(owner, Trip, MatchdayPlanCatalog.AwayFleet));
        Assert.Empty(sim.OrganizationPassport(owner).Entries);
        sim.AdvanceTo(world.Fixtures.Single(game => game.Id == Trip).Date);
        var outcome = sim.MatchdayPlanFor(owner, Trip)!.Outcome!;
        Assert.Equal(23, outcome.Attendance);
        Assert.Equal(4, outcome.LeftBehind.Count);
        Assert.Equal(23, outcome.Attendees.Distinct().Count());
        Assert.Single(sim.OrganizationPassport(owner).Entries);
        Assert.Throws<InvalidOperationException>(() => sim.CancelAwayTravel(owner, Trip));
    }

    [Fact]
    public void RegionalContractUsesLocalPricesAndDeadlineButIsNotRepricedLater()
    {
        var world = RegionalCircuitCampaign.Create(1403, includeSerrandiaPyramid: true);
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        var sim = CampaignSimulator.ForLivePilot(world);
        var game = world.Fixtures.Where(f => f.AwayClubId == group.ClubId && sim.RegionalJourneyFor(group.Id, f.Id) != null)
            .MaxBy(f => sim.RegionalJourneyFor(group.Id, f.Id)!.Kilometres)!;
        var route = sim.RegionalJourneyFor(group.Id, game.Id)!;
        AddTravellers(world, group.Id, 21 - sim.ProjectedMatchdayMembers(group.Id, game.Id).Count);
        var country = world.CountryOf(group.ClubId)!;
        world.Countries[country.Id] = country with { SimulatedEconomy = EconomyRates.Normal with { Transport = 1.17m } };
        world.Organizations[group.Id] = group with { Cash = 10000m };
        var preview = sim.PreviewMatchdayOptions(group.Id, game.Id).Single(p => p.Option.Id == CombinedTravel.Domestic);
        var rates = world.EconomyAt(group.ClubId, world.CurrentDate, group.Id);
        var coach = rates.Quote((130m + .95m * route.Kilometres) * 1.8m, true);
        var train = rates.Quote(45m + .42m * route.Kilometres, true);
        Assert.Equal(coach + train, preview.Option.Cost);
        Assert.Equal(route.BookingDays, preview.BookingDays);
        var paid = sim.ConfirmMatchdayPlan(group.Id, game.Id, preview.Option.Id);
        world.Countries[country.Id] = country;
        foreach (var member in group.Members.Keys.Skip(2).ToList()) group.Members[member] = MembershipStatus.InactiveMember;
        var filed = sim.PreviewMatchdayOptions(group.Id, game.Id).Single(p => p.Option.Id == paid.OptionId);
        Assert.Equal(paid.Cost, filed.Option.Cost);
        Assert.Equal(23, filed.Option.Capacity);
        Assert.True(filed.ProjectedAttendance <= 2);
        Assert.Equal(MatchdayPlanCancellation.RefundFor(paid.Cost, world.CurrentDate, game.Date),
            sim.CancelAwayTravel(group.Id, game.Id).Cancellation!.Refund);
    }

    [Fact]
    public void CrossBorderBundleUsesFourRailSeatsAndTheStricterThreeDayDeadline()
    {
        var world = NorthernCircuitCampaign.Create();
        var host = InternationalExchangeCatalogue.NorthStandCollective;
        var owner = PilotWorldGeography.NorthportAssembly;
        world.SelectOrganization(host);
        var sim = new CampaignSimulator(world);
        var exchange = sim.ArrangeInternationalProgram(host, InternationalProgramKind.HostExchange, owner);
        world.SelectOrganization(owner);
        var fixture = world.Fixtures.Single(game => game.Id == exchange.FixtureId);
        AddTravellers(world, owner, 12 - sim.ProjectedMatchdayMembers(owner, fixture.Id).Count);
        var group = world.Organizations[owner];
        world.Organizations[owner] = group with { Cash = 5000m };
        var offers = sim.PreviewMatchdayOptions(owner, fixture.Id);
        Assert.DoesNotContain(offers, entry => entry.Option.Id == CombinedTravel.Domestic);
        var mixed = offers.Single(o => o.Option.Id == CombinedTravel.International);
        Assert.Equal(12, mixed.Option.Capacity);
        Assert.Equal(3, mixed.BookingDays);
        Assert.Equal(offers.Single(o => o.Option.Id == MatchdayPlanCatalog.InternationalCoach).Option.Cost
            + offers.Single(o => o.Option.Id == MatchdayPlanCatalog.InternationalRail).Option.Cost, mixed.Option.Cost);
        sim.AdvanceTo(fixture.Date.AddDays(-3));
        Assert.Null(sim.MatchdayPlanUnavailableReason(owner, fixture.Id, mixed.Option.Id));
        sim.AdvanceTo(fixture.Date.AddDays(-2));
        Assert.Contains("at least 3 days", sim.MatchdayPlanUnavailableReason(owner, fixture.Id, mixed.Option.Id));
        Assert.Throws<InvalidOperationException>(() => sim.ConfirmMatchdayPlan(owner, fixture.Id, mixed.Option.Id));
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
