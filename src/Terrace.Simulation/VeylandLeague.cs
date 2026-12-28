using System.Globalization;
using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>
/// A fictional four-club national league run by the shared seasonal scheduler: a founding double round robin opened explicitly,
/// then (with recurring pilot seasons) one rotated season after each completed one. Each league owns its competition identifier,
/// country and a separate identifier namespace <c>N</c>: seasons 51000000-0000-000N-YYYY-000000000001 and fixtures
/// 40000000-0000-000N-YYYY-SSSSSSSSSSSS, where the founding season uses year 0000.
/// </summary>
internal sealed class FourClubLeague
{
    internal static readonly FourClubLeague Veyland = new("Veyland League", "Veyland",
        new CompetitionId(Guid.Parse("50000000-0000-0000-0000-000000000003")), InternationalExchangeCatalogue.VeylandCountry, 2);

    internal static readonly FourClubLeague Norhaven = new("Norhaven League", "Norhaven",
        new CompetitionId(Guid.Parse("50000000-0000-0000-0000-000000000004")), PilotWorldGeography.Norhaven, 3);

    private readonly int _namespace;

    /// <summary>Competitions with dedicated scheduling code; a regional catalog entry may never reuse one of them.</summary>
    internal static bool IsBuiltIn(CompetitionId competition) =>
        competition == PilotLeagueCalendar.CompetitionId || competition == PilotPyramid.SecondCompetitionId
        || competition == Veyland.Competition || competition == Norhaven.Competition;

    /// <summary>Identifier namespaces 0 (pilot), 1 (second division), 2 (Veyland) and 3 (Norhaven) are taken by built-in competitions.</summary>
    internal const int FirstCatalogNamespace = 4;

    internal FourClubLeague(string name, string countryName, CompetitionId competition, CountryId country, int idNamespace)
    {
        if (idNamespace is < 0 or > 9999) throw new ArgumentOutOfRangeException(nameof(idNamespace));
        Name = name;
        CountryName = countryName;
        Competition = competition;
        Country = country;
        _namespace = idNamespace;
        FoundingSeason = SeasonIdFor(0);
    }

    public string Name { get; }
    public string CountryName { get; }
    public CompetitionId Competition { get; }
    public CountryId Country { get; }
    public SeasonId FoundingSeason { get; }
    public int IdNamespace => _namespace;

    public SeasonId SeasonIdFor(int year) =>
        new(Guid.Parse(string.Create(CultureInfo.InvariantCulture, $"51000000-0000-{_namespace:D4}-{year:D4}-000000000001")));

    public FixtureId FixtureIdFor(int year, int slot) =>
        new(Guid.Parse(string.Create(CultureInfo.InvariantCulture, $"40000000-0000-{_namespace:D4}-{year:D4}-{slot:x12}")));

    public bool IsEnrolled(WorldState world) => world.Seasons.Any(season =>
        season.Id == FoundingSeason && season.CompetitionId == Competition);
}

public static class VeylandLeague
{
    public const string Name = "Veyland League";
    public static readonly CompetitionId Competition = FourClubLeague.Veyland.Competition;
    public static readonly SeasonId FoundingSeason = FourClubLeague.Veyland.FoundingSeason;

    internal static SeasonId SeasonIdFor(int year) => FourClubLeague.Veyland.SeasonIdFor(year);
    internal static FixtureId FixtureIdFor(int year, int slot) => FourClubLeague.Veyland.FixtureIdFor(year, slot);

    public static bool IsEnrolled(WorldState world) => FourClubLeague.Veyland.IsEnrolled(world);
}

/// <summary>
/// Optional fictional fourth competition: four clubs with grounds in Norhaven, scheduled exactly like the Veyland League but in its
/// own identifier namespace (seasons 51000000-0000-0003-…, fixtures 40000000-0000-0003-…).
/// </summary>
public static class NorhavenLeague
{
    public const string Name = "Norhaven League";
    public static readonly CompetitionId Competition = FourClubLeague.Norhaven.Competition;
    public static readonly SeasonId FoundingSeason = FourClubLeague.Norhaven.FoundingSeason;

    internal static SeasonId SeasonIdFor(int year) => FourClubLeague.Norhaven.SeasonIdFor(year);
    internal static FixtureId FixtureIdFor(int year, int slot) => FourClubLeague.Norhaven.FixtureIdFor(year, slot);

    public static bool IsEnrolled(WorldState world) => FourClubLeague.Norhaven.IsEnrolled(world);
}

