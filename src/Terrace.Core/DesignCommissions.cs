using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum ArtMotif { Block, Band, Checks, Wedge }
public enum ArtVerdict { Approved, Width, Contrast, Materials, Crew, Repeat, Motif, Centre, Monochrome }
public enum ArtIssuer { Group, Club, Publisher }
public enum ArtResult { Accepted, Rejected, Late, ClientCancelled, Withdrawn }

/// <summary>One fictional home-end commission. This pays for design labour only.
/// Accepted artwork grants the group in-campaign display and print use.</summary>
public sealed record ArtBrief(OrganizationId Client, CharacterId Artist, CharacterId Reviewer, CharacterId? Contributor,
    FixtureId Fixture, DateOnly Offered, DateOnly Deadline, bool Compact, int Reputation)
{
    public const int Window = 45;
    public const int PitchWindow = 90, PitchPremium = 3, PitchHours = 1;
    // The artist promises a specific motif before a client sets money aside.
    // Older noticeboard terms keep their original price, hours and receipt.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ArtMotif? Pitch { get; init; }
    // Client always owns the resulting display. A club office or a fictional
    // local publisher can fund the labour independently of the group's till.
    // The local press is keyed by its home city, not a municipal account.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ArtIssuer Issuer { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? Patron { get; init; }

    public static bool Allows(ArtIssuer issuer, bool compact, bool shared, ArtMotif? pitch) => issuer switch
    {
        ArtIssuer.Group => pitch == null || Enum.IsDefined(pitch.Value),
        ArtIssuer.Club => !compact && pitch == null,
        ArtIssuer.Publisher => compact && !shared && pitch == null,
        _ => false
    };

    public static Guid? PatronFor(WorldState world, ClubId club, ArtIssuer issuer)
    {
        if (club.Value == Guid.Empty || !world.Clubs.TryGetValue(club,out var home)) return null;
        if (issuer == ArtIssuer.Club) return club.Value;
        if (issuer == ArtIssuer.Publisher && home.HomeVenueId is { } ground &&
            world.Venues.TryGetValue(ground,out var venue) && venue.CityId.Value != Guid.Empty &&
            world.Cities.ContainsKey(venue.CityId)) return venue.CityId.Value;
        return null;
    }

    public static decimal AnnualLimit(ArtIssuer issuer) => issuer switch
    {
        ArtIssuer.Club => 45m, ArtIssuer.Publisher => 28m, _ => 0m
    };

    private const string PatronPrefix = "ArtFund/";
    public static bool IsPatronAccount(string? value) =>
        value?.StartsWith(PatronPrefix,StringComparison.OrdinalIgnoreCase) == true;
    [JsonIgnore] public string FundingAccount => Issuer == ArtIssuer.Group ? Client.Value.ToString() :
        FormattableString.Invariant($"{PatronPrefix}{(int)Issuer}/{Patron.GetValueOrDefault():N}/{Offered.Year}");
    internal Guid IssuerSeal() =>
        Seal(FormattableString.Invariant($"beneficiary/{Client.Value:N}/{Fixture.Value:N}/{FundingAccount}/{Budget:G29}/{Hours}/{Crew}"));

    public const int Lead = 4;
    [JsonIgnore] public int Width => Compact ? 6 : 10;
    [JsonIgnore] public int Crew => Compact ? 1 : 2;
    [JsonIgnore] public decimal Materials => Compact ? 24 : 38;
    [JsonIgnore] public decimal Budget => (Compact ? 10 : 16) + Math.Clamp(Reputation/3,0,6) + (Pitch.HasValue ? PitchPremium : 0)
        + (Issuer switch { ArtIssuer.Club => 4m, ArtIssuer.Publisher => 2m, _ => 0m });
    [JsonIgnore] public decimal ContributorPay => Contributor == null ? 0 : 4;
    [JsonIgnore] public decimal ArtistPay => Budget - ContributorPay;
    [JsonIgnore] public int Hours => (Compact ? 2 : 3) - (Contributor == null ? 0 : 1) + (Pitch.HasValue ? PitchHours : 0);
    public Guid[] Links(Guid? reserve) =>
        [Client.Value,Artist.Value,Reviewer.Value,Fixture.Value,
         Seal(FormattableString.Invariant($"{Offered.DayNumber}/{Deadline.DayNumber}/{Compact}/{Reputation}/{reserve.HasValue}")),
         .. Pitch is { } motif ? new[]{Seal(FormattableString.Invariant($"pitch/{(int)motif}"))} : Array.Empty<Guid>(),
         .. Issuer == ArtIssuer.Group ? Array.Empty<Guid>() : new[]{Patron.GetValueOrDefault(),IssuerSeal()},
         .. Contributor.HasValue ? new[]{Contributor.Value.Value} : Array.Empty<Guid>(),
         .. reserve.HasValue ? new[]{reserve.Value} : Array.Empty<Guid>()];

    internal static Guid Seal(string value) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes(value)).AsSpan(0,16));
}

