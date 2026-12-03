using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public class SeasonPersistenceTests
{
    private static readonly FixtureId HomeFixture = new(Guid.Parse("40000000-0000-0000-0000-000000000001"));
    private static readonly FixtureId AwayFixture = new(Guid.Parse("40000000-0000-0000-0000-000000000002"));
    private static readonly DateOnly FinalRound = new(2026, 9, 18);

    [Fact]
    public void Midseason_save_load_continues_to_an_identical_single_completion()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.AdvanceTo(new DateOnly(2026, 8, 10)); // three of six rounds played
        Assert.Equal(3, simulator.SeasonStatus(CampaignFactory.PilotSeasonId).RoundsPlayed);

        WithTempFile("midseason", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(JsonCampaignStore.StandardFormatVersion, json["FormatVersion"]!.GetValue<int>());
            Assert.Single(json["Seasons"]!.AsArray());
            Assert.Null(json["Seasons"]![0]!["CompletedOn"]);
            Assert.Null(json["Standings"]); // standings are projected, never saved

            var loaded = store.Load(path);
            var loadedSimulator = new CampaignSimulator(loaded);
            Assert.Equal(DescribeSeasons(world), DescribeSeasons(loaded));
            Assert.Equal(DescribeStandings(simulator), DescribeStandings(loadedSimulator));

            var target = new DateOnly(2027, 1, 1);
            var uninterrupted = simulator.AdvanceTo(target);
            var continued = loadedSimulator.AdvanceTo(target);

            Assert.Equal((1, 1), (uninterrupted.SeasonsCompleted, continued.SeasonsCompleted));
            Assert.Equal(DescribeSeasons(world), DescribeSeasons(loaded));
            Assert.Equal(DescribeStandings(simulator), DescribeStandings(loadedSimulator));
            Assert.Equal(world.Fixtures, loaded.Fixtures);
            Assert.Equal(world.History.Select(item => (item.Id, item.Type, item.Description)), loaded.History.Select(item => (item.Id, item.Type, item.Description)));
            Assert.Equal(world.Memories, loaded.Memories);
            Assert.Equal(world.Transactions, loaded.Transactions);
            Assert.Equal(world.Relationships, loaded.Relationships);
            Assert.Equal(world.IdentifierSequence, loaded.IdentifierSequence);
            Assert.Single(loaded.History, item => item.Type == WorldState.SeasonCompletedHistoryType);
            Assert.Equal(FinalRound, loaded.Seasons.Single().CompletedOn);
        });
    }

    [Fact]
    public void Completed_season_and_final_result_survive_reload_and_are_not_repeated()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.AdvanceTo(FinalRound.AddDays(2));
        var champions = simulator.SeasonStatus(CampaignFactory.PilotSeasonId).Champions;

        WithTempFile("completed", path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var loadedSimulator = new CampaignSimulator(loaded);

            var season = Assert.Single(loaded.Seasons);
            Assert.Equal((FinalRound, world.Seasons.Single().CompletionHistoryId), (season.CompletedOn!.Value, season.CompletionHistoryId));
            Assert.Equal(champions, loadedSimulator.SeasonStatus(season.Id).Champions);
            Assert.Contains(loaded.History, item => item.Id == season.CompletionHistoryId && item.Type == WorldState.SeasonCompletedHistoryType);

            var result = loadedSimulator.AdvanceTo(new DateOnly(2027, 7, 1));
            Assert.Equal(0, result.SeasonsCompleted);
            Assert.Single(loaded.History, item => item.Type == WorldState.SeasonCompletedHistoryType);
            Assert.Equal(season, Assert.Single(loaded.Seasons));
            Assert.Equal(12, loaded.Fixtures.Count);
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Legacy_saves_keep_their_fixtures_and_results_and_gain_no_season(int version)
    {
        // Build a legacy campaign the way an older build would have: the two-fixture pilot, played past both fixtures.
        var legacyPath = Path.Combine(Path.GetTempPath(), $"terrace-legacy-v{version}-{Guid.NewGuid():N}.json");
        try
        {
            var store = new JsonCampaignStore();
            store.Save(CampaignFactory.CreateNewCampaign(), legacyPath);
            RewriteAsLegacy(legacyPath, version);
            var legacy = store.Load(legacyPath);
            new CampaignSimulator(legacy).AdvanceTo(new DateOnly(2026, 7, 25));
            store.Save(legacy, legacyPath);
            RewriteAsLegacy(legacyPath, version);
            var savedFixtures = JsonNode.Parse(File.ReadAllText(legacyPath))!["Fixtures"]!.ToJsonString();

            var loaded = store.Load(legacyPath);

            Assert.Empty(loaded.Seasons);
            Assert.Equal(new[] { HomeFixture, AwayFixture }, loaded.Fixtures.Select(fixture => fixture.Id));
            Assert.Equal(legacy.Fixtures, loaded.Fixtures);
            Assert.All(loaded.Fixtures, fixture => Assert.NotNull(fixture.Result));
            Assert.Equal(2, loaded.Clubs.Count);

            var simulator = new CampaignSimulator(loaded);
            Assert.Null(simulator.NextFixtureDate());
            var result = simulator.AdvanceTo(new DateOnly(2027, 7, 1));

            Assert.Equal((0, 0), (result.FixturesResolved, result.SeasonsCompleted));
            Assert.Equal(legacy.Fixtures, loaded.Fixtures);
            Assert.Empty(loaded.Seasons);
            Assert.DoesNotContain(loaded.History, item => item.Type == WorldState.SeasonCompletedHistoryType);

            // Re-saving upgrades the format but still writes no season and the same two fixtures.
            store.Save(loaded, legacyPath);
            var resaved = JsonNode.Parse(File.ReadAllText(legacyPath))!;
            Assert.Equal(JsonCampaignStore.StandardFormatVersion, resaved["FormatVersion"]!.GetValue<int>());
            Assert.Empty(resaved["Seasons"]!.AsArray());
            Assert.Equal(savedFixtures, resaved["Fixtures"]!.ToJsonString());
        }
        finally
        {
            File.Delete(legacyPath);
        }
    }

    [Fact]
    public void Seasons_in_an_older_format_or_with_inconsistent_data_are_rejected()
    {
        var world = CampaignFactory.CreateNewCampaign();
        new CampaignSimulator(world).AdvanceTo(new DateOnly(2026, 7, 11));

        WithTempFile("invalid-season", path =>
        {
            var store = new JsonCampaignStore();

            // A version-3 file cannot carry seasons: an older build could not have written it.
            Mutate(store, world, path, json => json["FormatVersion"] = 3);
            Assert.Throws<InvalidDataException>(() => store.Load(path));

            Mutate(store, world, path, json => json["Seasons"]![0]!["FixtureIds"]![0] = Guid.NewGuid().ToString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));

            Mutate(store, world, path, json => json["Seasons"]![0]!["ParticipantClubIds"]!.AsArray().RemoveAt(3));
            Assert.Throws<InvalidDataException>(() => store.Load(path));

            // Marked complete while fixtures are still unplayed, or pointing at a non-completion record.
            var anyHistory = world.History[0].Id.Value.ToString();
            Mutate(store, world, path, json =>
            {
                json["Seasons"]![0]!["CompletedOn"] = "2026-07-11";
                json["Seasons"]![0]!["CompletionHistoryId"] = anyHistory;
            });
            Assert.Throws<InvalidDataException>(() => store.Load(path));

            Mutate(store, world, path, json => json["FormatVersion"] = JsonCampaignStore.CurrentFormatVersion + 1);
            Assert.Throws<InvalidDataException>(() => store.Load(path));

            // The unmodified save still loads.
            store.Save(world, path);
            Assert.Single(store.Load(path).Seasons);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Completed_season_requires_history_for_its_own_final_round(bool changeDate)
    {
        var world = CampaignFactory.CreateNewCampaign();
        new CampaignSimulator(world).AdvanceTo(FinalRound);

        WithTempFile("invalid-completion", path =>
        {
            var store = new JsonCampaignStore();
            Mutate(store, world, path, json =>
            {
                if (changeDate)
                {
                    json["Seasons"]![0]!["CompletedOn"] = "2026-09-17";
                }
                else
                {
                    var completion = json["History"]!.AsArray()
                        .Single(item => item!["Type"]!.GetValue<string>() == WorldState.SeasonCompletedHistoryType)!;
                    completion["RelatedEntityIds"]![0] = Guid.NewGuid().ToString();
                }
            });
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
    }

    private static void Mutate(JsonCampaignStore store, WorldState world, string path, Action<JsonObject> change)
    {
        store.Save(world, path);
        var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        change(json);
        File.WriteAllText(path, json.ToJsonString());
    }

    private static void RewriteAsLegacy(string path, int version)
    {
        var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        LegacySaveShape.Downgrade(json, version);
        File.WriteAllText(path, json.ToJsonString());
    }

    private static void WithTempFile(string label, Action<string> body)
    {
        var path = Path.Combine(Path.GetTempPath(), $"terrace-{label}-{Guid.NewGuid():N}.json");
        try
        {
            body(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static IEnumerable<string> DescribeSeasons(WorldState world) =>
        world.Seasons.Select(season => $"{season.Id.Value}|{season.CompetitionId.Value}|{season.CompetitionName}|{season.Name}|"
            + $"{string.Join(",", season.Participants.Select(club => club.Value))}|{string.Join(",", season.FixtureIds.Select(id => id.Value))}|"
            + $"{season.Provenance}|{season.CompletedOn}|{season.CompletionHistoryId?.Value}");

    private static IEnumerable<LeagueStandingRow> DescribeStandings(CampaignSimulator simulator) =>
        simulator.SeasonStatus(CampaignFactory.PilotSeasonId).Standings;
}
