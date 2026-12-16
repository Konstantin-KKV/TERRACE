using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>A personal affiliation attached to the booked national friendly.
/// The side followed does not determine the trip's point of departure or a club membership.</summary>
public sealed record NationalFollowing(FixtureId Fixture,EventId Agreement,ClubId? Team,DateOnly Day,EventId Note)
{
    public const string Evidence="PrivateNationalFollowing";
    public const int Hours=1;
    public bool SharesAllocation(Fixture fixture,MatchdayVenue? end) =>
        fixture.Id!=Fixture || end==MatchdayVenue.Home && Team==fixture.HomeClubId ||
        end==MatchdayVenue.Away && Team==fixture.AwayClubId;
    public Guid[] Sources(CharacterId fan)=>[fan.Value,Fixture.Value,Agreement.Value,
        ..Team is { } team ? new[]{team.Value} : []];
    public string Caption(WorldState world)=>Team is { } team
        ? $"National friendly · I support {world.Clubs[team].Name}." : "National friendly · I will watch as a neutral.";
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public NationalFollowing? National {get;set;}
}

public sealed partial class WorldState
{
    // The local ticket or cross-border journey keeps the existing travel
    // basis. A third-country observer can opt in and travel independently.
    public MatchdayVenue? PersonalTravelSide(PersonalCareer career,Fixture fixture,ClubId origin) =>
        SupporterVenueOf(origin,fixture) ??
        (fixture.Kind==FootballFixtureKind.NationalFriendly && career.National?.Fixture==fixture.Id
            ? MatchdayVenue.Away : null);
}