/// <summary>Two rows of cards and a cut-out. In a joint job the collaborator supplies
/// the lower strip. Reconstruct the same workshop layers for review and issue.</summary>
public sealed record ArtCut(string Title, int Width, DesignColour Ground, DesignColour Ink,
    ArtMotif Shape, DesignMaterial Stock, int Position)
{
    public bool Valid() => WorkshopEntry.ValidName(Title) && Width is 6 or 10 && Enum.IsDefined(Ground) &&
        Enum.IsDefined(Ink) && Enum.IsDefined(Shape) && Stock is DesignMaterial.Paper or DesignMaterial.Card or DesignMaterial.Foil &&
        Position is >= -1 and <= 1;
    private static bool Light(DesignColour colour) => colour is DesignColour.White or DesignColour.Yellow or DesignColour.Orange;

    public DesignElement[] Layers(EventId job, CharacterId? contributor)
    {
        if (!Valid()) throw new InvalidOperationException("The design is incomplete.");
        Guid Layer(string role) => ArtBrief.Seal($"stand-art/{job.Value:N}/{role}");
        int start = (StandSurface.Lower.Columns-Width)/2;
        int mark = Width == 6 ? 4 : 6;
        int left = (StandSurface.Lower.Columns-mark)/2 + Position*(Width-mark)/2;
        var paper = new DesignElement(DesignElementKind.Cards,1,start,contributor == null ? 2 : 1,
            Width,Ground,DesignMaterial.Paper) { LayerId = Layer("field") };
        var motif = new DesignElement(DesignElementKind.Shape,1,left,2,mark,Ink,Stock)
        {
            Shape = Shape switch
            {
                ArtMotif.Wedge => DesignShape.Triangle, ArtMotif.Band => DesignShape.Diamond,
                _ => DesignShape.Rectangle
            },
            TransparencyPercent = Shape == ArtMotif.Checks ? 50 : 0, LayerId = Layer("mark")
        };
        if (contributor is not { } other) return [paper,motif];
        var edge = Light(Ground) ? (Ground == DesignColour.White ? DesignColour.Yellow : DesignColour.White)
            : (Ground == DesignColour.Black ? DesignColour.Red : DesignColour.Black);
        var strip = paper with { Row=2, Colour=edge, LayerId=Layer($"strip/{other.Value:N}") };
        return [paper,strip,motif];
    }

    public ArtVerdict Verdict(ArtBrief terms, decimal material, int hands, StandDesignRevision? previous) =>
        Width != terms.Width ? ArtVerdict.Width :
        terms.Pitch is { } motif && motif != Shape ? ArtVerdict.Motif :
        terms.Issuer == ArtIssuer.Club && Position != 0 ? ArtVerdict.Centre :
        terms.Issuer == ArtIssuer.Publisher && (Ground != DesignColour.White || Ink != DesignColour.Black) ? ArtVerdict.Monochrome :
        Light(Ink) == Light(Ground) ? ArtVerdict.Contrast :
        material > terms.Materials ? ArtVerdict.Materials : hands > terms.Crew ? ArtVerdict.Crew :
        previous != null && StandDesignGeometry.Pattern(previous.Rows,previous.Columns,previous.Layers).SequenceEqual(
            StandDesignGeometry.Pattern(StandSurface.Lower.Rows,StandSurface.Lower.Columns,Layers(default,terms.Contributor)))
            ? ArtVerdict.Repeat : ArtVerdict.Approved;
}