public sealed partial class CampaignSimulator
{
    public string? VeylandSeasonPlanningProblem { get; private set; }
    public string? NorhavenSeasonPlanningProblem { get; private set; }

    public static void OpenVeylandLeague(WorldState world, IReadOnlyList<ClubId> clubs) =>
        OpenFourClubLeague(world, clubs, FourClubLeague.Veyland);

    /// <summary>
    /// Opens the founding Norhaven League season for four distinct clubs whose grounds are in Norhaven (the national select side is
    /// not eligible). Round dates avoid every day on which a participant or a national friendly already has a fixture.
    /// </summary>
    public static void OpenNorhavenLeague(WorldState world, IReadOnlyList<ClubId> clubs)
    {
        if (clubs.Contains(PilotWorldGeography.NorhavenSelect))
            throw new InvalidOperationException("The Norhaven League requires four distinct clubs with grounds in Norhaven.");
        OpenFourClubLeague(world, clubs, FourClubLeague.Norhaven);
    }

    private static void OpenFourClubLeague(WorldState world, IReadOnlyList<ClubId> clubs, FourClubLeague league)
    {
        if (league.IsEnrolled(world) || clubs.Count != 4 || clubs.Distinct().Count() != 4
            || clubs.Any(NationsCup.IsSelect)
            || clubs.Any(id => !world.Clubs.TryGetValue(id, out var club) || club.HomeVenueId is not { } venueId
                || !world.Venues.TryGetValue(venueId, out var venue) || !world.Cities.TryGetValue(venue.CityId, out var city)
                || city.CountryId != league.Country))
            throw new InvalidOperationException($"The {league.Name} requires four distinct clubs with grounds in {league.CountryName}.");

        IReadOnlyList<IReadOnlyList<(int Home, int Away)>> rounds = new (int, int)[][]
        {
            new[] { (0, 3), (1, 2) }, new[] { (2, 0), (3, 1) }, new[] { (0, 1), (2, 3) },
            new[] { (3, 0), (2, 1) }, new[] { (0, 2), (1, 3) }, new[] { (1, 0), (3, 2) }
        };
        var dates = FourClubRoundDates(world, clubs, rounds.Count, world.CurrentDate)
            ?? throw new InvalidOperationException($"No opening dates are available for the {league.Name}.");
        if (league.Competition == SerrandiaPyramid.Lower)
        {
            var occupied = world.Fixtures.Where(fixture => fixture.Kind == FootballFixtureKind.NationalFriendly
                    || clubs.Contains(fixture.HomeClubId) || clubs.Contains(fixture.AwayClubId)).Select(fixture => fixture.Date).ToHashSet();
            var span = SerrandiaCalendar.Window(world.CurrentDate, occupied)
                ?? throw new InvalidOperationException("The inland division has no free opening window.");
            dates = SerrandiaCalendar.InlandDates(span[0]);
        }
        var fixtures = PlanFixtures(rounds, clubs, dates, (_, slot) => league.FixtureIdFor(0, slot));
        var season = new LeagueSeason(league.FoundingSeason, league.Competition, league.Name,
            dates[0].Year.ToString(CultureInfo.InvariantCulture), clubs.ToArray(), fixtures.Select(item => item.Id).ToArray())
        { Provenance = DataProvenance.Fictional };
        if (!TryAddFourClubSeason(world, league, season, fixtures))
            throw new InvalidOperationException($"A founding season or fixture identifier for {league.CountryName} is already in use.");
    }

    private static FourClubLeague LocalLeague(SandboxCountry c) =>
        new(c.League,c.Name,new CompetitionId(c.Key("competition")),new CountryId(c.Key("country")),c.Number);

    public static void OpenSandboxLeague(WorldState world,SandboxCountry country,IReadOnlyList<ClubId> clubs)
    {
        if (country.Number is < 9001 or > 9099 || country.Rounds != 6 || world.Sandbox != null ||
            !country.Ends.Select(t=>new ClubId(country.Key("club",t.Number))).SequenceEqual(clubs))
            throw new InvalidDataException("Sandbox schedule");
        OpenFourClubLeague(world,clubs,LocalLeague(country));
    }

    private void PlanNextVeylandSeason()
    {
        if (TryPlanNextFourClubSeason(FourClubLeague.Veyland, out var problem)) VeylandSeasonPlanningProblem = problem;
    }

