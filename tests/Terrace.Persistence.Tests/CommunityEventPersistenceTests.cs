using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class CommunityEventPersistenceTests
{
    private static readonly OrganizationId NorthStand = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId Railway = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly DateOnly StoryDay = new(2026, 7, 3);

    [Fact]
    public void Community_events_use_their_funding_sources_and_create_earned_rankable_records_once()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.RecruitMember(NorthStand, new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000005")));
        simulator.RecruitMember(NorthStand, new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000006")));
        var fund = simulator.HoldFundraiser(NorthStand, CommunityEventCatalog.FundingPurpose);

        var story = simulator.ScheduleCommunityEvent(NorthStand, CommunityEventKind.Culture, CommunityEventScale.Local, StoryDay, null);
        var charity = simulator.ScheduleCommunityEvent(NorthStand, CommunityEventKind.Charity, CommunityEventScale.Local, StoryDay.AddDays(1), fund.Id);
        var cup = simulator.ScheduleCommunityEvent(NorthStand, CommunityEventKind.Tournament, CommunityEventScale.Local, StoryDay.AddDays(2), null);
        Assert.Equal(900m, world.Organizations[NorthStand].Cash);
        Assert.Equal(0m, world.RestrictedFunds.Single().Balance);
        var before = (world.IdentifierSequence, world.History.Count, world.Transactions.Count);
        Assert.Throws<InvalidOperationException>(() => simulator.ScheduleCommunityEvent(NorthStand,
            CommunityEventKind.Culture, CommunityEventScale.Local, StoryDay, null));
        Assert.Throws<InvalidOperationException>(() => simulator.ScheduleCommunityEvent(NorthStand,
            CommunityEventKind.Tournament, CommunityEventScale.Local, new DateOnly(2026, 7, 10), null));
        Assert.Equal(before, (world.IdentifierSequence, world.History.Count, world.Transactions.Count));

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var resumed = new CampaignSimulator(loaded);
            resumed.AdvanceTo(StoryDay.AddDays(2));
            Assert.Equal(3, loaded.Collectibles.Count);
            Assert.Equal(3, resumed.CommunityVisits(NorthStand, null).Count);
            Assert.Equal(26, resumed.CommunityStanding(NorthStand));
            Assert.Equal(3, loaded.CommunityEvents.Single(item => item.Id == cup.Id).Outcome!.TournamentPlace);
            Assert.Equal(20, loaded.CommunityEvents.Single(item => item.Id == charity.Id).Outcome!.Impact);
            Assert.Equal(3, loaded.Transactions.Count(item => item.Category == CommunityEventCatalog.LedgerCategory));
            Assert.Equal(900m, loaded.Organizations[NorthStand].Cash);
            var storyKey = $"event:{story.Id.Value:D}";
            resumed.SetPlayerTier(NorthStand, PlayerRankingKind.TerraceAchievements, storyKey, PlayerTier.S);
            var rankedStory = resumed.PlayerRankingsOf(NorthStand, PlayerRankingKind.TerraceAchievements).Single(item => item.Id == storyKey);
            Assert.Equal(PlayerTier.B, rankedStory.SimulationTier);
            Assert.Equal(PlayerTier.S, rankedStory.PlayerTier);
            Assert.Empty(resumed.PlayerRankingsOf(Railway, PlayerRankingKind.TerraceAchievements));

            resumed.ScheduleCommunityEvent(NorthStand, CommunityEventKind.Culture, CommunityEventScale.Local, StoryDay.AddDays(4), null);
            resumed.AdvanceTo(new DateOnly(2026, 7, 10));
            Assert.Single(loaded.History, item => item.Type == "CommunityTraditionEstablished");
            Assert.Equal(9, resumed.PreviewCommunityEvent(NorthStand, CommunityEventKind.Culture, CommunityEventScale.Local, StoryDay.AddDays(12)).EstimatedImpact);
            var football = resumed.PlayerRankingsOf(NorthStand, PlayerRankingKind.FootballSeasons).First();
            resumed.SetPlayerTier(NorthStand, PlayerRankingKind.FootballSeasons, football.Id, PlayerTier.D);
            store.Save(loaded, path);
            var after = store.Load(path);
            Assert.Equal(2, after.PlayerTierEntries.Count);
            Assert.Single(after.History, item => item.Type == "CommunityTraditionEstablished");
            Assert.Equal(4, after.Collectibles.Count);
            Assert.Equal(4, after.CommunityEvents.Count);
        });
    }

    [Fact]
    public void Two_completed_meetings_cannot_claim_the_same_print_or_share_a_charge()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        sim.RecruitMember(NorthStand, new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000005")));
        sim.RecruitMember(NorthStand, new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000006")));
        foreach (var day in new[] { StoryDay, StoryDay.AddDays(3) })
        {
            sim.ScheduleCommunityEvent(NorthStand, CommunityEventKind.Culture, CommunityEventScale.Local, day, null);
            sim.AdvanceTo(day);
        }
        Assert.Equal(2, world.Collectibles.Count);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var original = File.ReadAllText(path);
            Assert.Equal(world.Collectibles, store.Load(path).Collectibles);
            foreach (var kind in new[] { "reused", "payment", "missing", "extra", "crossed" })
            {
                var copy = JsonNode.Parse(original)!;
                var meetings = copy["CommunityEvents"]!.AsArray();
                var prints = copy["Collectibles"]!.AsArray();
                switch (kind)
                {
                    case "reused":
                        meetings[1]!["Outcome"]!["CollectibleId"] = meetings[0]!["Outcome"]!["CollectibleId"]!.DeepClone();
                        prints.RemoveAt(1);
                        break;
                    case "payment": meetings[1]!["TransactionId"] = meetings[0]!["TransactionId"]!.DeepClone(); break;
                    case "missing": prints.RemoveAt(0); break;
                    case "extra": prints.Add(prints[0]!.DeepClone()); break;
                    case "crossed": prints[0]!["SourceEventId"] = prints[1]!["SourceEventId"]!.DeepClone(); break;
                }
                File.WriteAllText(path, copy.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
        });
    }

    [Fact]
    public void An_understaffed_tournament_has_no_collectible_and_legacy_saves_keep_their_world()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.ScheduleCommunityEvent(NorthStand, CommunityEventKind.Tournament, CommunityEventScale.Open, StoryDay.AddDays(4), null);
        simulator.AdvanceTo(StoryDay.AddDays(4));
        Assert.Equal(CommunityEventResult.Understaffed, Assert.Single(world.CommunityEvents).Outcome!.Result);
        Assert.Empty(world.Collectibles);
        Assert.Empty(simulator.PlayerRankingsOf(NorthStand, PlayerRankingKind.TerraceAchievements));

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            var legacy = CampaignFactory.CreateNewCampaign();
            new CampaignSimulator(legacy).AdvanceTo(new DateOnly(2026, 7, 10));
            store.Save(legacy, path);
            var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            LegacySaveShape.Downgrade(json, 10);
            File.WriteAllText(path, json.ToJsonString());
            var loaded = store.Load(path);
            Assert.Empty(loaded.CommunityEvents);
            Assert.Empty(loaded.Collectibles);
            Assert.Equal(legacy.Fixtures, loaded.Fixtures);
        });
    }

    private static void WithSave(Action<string> run)
    {
        var directory = Directory.CreateTempSubdirectory("terrace-community-");
        try
        {
            run(Path.Combine(directory.FullName, "campaign.json"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
