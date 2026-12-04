using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class HeadquartersPersistenceTests
{
    [Fact]
    public void Rental_adds_real_capacity_and_culture_impact_and_recurs_once_after_reload()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var observer = world.Organizations.Keys.First(id => id != group);
        var game = CampaignSimulator.ForLivePilot(world);
        var initial = world.Organizations[group].Cash;
        var openingDay = world.CurrentDate;
        var eventDay = openingDay.AddDays(3);
        var prior = game.PreviewCommunityEvent(group, CommunityEventKind.Culture, CommunityEventScale.Local, eventDay);
        var receipt = game.RentHeadquartersRoom(group);
        Assert.Equal(2, receipt.Charges.Count);
        Assert.Equal(initial - 135m, world.Organizations[group].Cash);
        Assert.Equal(30, game.IndoorEventCapacity(group, eventDay).Capacity);
        var offered = game.PreviewCommunityEvent(group, CommunityEventKind.Culture, CommunityEventScale.Local, eventDay);
        Assert.Equal(prior.EstimatedImpact + 3, offered.EstimatedImpact);
        var scheduled = game.ScheduleCommunityEvent(group, CommunityEventKind.Culture, CommunityEventScale.Local, eventDay, null);
        Assert.False(game.PreviewHeadquarters(group).CanReturn);
        Assert.DoesNotContain(game.VisibleHistory(observer), item => item.Id == receipt.Decision.HistoryId);

        var directory = Directory.CreateTempSubdirectory("terrace-hq");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            world = store.Load(path);
            game = CampaignSimulator.ForLivePilot(world);
            game.AdvanceTo(openingDay.AddDays(7));
            Assert.Equal(3, world.HeadquartersCharges.Count);
            Assert.Equal(15m, world.HeadquartersCharges[^1].Amount);
            Assert.False(game.SettleHeadquartersUpkeep(group, world.CurrentDate).ChangedAnything);
            Assert.Equal(offered.EstimatedImpact, Assert.Single(world.CommunityEvents, item => item.Id == scheduled.Id).Outcome!.Impact);
            Assert.Equal(receipt.Decision.Id, world.HeadquartersTenancyOn(group, world.CurrentDate)!.Id);
            game.AdvanceTo(openingDay.AddDays(28));
            var beforeRefund = world.Organizations[group].Cash;
            var returned = game.ReturnToInformalPremises(group);
            Assert.Equal(HeadquartersDecisionKind.ReturnToInformal, returned.Decision.Kind);
            Assert.Equal(beforeRefund + 120m, world.Organizations[group].Cash);
            store.Save(world, path);
            Assert.Equal(HeadquartersPremisesKind.Informal, store.Load(path).HeadquartersPremisesOn(group, world.CurrentDate));
            var snapshot = JsonNode.Parse(File.ReadAllText(path))!;
            snapshot["HeadquartersCharges"]![0]!["Amount"] = 121m;
            File.WriteAllText(path, snapshot.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void Insufficient_cash_at_the_weekly_due_date_ends_rental_without_debt_or_refund()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        var group = world.SelectedOrganizationId!.Value;
        world.Organizations[group] = world.Organizations[group] with { Cash = 135m };
        var game = CampaignSimulator.ForLivePilot(world);
        var move = game.RentHeadquartersRoom(group);
        var due = world.CurrentDate.AddDays(7);
        var sequence = world.IdentifierSequence;
        Assert.Equal(new HeadquartersOperatingStatus(HeadquartersSituation.AtRisk, due, move.Decision.HistoryId),
            game.InspectHeadquartersOperations(group));
        Assert.Equal(sequence, world.IdentifierSequence);
        var other = world.Organizations.Keys.First(id => id != group);
        Assert.Equal(HeadquartersSituation.Normal, game.InspectHeadquartersOperations(other).Situation);
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        Assert.Equal(HeadquartersDecisionKind.RoomLostForArrears, world.HeadquartersDecisions[^1].Kind);
        Assert.Equal(HeadquartersPremisesKind.Informal, world.HeadquartersPremisesOn(group, world.CurrentDate));
        Assert.Equal(0m, world.Organizations[group].Cash);
        Assert.Equal(move.Charges, world.HeadquartersCharges);
        Assert.NotEmpty(game.VisibleHistory(group).Where(item => item.Type == HeadquartersCatalog.RoomLostHistoryType));
        Assert.Equal(new HeadquartersOperatingStatus(HeadquartersSituation.Inactive, due, world.HeadquartersDecisions[^1].HistoryId),
            game.InspectHeadquartersOperations(group));
        game.AdvanceTo(due.AddDays(8));
        Assert.NotEqual(HeadquartersSituation.Inactive, game.InspectHeadquartersOperations(group).Situation);
    }
}