public sealed record ArtStudy(ArtCut Cut, DateOnly On, int Hours, decimal Materials, int Hands, int Quality, ArtVerdict Verdict,
    EventId Review = default)
{
    public Guid[] Links(ArtCommission job) =>
        [job.Terms.Artist.Value,job.Brief.Value,job.Terms.Reviewer.Value,
         ArtBrief.Seal(FormattableString.Invariant($"{Hours}/{Materials:G29}/{Hands}/{Quality}/{(int)Verdict}/{Cut.Width}/{(int)Cut.Ground}/{(int)Cut.Ink}/{(int)Cut.Shape}/{(int)Cut.Stock}/{Cut.Position}/{Cut.Title}"))];
}

public sealed record ArtClosure(ArtResult Result, DateOnly On, Guid Payment, Guid? Share, StandDesignId? Drawing,
    EventId Receipt = default)
{
    public Guid[] Links(ArtCommission contract) =>
        [contract.Terms.Artist.Value,contract.Brief.Value,contract.Reserve!.Value,Payment,
         ArtBrief.Seal(Result.ToString()),
         .. contract.Terms.Issuer == ArtIssuer.Group ? Array.Empty<Guid>() :
            new[]{contract.Terms.Client.Value,contract.Terms.Patron.GetValueOrDefault(),contract.Terms.IssuerSeal()},
         .. contract.Studies.Select(s => s.Review.Value),
         .. Share is { } share ? new[]{share} : Array.Empty<Guid>(),
         .. Drawing is { } id ? new[]{id.Value} : Array.Empty<Guid>()];
}

public sealed record ArtCommission(ArtBrief Terms, EventId Brief, Guid? Reserve, IReadOnlyList<ArtStudy> Studies,
    ArtClosure? Closure = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ArtCut? Draft { get; init; }
    public const string Held = "Design reserve", Returned = "Design release", Fee = "Design fee", Share = "Design collaboration";
    public const string Signed = "ArtBriefSigned", Declined = "ArtBriefDeclined", Reviewed = "ArtRevisionReviewed",
        Closed = "ArtBriefClosed";
    [JsonIgnore] public bool Open => Reserve.HasValue && Closure == null;
    private const string Prefix = "Art/";
    [JsonIgnore] public string Account => $"{Prefix}{Brief.Value:N}";
    public static bool IsReserveAccount(string? value) => value != null && value.StartsWith(Prefix,StringComparison.Ordinal)
        && Guid.TryParseExact(value.AsSpan(Prefix.Length),"N",out _);
    [JsonIgnore] public int Standing => Closure?.Result switch
    {
        ArtResult.Accepted => 1 + (Studies[^1].Quality >= 45 ? 1 : 0) + (Studies.Count == 1 ? 1 : 0),
        ArtResult.Rejected => -1,
        ArtResult.Late => -2,
        _ => 0
    };
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ArtCommission>? DesignCommissions { get; set; }
    [JsonIgnore] public int ArtistStanding => DesignCommissions?.Sum(c => c.Standing) ?? 0;
    [JsonIgnore] public ArtCommission? CurrentCommission => DesignCommissions?.LastOrDefault() is { Open: true } c ? c : null;
    public int StudioHours(DateOnly on) => DesignCommissions?.Sum(c => c.Studies.Where(s => s.On == on).Sum(s => s.Hours)) ?? 0;
}
