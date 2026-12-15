using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class OrganizationOperatingCostsTests
{
    [Theory]
    [InlineData(2, 80)]
    [InlineData(8, 80)]
    [InlineData(9, 90)]
    [InlineData(48, 480)]
    [InlineData(200, 2000)]
    public void Classic_home_supplies_cover_eligible_places_once(int count, int cost)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        var game = CampaignSimulator.ForLivePilot(world);
        var home = game.UpcomingMatchdays(group.Id).First(f => f.HomeClubId == group.ClubId);
        AddMembers(world, group, count - 2, MembershipStatus.RegularMember);
        AddMembers(world, group, 2, MembershipStatus.InactiveMember);
        AddMembers(world, group, 3, MembershipStatus.Candidate);
        var quote = Assert.Single(game.PreviewMatchdayOptions(group.Id, home.Id));
        Assert.Equal(count, quote.ProjectedAttendance);
        Assert.Equal(count, quote.EligibleRoster);
        Assert.Null(quote.Option.Capacity);
        Assert.Equal(cost, quote.Option.Cost);
        Assert.Equal(group.Cash - cost, quote.BalanceAfter);
        Assert.Equal(0m, game.MonthlyOperatingCost(group.Id, home.Date));
        Assert.Equal(quote.UnavailableReason, game.MatchdayPlanUnavailableReason(group.Id, home.Id, MatchdayPlanCatalog.HomeBanner));
        if (group.Cash < cost)
        {
            Assert.NotNull(quote.UnavailableReason);
            Assert.Throws<InvalidOperationException>(() => game.ConfirmMatchdayPlan(group.Id, home.Id, MatchdayPlanCatalog.HomeBanner));
            Assert.Empty(world.Transactions);
            Assert.Empty(world.MatchdayPlans);
            Assert.Equal(group.Cash, world.Organizations[group.Id].Cash);
            world.Organizations[group.Id] = group with { Cash = cost };
        }
        var affordable = Assert.Single(game.PreviewMatchdayOptions(group.Id, home.Id));
        Assert.Null(affordable.UnavailableReason);
        var plan = game.ConfirmMatchdayPlan(group.Id, home.Id, affordable.Option.Id);
        Assert.Throws<InvalidOperationException>(() => game.ConfirmMatchdayPlan(group.Id, home.Id, affordable.Option.Id));
        Assert.Equal(affordable.BalanceAfter, world.Organizations[group.Id].Cash);
        var debit = Assert.Single(world.Transactions);
        Assert.Equal((plan.TransactionId, -plan.Cost, group.Id.Value.ToString(), "Matchday preparation"),
            (debit.Id, debit.Amount, debit.Source, debit.Category));
        Assert.Equal(cost, plan.Cost);
    }

    [Fact]
    public void Home_order_excludes_people_without_admission_and_preserves_a_paid_quote_when_more_become_eligible()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        var game = CampaignSimulator.ForLivePilot(world);
        var home = game.UpcomingMatchdays(group.Id).First(f => f.HomeClubId == group.ClubId);
        var transfer = game.FollowClubTransition(group.Id);
        game.AdvanceTo(transfer.TransferOn);
        Assert.Equal(2, game.RequestSupporterCredentials(group.Id));
        AddMembers(world, group, 8, MembershipStatus.ActiveMember);
        var eligible = Assert.Single(game.PreviewMatchdayOptions(group.Id, home.Id));
        Assert.Equal(2, eligible.ProjectedAttendance);
        Assert.Equal(80m, eligible.Option.Cost);
        var plan = game.ConfirmMatchdayPlan(group.Id, home.Id, eligible.Option.Id);
        Assert.Equal(8, game.RequestSupporterCredentials(group.Id));
        var filed = Assert.Single(game.PreviewMatchdayOptions(group.Id, home.Id));
        Assert.Equal(10, filed.ProjectedAttendance);
        Assert.Equal(80m, filed.Option.Cost);
        game.AdvanceTo(home.Date);
        Assert.Equal(10, game.MatchdayPlanFor(group.Id, home.Id)!.Outcome!.Attendance);
        Assert.Equal(-80m, Assert.Single(world.Transactions, payment => payment.Id == plan.TransactionId).Amount);
    }

    [Theory]
    [InlineData(false, 80)]
    [InlineData(true, 120)]
    public void Legacy_and_scaled_orders_keep_paid_amount_and_linked_receipt_across_reload(bool live, int price)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var owner = world.SelectedOrganizationId!.Value;
        var group = world.Organizations[owner];
        AddMembers(world, group, 10, MembershipStatus.RegularMember);
        var game = live ? CampaignSimulator.ForLivePilot(world) : new CampaignSimulator(world);
        var home = game.UpcomingMatchdays(owner).First(f => f.HomeClubId == group.ClubId);
        var order = game.ConfirmMatchdayPlan(owner, home.Id, MatchdayPlanCatalog.HomeBanner);
        Assert.Equal(price, order.Cost);
        AddMembers(world, group, 9, MembershipStatus.Veteran);
        var directory = Directory.CreateTempSubdirectory("terrace-materials-");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path, compress: true);
            var loaded = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(loaded);
            var filed = Assert.Single(resumed.PreviewMatchdayOptions(owner, home.Id));
            Assert.Equal(21, filed.ProjectedAttendance);
            Assert.Equal(price, filed.Option.Cost);
            Assert.Equal(210m, Assert.Single(resumed.PreviewMatchdayOptions(owner,
                resumed.UpcomingMatchdays(owner).First(f => f.HomeClubId == group.ClubId && f.Date > home.Date).Id)).Option.Cost);
            resumed.AdvanceTo(home.Date);
            store.Save(loaded, path);
            var final = store.Load(path);
            Assert.Equal(group.Cash - price, final.Organizations[owner].Cash);
            Assert.Equal(-price, Assert.Single(final.Transactions, item => item.Id == order.TransactionId).Amount);
            var history = Assert.Single(final.History, item => item.Id == order.ConfirmationHistoryId);
            Assert.Contains(order.TransactionId, history.RelatedEntityIds);
            Assert.Equal(21, Assert.Single(final.MatchdayPlans, item => item.Id == order.Id).Outcome!.Attendance);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void Local_material_prices_apply_once_and_only_to_new_home_orders()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        var country = world.CountryOf(group.ClubId)!;
        var game = CampaignSimulator.ForLivePilot(world);
        AddMembers(world, group, 10, MembershipStatus.ActiveMember);
        var home = game.UpcomingMatchdays(group.Id).Where(f => f.HomeClubId == group.ClubId).Take(2).ToList();
        world.Countries[country.Id] = country with { SimulatedEconomy = EconomyRates.Normal with { Materials = 1.15m, Transport = 1.70m } };
        Assert.Equal(138m, Assert.Single(game.PreviewMatchdayOptions(group.Id, home[0].Id)).Option.Cost);
        var paid = game.ConfirmMatchdayPlan(group.Id, home[0].Id, MatchdayPlanCatalog.HomeBanner);
        Assert.Equal(138m, paid.Cost);
        world.Countries[country.Id] = country;
        Assert.Equal(138m, Assert.Single(game.PreviewMatchdayOptions(group.Id, home[0].Id)).Option.Cost);
        Assert.Equal(120m, Assert.Single(game.PreviewMatchdayOptions(group.Id, home[1].Id)).Option.Cost);
    }

    [Fact]
    public void Two_division_clubs_already_pay_monthly_and_do_not_also_pay_per_place()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        AddMembers(world, group, 10, MembershipStatus.ActiveMember);
        var game = CampaignSimulator.ForLivePilot(world);
        var home = game.UpcomingMatchdays(group.Id).First(f => f.HomeClubId == group.ClubId);
        var price = Assert.Single(game.PreviewMatchdayOptions(group.Id, home.Id)).Option.Cost;
        Assert.Equal(36m, game.MonthlyOperatingCost(group.Id, world.CurrentDate));
        Assert.Equal(80m, price);
    }

    [Theory]
    [InlineData(239, false)]
    [InlineData(240, true)]
    public void Automatic_booking_respects_scaled_quote_and_dues_reserve(int cash, bool canBook)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var npc = world.Organizations.Values.Single(item => item.Id != player);
        world.Organizations[npc.Id] = npc with { Cash = cash };
        AddMembers(world, npc, 10, MembershipStatus.RegularMember);
        var game = CampaignSimulator.ForLivePilot(world);
        var home = game.UpcomingMatchdays(npc.Id).First(f => f.HomeClubId == npc.ClubId);
        Assert.Equal(120m, Assert.Single(game.PreviewMatchdayOptions(npc.Id, home.Id)).Option.Cost);
        game.AdvanceTo(home.Date);
        Assert.Null(game.MatchdayPlanFor(player, home.Id));
        Assert.Equal(canBook, game.MatchdayPlanFor(npc.Id, home.Id) is not null);
        Assert.Equal(cash - (canBook ? 120m : 0m), world.Organizations[npc.Id].Cash);
    }
}
