using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum ShirtClaim { Replica, PlayerIssued, MatchWorn, Prototype, HistoricalOriginal }
public enum ShirtSource { NoRecord, RetailInvoice, EquipmentIssue, SampleBook, OriginalRun }
public enum ShirtFinding { Unchecked, Inconclusive, Supported, Contradicted }
public enum ShirtAction { Trace, Purchase }

// The store advertises one numbered piece per claim for a fixture. The admission is
// the collector's route to that match, never a document proving who wore a shirt.
public sealed record ShirtPiece(Guid Serial, FixtureId Fixture, DateOnly Match, ShirtClaim Claim,
    int Season, int Number, int Wear, int Ask)
{
    public const int ResearchFee = 3;

    public static ShirtPiece At(int seed, TicketStub ticket, ShirtClaim claim)
    {
        if (!Enum.IsDefined(claim)) throw new ArgumentOutOfRangeException(nameof(claim));
        var draw = CupPartners.Draw(FormattableString.Invariant(
            $"terrace/shirt-rack/1/{seed}/{ticket.Fixture.Value:N}/{(int)claim}"));
        int season = ticket.Acquired.Year - (claim == ShirtClaim.HistoricalOriginal ? 10 : 0);
        int ask = claim switch
        {
            ShirtClaim.Replica => 9,
            ShirtClaim.PlayerIssued => 19,
            ShirtClaim.MatchWorn => 32,
            ShirtClaim.Prototype => 24,
            _ => 26
        };
        return new(new Guid(draw.AsSpan(0,16)),ticket.Fixture,ticket.Acquired,claim,season,
            1 + draw[16] % 39,5 + draw[17] % 34,ask + draw[18] % 5);
    }

    public string Mark() => Serial.ToString("N")[..8].ToUpperInvariant();
    public int Condition(DateOnly on) => Math.Max(15,100 - Wear - (on.DayNumber - Match.DayNumber) / 120);
    public int Due(ShirtAction action) => action == ShirtAction.Trace ? ResearchFee : Ask;

    // Immutable fictional maker index. A check retrieves an existing batch sheet.
    // It neither consumes the simulation's random stream nor rolls for success.
    public ShirtDocument SourceSheet()
    {
        var draw = CupPartners.Draw($"terrace/shirt-index/1/{Serial:N}");
        int bin = draw[0] % 10;
        if (bin == 0) return new(ShirtSource.NoRecord,null,null);
        var source = Claim switch
        {
            ShirtClaim.Replica => ShirtSource.RetailInvoice,
            ShirtClaim.PlayerIssued or ShirtClaim.MatchWorn when bin > 2 => ShirtSource.EquipmentIssue,
            ShirtClaim.Prototype when bin > 4 => ShirtSource.SampleBook,
            ShirtClaim.HistoricalOriginal when bin > 5 => ShirtSource.OriginalRun,
            _ => ShirtSource.RetailInvoice
        };
        int year = source == ShirtSource.OriginalRun ? Season : Match.Year;
        return new(source, year, new Guid(draw.AsSpan(1,16)));
    }

    public ShirtFinding Assess(ShirtDocument? sheet, KitReport? report = null)
    {
        if (Claim == ShirtClaim.MatchWorn && sheet?.Source == ShirtSource.EquipmentIssue && report?.Serial == Serial)
        {
            if (report.Status == KitDisposition.Used) return ShirtFinding.Supported;
            if (report.Status == KitDisposition.Spare) return ShirtFinding.Contradicted;
        }
        return MakerFinding(sheet);
    }

    private ShirtFinding MakerFinding(ShirtDocument? sheet) => (Claim,sheet?.Source) switch
    {
        (_, null) => ShirtFinding.Unchecked,
        (_, ShirtSource.NoRecord) => ShirtFinding.Inconclusive,
        (ShirtClaim.MatchWorn, ShirtSource.EquipmentIssue) => ShirtFinding.Inconclusive,
        (ShirtClaim.PlayerIssued, ShirtSource.EquipmentIssue) or
        (ShirtClaim.Replica, ShirtSource.RetailInvoice) or
        (ShirtClaim.Prototype, ShirtSource.SampleBook) or
        (ShirtClaim.HistoricalOriginal, ShirtSource.OriginalRun) when sheet.Season == Season => ShirtFinding.Supported,
        _ => ShirtFinding.Contradicted
    };

    // Sellers' asking prices and unsupported claims have no influence on the guide.
    // Auction activity is a small, local signal of demand for the fixture only.
    public (int Low,int High) Guide(DateOnly on, ShirtDocument? paper, bool decisive, StubSettlement? market, KitReport? report = null)
    {
        int baseValue = paper?.Source switch
        {
            ShirtSource.EquipmentIssue when Claim == ShirtClaim.MatchWorn && Assess(paper,report) == ShirtFinding.Supported => 27,
            ShirtSource.EquipmentIssue => 19,
            ShirtSource.SampleBook => 23,
            ShirtSource.OriginalRun => 18,
            _ => 9
        };
        int demand = market == null ? 0 : market.Buyer == null ? -3 : Math.Min(4,1 + market.Amount / 6);
        int age = Math.Clamp(on.Year - (paper?.Season ?? Match.Year),0,8);
        int middle = Math.Max(2,(baseValue + age + demand + (decisive ? 2 : 0)) * Condition(on) / 100);
        int spread = Assess(paper,report) == ShirtFinding.Supported ? 2 : 5;
        return (Math.Max(1,middle-spread),middle+spread);
    }
}

public sealed record ShirtDocument(ShirtSource Source, int? Season, Guid? Batch);

// The first purchase transfers custody from the fictional Turnstile shop to the
// supporter. Research may precede or follow that receipt and never conveys title.
public sealed record ShirtSlip(ShirtPiece Piece, Guid Ticket, CharacterId Customer, ShirtAction Action,
    DateOnly On, ShirtDocument? Document, Guid Debit, EventId Record)
{
    public const string Checked = "PersonalShirtTrace";
    public const string Bought = "PersonalShirtBought";
    public const string Research = "Kit register search";
    public const string Payment = "Collector shirt";
    public static string Wallet(ShirtAction action) => action == ShirtAction.Trace ? Research : Payment;
    public string Kind() => Action == ShirtAction.Trace ? Checked : Bought;
    public string Text() => FormattableString.Invariant(
        $"Turnstile · {Piece.Mark()} · {Piece.Claim} · {Piece.Condition(On)} · {Piece.Due(Action)} · {Document?.Source}");
    public Guid[] Links(TicketStub stub) =>
        [Customer.Value,Piece.Serial,Ticket,stub.Admission.Value,stub.Stamp.Value,stub.Purchase,
            Piece.Fixture.Value,Debit,.. Document?.Batch is { } batch ? new[] {batch} : Array.Empty<Guid>()];
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ShirtSlip>? ShirtSlips { get; set; }
}