    /// <remarks>
    /// Also plans installed regional leagues (see <see cref="PlanNextRegionalSeasons"/>), so the central day loop needs no change:
    /// this runs on the first day advanced and right after any season completes, exactly when regional leagues need planning.
    /// </remarks>
    private void PlanNextNorhavenSeason()
    {
        if (TryPlanNextFourClubSeason(FourClubLeague.Norhaven, out var problem)) NorhavenSeasonPlanningProblem = problem;
        PlanNextRegionalSeasons();
        if (_world.Sandbox is { } project)
            foreach (var country in project.Countries)
            {
                var league = LocalLeague(country);
                if (TryPlanNextFourClubSeason(league,out var blocked))
                    _regionalSeasonPlanningProblems[league.Competition] = blocked;
            }
    }

    private readonly Dictionary<CompetitionId, string?> _regionalSeasonPlanningProblems = new();

    /// <summary>
    /// The latest planning outcome of each active regional league: null after a season was planned, otherwise why none was added.
    /// Leagues that have not needed planning since this simulator was created are absent.
    /// </summary>
    public IReadOnlyDictionary<CompetitionId, string?> RegionalSeasonPlanningProblems => _regionalSeasonPlanningProblems;

    /// <summary>
    /// Opens the founding season of an installed regional league (see <see cref="RegionalLeagueCatalog"/>). The clubs must be the
    /// catalog roster (in any order; the order given fixes the round slots), all with grounds in the league's country, and the
    /// competition must not already have any season in the world. Round dates avoid every day on which a participant or a national
    /// friendly already has a fixture. On failure nothing is added.
    /// </summary>
    public static void OpenRegionalLeague(WorldState world, CompetitionId competition, IReadOnlyList<ClubId> clubs)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(clubs);
        var definition = RegionalLeagueCatalog.Find(competition)
            ?? throw new InvalidOperationException($"Competition {competition.Value} is not an installed regional league.");
        if (clubs.Count != definition.Clubs.Count || !clubs.ToHashSet().SetEquals(definition.Clubs))
            throw new InvalidOperationException($"The {definition.Name} must open with exactly its catalog roster of {definition.Clubs.Count} clubs.");
        if (world.Seasons.Any(season => season.CompetitionId == competition))
            throw new InvalidOperationException($"The {definition.Name} already has a season in this world.");
        if (competition == SerrandiaPyramid.Lower)
        {
            var upper = world.Seasons.FirstOrDefault(season => season.Id == SerrandiaPyramid.FoundingUpper);
            if (upper is null || world.Fixtures.Any(fixture => upper.FixtureIds.Contains(fixture.Id) && fixture.Date <= world.CurrentDate))
                throw new InvalidOperationException("The Serrandia inland division must open with the founding coast season before its first round.");
        }
        var id = competition.Value;
        if (world.Clubs.Keys.Any(item => item.Value == id) || world.Countries.Keys.Any(item => item.Value == id)
            || world.Cities.Keys.Any(item => item.Value == id) || world.Venues.Keys.Any(item => item.Value == id)
            || world.Organizations.Keys.Any(item => item.Value == id) || world.Characters.Keys.Any(item => item.Value == id))
            throw new InvalidOperationException($"The {definition.Name} competition identifier is already used by another record.");
        OpenFourClubLeague(world, clubs, definition.League);
    }

    /// <summary>
    /// Active regional leagues are derived, never stored: a competition is active when the world records its founding season and
    /// the installed catalog defines it. Worlds without such a season (every campaign and save that predates the catalog) return
    /// before the catalog is read, so they are scheduled exactly as before. A founding season whose roster no longer matches the
    /// catalog is reported and left alone. Identifiers come only from each league's namespace; no world identifier is drawn.
    /// </summary>
    private void PlanNextRegionalSeasons()
    {
        if (!_recurringPilotSeasons) return;
        var recorded = _world.Seasons.Select(season => season.CompetitionId)
            .Where(competition => !FourClubLeague.IsBuiltIn(competition)).ToHashSet();
        if (recorded.Count == 0) return;

        foreach (var definition in RegionalLeagueCatalog.Installed)
        {
            if (!recorded.Contains(definition.Competition) || !definition.League.IsEnrolled(_world)) continue;
            if (SerrandiaPyramid.IsEnrolled(_world))
            {
                if (definition.Competition == SerrandiaPyramid.Lower) continue;
                if (definition.Competition == SerrandiaPyramid.Upper)
                {
                    var lower = RegionalLeagueCatalog.Find(SerrandiaPyramid.Lower)!;
                    PlanNextPyramidSeasons((definition, lower));
                    continue;
                }
            }
            var founding = _world.Seasons.First(season => season.Id == definition.FoundingSeason);
            if (!founding.Participants.ToHashSet().SetEquals(definition.Clubs))
            {
                _regionalSeasonPlanningProblems[definition.Competition] =
                    $"The {definition.Name} founding season no longer matches the installed catalog roster.";
                continue;
            }

            try
            {
                if (TryPlanNextFourClubSeason(definition.League, out var problem))
                    _regionalSeasonPlanningProblems[definition.Competition] = problem;
            }
            catch (InvalidOperationException exception)
            {
                // TryAddFourClubSeason has already removed the fixtures it added, so no orphan remains.
                _regionalSeasonPlanningProblems[definition.Competition] = exception.Message;
            }
        }
    }

    /// <summary>
    /// Plans the next season once the latest one is complete. Returns false (leaving the planning problem untouched) when the
    /// option is off, the league is not enrolled, or its latest season is still being played.
    /// </summary>
    private bool TryPlanNextFourClubSeason(FourClubLeague league, out string? problem)
    {
        problem = null;
        if (!_recurringPilotSeasons || !league.IsEnrolled(_world)) return false;
        var seasons = _world.Seasons.Where(season => season.CompetitionId == league.Competition).ToList();
        var founding = seasons[0];
        var last = seasons[^1];
        if (!last.IsComplete) return false;

        var rounds = FoundingSlotRounds(founding);
        if (rounds is null || last.CompletedOn is not { } completed
            || !last.Participants.ToHashSet().SetEquals(founding.Participants))
        {
            problem = $"The {league.Name} needs a completed season and the four founding clubs.";
            return true;
        }
        var dates = FourClubRoundDates(_world, founding.Participants, rounds.Count, completed > _world.CurrentDate ? completed : _world.CurrentDate);
        if (dates is null)
        {
            problem = $"No conflict-free round dates are available for the {league.Name}.";
            return true;
        }
        var year = dates[0].Year;
        var name = year.ToString(CultureInfo.InvariantCulture);
        if (seasons.Any(season => season.Name == name))
        {
            problem = $"The {league.Name} already has a season named {name}.";
            return true;
        }
        var fixtures = PlanFixtures(PilotLeagueCalendar.Rotate(rounds, seasons.Count), founding.Participants, dates, league.FixtureIdFor);
        var season = CreateSeason(last, league.SeasonIdFor(year), name, founding.Participants, fixtures);
        if (!TryAddFourClubSeason(_world, league, season, fixtures))
            problem = $"A generated {league.CountryName} season or fixture identifier is already in use.";
        return true;
    }

    /// <summary>
    /// Round dates on which no participant already plays and no national friendly is staged, so a club never has two matches on
    /// one day across competitions.
    /// </summary>
    private static IReadOnlyList<DateOnly>? FourClubRoundDates(WorldState world, IReadOnlyList<ClubId> clubs, int roundCount, DateOnly after)
    {
        var participants = clubs.ToHashSet();
        var occupied = world.Fixtures.Where(fixture => fixture.Kind == FootballFixtureKind.NationalFriendly
            || participants.Contains(fixture.HomeClubId) || participants.Contains(fixture.AwayClubId)).Select(fixture => fixture.Date).ToHashSet();
        return PilotLeagueCalendar.ScheduleRounds(roundCount, after, occupied.Contains);
    }

    private static bool TryAddFourClubSeason(WorldState world, FourClubLeague league, LeagueSeason season, IReadOnlyList<Fixture> fixtures)
    {
        var occupied = world.Fixtures.Select(fixture => fixture.Id.Value)
            .Concat(world.Seasons.Select(item => item.Id.Value)).Concat(world.Seasons.Select(item => item.CompetitionId.Value))
            .Concat(world.Clubs.Keys.Select(id => id.Value)).Append(league.Competition.Value).ToHashSet();
        if (fixtures.Select(fixture => fixture.Id.Value).Append(season.Id.Value).Any(id => !occupied.Add(id))) return false;
        var fixturesBefore = world.Fixtures.Count;
        world.Fixtures.AddRange(fixtures);
        try
        {
            world.AddSeason(season);
        }
        catch (InvalidOperationException)
        {
            // A rejected season must not leave its fixtures behind as orphans; the error is still reported to the caller.
            world.Fixtures.RemoveRange(fixturesBefore, world.Fixtures.Count - fixturesBefore);
            throw;
        }
        return true;
    }
}
