using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class HeadquartersPersistenceTests
{
    [Fact]
    public void The_cultural_centre_requires_its_own_fitted_tenancy_exhibition_and_two_successful_evenings()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var game = CampaignSimulator.ForLivePilot(world);
        DateOnly BookEvening()
        {
            var day = Enumerable.Range(2, 20).Select(days => world.CurrentDate.AddDays(days)).First(candidate =>
                game.PreviewCommunityEvent(group, CommunityEventKind.Culture, CommunityEventScale.Local, candidate)
                    .Funding.Single(fund => fund.FundId is null).UnavailableReason is null);
            game.ScheduleCommunityEvent(group, CommunityEventKind.Culture, CommunityEventScale.Local, day, null);
            return day;
        }

        var temporary = BookEvening();
        Assert.Null(game.InspectRoomProgramme(group).TemporaryMeeting);
        game.AdvanceTo(temporary);
        Assert.Equal(temporary, game.InspectRoomProgramme(group).TemporaryMeeting!.EventDate);
        game.AdvanceTo(temporary.AddDays(1));
        Assert.Null(game.InspectRoomProgramme(group).TemporaryMeeting);

        var lease = game.RentHeadquartersRoom(group);
        var work = game.FitOutHeadquartersRoom(group);
        var openingObject = game.CollectiblesOf(group).First();
        game.OpenMuseumExhibition(group, new[] { openingObject.Id.Value });
        game.AdvanceTo(BookEvening());
        Assert.False(game.InspectRoomProgramme(group).IsCulturalCentre);
        game.AdvanceTo(BookEvening());
        if (world.CurrentDate < work.Project.ReadyOn) game.AdvanceTo(work.Project.ReadyOn);
        var earned = game.InspectRoomProgramme(group);
        Assert.Equal((true, 1, 2), (earned.IsCulturalCentre, earned.Exhibitions, earned.CompletedEvenings));

        var directory = Directory.CreateTempSubdirectory("terrace-centre");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            world = store.Load(path);
            game = CampaignSimulator.ForLivePilot(world);
            Assert.Equal(earned, game.InspectRoomProgramme(group));
            game.AdvanceTo(lease.Decision.EffectiveOn.AddDays(28));
            game.ReturnToInformalPremises(group);
            Assert.False(game.InspectRoomProgramme(group).IsCulturalCentre);
            Assert.Equal(0, game.InspectRoomProgramme(group).CompletedEvenings);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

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

    [Fact]
    public void Fit_out_is_refused_without_a_room_or_the_cash_or_twice_and_changes_nothing()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var observer = world.Organizations.Keys.First(id => id != group);
        var game = CampaignSimulator.ForLivePilot(world);
        var today = world.CurrentDate;
        world.Organizations[group] = world.Organizations[group] with { Cash = 500m };

        // No rented room: nothing to fit out, however much cash there is.
        var before = Footprint(world, group);
        Assert.Equal(HeadquartersFitOutBlock.NoRentedRoom, game.PreviewHeadquartersFitOut(group).Block);
        Assert.Throws<InvalidOperationException>(() => game.FitOutHeadquartersRoom(group));
        Assert.Equal(before, Footprint(world, group));

        var lease = game.RentHeadquartersRoom(group);
        var directory = Directory.CreateTempSubdirectory("terrace-hq-fit-out-refused");
        try
        {
            // A lease without an improvement keeps the format it always had.
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            Assert.Equal(19, JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!.GetValue<int>());
            Assert.Empty(store.Load(path).HeadquartersImprovements);
        }
        finally
        {
            directory.Delete(recursive: true);
        }

        // One hundredth short of the cost, and an organization the player does not run.
        world.Organizations[group] = world.Organizations[group] with { Cash = 89.99m };
        before = Footprint(world, group);
        var unaffordable = game.PreviewHeadquartersFitOut(group);
        Assert.Equal(HeadquartersFitOutBlock.InsufficientCash, unaffordable.Block);
        Assert.False(unaffordable.CanFitOut);
        Assert.Equal(90m, unaffordable.Cost);
        Assert.Throws<InvalidOperationException>(() => game.FitOutHeadquartersRoom(group));
        Assert.Equal(HeadquartersFitOutBlock.NotSelected, game.PreviewHeadquartersFitOut(observer).Block);
        Assert.Throws<InvalidOperationException>(() => game.FitOutHeadquartersRoom(observer));
        Assert.Equal(before, Footprint(world, group));

        // Exactly the cost is enough, and is paid once from ordinary cash.
        world.Organizations[group] = world.Organizations[group] with { Cash = 90m };
        var offer = game.PreviewHeadquartersFitOut(group);
        Assert.True(offer.CanFitOut);
        Assert.Null(offer.Project);
        Assert.Equal(0m, offer.CashAfter);
        Assert.Equal(7, offer.WorkDays);
        Assert.Equal(today.AddDays(7), offer.ReadyOn);
        Assert.Equal(30, offer.IndoorCapacity);
        Assert.Equal(42, offer.IndoorCapacityWhenReady);
        Assert.Equal(before, Footprint(world, group) with { Cash = 89.99m });

        var ordered = game.FitOutHeadquartersRoom(group, lease.Decision.Id);
        Assert.Equal(0m, world.Organizations[group].Cash);
        Assert.Equal(new HeadquartersImprovement(ordered.Project.Id, group, lease.Decision.Id, HeadquartersImprovementKind.RoomFitOut,
            today, today.AddDays(7), 90m, 12, ordered.Payment.Id, ordered.Project.HistoryId), Assert.Single(world.HeadquartersImprovements));
        Assert.Equal(HeadquartersChargeKind.FitOut, ordered.Payment.Kind);
        Assert.Equal(90m, ordered.Payment.Amount);
        Assert.Equal(today, ordered.Payment.PaidOn);
        Assert.Equal(lease.Decision.Id, ordered.Payment.TenancyId);
        Assert.Equal(ordered.Project.HistoryId, ordered.Payment.HistoryId);
        Assert.Equal(ordered.Payment, world.HeadquartersCharges[^1]);
        var entry = Assert.Single(world.Transactions, item => item.Id == ordered.Payment.TransactionId);
        Assert.Equal(-90m, entry.Amount);
        Assert.Equal(today, entry.Date);
        Assert.Equal(group.Value.ToString(), entry.Source);
        Assert.Equal(HeadquartersCatalog.LedgerCategory, entry.Category);
        var receipt = Assert.Single(game.VisibleHistory(group), item => item.Id == ordered.Project.HistoryId);
        Assert.Equal(HeadquartersCatalog.FitOutStartedHistoryType, receipt.Type);
        Assert.Equal(today, receipt.Date);
        Assert.DoesNotContain(game.VisibleHistory(observer), item => item.Id == ordered.Project.HistoryId);

        // A second project for the same tenancy is refused even when it could be paid for.
        world.Organizations[group] = world.Organizations[group] with { Cash = 500m };
        before = Footprint(world, group);
        var repeated = game.PreviewHeadquartersFitOut(group);
        Assert.Equal(HeadquartersFitOutBlock.WorkUnderWay, repeated.Block);
        Assert.Equal(HeadquartersImprovementStatus.InProgress, repeated.Status);
        Assert.Equal(ordered.Project, repeated.Project);
        Assert.Equal(500m, repeated.CashAfter);
        Assert.Throws<InvalidOperationException>(() => game.FitOutHeadquartersRoom(group));
        Assert.Throws<InvalidOperationException>(() => game.FitOutHeadquartersRoom(group, lease.Decision.Id));
        Assert.Equal(before, Footprint(world, group));
    }

    [Fact]
    public void Fit_out_counts_after_seven_days_survives_reload_and_never_follows_the_group_to_another_room()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var game = CampaignSimulator.ForLivePilot(world);
        var openingDay = world.CurrentDate;
        var ready = openingDay.AddDays(7);
        world.Organizations[group] = world.Organizations[group] with { Cash = 1000m };
        var lease = game.RentHeadquartersRoom(group);
        var originalImpact = game.PreviewCommunityEvent(group, CommunityEventKind.Culture, CommunityEventScale.Local, ready).EstimatedImpact;
        var first = game.FitOutHeadquartersRoom(group);

        Assert.Equal(originalImpact + CampaignSimulator.FitOutStoryBonus,
            game.PreviewCommunityEvent(group, CommunityEventKind.Culture, CommunityEventScale.Local, ready).EstimatedImpact);

        // During the work the room is the group's rented room at its ordinary capacity, and events can be held in it.
        var working = game.IndoorEventCapacity(group, openingDay);
        Assert.Equal(HeadquartersPremisesKind.RentedRoom, working.Premises);
        Assert.Equal(30, working.Capacity);
        Assert.Equal(0, working.ImprovementBonus);
        Assert.Null(working.ImprovementId);
        Assert.Equal(30, game.IndoorEventCapacity(group, ready.AddDays(-1)).Capacity);
        Assert.Equal(30, game.PreviewHeadquarters(group).IndoorCapacity);
        var evening = game.ScheduleCommunityEvent(group, CommunityEventKind.Culture, CommunityEventScale.Local, openingDay.AddDays(3), null);
        Assert.Equal(lease.Decision.Place, evening.Venue);

        // Scheduling for a date after the work period already sees the finished room, from the stored date alone.
        var sequence = world.IdentifierSequence;
        var planned = game.IndoorEventCapacity(group, ready);
        Assert.Equal(42, planned.Capacity);
        Assert.Equal(12, planned.ImprovementBonus);
        Assert.Equal(first.Project.Id, planned.ImprovementId);
        Assert.Equal(lease.Decision.Id, planned.TenancyId);
        Assert.Equal(first.Project, world.HeadquartersImprovementInForceOn(group, ready));
        Assert.Null(world.HeadquartersImprovementInForceOn(group, ready.AddDays(-1)));
        Assert.Equal(sequence, world.IdentifierSequence);

        var directory = Directory.CreateTempSubdirectory("terrace-hq-fit-out");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            Assert.Equal(22, JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!.GetValue<int>());
            world = store.Load(path);
            game = CampaignSimulator.ForLivePilot(world);
            Assert.Equal(first.Project, Assert.Single(world.HeadquartersImprovements));
            Assert.Contains(first.Payment, world.HeadquartersCharges);

            // Time progression: nothing on the day before, the full bonus from the ready date, and no second project.
            game.AdvanceTo(ready.AddDays(-1));
            Assert.Equal(30, game.IndoorEventCapacity(group, world.CurrentDate).Capacity);
            Assert.Equal(HeadquartersImprovementStatus.InProgress, game.PreviewHeadquartersFitOut(group).Status);
            var held = Assert.Single(world.CommunityEvents, item => item.Id == evening.Id);
            Assert.NotNull(held.Outcome);
            Assert.Equal(lease.Decision.Place, held.Venue);
            game.AdvanceTo(ready);
            Assert.Equal(42, game.IndoorEventCapacity(group, world.CurrentDate).Capacity);
            Assert.Equal(42, game.PreviewHeadquarters(group).IndoorCapacity);
            var finished = game.PreviewHeadquartersFitOut(group);
            Assert.Equal(HeadquartersImprovementStatus.Complete, finished.Status);
            Assert.Equal(HeadquartersFitOutBlock.AlreadyFittedOut, finished.Block);
            Assert.Equal(42, finished.IndoorCapacity);
            var before = Footprint(world, group);
            Assert.Throws<InvalidOperationException>(() => game.FitOutHeadquartersRoom(group));
            Assert.Equal(before, Footprint(world, group));

            // Lease end: the deposit comes back, the fit-out does not, and the bonus stops on the day the tenancy ends.
            game.AdvanceTo(openingDay.AddDays(28));
            var returnDay = world.CurrentDate;
            var cash = world.Organizations[group].Cash;
            Assert.Equal(HeadquartersDecisionKind.ReturnToInformal, game.ReturnToInformalPremises(group).Decision.Kind);
            Assert.Equal(cash + 120m, world.Organizations[group].Cash);
            Assert.Equal(12, game.IndoorEventCapacity(group, returnDay).Capacity);
            Assert.Equal(0, game.IndoorEventCapacity(group, returnDay).ImprovementBonus);
            Assert.Equal(42, game.IndoorEventCapacity(group, returnDay.AddDays(-1)).Capacity);
            Assert.Equal(HeadquartersImprovementStatus.EndedWithTenancy, world.HeadquartersImprovementStatusOn(first.Project, returnDay));
            Assert.Equal(first.Project, Assert.Single(game.HeadquartersImprovementsOf(group)));

            // The finished tenancy can no longer be fitted out, by name or by default.
            before = Footprint(world, group);
            Assert.Equal(HeadquartersFitOutBlock.TenancyEnded, game.PreviewHeadquartersFitOut(group, lease.Decision.Id).Block);
            Assert.Equal(HeadquartersFitOutBlock.NoRentedRoom, game.PreviewHeadquartersFitOut(group).Block);
            Assert.Throws<InvalidOperationException>(() => game.FitOutHeadquartersRoom(group, lease.Decision.Id));
            Assert.Throws<InvalidOperationException>(() => game.FitOutHeadquartersRoom(group));
            Assert.Equal(before, Footprint(world, group));

            // A room rented later is a new tenancy: it starts without the old improvement, now and on any later date.
            game.AdvanceTo(returnDay.AddDays(28));
            world.Organizations[group] = world.Organizations[group] with { Cash = 1000m };
            var renewed = game.RentHeadquartersRoom(group);
            var renewedDay = world.CurrentDate;
            Assert.NotEqual(lease.Decision.Id, renewed.Decision.Id);
            Assert.Equal(30, game.IndoorEventCapacity(group, renewedDay).Capacity);
            Assert.Equal(30, game.IndoorEventCapacity(group, renewedDay.AddDays(60)).Capacity);
            Assert.Null(world.HeadquartersImprovementInForceOn(group, renewedDay.AddDays(60)));
            var again = game.PreviewHeadquartersFitOut(group);
            Assert.Null(again.Project);
            Assert.True(again.CanFitOut);
            Assert.Equal(renewed.Decision.Id, again.TenancyId);
            Assert.Throws<InvalidOperationException>(() => game.FitOutHeadquartersRoom(group, lease.Decision.Id));

            // The improvement is repeatable, once per tenancy, with its own project, payment and work period.
            var second = game.FitOutHeadquartersRoom(group, renewed.Decision.Id);
            Assert.Equal(renewed.Decision.Id, second.Project.TenancyId);
            Assert.Equal(renewedDay.AddDays(7), second.Project.ReadyOn);
            Assert.Equal(1000m - 135m - 90m, world.Organizations[group].Cash);
            Assert.Equal(30, game.IndoorEventCapacity(group, renewedDay.AddDays(6)).Capacity);
            Assert.Equal(42, game.IndoorEventCapacity(group, renewedDay.AddDays(7)).Capacity);
            Assert.Equal(new[] { first.Project, second.Project }, world.HeadquartersImprovements);

            store.Save(world, path);
            var reloaded = store.Load(path);
            Assert.Equal(world.HeadquartersImprovements, reloaded.HeadquartersImprovements);
            Assert.Equal(world.HeadquartersCharges, reloaded.HeadquartersCharges);
            Assert.Equal(42, CampaignSimulator.ForLivePilot(reloaded).IndoorEventCapacity(group, renewedDay.AddDays(7)).Capacity);

            // Saved references are checked: an improvement cannot be moved to the renewed room, lose its payment, be claimed
            // by an older format, or be duplicated for one tenancy.
            var saved = File.ReadAllText(path);
            void Rejects(Action<JsonNode> tamper)
            {
                var snapshot = JsonNode.Parse(saved)!;
                tamper(snapshot);
                File.WriteAllText(path, snapshot.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }

            Rejects(json => json["HeadquartersImprovements"]![0]!["TenancyId"]!["Value"] = renewed.Decision.Id.Value.ToString());
            Rejects(json => json["HeadquartersImprovements"]![0]!["Cost"] = 80m);
            Rejects(json => json["HeadquartersImprovements"]![0]!["OrganizationId"]!["Value"] = Guid.NewGuid().ToString());
            Rejects(json => json["HeadquartersImprovements"]![0]!["HistoryId"]!["Value"] = Guid.NewGuid().ToString());
            Rejects(json => json["HeadquartersImprovements"]![1]!["ReadyOn"] = json["HeadquartersImprovements"]![1]!["StartedOn"]!.GetValue<string>());
            Rejects(json => json["HeadquartersImprovements"]!.AsArray().RemoveAt(0));
            Rejects(json => json["HeadquartersImprovements"]!.AsArray().Add(JsonNode.Parse(json["HeadquartersImprovements"]![0]!.ToJsonString())));
            Rejects(json => json["FormatVersion"] = 21);
            File.WriteAllText(path, saved);
            Assert.Equal(2, store.Load(path).HeadquartersImprovements.Count);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void Fit_out_is_lost_with_a_room_lost_for_arrears_and_the_record_survives_reload()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        var group = world.SelectedOrganizationId!.Value;
        world.Organizations[group] = world.Organizations[group] with { Cash = 225m };
        var game = CampaignSimulator.ForLivePilot(world);
        var lease = game.RentHeadquartersRoom(group);
        var work = game.FitOutHeadquartersRoom(group);
        var due = world.CurrentDate.AddDays(7);
        Assert.Equal(0m, world.Organizations[group].Cash);
        Assert.Equal(42, game.IndoorEventCapacity(group, due).Capacity);

        // The second week's rent cannot be paid on the very day the work would have counted.
        game.AdvanceTo(due);
        Assert.Equal(HeadquartersDecisionKind.RoomLostForArrears, world.HeadquartersDecisions[^1].Kind);
        Assert.Equal(12, game.IndoorEventCapacity(group, due).Capacity);
        Assert.Null(world.HeadquartersImprovementInForceOn(group, due));
        Assert.Equal(HeadquartersImprovementStatus.EndedWithTenancy, world.HeadquartersImprovementStatusOn(work.Project, due));
        Assert.Equal(work.Project, Assert.Single(world.HeadquartersImprovements));
        Assert.Equal(lease.Charges.Append(work.Payment), world.HeadquartersCharges);
        Assert.Equal(HeadquartersFitOutBlock.NoRentedRoom, game.PreviewHeadquartersFitOut(group).Block);

        var directory = Directory.CreateTempSubdirectory("terrace-hq-fit-out-lost");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            Assert.Equal(work.Project, Assert.Single(loaded.HeadquartersImprovements));
            Assert.Equal(12, CampaignSimulator.ForLivePilot(loaded).IndoorEventCapacity(group, loaded.CurrentDate).Capacity);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>Everything a refused command must leave alone: identifiers, cash, and every record list it could have written to.</summary>
    private sealed record WorldFootprint(long Identifiers, decimal Cash, int Improvements, int Charges, int Decisions, int Transactions,
        int History, int Memories);

    private static WorldFootprint Footprint(WorldState world, OrganizationId group) =>
        new(world.IdentifierSequence, world.Organizations[group].Cash, world.HeadquartersImprovements.Count, world.HeadquartersCharges.Count,
            world.HeadquartersDecisions.Count, world.Transactions.Count, world.History.Count, world.Memories.Count);
}
