using System.Text;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;
using Xunit;

namespace Terrace.Persistence.Tests;

public sealed class RegionalCircuitTests
{
    private static readonly DateOnly Target = new(2028, 1, 1);

    private const string ValidLeague = """
        { "key": "test-league", "competitionId": "50000000-0000-0000-0000-0000000000f1", "name": "Test League",
          "countryName": "Testland", "setting": "An invented test setting.", "countryId": "71000000-0000-00ff-0000-000000000001",
          "idNamespace": 40, "contentPack": "test-pack",
          "clubIds": ["1f000000-0000-0000-0000-000000000001", "1f000000-0000-0000-0000-000000000002", "1f000000-0000-0000-0000-000000000003", "1f000000-0000-0000-0000-000000000004"],
          "provenance": "fictional" }
        """;

    private static string Catalog(params string[] leagues) =>
        $$"""{ "version": 1, "id": "test-catalog", "source": "Test fixture only.", "leagues": [{{string.Join(", ", leagues)}}] }""";

    private static IReadOnlyList<RegionalLeagueDefinition> Parse(string json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        return RegionalLeagueCatalog.Parse(stream);
    }

    public static TheoryData<string> InvalidCatalogs => new()
    {
        Catalog(ValidLeague).Replace("\"version\": 1", "\"version\": 2"),
        "// comment\n" + Catalog(ValidLeague),
        Catalog(ValidLeague, ValidLeague),
        Catalog(ValidLeague.Replace("\"idNamespace\": 40", "\"idNamespace\": 3")),
        Catalog(ValidLeague.Replace("0000000000f1", "000000000004")),
        Catalog(ValidLeague.Replace(", \"1f000000-0000-0000-0000-000000000004\"", "")),
        Catalog(ValidLeague.Replace("000000000004\"]", "000000000003\"]")),
        Catalog(ValidLeague.Replace("71000000-0000-00ff-0000-000000000001", "71000000-0000-0000-0000-000000000001")),
        Catalog(ValidLeague.Replace("\"fictional\"", "\"real\"")),
        Catalog(ValidLeague.Replace("\"name\": \"Test League\"", "\"name\": \"Norhaven League\"")),
        Catalog(ValidLeague.Replace("\"name\": \"Test League\"", "\"name\": \"Test League\", \"name\": \"Other\"")),
        Catalog(ValidLeague.Replace("\"provenance\": \"fictional\"", "\"provenance\": \"fictional\", \"claimsRealClub\": true")),
        Catalog(ValidLeague.Replace("\"key\": \"test-league\"", "\"key\": \"Test League\""))
    };

    [Theory]
    [MemberData(nameof(InvalidCatalogs))]
    public void Catalog_rejects_invalid_definitions(string json) =>
        Assert.Throws<InvalidDataException>(() => Parse(json));

    [Fact]
    public void Catalog_accepts_a_valid_definition_with_reproducible_ids()
    {
        var league = Assert.Single(Parse(Catalog(ValidLeague)));
        Assert.Equal(new SeasonId(Guid.Parse("51000000-0000-0040-0000-000000000001")), league.FoundingSeason);
        Assert.Equal(new FixtureId(Guid.Parse("40000000-0000-0040-2027-00000000000c")), league.FixtureIdFor(2027, 12));
    }

    [Fact]
    public void Installed_catalog_is_bundled_fictional_and_disjoint_from_built_in_competitions()
    {
        Assert.True(RegionalLeagueCatalog.IsBundled);
        var leagues = RegionalLeagueCatalog.Installed;
        Assert.Equal(new[] { "serrandia-coast", "lorvenne-valley", "serrandia-inland" }, leagues.Select(league => league.Key));
        Assert.Equal(leagues.Count, leagues.Select(league => league.IdNamespace).Distinct().Count());
        var builtIn = new[] { PilotLeagueCalendar.CompetitionId, PilotPyramid.SecondCompetitionId, VeylandLeague.Competition, NorhavenLeague.Competition };
        Assert.All(leagues, league =>
        {
            Assert.Equal(DataProvenance.Fictional, league.Provenance);
            Assert.Equal(4, league.Clubs.Distinct().Count());
            Assert.DoesNotContain(league.Competition, builtIn);
        });
    }

    [Fact]
    public void A_regional_league_opens_only_once_and_only_with_its_roster()
    {
        var world = RegionalCircuitCampaign.Create();
        var league = RegionalLeagueCatalog.Installed[0];
        var fixtures = world.Fixtures.Count;
        Assert.Throws<InvalidOperationException>(() => CampaignSimulator.OpenRegionalLeague(world, league.Competition, league.Clubs));
        Assert.Throws<InvalidOperationException>(() => CampaignSimulator.OpenRegionalLeague(world, VeylandLeague.Competition, league.Clubs));
        Assert.Throws<InvalidOperationException>(() => CampaignSimulator.OpenRegionalLeague(NorthernCircuitCampaign.Create(), league.Competition, league.Clubs));
        Assert.Equal(fixtures, world.Fixtures.Count);
    }

