using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class AutonomousCommunityPersistenceTests
{
    [Fact]
    public void The_NPC_season_gathering_pays_once_and_the_result_becomes_a_collectible_after_reload()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = CampaignSimulator.ForLivePilot(world);
        var player = world.SelectedOrganizationId!.Value;
        var railway = world.Organizations.Values.Single(item => item.Id != player);
        var completion = new DateOnly(2026, 9, 18);
        simulator.AdvanceTo(completion);
        var eventPlan = Assert.Single(world.CommunityEvents);
        Assert.Equal(railway.Id, eventPlan.OrganizationId);
        Assert.Equal(completion, eventPlan.ScheduledOn);
        Assert.Null(eventPlan.Outcome);
        Assert.Null(eventPlan.FundId);
        var payment = Assert.Single(world.Transactions, item => item.Id == eventPlan.TransactionId);
        Assert.Equal(-eventPlan.Cost, payment.Amount);
        Assert.Equal(railway.Id.Value.ToString(), payment.Source);

        var directory = Directory.CreateTempSubdirectory("terrace-community-reload-");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var reloaded = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(reloaded);
            resumed.AdvanceTo(eventPlan.EventDate);
            var completed = Assert.Single(reloaded.CommunityEvents);
            Assert.Equal(eventPlan.Id, completed.Id);
            Assert.Equal(CommunityEventResult.Completed, completed.Outcome!.Result);
            Assert.Single(reloaded.Transactions, item => item.Id == eventPlan.TransactionId);
            var collectible = Assert.Single(reloaded.Collectibles);
            Assert.Equal(completed.Outcome.CollectibleId, collectible.Id);
            Assert.Equal(eventPlan.Id, collectible.SourceEventId);
            Assert.Equal(railway.Id, collectible.OwnerId);
            Assert.Null(resumed.HistoryTextFor(eventPlan.SchedulingHistoryId, player));

            resumed.AdvanceTo(new DateOnly(2031, 1, 1));
            Assert.True(reloaded.CommunityEvents.Count >= 2);
            Assert.All(reloaded.CommunityEvents, item => Assert.Equal(railway.Id, item.OrganizationId));
            Assert.Single(reloaded.CommunityEvents, item => item.Outcome?.TraditionHistoryId is not null);
            store.Save(reloaded, path);
            Assert.Equal(reloaded.Collectibles.Count, store.Load(path).Collectibles.Count);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
