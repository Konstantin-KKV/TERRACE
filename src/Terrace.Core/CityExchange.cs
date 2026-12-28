using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>One private exchange for each pair of distinct home games. Neither
/// party receives a passport stamp or a ticket for the other's ground.</summary>
public sealed record CityExchange(CharacterId Friend, OrganizationId Circle, EventId Introduction,
    EventId Mine, EventId Theirs, CityId City, DateOnly Played, DateOnly On, EventId Action, EventId Receipt)
{
    public const string Evidence = "TwoHomeProgrammes";
    public const int Window = 7;

    public Guid[] Sources(CharacterId me) =>
        [me.Value, Friend.Value, Circle.Value, City.Value, Introduction.Value, Mine.Value, Theirs.Value, Action.Value];

    public string Summary() => FormattableString.Invariant($"Two home programmes / {Played:yyyy-MM-dd} / {On:yyyy-MM-dd}");

    public static bool Neighbours(WorldState world, PassportStamp first, PassportStamp second,
        Fixture one, Fixture two, CityId city) =>
        first.Date == second.Date && first.Venue == MatchdayVenue.Home && second.Venue == MatchdayVenue.Home &&
        first.CharacterId != second.CharacterId && first.FixtureId == one.Id && second.FixtureId == two.Id &&
        one.Kind == FootballFixtureKind.Club && two.Kind == FootballFixtureKind.Club &&
        one.Date == first.Date && two.Date == second.Date && one.Result.HasValue && two.Result.HasValue &&
        one.HomeClubId != two.HomeClubId && first.HostClubId == one.HomeClubId && second.HostClubId == two.HomeClubId &&
        world.GroundIdOf(one) is { } a && world.GroundIdOf(two) is { } b && a != b &&
        world.Venues.TryGetValue(a, out var from) && world.Venues.TryGetValue(b, out var to) &&
        from.CityId == city && to.CityId == city;
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<CityExchange>? CityExchanges { get; set; }
}
