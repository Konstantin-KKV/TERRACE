namespace Terrace.Core;

/// <summary>A single three-association round robin in the expanded pilot.
/// The scheduled international opener and existing supporter bookings stand.
/// Extra dates, grounds and participants are part of the signed programme.</summary>
public sealed record NationsCup(OrganizationId Organizer,FixtureId Opening,EventId Agreement,DateOnly Filed,
    DateOnly Northport, DateOnly Breakwater, Guid Transfer, EventId Record)
{
    public const decimal Cost=35m;
    public const string Evidence="ThreeNationsDraw", Account="Three nations entry", Title="Three Nations Cup";
    public static readonly CompetitionId Competition=new(Key(1));
    public static readonly SeasonId Edition=new(Key(2));
    public static readonly ClubId Veyland=new(Key(3));
    public static readonly FixtureId Second=new(Key(4)), Third=new(Key(5));
    public static readonly VenueId MainEnd=new(Guid.Parse("73000000-0000-0001-0000-000000000001"));
    public static readonly ClubId Domestic=new(Guid.Parse("10000000-0000-0000-0000-000000000006"));
    public static readonly ClubId Norhaven=new(Guid.Parse("10000000-0000-0000-0000-000000000007"));
    private static Guid Key(int i)=>new($"7a180000-0000-0278-0000-{i:x12}");

    public static bool IsSelect(ClubId id)=>id==Domestic || id==Norhaven || id==Veyland;
    public bool Includes(FixtureId id)=>id==Opening || id==Second || id==Third;
    public static FootballClub Visitors(WorldState w)
    {
        var venue=w.Venues[MainEnd];
        return new(Veyland,"Veyland Select",w.Cities[venue.CityId].Name)
            {Ground=venue.Name,HomeVenueId=venue.Id,Provenance=DataProvenance.Fictional};
    }
    public Fixture[] Games()=>[
        new(Second,Norhaven,Veyland,Northport)
            {VenueId=InterruptedSeason.Harbour,Kind=FootballFixtureKind.NationalFriendly,Provenance=DataProvenance.Simulated},
        new(Third,Veyland,Domestic,Breakwater)
            {VenueId=MainEnd,Kind=FootballFixtureKind.NationalFriendly,Provenance=DataProvenance.Simulated}
    ];
    public LeagueSeason Season()=>new(Edition,Competition,Title,Filed.Year.ToString(System.Globalization.CultureInfo.InvariantCulture),
        [Domestic,Norhaven,Veyland],[Opening,Second,Third]){Provenance=DataProvenance.Simulated};
    public FinancialTransaction Charge()=>new(Transfer,Filed,-Cost,Organizer.Value.ToString(),Title,Account);
    public HistoricalEvent Draw()=>new(Record,Filed,Evidence,FormattableString.Invariant(
        $"Three Nations Cup · Northport {Northport:yyyy-MM-dd} · Breakwater {Breakwater:yyyy-MM-dd}. The table decides the cup."),
        [Organizer.Value,Opening.Value,Agreement.Value,Second.Value,Third.Value,Domestic.Value,Norhaven.Value,Veyland.Value,
            Competition.Value,Edition.Value,InterruptedSeason.Harbour.Value,MainEnd.Value,Transfer]);
}

public sealed partial class WorldState
{
    public NationsCup? Nations {get;set;}

    public bool FollowingDate(NationalFollowing side,Fixture match)=>side.Fixture==match.Id ||
        Nations is {} cup && cup.Opening==side.Fixture && cup.Includes(match.Id);
}
