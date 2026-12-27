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
            var proposed = resumed.SuggestRehearsal(NorthStand, nextHome)!;
            Assert.Equal(RehearsalReason.Tradition, proposed.Reason);
            Assert.Equal(ChantCatalog.NorthBankPulse, proposed.Terms.Motif.Id);
            Assert.False(proposed.Pair);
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

    [Fact]
    public void Two_singers_can_trade_cash_and_time_for_a_response_with_no_double_booking()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var game = new CampaignSimulator(world);
        game.ConfirmMatchdayPlan(NorthStand, Home, MatchdayPlanCatalog.HomeBanner);
        var usual = game.PreviewChant(NorthStand, Home, ChantCatalog.TwoEndsEcho);
        var pair = game.PreviewChant(NorthStand, Home, ChantCatalog.TwoEndsEcho, true);
        Assert.Equal((45m, 3, 4), (usual.Motif.Cost, usual.Motif.RehearsalDays, usual.RequiredVoices));
        Assert.Equal((60m, 5, 2), (pair.Motif.Cost, pair.Motif.RehearsalDays, pair.RequiredVoices));
        var cash = world.Organizations[NorthStand].Cash;
        var order = new PrepareChantCommand(NorthStand, Home, ChantCatalog.TwoEndsEcho, PairPractice: true);
        game.Execute(order);
        Assert.Throws<InvalidOperationException>(() => game.Execute(order));
        Assert.Equal(cash - 60m, world.Organizations[NorthStand].Cash);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            Assert.True(Assert.Single(loaded.ChantPlans).PairPractice);
            new CampaignSimulator(loaded).AdvanceTo(new DateOnly(2026, 7, 10));
            var performed = Assert.Single(loaded.ChantPlans);
            Assert.Equal(ChantPerformance.Coordinated, performed.Outcome!.Performance);
            Assert.Equal(2, performed.Outcome.Voices.Count);
            foreach (var invalid in new[] { performed with { RequiredVoices = 1 }, performed with { RehearsalDays = 3 },
                performed with { EstablishedTradition = true }, performed with { MotifId = ChantCatalog.NorthBankPulse } })
            {
                loaded.ChantPlans[0] = invalid;
                store.Save(loaded, path);
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
        });
    }

    [Fact]
    public void A_late_or_unaffordable_second_session_has_no_side_effects()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var game = new CampaignSimulator(world);
        game.ConfirmMatchdayPlan(NorthStand, Home, MatchdayPlanCatalog.HomeBanner);
        var group = world.Organizations[NorthStand];
        world.Organizations[NorthStand] = group with { Cash = 45m };
        Assert.Null(game.PreviewChant(NorthStand, Home, ChantCatalog.TwoEndsEcho).UnavailableReason);
        Assert.Throws<InvalidOperationException>(() => game.PrepareChant(NorthStand, Home, ChantCatalog.TwoEndsEcho, true));
        world.Organizations[NorthStand] = group;
        game.AdvanceTo(new DateOnly(2026, 7, 6));
        var before = (world.IdentifierSequence, world.History.Count, world.Transactions.Count);
        Assert.Throws<InvalidOperationException>(() => game.PrepareChant(NorthStand, Home, ChantCatalog.TwoEndsEcho, true));
        Assert.Throws<InvalidOperationException>(() => game.PrepareChant(NorthStand, Home, ChantCatalog.NorthBankPulse, true));
        Assert.Equal(before, (world.IdentifierSequence, world.History.Count, world.Transactions.Count));
        Assert.Empty(world.ChantPlans);
        game.PrepareChant(NorthStand, Home, ChantCatalog.TwoEndsEcho);
    }

    [Fact]
    public void Long_absence_requires_relearning_without_rewriting_the_original_tradition()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var game = new CampaignSimulator(world, recurringPilotSeasons: true, boundRecurringAgenda: true);
        const string motif = ChantCatalog.NorthBankPulse;
        foreach (var id in new[] { Home, Away })
        {
            game.ConfirmMatchdayPlan(NorthStand, id, id == Home ? MatchdayPlanCatalog.HomeBanner : MatchdayPlanCatalog.AwayRail);
            game.PrepareChant(NorthStand, id, motif);
        }
        game.AdvanceTo(new DateOnly(2026, 7, 24));
        var origin = Assert.Single(game.ChantTraditionsOf(NorthStand));
        game.AdvanceTo(new DateOnly(2029, 7, 1));
        var games = game.UpcomingMatchdays(NorthStand).Where(f => f.HomeClubId == world.Organizations[NorthStand].ClubId).Take(2).ToList();
        game.ConfirmMatchdayPlan(NorthStand, games[0].Id, MatchdayPlanCatalog.HomeBanner);
        var quote = game.PreviewChant(NorthStand, games[0].Id, motif);
        Assert.Equal(ChantContinuity.LongAbsence, quote.Continuity);
        Assert.Equal(2, quote.RequiredVoices);
        game.PrepareChant(NorthStand, games[0].Id, motif);
        game.AdvanceTo(games[0].Date);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var resumed = new CampaignSimulator(loaded);
            var revival = Assert.Single(loaded.History.Where(h => h.Type == "ChantTraditionRevived"));
            Assert.Contains(origin.HistoryId.Value, revival.RelatedEntityIds);
            Assert.Equal(2, loaded.Memories.Count(m => m.HistoricalEventId == revival.Id));
            Assert.Equal(origin.HistoryId, Assert.Single(resumed.ChantTraditionsOf(NorthStand)).HistoryId);
            resumed.ConfirmMatchdayPlan(NorthStand, games[1].Id, MatchdayPlanCatalog.HomeBanner);
            Assert.Equal(ChantContinuity.Carried, resumed.PreviewChant(NorthStand, games[1].Id, motif).Continuity);
            Assert.Equal(1, resumed.PrepareChant(NorthStand, games[1].Id, motif).RequiredVoices);
            resumed.AdvanceTo(games[1].Date);
            Assert.Single(loaded.History.Where(h => h.Type == "ChantTraditionRevived"));
            Assert.Single(loaded.History.Where(h => h.Type == "ChantTraditionEstablished"));
            var founder = loaded.ChantPlans.Single(p => p.Outcome?.TraditionHistoryId != null);
            loaded.ChantPlans[loaded.ChantPlans.IndexOf(founder)] = founder with
                { Outcome = founder.Outcome! with { TraditionHistoryId = null } };
            store.Save(loaded, path);
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
    }

    [Fact]
    public void The_same_song_needs_a_full_chorus_when_every_singer_is_new()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var game = new CampaignSimulator(world);
        foreach (var id in new[] { Home, Away })
        {
            game.ConfirmMatchdayPlan(NorthStand, id, id == Home ? MatchdayPlanCatalog.HomeBanner : MatchdayPlanCatalog.AwayRail);
            game.PrepareChant(NorthStand, id, ChantCatalog.NorthBankPulse);
        }
        game.AdvanceTo(new DateOnly(2026, 7, 24));
        var upcoming = game.UpcomingMatchdays(NorthStand).First(f => f.HomeClubId == world.Organizations[NorthStand].ClubId);
        game.ConfirmMatchdayPlan(NorthStand, upcoming.Id, MatchdayPlanCatalog.HomeBanner);
        var group = world.Organizations[NorthStand];
        var previous = world.ChantPlans.Last().Outcome!.Voices;
        Assert.Equal(ChantContinuity.Carried, game.PreviewChant(NorthStand, upcoming.Id, ChantCatalog.NorthBankPulse).Continuity);
        foreach (var id in previous)
        {
            group.Members[id] = MembershipStatus.InactiveMember;
            var recruit = new CharacterId(world.NextDeterministicGuid());
            world.Characters[recruit] = new Character(recruit, "New singer", new DateOnly(2000, 7, 1), group.ClubId);
            group.Members[recruit] = MembershipStatus.NewMember;
        }
        var quote = game.PreviewChant(NorthStand, upcoming.Id, ChantCatalog.NorthBankPulse);
        Assert.Equal(ChantContinuity.NewVoices, quote.Continuity);
        Assert.Equal((2, 2), (quote.RequiredVoices, quote.ProjectedVoices));
        game.PrepareChant(NorthStand, upcoming.Id, ChantCatalog.NorthBankPulse);
        game.AdvanceTo(upcoming.Date);
        var revived = Assert.Single(world.History.Where(h => h.Type == "ChantTraditionRevived"));
        Assert.DoesNotContain(world.Memories, item => item.HistoricalEventId == revived.Id && previous.Contains(item.CharacterId));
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
