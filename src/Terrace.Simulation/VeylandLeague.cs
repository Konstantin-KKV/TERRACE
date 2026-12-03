using System.Globalization;
using Terrace.Core;

namespace Terrace.Simulation;

public static class VeylandLeague
{
    public const string Name = "Veyland League";
    public static readonly CompetitionId Competition = new(Guid.Parse("50000000-0000-0000-0000-000000000003"));
    public static readonly SeasonId FoundingSeason = SeasonIdFor(0);

    internal static SeasonId SeasonIdFor(int year) => new(Guid.Parse($"51000000-0000-0002-{year:D4}-000000000001"));
    internal static FixtureId FixtureIdFor(int year, int slot) => new(Guid.Parse($"40000000-0000-0002-{year:D4}-{slot:x12}"));

    public static bool IsEnrolled(WorldState world) => world.Seasons.Any(season =>
        season.Id == FoundingSeason && season.CompetitionId == Competition);
}

public sealed partial class CampaignSimulator
{
    public string? VeylandSeasonPlanningProblem { get; private set; }

    public static void OpenVeylandLeague(WorldState world, IReadOnlyList<ClubId> clubs)
    {
        if (VeylandLeague.IsEnrolled(world) || clubs.Count != 4 || clubs.Distinct().Count() != 4
            || clubs.Any(id => !world.Clubs.TryGetValue(id, out var club) || club.HomeVenueId is not { } venueId
                || !world.Venues.TryGetValue(venueId, out var venue) || !world.Cities.TryGetValue(venue.CityId, out var city)
                || city.CountryId != InternationalExchangeCatalogue.VeylandCountry))
            throw new InvalidOperationException("The Veyland League requires four distinct clubs with grounds in Veyland.");

        IReadOnlyList<IReadOnlyList<(int Home, int Away)>> rounds = new (int, int)[][]
        {
            new[] { (0, 3), (1, 2) }, new[] { (2, 0), (3, 1) }, new[] { (0, 1), (2, 3) },
            new[] { (3, 0), (2, 1) }, new[] { (0, 2), (1, 3) }, new[] { (1, 0), (3, 2) }
        };
        var dates = VeylandRoundDates(world, clubs, rounds.Count, world.CurrentDate)
            ?? throw new InvalidOperationException("No opening dates are available for the Veyland League.");
        var fixtures = PlanFixtures(rounds, clubs, dates, (_, slot) => VeylandLeague.FixtureIdFor(0, slot));
        var season = new LeagueSeason(VeylandLeague.FoundingSeason, VeylandLeague.Competition, VeylandLeague.Name,
            dates[0].Year.ToString(CultureInfo.InvariantCulture), clubs.ToArray(), fixtures.Select(item => item.Id).ToArray())
        { Provenance = DataProvenance.Fictional };
        if (!TryAddVeylandSeason(world, season, fixtures))
            throw new InvalidOperationException("A founding season or fixture identifier for Veyland is already in use.");
    }

    private void PlanNextVeylandSeason()
    {
        if (!_recurringPilotSeasons || !VeylandLeague.IsEnrolled(_world)) return;
        var seasons = _world.Seasons.Where(season => season.CompetitionId == VeylandLeague.Competition).ToList();
        var founding = seasons[0];
        var last = seasons[^1];
        if (!last.IsComplete) return;

        var rounds = FoundingSlotRounds(founding);
        if (rounds is null || last.CompletedOn is not { } completed
            || !last.Participants.ToHashSet().SetEquals(founding.Participants))
        {
            VeylandSeasonPlanningProblem = "The Veyland League needs a completed season and the four founding clubs.";
            return;
        }
        var dates = VeylandRoundDates(_world, founding.Participants, rounds.Count, completed > _world.CurrentDate ? completed : _world.CurrentDate);
        if (dates is null)
        {
            VeylandSeasonPlanningProblem = "No conflict-free round dates are available for the Veyland League.";
            return;
        }
        var year = dates[0].Year;
        var name = year.ToString(CultureInfo.InvariantCulture);
        if (seasons.Any(season => season.Name == name))
        {
            VeylandSeasonPlanningProblem = $"The Veyland League already has a season named {name}.";
            return;
        }
        var fixtures = PlanFixtures(PilotLeagueCalendar.Rotate(rounds, seasons.Count), founding.Participants, dates, VeylandLeague.FixtureIdFor);
        var season = CreateSeason(last, VeylandLeague.SeasonIdFor(year), name, founding.Participants, fixtures);
        VeylandSeasonPlanningProblem = TryAddVeylandSeason(_world, season, fixtures)
            ? null : "A generated Veyland season or fixture identifier is already in use.";
    }

    private static IReadOnlyList<DateOnly>? VeylandRoundDates(WorldState world, IReadOnlyList<ClubId> clubs, int roundCount, DateOnly after)
    {
        var participants = clubs.ToHashSet();
        var occupied = world.Fixtures.Where(fixture => fixture.Kind == FootballFixtureKind.NationalFriendly
            || participants.Contains(fixture.HomeClubId) || participants.Contains(fixture.AwayClubId)).Select(fixture => fixture.Date).ToHashSet();
        return PilotLeagueCalendar.ScheduleRounds(roundCount, after, occupied.Contains);
    }

    private static bool TryAddVeylandSeason(WorldState world, LeagueSeason season, IReadOnlyList<Fixture> fixtures)
    {
        var occupied = world.Fixtures.Select(fixture => fixture.Id.Value)
            .Concat(world.Seasons.Select(item => item.Id.Value)).Concat(world.Seasons.Select(item => item.CompetitionId.Value))
            .Concat(world.Clubs.Keys.Select(id => id.Value)).Append(VeylandLeague.Competition.Value).ToHashSet();
        if (fixtures.Select(fixture => fixture.Id.Value).Append(season.Id.Value).Any(id => !occupied.Add(id))) return false;
        world.Fixtures.AddRange(fixtures);
        world.AddSeason(season);
        return true;
    }
}
