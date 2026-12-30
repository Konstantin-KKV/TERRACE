using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public class MatchdayPlanningTests
{
    private static readonly FixtureId HomeFixture = new(Guid.Parse("40000000-0000-0000-0000-000000000001"));
    private static readonly FixtureId AwayFixture = new(Guid.Parse("40000000-0000-0000-0000-000000000002"));
    private static readonly CharacterId Nikita = new(Guid.Parse("30000000-0000-0000-0000-000000000005"));
    private static readonly CharacterId Sofia = new(Guid.Parse("30000000-0000-0000-0000-000000000006"));

    [Fact]
    public void Passport_groups_one_match_by_party_and_only_stamps_actual_attendance()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var simulator = new CampaignSimulator(world);
        simulator.Execute(new ConfirmMatchdayPlanCommand(player, HomeFixture, MatchdayPlanCatalog.HomeBanner));
        Assert.Empty(simulator.OrganizationPassport(player).Entries);
        simulator.AdvanceTo(new DateOnly(2026, 7, 12));
        var attendees = Assert.Single(world.MatchdayPlans).Outcome!.Attendees;
        var entry = Assert.Single(simulator.OrganizationPassport(player).Entries);
        Assert.Equal(2, attendees.Count);
        Assert.Equal(HomeFixture, entry.FixtureId);
        Assert.Equal(attendees.Count, entry.Party);
        foreach (var id in attendees)
            Assert.Equal(entry, Assert.Single(simulator.IndividualPassport(id).Entries));
        Assert.Empty(simulator.IndividualPassport(Nikita).Entries);
    }

    [Fact]
    public void Home_preparation_is_paid_once_on_confirmation_and_produces_a_linked_outcome_on_matchday()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var leaderBefore = world.Organizations[player].LeaderId;
        var simulator = new CampaignSimulator(world);
        // The original pilot pair still opens the calendar; the league season adds Red Stars' remaining four fixtures.
        Assert.Equal(new[] { HomeFixture, AwayFixture, PilotFixture(5), PilotFixture(6), PilotFixture(9), PilotFixture(10) },
            simulator.UpcomingMatchdays(player).Select(fixture => fixture.Id));
        Assert.Equal(new MatchdayVenue?[] { MatchdayVenue.Home, MatchdayVenue.Away, MatchdayVenue.Home, MatchdayVenue.Away, MatchdayVenue.Home, MatchdayVenue.Away },
            simulator.UpcomingMatchdays(player).Select(fixture => simulator.MatchdayVenueFor(player, fixture.Id)));
        Assert.Equal(MatchdayVenue.Home, simulator.MatchdayVenueFor(player, HomeFixture));
        var preview = Assert.Single(simulator.PreviewMatchdayOptions(player, HomeFixture));
        Assert.Equal(MatchdayPlanCatalog.HomeBanner, preview.Option.Id);
        Assert.Null(preview.UnavailableReason);
        Assert.Equal((2, 2, 920m), (preview.EligibleRoster, preview.ProjectedAttendance, preview.BalanceAfter));

        simulator.Execute(new ConfirmMatchdayPlanCommand(player, HomeFixture, MatchdayPlanCatalog.HomeBanner));

        var plan = Assert.Single(world.MatchdayPlans);
        Assert.Equal((player, HomeFixture, MatchdayVenue.Home, 80m, (int?)null, new DateOnly(2026, 7, 1)),
            (plan.OrganizationId, plan.FixtureId, plan.Venue, plan.Cost, plan.Capacity, plan.ConfirmedOn));
        Assert.Null(plan.Outcome);
        Assert.Equal(920m, world.Organizations[player].Cash);
        var payment = Assert.Single(world.Transactions);
        Assert.Equal((plan.TransactionId, -80m, "Matchday preparation"), (payment.Id, payment.Amount, payment.Category));
        var confirmation = world.History.Single(item => item.Id == plan.ConfirmationHistoryId);
        Assert.Equal("MatchdayPlanConfirmed", confirmation.Type);
        Assert.Contains(plan.Id.Value, confirmation.RelatedEntityIds);
        Assert.Contains(HomeFixture.Value, confirmation.RelatedEntityIds);
        Assert.Contains(payment.Id, confirmation.RelatedEntityIds);
        Assert.Equal(plan, simulator.MatchdayPlanFor(player, HomeFixture));
        Assert.NotNull(Assert.Single(simulator.PreviewMatchdayOptions(player, HomeFixture)).UnavailableReason);

        simulator.AdvanceTo(new DateOnly(2026, 7, 12));

        var settled = Assert.Single(world.MatchdayPlans);
        var outcome = Assert.IsType<MatchdayOutcome>(settled.Outcome);
        Assert.Equal(new DateOnly(2026, 7, 10), outcome.ResolvedOn);
        Assert.Equal((2, 2), (outcome.EligibleRoster, outcome.Attendance));
        Assert.Empty(outcome.LeftBehind);
        var fixtureHistory = world.History.Single(item => item.Type == "FixtureResult" && item.RelatedEntityIds.Contains(HomeFixture.Value));
        var outcomeHistory = world.History.Single(item => item.Id == outcome.HistoryId);
        Assert.Equal("MatchdayOutcome", outcomeHistory.Type);
        Assert.Equal(new[] { plan.Id.Value, player.Value, HomeFixture.Value, fixtureHistory.Id.Value }, outcomeHistory.RelatedEntityIds);
        Assert.All(outcome.Attendees, id => Assert.Contains(world.Memories,
            memory => memory.CharacterId == id && memory.HistoricalEventId == outcome.HistoryId));
        // Paid exactly once: the only ledger entry for the plan is the confirmation payment.
        Assert.Equal(-80m, world.Transactions.Where(item => item.Category == "Matchday preparation").Sum(item => item.Amount));
        Assert.Equal(920m, world.Organizations[player].Cash);
        Assert.Equal(leaderBefore, world.Organizations[player].LeaderId);
    }

    [Theory]
    [InlineData(21, 8, 2, 1, 13, 6, 1)]
    [InlineData(4, 3, 0, 0, 1, 3, 0)]
    [InlineData(2, 3, null, 2, 0, 0, 0)]
    [InlineData(0, 8, 4, 0, 0, 0, 0)]
    [InlineData(200, 200, 100, 91, 0, 100, 9)]
    public void A_passenger_can_be_short_of_transport_admission_or_staff_but_is_counted_once(
        int roster, int seats, int? limit, int forecast, int transport, int admission, int staffing)
    {
        CreatePilotWithRecruits(out var game, out var owner);
        var original = game.PreviewMatchdayOptions(owner, AwayFixture).First();
        var offer = original with { EligibleRoster = roster, GuestLimit = limit,
            ProjectedAttendance = forecast, Option = original.Option with { Capacity = seats } };
        Assert.Equal((transport, admission, staffing), (offer.WithoutTransport, offer.WaitingForTicket, offer.Unconfirmed));
        Assert.Equal(roster, forecast + transport + admission + staffing);
    }

    [Fact]
    public void Away_rail_and_charter_differ_in_cost_and_attendance_for_the_same_roster()
    {
        var rail = CreatePilotWithRecruits(out var railSimulator, out var player);
        var charter = CreatePilotWithRecruits(out var charterSimulator, out _);

        var previews = railSimulator.PreviewMatchdayOptions(player, AwayFixture);
        Assert.Equal(new[] { MatchdayPlanCatalog.AwayRail, MatchdayPlanCatalog.AwayCharter }, previews.Select(item => item.Option.Id));
        Assert.Equal(new[] { (90m, 4, 3), (280m, 4, 4) },
            previews.Select(item => (item.Option.Cost, item.EligibleRoster, item.ProjectedAttendance)));
        Assert.All(previews, item => Assert.Null(item.UnavailableReason));
        var forecastRail = railSimulator.PreviewAwayParty(player, AwayFixture, previews[0]).Take(3).ToArray();
        var forecastBus = charterSimulator.PreviewAwayParty(player, AwayFixture, previews[1]).Take(4).ToArray();
        Assert.DoesNotContain(Sofia, forecastRail);
        Assert.Contains(Sofia, forecastBus);
        Assert.Empty(rail.MatchdayPlans);
        Assert.Empty(charter.MatchdayPlans);

        railSimulator.ConfirmMatchdayPlan(player, AwayFixture, MatchdayPlanCatalog.AwayRail);
        charterSimulator.ConfirmMatchdayPlan(player, AwayFixture, MatchdayPlanCatalog.AwayCharter);
        Assert.Equal(910m, rail.Organizations[player].Cash);
        Assert.Equal(720m, charter.Organizations[player].Cash);
        Assert.Contains(rail.Transactions, item => item.Amount == -90m && item.Category == "Away travel");
        Assert.Contains(charter.Transactions, item => item.Amount == -280m && item.Category == "Away travel");

        railSimulator.AdvanceTo(new DateOnly(2026, 7, 24));
        charterSimulator.AdvanceTo(new DateOnly(2026, 7, 24));

        var railOutcome = rail.MatchdayPlans.Single().Outcome!;
        var charterOutcome = charter.MatchdayPlans.Single().Outcome!;
        Assert.Equal(forecastRail, railOutcome.Attendees);
        Assert.Equal(forecastBus, charterOutcome.Attendees);
        Assert.Equal((4, 3), (railOutcome.EligibleRoster, railOutcome.Attendance));
        Assert.Equal(Sofia, Assert.Single(railOutcome.LeftBehind)); // lowest seat priority: regular member with the highest ID
        Assert.Equal(rail.Organizations[player].LeaderId!.Value, railOutcome.Attendees[0]);
        Assert.Contains(rail.Memories, memory => memory.CharacterId == Sofia && memory.HistoricalEventId == railOutcome.HistoryId
            && memory.Summary.StartsWith("Stayed home", StringComparison.Ordinal));
        Assert.Equal((4, 4), (charterOutcome.EligibleRoster, charterOutcome.Attendance));
        Assert.Empty(charterOutcome.LeftBehind);
        Assert.Contains(charter.Memories, memory => memory.CharacterId == Sofia && memory.HistoricalEventId == charterOutcome.HistoryId
            && memory.Summary.StartsWith("Travelled", StringComparison.Ordinal));
        Assert.Contains("stayed home", rail.History.Single(item => item.Id == railOutcome.HistoryId).Description);

        // The plan does not change fixture score rules.
        Assert.Equal(rail.Fixtures, charter.Fixtures);
    }

    [Fact]
    public void Outcome_uses_matchday_roster_not_confirmation_roster()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var simulator = new CampaignSimulator(world);
        simulator.ConfirmMatchdayPlan(player, AwayFixture, MatchdayPlanCatalog.AwayRail);

        simulator.AdvanceTo(new DateOnly(2026, 7, 15));
        simulator.Execute(new RecruitMemberCommand(player, Nikita));
        simulator.Execute(new RecruitMemberCommand(player, Sofia));
        simulator.AdvanceTo(new DateOnly(2026, 7, 24));

        var outcome = world.MatchdayPlans.Single().Outcome!;
        Assert.Equal((4, 3, 1), (outcome.EligibleRoster, outcome.Attendance, outcome.LeftBehind.Count));
    }

    [Theory]
    [InlineData(MatchdayPlanCatalog.HomeBanner, "banner was not raised", "raised its prepared banner")]
    [InlineData(MatchdayPlanCatalog.AwayRail, "booking went unused", "travelled to")]
    public void Plan_with_no_eligible_members_on_matchday_records_a_truthful_outcome_without_second_debit_or_refund(
        string optionId, string expectedPhrase, string forbiddenPhrase)
    {
        var option = MatchdayPlanCatalog.Find(optionId)!;
        var fixtureId = option.Venue == MatchdayVenue.Home ? HomeFixture : AwayFixture;
        var world = CampaignFactory.CreateNewCampaign();
        var planFree = CampaignFactory.CreateNewCampaign(); // same roster changes, no plan: isolates the plan's cash effect
        var player = world.SelectedOrganizationId!.Value;
        var simulator = new CampaignSimulator(world);
        var planFreeSimulator = new CampaignSimulator(planFree);
        var preview = simulator.PreviewMatchdayOptions(player, fixtureId).Single(item => item.Option.Id == optionId);
        Assert.Null(preview.UnavailableReason);
        Assert.True(preview.ProjectedAttendance > 0);

        var plan = simulator.ConfirmMatchdayPlan(player, fixtureId, optionId);
        foreach (var member in world.Organizations[player].Members.Keys.OrderBy(id => id.Value).ToList())
        {
            simulator.Execute(new ChangeMembershipStatusCommand(player, member, MembershipStatus.InactiveMember));
            planFreeSimulator.Execute(new ChangeMembershipStatusCommand(player, member, MembershipStatus.InactiveMember));
        }

        var matchday = world.Fixtures.Single(fixture => fixture.Id == fixtureId).Date;
        simulator.AdvanceTo(matchday);
        planFreeSimulator.AdvanceTo(matchday);

        var outcome = Assert.IsType<MatchdayOutcome>(world.MatchdayPlans.Single().Outcome);
        Assert.Equal((matchday, 0, 0), (outcome.ResolvedOn, outcome.EligibleRoster, outcome.Attendance));
        Assert.Empty(outcome.Attendees);
        Assert.Empty(outcome.LeftBehind);
        var history = world.History.Single(item => item.Id == outcome.HistoryId);
        Assert.Equal("MatchdayOutcome", history.Type);
        Assert.Contains(expectedPhrase, history.Description, StringComparison.Ordinal);
        Assert.DoesNotContain(forbiddenPhrase, history.Description, StringComparison.Ordinal);
        Assert.DoesNotContain(world.Memories, memory => memory.HistoricalEventId == outcome.HistoryId);

        // Paid on confirmation, exactly once: no second debit and no refund when nobody turns up.
        var payment = Assert.Single(world.Transactions, item => item.Category == CampaignSimulator.LedgerCategory(option.Venue));
        Assert.Equal((plan.TransactionId, -option.Cost), (payment.Id, payment.Amount));
        Assert.Equal(planFree.Transactions.Count + 1, world.Transactions.Count);
        Assert.Equal(planFree.Organizations[player].Cash - option.Cost, world.Organizations[player].Cash);
    }

    [Fact]
    public void Invalid_plans_are_rejected_before_any_mutation()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var other = world.Organizations.Keys.Single(id => id != player);
        var outsiderHome = new FootballClub(new ClubId(Guid.Parse("10000000-0000-0000-0000-0000000000a1")), "Fictional Outsiders", "Test City");
        var outsiderAway = new FootballClub(new ClubId(Guid.Parse("10000000-0000-0000-0000-0000000000a2")), "Fictional Visitors", "Test City");
        world.Clubs[outsiderHome.Id] = outsiderHome;
        world.Clubs[outsiderAway.Id] = outsiderAway;
        var unrelatedFixture = new Fixture(new FixtureId(Guid.Parse("40000000-0000-0000-0000-0000000000a1")),
            outsiderHome.Id, outsiderAway.Id, new DateOnly(2026, 7, 20));
        world.Fixtures.Add(unrelatedFixture);
        var simulator = new CampaignSimulator(world);
        Assert.DoesNotContain(simulator.UpcomingMatchdays(player), fixture => fixture.Id == unrelatedFixture.Id);

        AssertRejected<InvalidOperationException>(world, () => simulator.ConfirmMatchdayPlan(player, HomeFixture, MatchdayPlanCatalog.AwayRail));
        AssertRejected<InvalidOperationException>(world, () => simulator.ConfirmMatchdayPlan(player, AwayFixture, MatchdayPlanCatalog.HomeBanner));
        AssertRejected<InvalidOperationException>(world, () => simulator.ConfirmMatchdayPlan(player, unrelatedFixture.Id, MatchdayPlanCatalog.AwayRail));
        AssertRejected<InvalidOperationException>(world, () => simulator.ConfirmMatchdayPlan(other, AwayFixture, MatchdayPlanCatalog.AwayRail));
        AssertRejected<ArgumentException>(world, () => simulator.ConfirmMatchdayPlan(player, AwayFixture, "away-balloon"));
        AssertRejected<ArgumentException>(world, () => simulator.ConfirmMatchdayPlan(player, AwayFixture, " "));
        AssertRejected<KeyNotFoundException>(world, () => simulator.ConfirmMatchdayPlan(player, new FixtureId(Guid.NewGuid()), MatchdayPlanCatalog.AwayRail));
        AssertRejected<KeyNotFoundException>(world, () => simulator.ConfirmMatchdayPlan(new OrganizationId(Guid.NewGuid()), AwayFixture, MatchdayPlanCatalog.AwayRail));
        Assert.NotNull(simulator.MatchdayPlanUnavailableReason(other, AwayFixture, MatchdayPlanCatalog.AwayRail));

        // Insufficient funds: the charter costs more than the remaining balance.
        simulator.Spend(player, 800m, "Fictional unrelated expense");
        Assert.NotNull(simulator.MatchdayPlanUnavailableReason(player, AwayFixture, MatchdayPlanCatalog.AwayCharter));
        AssertRejected<InvalidOperationException>(world, () => simulator.ConfirmMatchdayPlan(player, AwayFixture, MatchdayPlanCatalog.AwayCharter));
        Assert.Null(simulator.MatchdayPlanUnavailableReason(player, AwayFixture, MatchdayPlanCatalog.AwayRail));

        // Duplicate: only one plan per organization and fixture; the second attempt does not debit again.
        simulator.ConfirmMatchdayPlan(player, AwayFixture, MatchdayPlanCatalog.AwayRail);
        Assert.Equal(110m, world.Organizations[player].Cash);
        AssertRejected<InvalidOperationException>(world, () => simulator.ConfirmMatchdayPlan(player, AwayFixture, MatchdayPlanCatalog.AwayRail));
        AssertRejected<InvalidOperationException>(world, () => simulator.Execute(new ConfirmMatchdayPlanCommand(player, AwayFixture, MatchdayPlanCatalog.AwayCharter)));
        Assert.Single(world.MatchdayPlans);

        // Date: once matchday has arrived (and the fixture is resolved) a plan can no longer be confirmed.
        simulator.AdvanceTo(new DateOnly(2026, 7, 10));
        Assert.DoesNotContain(simulator.UpcomingMatchdays(player), fixture => fixture.Id == HomeFixture);
        AssertRejected<InvalidOperationException>(world, () => simulator.ConfirmMatchdayPlan(player, HomeFixture, MatchdayPlanCatalog.HomeBanner));
    }

    [Fact]
    public void Plans_do_not_change_fixture_scores_or_plan_free_progression()
    {
        var planFree = CampaignFactory.CreateNewCampaign();
        var planned = CampaignFactory.CreateNewCampaign();
        var player = planned.SelectedOrganizationId!.Value;
        var plannedSimulator = new CampaignSimulator(planned);
        plannedSimulator.ConfirmMatchdayPlan(player, HomeFixture, MatchdayPlanCatalog.HomeBanner);
        plannedSimulator.ConfirmMatchdayPlan(player, AwayFixture, MatchdayPlanCatalog.AwayCharter);

        var target = new DateOnly(2026, 9, 1);
        new CampaignSimulator(planFree).AdvanceTo(target);
        plannedSimulator.AdvanceTo(target);

        Assert.Equal(planFree.Fixtures, planned.Fixtures);
        Assert.Empty(planFree.MatchdayPlans);
        Assert.DoesNotContain(planFree.History, item => item.Type is "MatchdayPlanConfirmed" or "MatchdayOutcome");
        Assert.All(planned.MatchdayPlans, plan => Assert.NotNull(plan.Outcome));
        Assert.Equal(planFree.Organizations[player].Cash - 360m, planned.Organizations[player].Cash);
        Assert.Equal(planFree.Organizations[player].LeaderId, planned.Organizations[player].LeaderId);
        Assert.Equal(planFree.Organizations[player].LeadershipConfidence, planned.Organizations[player].LeadershipConfidence);
        Assert.Equal(planFree.TriggeredEvents.Select(item => (item.DefinitionId, item.OrganizationId, item.TriggeredOn, item.SelectedChoiceId, item.ResolvedOn)),
            planned.TriggeredEvents.Select(item => (item.DefinitionId, item.OrganizationId, item.TriggeredOn, item.SelectedChoiceId, item.ResolvedOn)));
    }

    [Fact]
    public void Pilot_catalog_values_are_fictional_and_distinct()
    {
        var rail = MatchdayPlanCatalog.Find(MatchdayPlanCatalog.AwayRail)!;
        var charter = MatchdayPlanCatalog.Find(MatchdayPlanCatalog.AwayCharter)!;
        Assert.All(MatchdayPlanCatalog.PilotOptions, option =>
        {
            Assert.Equal(DataProvenance.Fictional, option.Provenance);
            Assert.True(option.Cost > 0);
            Assert.True(option.Capacity is null or > 0);
        });
        Assert.True(rail.Cost < charter.Cost);
        Assert.True(rail.Capacity < charter.Capacity);
        Assert.Equal(MatchdayPlanCatalog.PilotOptions.Count, MatchdayPlanCatalog.PilotOptions.Select(option => option.Id).Distinct().Count());
    }

    private static FixtureId PilotFixture(int number) => new(Guid.Parse($"40000000-0000-0000-0000-{number:x12}"));

    private static WorldState CreatePilotWithRecruits(out CampaignSimulator simulator, out OrganizationId player)
    {
        var world = CampaignFactory.CreateNewCampaign();
        player = world.SelectedOrganizationId!.Value;
        simulator = new CampaignSimulator(world);
        simulator.Execute(new RecruitMemberCommand(player, Nikita));
        simulator.Execute(new RecruitMemberCommand(player, Sofia));
        return world;
    }

    private static void AssertRejected<TException>(WorldState world, Action action) where TException : Exception
    {
        var before = Fingerprint(world);
        Assert.ThrowsAny<TException>(action);
        Assert.Equal(before, Fingerprint(world));
    }

    private static string Fingerprint(WorldState world) =>
        string.Join("|", world.Organizations.OrderBy(pair => pair.Key.Value).Select(pair => $"{pair.Key.Value}:{pair.Value.Cash}"))
        + $"|tx={world.Transactions.Count}|history={world.History.Count}|memories={world.Memories.Count}"
        + $"|plans={world.MatchdayPlans.Count}|sequence={world.IdentifierSequence}";
}
