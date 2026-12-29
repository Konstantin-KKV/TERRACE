using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum SectionDisplay { Shown, Football, Unavailable, Closed }

/// <summary>Recorded decision and cost of one paper reproduction and one hall ticket. No claim on personal money.</summary>
public sealed record SectionPrint(OrganizationId Owner,Guid Match,SectionGame Game,DateOnly Day,DateOnly Ordered,
    StandDesignId Design,int Revision,EventId Artwork,CharacterId Volunteer,CharacterId Signer,GovernanceKind Rule,
    int Seats,int Required,int Support,decimal Treasury,decimal FootballReserve,int Cells,decimal Ticket)
{
    public const string OrderedType="GroupSectionOrder", SettledType="GroupSectionResult", DebitType="Section display";
    public const int Gap=7;
    // The pilot reproduces a single copy in paper, one unit per visible card.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public CarriedPrint? Carry { get; init; }
    [JsonIgnore] public decimal Cost => (Carry == null ? Cells : 0) + Ticket;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SectionDisplay? Result { get; init; }

    public static int Paper(StandDesignRevision revision) => StandDesignGeometry.Pattern(
        revision.Rows,revision.Columns,revision.Layers).Sum(row => row.Count(c => c!=StandDesignGeometry.EmptyCell));
    public static bool Original(StandDesignRevision revision) => revision.Layers.All(layer => layer.LocalMosaic==null);
    public bool Approved() => Enum.IsDefined(Rule) && Seats>0 && Support>=Required && Support<=Seats && Required==
        (Rule switch {GovernanceKind.SingleLeader=>1, GovernanceKind.Democratic=>Seats/2+1, _=>(2L*Seats+2)/3})
        && (Rule!=GovernanceKind.SingleLeader || Seats==1);

    // Event links seal the reviewed edition and vote. Settling never changes the order key.
    private Guid Key(string kind) => new(SHA256.HashData(Encoding.UTF8.GetBytes(kind+"/v1/"+
        JsonSerializer.Serialize(this with { Result = null }))).AsSpan(0,16));

    public EventId OrderId() => new(Key(OrderedType));

    public FinancialTransaction Payment() => new(Key(DebitType),Ordered,-Cost,Owner.Value.ToString(),
        $"Section/{Match:N}",DebitType);

    public HistoricalEvent Evidence(SectionFixture fixture,bool settled)
    {
        var type = settled ? SettledType : OrderedType;
        var description = settled
            ? FormattableString.Invariant($"{fixture.Section.Code} · {fixture.Section.Hall} · {fixture.Home}–{fixture.Away} · {Result}")
            : FormattableString.Invariant($"{fixture.Section.Code} · {Day:yyyy-MM-dd} · r{Revision} · {Support}/{Seats} · {Cost:G29}");
        Guid[] links = [Owner.Value,Match,Design.Value,Artwork.Value,Volunteer.Value,Signer.Value,Payment().Id];
        if (Carry is { } saved) links = [..links,saved.Original.Value];
        if (settled) links = [..links,Key(OrderedType)];
        return new(new EventId(Key(settled ? type+"/"+Result : type)),settled ? Day : Ordered,type,description,links)
            { RestrictedTo = [Owner], Provenance = DataProvenance.Simulated };
    }
}

public sealed partial class WorldState
{
    public List<SectionPrint> SectionPrints { get; } = [];
    public bool SectionDuty(CharacterId member,DateOnly day) => SectionPrints.Any(p =>
        p.Day==day && p.Volunteer==member && p.Result is null or SectionDisplay.Shown);
    public bool FootballOn(ClubId club,DateOnly day) => Fixtures.Any(f=>f.Date==day && SupporterVenueOf(club,f)!=null);
    public bool CourtDuty(CharacterId member,DateOnly day) => Career?.Sport?.Any(s =>
        s.Day==day && s.Result is null or CourtResult.Completed &&
        (s.Shift?.Volunteers.People().Contains(member)==true ||
            (s.Round?.Partners ?? s.Entered) is { } pair && (pair.First==member || pair.Second==member)))==true;
}
