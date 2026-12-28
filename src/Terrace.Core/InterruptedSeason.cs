namespace Terrace.Core;

/// <summary>A postponed opening programme. Only a ground agreement turns
/// its dated notices into playable fixtures. No ticket is sold against a notice.</summary>
public sealed record InterruptedSeason(DateOnly On, EventId Notice, Guid Removal, GroundShare? Share = null,
    EventId? Reissued = null)
{
    public const string Halt = "NorthportSeasonInterrupted", Backing = "MillYardShare", Return = "NorhavenCupReissued";
    public const string RemovalAccount = "Temporary supporters room", ShareAccount = "Mill Yard reservation";
    public const string Unavailable = "Harbour Field and ordinary Northport exchanges are unavailable.";
    public const decimal Relocation = 360m, Rent = 80m;
    public const string Room = "Millhaven reading room";
    private static Guid Key(int n) => Guid.Parse($"7a180000-0000-0115-0000-{n:x12}");
    public static readonly WorldCity Town = new(new CityId(Key(1)),HarbourLease.Norhaven,"Millhaven",DataProvenance.Fictional);
    public static readonly WorldVenue Yard = new(new VenueId(Key(2)),Town.Id,"Mill Yard",DataProvenance.Fictional);
    public static readonly WorldVenue Park = new(new VenueId(Key(3)),Town.Id,"Ferrybank Park",DataProvenance.Fictional);
    public static readonly FootballClub TownClub = new(new ClubId(Key(4)),"Ferrybank Town",Town.Name)
        { Ground=Park.Name,HomeVenueId=Park.Id,Provenance=DataProvenance.Fictional };
    public static readonly VenueId Harbour = new(Guid.Parse("73000000-0000-0000-0000-000000000006"));
    public static readonly FixtureId First = new(Key(5)), Second = new(Key(6));
    public static readonly CompetitionId Cup = new(Key(7));
    public static readonly SeasonId Edition = new(Key(8));
    public static bool IsRecord(string type) => type is Halt or Backing or Return;
    public DateOnly Review() => On.AddDays(21);
    public DateOnly Release() => Share==null ? On.AddDays(56) : Review();
    public int Places() => Share==null ? 1 : 2;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CupSlot? Saturday { get; init; }

    public Fixture[] Programme()
    {
        var dates=Printed();
        if (Saturday!=null) dates[1]=dates[1] with {Date=Saturday.To};
        return dates;
    }

    public Fixture[] Printed() =>
    [
        new(First,HarbourLease.Northport,TownClub.Id,Release().AddDays(7))
            {VenueId=Yard.Id,Provenance=DataProvenance.Simulated},
        new(Second,TownClub.Id,HarbourLease.Northport,Release().AddDays(21))
            {VenueId=Park.Id,Provenance=DataProvenance.Simulated}
    ];
    public LeagueSeason Season() => new(Edition,Cup,"Norhaven · Harbour Cup",On.Year.ToString(),
        [HarbourLease.Northport,TownClub.Id],[First,Second]) {Provenance=DataProvenance.Simulated};

    public IEnumerable<FinancialTransaction> Payments()
    {
        yield return new(Removal,On,-Relocation,HarbourLease.Assembly.Value.ToString(),Room,RemovalAccount);
        if (Share is { } s)
            yield return new(s.Payment,s.On,-Rent,s.Group.Value.ToString(),Yard.Name,ShareAccount);
    }

    public IEnumerable<HistoricalEvent> Evidence()
    {
        yield return new(Notice,On,Halt,FormattableString.Invariant(
            $"Fictional conflict in Norhaven · Harbour Field closed. Cup dates {On.AddDays(9):yyyy-MM-dd} and {On.AddDays(23):yyyy-MM-dd} suspended. Northport supporters relocated to Millhaven. Room cost {Relocation}."),
            [HarbourLease.Northport.Value,HarbourLease.Assembly.Value,HarbourLease.Norhaven.Value,PrintResidency.Port.Value,
                Town.Id.Value,Harbour.Value,Cup.Value,Removal]);
        if (Share is { } s)
            yield return new(s.Record,s.On,Backing,FormattableString.Invariant(
                $"Mill Yard · {Rent} paid to reserve the first available dates. Two group places."),
                [Notice.Value,s.Group.Value,Yard.Id.Value,s.Payment]);
        if (Reissued is { } id)
        {
            var games=Printed();
            yield return new(id,Release(),Return,FormattableString.Invariant(
                $"Harbour Cup · Mill Yard {games[0].Date:yyyy-MM-dd} · Ferrybank Park {games[1].Date:yyyy-MM-dd}. Group places at Mill Yard · {Places()}. Harbour Field remains closed."),
                [Notice.Value,(Share?.Record??Notice).Value,Cup.Value,Edition.Value,First.Value,Second.Value,Yard.Id.Value,Park.Id.Value]);
        }
    }
}

public sealed record GroundShare(OrganizationId Group,DateOnly On,Guid Payment,EventId Record);

public sealed partial class WorldState
{
    public InterruptedSeason? Interruption { get; set; }
}
