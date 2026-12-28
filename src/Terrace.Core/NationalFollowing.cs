using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>A personal affiliation attached to the booked national friendly.
/// The side followed does not determine the trip's point of departure or a club membership.</summary>
public sealed record NationalFollowing(FixtureId Fixture,EventId Agreement,ClubId? Team,DateOnly Day,EventId Note)
{
    public const string Evidence="PrivateNationalFollowing";
    public const int Hours=1;
    public bool SharesAllocation(Fixture fixture,MatchdayVenue? end) =>
        fixture.Id!=Fixture && fixture.Id!=NationsCup.Second && fixture.Id!=NationsCup.Third ||
        end==MatchdayVenue.Home && Team==fixture.HomeClubId ||
        end==MatchdayVenue.Away && Team==fixture.AwayClubId;
    public Guid[] Sources(CharacterId fan)=>[fan.Value,Fixture.Value,Agreement.Value,
        ..Team is { } team ? new[]{team.Value} : []];
    public string Caption(WorldState world)
    {
        var filed=world.Nations is {} cup && cup.Opening==Fixture &&
            (world.NorthernFile==null || Note.Value==Guid.Empty ||
                world.History.FindIndex(e=>e.Id==cup.Record)<world.History.FindIndex(e=>e.Id==Note));
        var title=filed ? NationsCup.Title : "National friendly";
        return title+(Team is { } team ? $" · I support {world.Clubs[team].Name}." : " · I will watch as a neutral.");
    }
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
        (fixture.Kind==FootballFixtureKind.NationalFriendly && career.National is {} side &&
            FollowingDate(side,fixture) && (fixture.Id==side.Fixture || side.Team==null ||
                side.Team==fixture.HomeClubId || side.Team==fixture.AwayClubId)
            ? MatchdayVenue.Away : null);
}