    [Theory]
    [InlineData(2026)]
    [InlineData(99)]
    public void Regional_leagues_recur_for_two_seasons_with_reproducible_ids_and_survive_reload(int seed)
    {
        var world = RegionalCircuitCampaign.Create(seed);
        var leagues = RegionalLeagueCatalog.Enrolled(world);
        Assert.Equal(RegionalCircuitCampaign.CustomsHouseStand, world.SelectedOrganizationId);
        Assert.Equal(4 + leagues.Count, world.Seasons.Select(season => season.CompetitionId).Distinct().Count());
        foreach (var league in leagues)
        {
            var founding = Assert.Single(world.Seasons, season => season.CompetitionId == league.Competition);
            Assert.Equal(league.FoundingSeason, founding.Id);
            Assert.Equal(league.Clubs, founding.Participants);
            Assert.Equal(Enumerable.Range(1, 12).Select(slot => league.FixtureIdFor(0, slot)), founding.FixtureIds);
            Assert.Equal(DataProvenance.Fictional, world.Countries[league.Country].Provenance);
            Assert.All(league.Clubs, club =>
            {
                Assert.Equal(league.Country, world.CountryOf(club)!.Id);
                Assert.Equal(DataProvenance.Fictional, world.Clubs[club].Provenance);
            });
        }
        var cohort = world.Organizations.Values.Where(group => leagues.Any(league => league.Clubs.Contains(group.ClubId))).ToList();
        Assert.Equal(8, cohort.Count);
        Assert.All(cohort, group => Assert.True(group.Provenance == DataProvenance.Fictional && group.Members.Count >= 2));

        var game = CampaignSimulator.ForLivePilot(world);
        game.AdvanceTo(new DateOnly(2027, 1, 1));
        var directory = Directory.CreateTempSubdirectory("terrace-regional-");
        try
        {
            var first = Path.Combine(directory.FullName, "first.json");
            var second = Path.Combine(directory.FullName, "second.json");
            var store = new JsonCampaignStore();
            store.Save(world, first);
            var replayed = store.Load(first);
            var resumed = CampaignSimulator.ForLivePilot(replayed);
            game.AdvanceTo(Target);
            resumed.AdvanceTo(Target);

            foreach (var candidate in new[] { world, replayed })
            foreach (var league in leagues)
            {
                var seasons = candidate.Seasons.Where(season => season.CompetitionId == league.Competition).ToList();
                Assert.Equal(new[] { league.FoundingSeason, league.SeasonIdFor(2027), league.SeasonIdFor(2028) }, seasons.Select(season => season.Id));
                Assert.Equal(new[] { "2026", "2027", "2028" }, seasons.Select(season => season.Name));
                Assert.Equal(2, seasons.Count(season => season.IsComplete));
                Assert.All(seasons, season => Assert.True(season.Participants.ToHashSet().SetEquals(league.Clubs)));
                Assert.Equal(Enumerable.Range(1, 12).Select(slot => league.FixtureIdFor(2027, slot)), seasons[1].FixtureIds);

                var owned = seasons.SelectMany(season => season.FixtureIds).ToHashSet();
                var prefix = $"40000000-0000-{league.IdNamespace:D4}-";
                Assert.Equal(36, owned.Count);
                Assert.Equal(36, candidate.Fixtures.Count(fixture => owned.Contains(fixture.Id)));
                Assert.All(candidate.Fixtures.Where(fixture => fixture.Id.Value.ToString("D").StartsWith(prefix, StringComparison.Ordinal)
                        || fixture.Kind == FootballFixtureKind.Club && (league.Clubs.Contains(fixture.HomeClubId) || league.Clubs.Contains(fixture.AwayClubId))),
                    fixture => Assert.Contains(fixture.Id, owned));
            }
            Assert.All(game.RegionalSeasonPlanningProblems.Values, problem => Assert.Null(problem));
            Assert.All(resumed.RegionalSeasonPlanningProblems.Values, problem => Assert.Null(problem));
            Assert.True(leagues.Select(league => league.Competition).ToHashSet().SetEquals(resumed.RegionalSeasonPlanningProblems.Keys));

            store.Save(world, first);
            store.Save(replayed, second);
            Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(second));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(2026)]
    [InlineData(99)]
    public void Regional_leagues_leave_existing_competitions_and_campaigns_unchanged(int seed)
    {
        var catalogCompetitions = RegionalLeagueCatalog.Installed.Select(league => league.Competition).ToHashSet();
        var catalogClubs = RegionalLeagueCatalog.Installed.SelectMany(league => league.Clubs).ToHashSet();
        var northern = NorthernCircuitCampaign.Create(seed);
        var regional = RegionalCircuitCampaign.Create(seed);
        Assert.Equal(4, northern.Seasons.Select(season => season.CompetitionId).Distinct().Count());

        var northernGame = CampaignSimulator.ForLivePilot(northern);
        CampaignSimulator.ForLivePilot(regional).AdvanceTo(Target);
        northernGame.AdvanceTo(Target);

        Assert.DoesNotContain(northern.Seasons, season => catalogCompetitions.Contains(season.CompetitionId));
        Assert.DoesNotContain(northern.Clubs.Keys, club => catalogClubs.Contains(club));
        Assert.Empty(northernGame.RegionalSeasonPlanningProblems);
        // Every built-in competition is scheduled and played exactly as in the campaign without regional leagues.
        Assert.Equal(Schedule(northern, _ => true), Schedule(regional, competition => !catalogCompetitions.Contains(competition)));
        Assert.All(regional.Seasons.Where(season => !catalogCompetitions.Contains(season.CompetitionId)),
            season => Assert.DoesNotContain(season.Participants, club => catalogClubs.Contains(club)));
    }

    private static List<string> Schedule(WorldState world, Func<CompetitionId, bool> include)
    {
        var fixtures = world.Fixtures.ToDictionary(fixture => fixture.Id);
        return world.Seasons.Where(season => include(season.CompetitionId)).SelectMany(season => season.FixtureIds
                .Select(id => fixtures[id])
                .Select(fixture => $"{season.CompetitionId.Value}|{season.Id.Value}|{season.Name}|{fixture.Id.Value}|"
                    + $"{fixture.HomeClubId.Value}|{fixture.AwayClubId.Value}|{fixture.Date:yyyy-MM-dd}|{fixture.Result}"))
            .ToList();
    }
}
