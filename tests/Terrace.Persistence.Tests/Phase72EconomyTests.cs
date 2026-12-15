using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class Phase72EconomyTests
{
    private static readonly OrganizationId North = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly CharacterId Mikhail = new(Guid.Parse("30000000-0000-0000-0000-000000000001"));
    private static readonly CharacterId Aida = new(Guid.Parse("30000000-0000-0000-0000-000000000002"));

    private static WorldState Reload(WorldState world)
    {
        var path = Path.Join(Path.GetTempPath(), $"terrace-economy-{Guid.NewGuid():N}.json");
        var store = new JsonCampaignStore();
        store.Save(world, path, compress: true);
        try { return store.Load(path); }
        finally { File.Delete(path); }
    }

    private static void RejectWithoutPayment(WorldState world, Action attempt)
    {
        var ordinary = world.Organizations[North].Cash;
        var funds = world.RestrictedFunds.Select(f => (f.Id, f.Balance, f.Movements.Count)).ToArray();
        var journal = (world.IdentifierSequence, world.History.Count, world.Transactions.Count);
        Assert.Throws<InvalidOperationException>(attempt);
        Assert.Equal(ordinary, world.Organizations[North].Cash);
        Assert.Equal(funds, world.RestrictedFunds.Select(f => (f.Id, f.Balance, f.Movements.Count)));
        Assert.Equal(journal, (world.IdentifierSequence, world.History.Count, world.Transactions.Count));
    }

    private static void LeaveCash(WorldState world, CampaignSimulator game, decimal cash) =>
        game.Spend(North, world.Organizations[North].Cash - cash, "Prior operating expenses");

    [Theory]
    [InlineData(false, false, 20)]
    [InlineData(true, false, 10)]
    [InlineData(false, true, 12)]
    [InlineData(true, true, 6)]
    public void Fewer_payers_and_a_regional_shock_jointly_constrain_an_actual_order(bool departure, bool crisis, int dues)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        // Controlled starting rosters isolate the fiscal effect of losing one payer.
        if (departure) world.Organizations[North].Members[Aida] = MembershipStatus.FormerMember;
        var game = new CampaignSimulator(world);
        if (crisis) game.FollowRegionalCrisis(North);
        LeaveCash(world, game, 18m);
        var next = new DateOnly(2026, 8, 1);
        game.AdvanceTo(next.AddDays(-1));
        world = Reload(world);
        game = new CampaignSimulator(world);
        game.AdvanceTo(next);
        Assert.Equal(dues, Assert.Single(world.Transactions, t => t.Destination == North.Value.ToString()
            && t.Date == next && t.Category == "Membership dues").Amount);
        Assert.Equal(18m + dues, world.Organizations[North].Cash);
        const string title = "August";
        const string text = "The collection and the printing bill";
        var quote = game.QuoteFanzine(North, title, text, 20);
        Assert.Equal(30m, quote.Cost);
        if (18 + dues < quote.Cost)
        {
            Assert.NotNull(quote.UnavailableReason);
            RejectWithoutPayment(world, () => game.PublishFanzine(North, title, text, 20));
        }
        else
        {
            var issue = game.PublishFanzine(North, title, text, 20);
            Assert.Equal(18 + dues - quote.Cost, world.Organizations[North].Cash);
            Assert.Equal(-quote.Cost, Assert.Single(world.Transactions, t => t.Id == issue.TransactionId).Amount);
            world = Reload(world);
            game = new CampaignSimulator(world);
            RejectWithoutPayment(world, () => game.PublishFanzine(North, "Duplicate", text, 20));
        }
    }

    [Fact]
    public void No_donors_means_no_fund_or_journal_entry()
    {
        var world = CampaignFactory.CreateNewCampaign();
        world.Organizations[North].Members[Mikhail] = MembershipStatus.FormerMember;
        world.Organizations[North].Members[Aida] = MembershipStatus.FormerMember;
        var game = new CampaignSimulator(world);
        Assert.Contains("no members", game.FundraiserUnavailableReason(North, CommunityEventCatalog.FundingPurpose));
        RejectWithoutPayment(world, () => game.HoldFundraiser(North, CommunityEventCatalog.FundingPurpose));
    }

    [Fact]
    public void An_underfunded_appeal_cannot_be_relabelled_or_repeated_and_can_recover_at_the_deadline()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var game = new CampaignSimulator(world);
        LeaveCash(world, game, 0m);
        var first = game.HoldFundraiser(North, CommunityEventCatalog.FundingPurpose);
        Assert.Equal(30m, first.Balance);
        var collected = world.CurrentDate;
        var lead = CommunityEventCatalog.Find(CommunityEventKind.Charity).LeadDays;
        void RejectProject() => RejectWithoutPayment(world, () => game.ScheduleCommunityEvent(North,
            CommunityEventKind.Charity, CommunityEventScale.Local, world.CurrentDate.AddDays(lead), first.Id));
        var offer = game.PreviewCommunityEvent(North, CommunityEventKind.Charity, CommunityEventScale.Local,
            world.CurrentDate.AddDays(lead));
        Assert.Contains("units in the fund", offer.Funding.Single(f => f.FundId == first.Id).UnavailableReason);
        RejectProject();
        RejectWithoutPayment(world, () => game.HoldFundraiser(North, BranchPolicy.LocalBanner));
        Assert.Contains("donors' restriction", game.ExpenseUnavailableReason(North, BranchPolicy.KalinovkaBanner, first.Id));
        RejectWithoutPayment(world, () => game.PayBudgetExpense(North, BranchPolicy.KalinovkaBanner, first.Id));
        RejectWithoutPayment(world, () => game.PublishFanzine(North, "Print", "Unrestricted balance is empty.", 20));
        game.AdvanceTo(collected.AddDays(BranchPolicy.FundraiserCooldownDays - 1));
        world = Reload(world);
        game = new CampaignSimulator(world);
        RejectWithoutPayment(world, () => game.HoldFundraiser(North, CommunityEventCatalog.FundingPurpose));
        RejectProject();
        game.AdvanceTo(collected.AddDays(BranchPolicy.FundraiserCooldownDays));
        var second = game.HoldFundraiser(North, CommunityEventCatalog.FundingPurpose);
        Assert.Equal(first.Id, second.Id);
        Assert.Equal(60m, second.Balance);
        Assert.Equal(0m, world.Organizations[North].Cash);
        var charity = game.ScheduleCommunityEvent(North, CommunityEventKind.Charity, CommunityEventScale.Local,
            world.CurrentDate.AddDays(lead), second.Id);
        Assert.Equal(60m, charity.Cost);
        world = Reload(world);
        game = new CampaignSimulator(world);
        RejectWithoutPayment(world, () => game.HoldFundraiser(North, BranchPolicy.AwayTravel));
        RejectProject();
        game.AdvanceTo(charity.EventDate);
        var saved = Reload(world);
        Assert.Equal(20m, saved.Organizations[North].Cash); // Only August dues, no donation or refund.
        Assert.Equal(0m, saved.RestrictedFunds.Single(f => f.Id == first.Id).Balance);
        Assert.Equal(-60m, Assert.Single(saved.Transactions, t => t.Id == charity.TransactionId).Amount);
        Assert.Equal(CommunityEventResult.Understaffed, saved.CommunityEvents.Single(e => e.Id == charity.Id).Outcome!.Result);
        Assert.Equal(0m, new CampaignSimulator(saved).DuesPlan(North, saved.CurrentDate.AddDays(1)).AnnualWork);
    }

    [Fact]
    public void A_borrowed_room_expires_after_one_evening_without_creating_rent_or_a_refund()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var game = new CampaignSimulator(world);
        LeaveCash(world, game, 35m);
        var booking = game.ScheduleCommunityEvent(North, CommunityEventKind.Culture, CommunityEventScale.Local,
            world.CurrentDate.AddDays(2), null);
        Assert.Null(game.InspectRoomProgramme(North).TemporaryMeeting);
        game.AdvanceTo(booking.EventDate);
        world = Reload(world);
        game = new CampaignSimulator(world);
        Assert.Equal(booking.Id, game.InspectRoomProgramme(North).TemporaryMeeting!.Id);
        game.AdvanceTo(booking.EventDate.AddDays(1));
        world = Reload(world);
        game = new CampaignSimulator(world);
        Assert.Null(game.InspectRoomProgramme(North).TemporaryMeeting);
        Assert.Equal(0m, world.Organizations[North].Cash);
        Assert.Equal(-35m, Assert.Single(world.Transactions, t => t.Id == booking.TransactionId).Amount);
        Assert.Empty(game.HeadquartersChargesOf(North));
        Assert.Equal(CommunityEventResult.Completed, world.CommunityEvents.Single(e => e.Id == booking.Id).Outcome!.Result);
        Assert.Equal(35m, game.DuesPlan(North, world.CurrentDate).AnnualWork);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void One_unit_of_cover_decides_arrears_deposit_and_the_ability_to_move(bool emergency)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var game = new CampaignSimulator(world);
        var day = world.CurrentDate;
        var lease = game.RentHeadquartersRoom(North).Decision;
        game.FitOutHeadquartersRoom(North);
        var earmarked = game.HoldFundraiser(North, BranchPolicy.LocalBanner);
        var due = day.AddDays(HeadquartersCatalog.DecisionIntervalDays);
        game.AdvanceTo(due.AddDays(-1));
        LeaveCash(world, game, lease.WeeklyRent);
        if (emergency) game.Spend(North, 1m, "Emergency room maintenance");
        world = Reload(world);
        game = new CampaignSimulator(world);
        Assert.Equal(emergency, game.InspectHeadquartersOperations(North).Situation == HeadquartersSituation.AtRisk);
        game.AdvanceTo(due);
        if (!emergency)
        {
            var move = game.ReturnToInformalPremises(North, "Library annex");
            Assert.Equal("Library annex", move.Decision.Place);
            Assert.Equal(lease.Deposit, Assert.Single(move.Charges, c => c.Kind == HeadquartersChargeKind.DepositRefund).Amount);
        }
        world = Reload(world);
        game = new CampaignSimulator(world);
        var end = Assert.Single(game.HeadquartersDecisionsOf(North), d => d.EndsTenancyId == lease.Id);
        Assert.Equal(emergency ? HeadquartersDecisionKind.RoomLostForArrears : HeadquartersDecisionKind.ReturnToInformal, end.Kind);
        Assert.Equal(emergency ? lease.WeeklyRent - 1m : lease.Deposit, world.Organizations[North].Cash);
        Assert.Equal(earmarked.Balance, world.RestrictedFunds.Single(f => f.Id == earmarked.Id).Balance);
        Assert.Equal(emergency ? 0 : 1, game.HeadquartersChargesOf(North).Count(c => c.Kind == HeadquartersChargeKind.DepositRefund));
        RejectWithoutPayment(world, () => game.ReturnToInformalPremises(North));
        var sequence = world.IdentifierSequence;
        Assert.Empty(game.SettleHeadquartersUpkeep(North, due).Charges);
        Assert.Equal(sequence, world.IdentifierSequence);
        game.AdvanceTo(due.AddDays(HeadquartersCatalog.DecisionIntervalDays));
        if (emergency)
        {
            RejectWithoutPayment(world, () => game.RentHeadquartersRoom(North));
            Assert.Equal(HeadquartersPremisesKind.Informal, world.HeadquartersPremisesOn(North, world.CurrentDate));
        }
        else
        {
            var next = game.RentHeadquartersRoom(North).Decision;
            Assert.NotEqual(lease.Id, next.Id);
            Assert.Equal("Library annex", next.PreviousPlace);
            Assert.Null(game.IndoorEventCapacity(North, world.CurrentDate).ImprovementId);
        }
    }

    [Theory]
    [InlineData(119, true, false, 119)]
    [InlineData(209, true, false, 89)]
    [InlineData(209, false, true, 74)]
    [InlineData(210, true, true, 0)]
    public void A_cheaper_ticket_can_still_price_the_group_out_after_the_contract_fee(
        int cash, bool seekAid, bool canTravel, int expectedCash)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var game = new CampaignSimulator(world);
        var crisis = game.FollowRegionalCrisis(North);
        game.AdvanceTo(crisis.StartsOn);
        LeaveCash(world, game, cash);
        var away = game.UpcomingMatchdays(North).First(f => game.MatchdayVenueFor(North, f.Id) == MatchdayVenue.Away);
        var signed = seekAid && cash >= EconomicCrisis.MutualAidCost;
        if (signed)
            game.SetRegionalCrisisResponse(North, CrisisResponseKind.MutualAid);
        else if (seekAid)
            RejectWithoutPayment(world, () => game.SetRegionalCrisisResponse(North, CrisisResponseKind.MutualAid));
        world = Reload(world);
        game = new CampaignSimulator(world);
        var rail = game.PreviewMatchdayOptions(North, away.Id).Single(p => p.Option.Id == MatchdayPlanCatalog.AwayRail);
        Assert.Equal(signed ? 90m : 135m, rail.Option.Cost);
        if (canTravel)
            game.ConfirmMatchdayPlan(North, away.Id, MatchdayPlanCatalog.AwayRail);
        else
            RejectWithoutPayment(world, () => game.ConfirmMatchdayPlan(North, away.Id, MatchdayPlanCatalog.AwayRail));
        world = Reload(world);
        game = new CampaignSimulator(world);
        Assert.Equal(expectedCash, world.Organizations[North].Cash);
        Assert.Equal(signed ? 1 : 0, world.Transactions.Count(t => t.Category == "Crisis mutual aid"));
        Assert.Equal(canTravel, game.MatchdayPlanFor(North, away.Id) != null);
        if (signed)
        {
            RejectWithoutPayment(world, () => game.SetRegionalCrisisResponse(North, CrisisResponseKind.MutualAid));
            RejectWithoutPayment(world, () => game.SetRegionalCrisisResponse(North, CrisisResponseKind.PublicHearing));
        }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(2, 45)]
    public void A_crisis_cannot_reprice_an_old_ticket_or_duplicate_its_refund(int notice, int refund)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var game = new CampaignSimulator(world);
        var matches = game.UpcomingMatchdays(North);
        var away = matches.Where(f => game.MatchdayVenueFor(North, f.Id) == MatchdayVenue.Away).Take(2).ToArray();
        var home = matches.First(f => game.MatchdayVenueFor(North, f.Id) == MatchdayVenue.Home);
        var old = game.ConfirmMatchdayPlan(North, away[0].Id, MatchdayPlanCatalog.AwayRail);
        var crisis = game.FollowRegionalCrisis(North);
        game.AdvanceTo(crisis.StartsOn);
        var ticket = game.ConfirmMatchdayPlan(North, away[1].Id, MatchdayPlanCatalog.AwayRail);
        var banner = game.ConfirmMatchdayPlan(North, home.Id, MatchdayPlanCatalog.HomeBanner);
        Assert.Equal(90m, old.Cost);
        Assert.Equal(135m, ticket.Cost);
        Assert.Equal(100m, banner.Cost);
        game.AdvanceTo(away[0].Date.AddDays(-notice));
        world = Reload(world);
        game = new CampaignSimulator(world);
        var ordinary = world.Organizations[North].Cash;
        if (notice == 0)
            Assert.NotNull(game.MatchdayPlanFor(North, away[0].Id)!.Outcome);
        else
            Assert.Equal(refund, game.CancelAwayTravel(North, away[0].Id).Cancellation!.Refund);
        world = Reload(world);
        game = new CampaignSimulator(world);
        Assert.Equal(ordinary + refund, world.Organizations[North].Cash);
        RejectWithoutPayment(world, () => game.CancelAwayTravel(North, away[0].Id));
        RejectWithoutPayment(world, () => game.ConfirmMatchdayPlan(North, away[0].Id, MatchdayPlanCatalog.AwayCharter));
        Assert.Equal(refund == 0 ? 0 : 1, world.Transactions.Count(t => t.Destination == North.Value.ToString()
            && t.Category == MatchdayPlanCancellation.RefundLedgerCategory));
        foreach (var order in new[] { old, ticket, banner })
            Assert.Equal(-order.Cost, Assert.Single(world.Transactions, t => t.Id == order.TransactionId).Amount);
        Assert.Equal(banner.Cost + (notice == 0 ? old.Cost : 0m), game.DuesPlan(North, world.CurrentDate.AddDays(1)).AnnualWork);
        if (refund > 0)
        {
            var index = world.Transactions.FindIndex(t => t.Destination == North.Value.ToString()
                && t.Category == MatchdayPlanCancellation.RefundLedgerCategory);
            world.Transactions[index] = world.Transactions[index] with { Amount = refund + 1m };
            Assert.Throws<InvalidDataException>(() => Reload(world));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_last_print_and_the_home_display_compete_for_real_cash(bool publishFirst)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var game = new CampaignSimulator(world);
        var home = game.UpcomingMatchdays(North).First(f => game.MatchdayVenueFor(North, f.Id) == MatchdayVenue.Home);
        var price = game.PreviewMatchdayOptions(North, home.Id).Single(p => p.Option.Id == MatchdayPlanCatalog.HomeBanner).Option.Cost;
        var quote = game.QuoteFanzine(North, "North", "One issue only.", 20);
        LeaveCash(world, game, price + quote.Cost - 1m);
        void Print() => game.PublishFanzine(North, "North", "One issue only.", 20);
        void Display() => game.ConfirmMatchdayPlan(North, home.Id, MatchdayPlanCatalog.HomeBanner);
        if (publishFirst) Print(); else Display();
        world = Reload(world);
        game = new CampaignSimulator(world);
        RejectWithoutPayment(world, publishFirst ? Display : Print);
        Assert.Equal((publishFirst ? price : quote.Cost) - 1m, world.Organizations[North].Cash);
        Assert.Equal(publishFirst, game.FanzineIssuesOf(North).Any());
        Assert.Equal(!publishFirst, game.MatchdayPlanFor(North, home.Id) != null);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Losing_work_can_waive_a_personal_share_but_never_turn_donations_into_wages(bool unemployed)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(Mikhail, CareerOpening.Trainee);
        if (unemployed)
        {
            game.ChangePersonalEmployment(PersonalEmployment.Unemployed);
            game.DoPersonalActivity(PersonalActionKind.Study);
        }
        game.AdvanceTo(new DateOnly(2026, 7, 31));
        var forecast = game.PreviewMemberDues()!;
        var pocket = world.PersonalBalance(Mikhail);
        game.SetPersonalMode(false);
        var fund = game.HoldFundraiser(North, BranchPolicy.LocalBanner);
        world = Reload(world);
        game = CampaignSimulator.ForLivePilot(world);
        game.AdvanceTo(forecast.Day);
        var entry = Assert.Single(world.Career!.Contributions!);
        Assert.Equal(unemployed ? 0m : 10m, entry.Paid);
        Assert.Equal(forecast.Paid, entry.Paid);
        Assert.Equal(pocket - entry.Paid, world.PersonalBalance(Mikhail));
        Assert.Equal((entry.Payers - 1) * 10m + entry.Paid, Assert.Single(world.Transactions,
            t => t.Category == "Membership dues" && t.Destination == North.Value.ToString() && t.Date == forecast.Day).Amount);
        Assert.Equal(fund.Balance, world.RestrictedFunds.Single(f => f.Id == fund.Id).Balance);
        Assert.Equal(unemployed ? 0 : 1, world.Transactions.Count(t => t.Category == MemberContribution.Ledger));
    }
}
