using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum ClubResponse { Follow, Pause, Return }

/// <summary>Two actual passport entries anchor a voluntary, private following.
/// A separate ticket can reference only an active entry. The primary club stays on the character.</summary>
public sealed record ClubFollowing(ClubId Primary, ClubId Other, EventId Home, EventId Away, DateOnly On,
    ClubResponse Response, EventId? Prior, EventId Record)
{
    public const string Evidence = "PrivateClubFollowing";
    public bool Active() => Response != ClubResponse.Pause;
    public string Caption() => FormattableString.Invariant(
        $"Two grounds · {Response} · {On:yyyy-MM-dd} · primary unchanged");
    public Guid[] References(CharacterId fan) =>
        [fan.Value,Primary.Value,Other.Value,Home.Value,Away.Value,..Prior.HasValue ? new[]{Prior.Value.Value} : []];

    public static bool Covers(WorldState world, ClubId home, ClubId other) =>
        home != other && GroundTransfer.Pilot(world) && world.Clubs.TryGetValue(home,out var a) &&
        world.Clubs.TryGetValue(other,out var b) && a.Provenance == DataProvenance.Fictional &&
        b.Provenance == DataProvenance.Fictional && world.CountryOf(home) is { } country &&
        world.CountryOf(other)?.Id == country.Id && a.City != b.City;

    public static bool ThirdGround(WorldState world, ClubFollowing current, Fixture match) =>
        match.Kind == FootballFixtureKind.Club && match.AwayClubId == current.Other &&
        match.HomeClubId != current.Primary && match.HomeClubId != current.Other &&
        Covers(world,current.Primary,match.HomeClubId);

    public static ClubFollowing? Choice(WorldState world, PersonalCareer career, ClubId other, DateOnly on,
        ClubFollowing? previous)
    {
        var primary = world.Characters[career.CharacterId].ClubAffinity;
        if (!Covers(world,primary,other) || previous != null && previous.On >= on) return null;
        if (previous?.Active() == true)
            return previous with { Response=ClubResponse.Pause, On=on, Prior=previous.Record, Record=default };
        var games = world.Fixtures.Where(f => f.Kind == FootballFixtureKind.Club && f.Date <= on && f.Result != null &&
            (f.HomeClubId == primary && f.AwayClubId == other || f.HomeClubId == other && f.AwayClubId == primary))
            .Select(f => f.Id).ToHashSet();
        var stamps = world.PassportStamps.Where(s => s.CharacterId == career.CharacterId &&
            s.Date >= career.StartedOn && s.Date <= on && games.Contains(s.FixtureId))
            .OrderByDescending(s => s.Date).ThenBy(s => s.FixtureId.Value).ToList();
        var home = stamps.FirstOrDefault(s => s.Venue == MatchdayVenue.Home && s.HostClubId == primary);
        var away = stamps.FirstOrDefault(s => s.Venue == MatchdayVenue.Away && s.HostClubId == other);
        if (home == null || away == null || home.Date == away.Date ||
            previous != null && away.Date <= previous.On && home.Date <= previous.On) return null;
        return new(primary,other,home.HistoryId,away.HistoryId,on,previous == null ? ClubResponse.Follow : ClubResponse.Return,
            previous?.Record,default);
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ClubFollowing>? OtherClubs { get; set; }
    public ClubFollowing? LatestClub(ClubId team) => OtherClubs?.LastOrDefault(e => e.Other == team);
}
