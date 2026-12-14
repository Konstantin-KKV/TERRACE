using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public class MatchdayPlanPersistenceTests
{
    private static readonly FixtureId HomeFixture = new(Guid.Parse("40000000-0000-0000-0000-000000000001"));
    private static readonly FixtureId AwayFixture = new(Guid.Parse("40000000-0000-0000-0000-000000000002"));
    private static readonly CharacterId Nikita = new(Guid.Parse("30000000-0000-0000-0000-000000000005"));
    private static readonly CharacterId Sofia = new(Guid.Parse("30000000-0000-0000-0000-000000000006"));

    [Theory]
    [InlineData(2, true, MatchdayPlanCatalog.AwayRail)]
    [InlineData(1, false, MatchdayPlanCatalog.AwayRail)]
    [InlineData(2, true, CombinedTravel.Domestic)]
    [InlineData(1, false, CombinedTravel.Domestic)]
    public void Cancelling_away_travel_keeps_the_receipt_and_only_refunds_before_the_deadline(int notice, bool refundable, string option)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var simulator = new CampaignSimulator(world);
        var fixture = world.Fixtures.Single(item => item.Id == AwayFixture);
        if (option == CombinedTravel.Domestic)
        {
            var group = world.Organizations[player];
            for (var i = 0; i < 8; i++)
            {
                var member = new CharacterId(Guid.NewGuid());
                world.Characters.Add(member, new Character(member, $"Traveller {i}", new DateOnly(1992, 1, 1), group.ClubId));
                group.Members[member] = MembershipStatus.RegularMember;
            }
        }
        var booking = simulator.ConfirmMatchdayPlan(player, AwayFixture, option);
        simulator.AdvanceTo(fixture.Date.AddDays(-notice));
        var refund = refundable ? booking.Cost / 2m : 0m;
        var balance = world.Organizations[player].Cash;
        var sequence = world.IdentifierSequence;
        var preview = simulator.PreviewAwayTravelCancellation(player, AwayFixture);
        Assert.Null(preview.UnavailableReason);
        Assert.Equal(refund, preview.Refund);
        Assert.Equal(balance + refund, preview.BalanceAfter);
        Assert.Equal(sequence, world.IdentifierSequence);

        var cancelled = simulator.CancelAwayTravel(player, AwayFixture);
        var cancellation = Assert.IsType<MatchdayPlanCancellation>(cancelled.Cancellation);
        Assert.Equal(balance + refund, world.Organizations[player].Cash);
        Assert.Equal(refund, cancellation.Refund);
        Assert.Equal(refundable, cancellation.RefundTransactionId.HasValue);
        Assert.Equal(-booking.Cost, Assert.Single(world.Transactions, item => item.Id == booking.TransactionId).Amount);
        Assert.Null(simulator.MatchdayPlanFor(player, AwayFixture));
        Assert.Equal(cancelled, simulator.CancelledMatchdayPlanFor(player, AwayFixture));
        Assert.Throws<InvalidOperationException>(() => simulator.ConfirmMatchdayPlan(player, AwayFixture, MatchdayPlanCatalog.AwayRail));
        sequence = world.IdentifierSequence;
        Assert.Throws<InvalidOperationException>(() => simulator.CancelAwayTravel(player, AwayFixture));
        Assert.Equal(sequence, world.IdentifierSequence);

        var directory = Directory.CreateTempSubdirectory("terrace-cancelled-trip-");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var resumed = new CampaignSimulator(loaded);
            resumed.AdvanceTo(fixture.Date);
            Assert.Equal(cancelled, resumed.CancelledMatchdayPlanFor(player, AwayFixture));
            Assert.DoesNotContain(loaded.History, item => item.Type == "MatchdayOutcome" && item.RelatedEntityIds.Contains(booking.Id.Value));
            store.Save(loaded, path);
            var snapshot = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(23, snapshot["FormatVersion"]!.GetValue<int>());
            if (option == CombinedTravel.Domestic)
            {
                var contract = snapshot["MatchdayPlans"]![0]!;
                // 23 is a real allocation but is not the one paid for on this receipt.
                foreach (var seats in new[] { -1, 10, 23, int.MaxValue })
                {
                    contract["Capacity"] = seats;
                    File.WriteAllText(path, snapshot.ToJsonString());
                    Assert.Throws<InvalidDataException>(() => store.Load(path));
                }
                contract["Capacity"] = booking.Capacity!.Value;
                contract["Cost"] = booking.Cost + 1m;
                File.WriteAllText(path, snapshot.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
                contract["Cost"] = booking.Cost;
            }
            snapshot["FormatVersion"] = 22;
            File.WriteAllText(path, snapshot.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            snapshot["FormatVersion"] = 23;
            snapshot["MatchdayPlans"]![0]!["Cancellation"]!["Refund"] = refund + 1m;
            File.WriteAllText(path, snapshot.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void Completed_and_pending_plans_survive_save_load_and_continue_deterministically()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        var simulator = new CampaignSimulator(world);
        simulator.Execute(new RecruitMemberCommand(player, Nikita));
        simulator.Execute(new RecruitMemberCommand(player, Sofia));
        simulator.Execute(new ConfirmMatchdayPlanCommand(player, HomeFixture, MatchdayPlanCatalog.HomeBanner));
        simulator.Execute(new ConfirmMatchdayPlanCommand(player, AwayFixture, MatchdayPlanCatalog.AwayRail));
        simulator.AdvanceTo(new DateOnly(2026, 7, 12));
        Assert.NotNull(simulator.MatchdayPlanFor(player, HomeFixture)!.Outcome);
        Assert.Null(simulator.MatchdayPlanFor(player, AwayFixture)!.Outcome);

        var path = Path.Combine(Path.GetTempPath(), $"terrace-matchday-{Guid.NewGuid():N}.json");
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            Assert.Equal(JsonCampaignStore.StandardFormatVersion, JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!.GetValue<int>());
            var loaded = store.Load(path);
            var loadedSimulator = new CampaignSimulator(loaded);

            Assert.Equal(DescribePlans(world), DescribePlans(loaded));
            Assert.Equal(world.IdentifierSequence, loaded.IdentifierSequence);
            Assert.Equal(world.Organizations[player].Cash, loaded.Organizations[player].Cash);
            // A duplicate is still rejected after reload, and nothing is debited again.
            Assert.NotNull(loadedSimulator.MatchdayPlanUnavailableReason(player, AwayFixture, MatchdayPlanCatalog.AwayCharter));

            var target = new DateOnly(2026, 8, 15);
            simulator.AdvanceTo(target);
            loadedSimulator.AdvanceTo(target);

            Assert.Equal(DescribePlans(world), DescribePlans(loaded));
            var away = loaded.MatchdayPlans.Single(plan => plan.FixtureId == AwayFixture).Outcome!;
            Assert.Equal((4, 3, 1), (away.EligibleRoster, away.Attendance, away.LeftBehind.Count));
            Assert.Contains(loaded.History, item => item.Id == away.HistoryId && item.Type == "MatchdayOutcome");
            Assert.Equal(world.History.Select(item => item.Id), loaded.History.Select(item => item.Id));
            Assert.Equal(world.Transactions, loaded.Transactions);
            Assert.Equal(world.Memories, loaded.Memories);
            Assert.Equal(world.Relationships, loaded.Relationships);
            Assert.Equal(world.Fixtures, loaded.Fixtures);
            Assert.Equal(world.Organizations[player].Cash, loaded.Organizations[player].Cash);
            Assert.Equal(world.IdentifierSequence, loaded.IdentifierSequence);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Version_two_save_without_matchday_plans_loads_and_can_start_planning()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        new CampaignSimulator(world).AdvanceTo(new DateOnly(2026, 7, 3));

        var path = Path.Combine(Path.GetTempPath(), $"terrace-v2-{Guid.NewGuid():N}.json");
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var snapshot = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            Assert.NotNull(snapshot["MatchdayPlans"]);
            LegacySaveShape.Downgrade(snapshot, 2);
            Assert.Null(snapshot["MatchdayPlans"]);
            File.WriteAllText(path, snapshot.ToJsonString());

            var loaded = store.Load(path);
            Assert.Empty(loaded.MatchdayPlans);
            Assert.Empty(loaded.Seasons);
            Assert.Equal(new[] { HomeFixture, AwayFixture }, loaded.Fixtures.Select(fixture => fixture.Id));
            Assert.Equal(world.History.Select(item => item.Id), loaded.History.Select(item => item.Id));
            Assert.Equal(world.Organizations[player].Cash, loaded.Organizations[player].Cash);
            Assert.Equal(world.IdentifierSequence, loaded.IdentifierSequence);

            var simulator = new CampaignSimulator(loaded);
            simulator.ConfirmMatchdayPlan(player, AwayFixture, MatchdayPlanCatalog.AwayCharter);
            simulator.AdvanceTo(new DateOnly(2026, 7, 24));
            Assert.NotNull(Assert.Single(loaded.MatchdayPlans).Outcome);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Plan_referring_to_a_missing_fixture_or_unknown_format_is_rejected()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var player = world.SelectedOrganizationId!.Value;
        new CampaignSimulator(world).ConfirmMatchdayPlan(player, AwayFixture, MatchdayPlanCatalog.AwayRail);

        var path = Path.Combine(Path.GetTempPath(), $"terrace-matchday-invalid-{Guid.NewGuid():N}.json");
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var snapshot = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            snapshot["MatchdayPlans"]![0]!["FixtureId"] = Guid.Parse("40000000-0000-0000-0000-0000000000ff").ToString();
            File.WriteAllText(path, snapshot.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));

            store.Save(world, path);
            snapshot = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            snapshot["FormatVersion"] = JsonCampaignStore.CurrentFormatVersion + 1;
            File.WriteAllText(path, snapshot.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Autonomous_booking_survives_reload_without_a_second_debit()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world, autonomousMatchdayPlanning: true);
        simulator.AdvanceTo(new DateOnly(2026, 7, 9));
        var pending = Assert.Single(world.MatchdayPlans);
        var path = Path.Combine(Path.GetTempPath(), $"terrace-npc-matchday-{Guid.NewGuid():N}.json");
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var continued = new CampaignSimulator(loaded, autonomousMatchdayPlanning: true);
            simulator.AdvanceTo(new DateOnly(2026, 7, 10));
            continued.AdvanceTo(new DateOnly(2026, 7, 10));
            Assert.Equal(DescribePlans(world), DescribePlans(loaded));
            Assert.Equal(world.Transactions, loaded.Transactions);
            Assert.Equal(pending.TransactionId, Assert.Single(loaded.Transactions).Id);
            Assert.Equal(world.Organizations[pending.OrganizationId].Cash, loaded.Organizations[pending.OrganizationId].Cash);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static IEnumerable<string> DescribePlans(WorldState world) =>
        world.MatchdayPlans.Select(plan =>
            $"{plan.Id.Value}|{plan.OrganizationId.Value}|{plan.FixtureId.Value}|{plan.OptionId}|{plan.Venue}|{plan.Cost}|{plan.Capacity}|"
            + $"{plan.ConfirmedOn}|{plan.TransactionId}|{plan.ConfirmationHistoryId.Value}|"
            + (plan.Outcome is not { } outcome
                ? "pending"
                : $"{outcome.ResolvedOn}|{outcome.EligibleRoster}|{string.Join(",", outcome.Attendees)}|"
                  + $"{string.Join(",", outcome.LeftBehind)}|{outcome.HistoryId.Value}"));
}
