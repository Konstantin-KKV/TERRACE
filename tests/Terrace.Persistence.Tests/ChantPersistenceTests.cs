using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class ChantPersistenceTests
{
    private static readonly OrganizationId NorthStand = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly FixtureId Home = new(Guid.Parse("40000000-0000-0000-0000-000000000001"));
    private static readonly FixtureId Away = new(Guid.Parse("40000000-0000-0000-0000-000000000002"));

    [Fact]
    public void Rehearsals_charge_once_and_repeated_attendance_establishes_a_tradition_after_reload()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        Assert.Throws<InvalidOperationException>(() => simulator.PrepareChant(NorthStand, Home, ChantCatalog.NorthBankPulse));
        simulator.ConfirmMatchdayPlan(NorthStand, Home, MatchdayPlanCatalog.HomeBanner);
        simulator.ConfirmMatchdayPlan(NorthStand, Away, MatchdayPlanCatalog.AwayRail);
        var first = simulator.PrepareChant(NorthStand, Home, ChantCatalog.NorthBankPulse);
        var second = simulator.PrepareChant(NorthStand, Away, ChantCatalog.NorthBankPulse);
        Assert.Equal(790m, world.Organizations[NorthStand].Cash);
        var before = (world.IdentifierSequence, world.History.Count, world.Transactions.Count);
        Assert.Equal(AwayTravelCancellationBlock.RehearsalBooked, simulator.PreviewAwayTravelCancellation(NorthStand, Away).Block);
        Assert.Throws<InvalidOperationException>(() => simulator.CancelAwayTravel(NorthStand, Away));
        Assert.Throws<InvalidOperationException>(() => simulator.PrepareChant(NorthStand, Home, ChantCatalog.TwoEndsEcho));
        Assert.Equal(before, (world.IdentifierSequence, world.History.Count, world.Transactions.Count));

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            simulator.AdvanceTo(new DateOnly(2026, 7, 10));
            store.Save(world, path);
            var loaded = store.Load(path);
            var resumed = new CampaignSimulator(loaded);
            Assert.Empty(resumed.ChantTraditionsOf(NorthStand));
            Assert.Equal(ChantPerformance.Coordinated, loaded.ChantPlans.Single(plan => plan.Id == first.Id).Outcome!.Performance);
            Assert.Null(loaded.ChantPlans.Single(plan => plan.Id == second.Id).Outcome);
            resumed.AdvanceTo(new DateOnly(2026, 7, 24));
            var tradition = Assert.Single(resumed.ChantTraditionsOf(NorthStand));
            Assert.Equal(2, tradition.CoordinatedPerformances);
            var records = resumed.ChantsOf(NorthStand);
            Assert.Equal(new[] { 64, 42 }, records.Select(plan => plan.Outcome!.CrowdIntensity));
            Assert.Equal(790m, loaded.Organizations[NorthStand].Cash);
            Assert.Equal(2, loaded.Transactions.Count(item => item.Category == ChantCatalog.LedgerCategory));
            var nextDate = new DateOnly(2026, 8, 7);
            var nextHome = loaded.Fixtures.Single(fixture => fixture.Date == nextDate
                && fixture.HomeClubId == loaded.Organizations[NorthStand].ClubId).Id;
            resumed.ConfirmMatchdayPlan(NorthStand, nextHome, MatchdayPlanCatalog.HomeBanner);
            Assert.Equal(1, resumed.PreviewChant(NorthStand, nextHome, ChantCatalog.NorthBankPulse).RequiredVoices);
            Assert.Equal(4, resumed.PreviewChant(NorthStand, nextHome, ChantCatalog.TwoEndsEcho).RequiredVoices);
            resumed.PrepareChant(NorthStand, nextHome, ChantCatalog.TwoEndsEcho);
            resumed.AdvanceTo(nextDate);
            Assert.Equal(ChantPerformance.Fragmented, resumed.ChantsOf(NorthStand)[2].Outcome!.Performance);
            store.Save(loaded, path);
            Assert.Single(new CampaignSimulator(store.Load(path)).ChantTraditionsOf(NorthStand));
        });
    }

    [Fact]
    public void Version_nine_keeps_attendance_without_inventing_a_performance()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.ConfirmMatchdayPlan(NorthStand, Home, MatchdayPlanCatalog.HomeBanner);
        simulator.AdvanceTo(new DateOnly(2026, 7, 10));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            LegacySaveShape.Downgrade(json, 9);
            File.WriteAllText(path, json.ToJsonString());
            var loaded = store.Load(path);
            Assert.Empty(loaded.ChantPlans);
            Assert.Equal(2, loaded.PassportStamps.Count);
            Assert.Equal(world.IdentifierSequence, loaded.IdentifierSequence);
        });
    }

    [Fact]
    public void A_save_linking_a_rehearsal_to_cancelled_away_travel_is_rejected()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.ConfirmMatchdayPlan(NorthStand, Away, MatchdayPlanCatalog.AwayRail);
        var chant = simulator.PrepareChant(NorthStand, Away, ChantCatalog.NorthBankPulse);
        world.ChantPlans.Remove(chant);
        simulator.CancelAwayTravel(NorthStand, Away);
        world.ChantPlans.Add(chant);

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var error = Assert.Throws<InvalidDataException>(() => store.Load(path));
            Assert.Contains("cannot refer to cancelled away travel", error.Message, StringComparison.Ordinal);
        });
    }

    private static void WithSave(Action<string> action)
    {
        var directory = Directory.CreateTempSubdirectory("terrace-chants-");
        try
        {
            action(Path.Combine(directory.FullName, "campaign.json"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
