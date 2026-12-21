using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum GoodsKind { Card, Patch, Scarf, Cover }

/// <summary>Artwork credit remains on the original StandDesign. The maker signs only this adaptation.</summary>
public sealed record GoodsProof(StandDesignId Design, int Revision, GoodsKind Kind, bool Large,
    DesignColour Field, DesignColour Band, string Caption, CharacterId Maker, FixtureId? Fixture = null,
    FanzineIssueId? Issue = null)
{
    public const int TitleLimit = 28;
    public bool IsValid() => Enum.IsDefined(Kind) && Enum.IsDefined(Field) && Enum.IsDefined(Band)
        && Field != Band && Caption is { Length: > 0 and <= TitleLimit } && Caption == Caption.Trim()
        && !Caption.Any(char.IsControl) && (Fixture == null || Kind == GoodsKind.Card)
        && (Issue != null) == (Kind == GoodsKind.Cover);
}

/// <summary>Fictional local printer rate card. Keep rate 1 readable for the life of its receipts.</summary>
public sealed record GoodsRate(int Tariff, int WidthMm, int HeightMm, int DailyCapacity,
    decimal Setup, decimal Material, decimal Labour)
{
    [JsonIgnore] public decimal Unit => Material + Labour;
    public decimal Total(int quantity) => Setup + Unit * quantity;
    public int Days(int quantity) => (quantity + DailyCapacity - 1) / DailyCapacity;

    public static GoodsRate Pilot(GoodsProof p) => (p.Kind, p.Large) switch
    {
        (GoodsKind.Card, false) => new(1,105,148,4,3,1,1),
        (GoodsKind.Card, true)  => new(1,148,210,3,3,2,1),
        (GoodsKind.Patch,false) => new(1, 75, 75,3,4,2,2),
        (GoodsKind.Patch,true)  => new(1,100,100,2,4,3,3),
        (GoodsKind.Scarf,false) => new(1,1300,160,1,6,6,4),
        (GoodsKind.Scarf,true)  => new(1,1550,190,1,6,8,5),
        (GoodsKind.Cover,false) => new(1,148,210,3,3,2,1),
        (GoodsKind.Cover,true)  => new(1,210,297,2,3,3,2),
        _ => throw new ArgumentOutOfRangeException(nameof(p))
    };
}

/// <summary>Sorting and cutting done in the room at handover. This is a one-off
/// setup cost. The printer keeps the prepared job even if the group moves.</summary>
public sealed record GoodsBench(HeadquartersDecisionId Tenancy,HeadquartersImprovementId? Fit)
{
    [JsonIgnore] public int Extra=>Fit.HasValue ? 2 : 1;
    public GoodsRate Apply(GoodsRate standard) => standard with
    {
        Tariff=standard.Tariff+Extra,
        DailyCapacity=standard.DailyCapacity+Extra,
        Setup=standard.Setup+3*Extra
    };
}

public sealed record GoodsBalance(DateOnly On, decimal Amount, Guid Debit, EventId Record);
public sealed record GoodsDeposit(DateOnly Due, GoodsBalance? Paid=null)
{
    public const int Days=3;
}

/// <summary>Actual service on the terrace postponed one handover after today's lot.</summary>
public sealed record GoodsDelay(DateOnly On, EventId Duty, EventId Record)
{
    [JsonIgnore] public DateOnly Skip => On.AddDays(1);
}

public sealed record GoodsDelivery(DateOnly On, IReadOnlyList<Guid> Items, EventId Record);
public sealed record GoodsCancellation(DateOnly On, decimal Returned, Guid Credit, EventId Record);

/// <summary>Terms reviewed by the owner. An unpaid hold and one final unmade unit
/// can have exactly the same return but represent different commitments.</summary>
public sealed record GoodsStopQuote(Guid Run, OrganizationId Owner, EventId Receipt, bool Awaiting,
    EventId? Settlement, int Quantity, int Received, int Deliveries, EventId? LastDelivery,
    EventId? Sale, EventId? Deferred, decimal Refund);

public sealed record GoodsSale(DateOnly On, CharacterId Buyer, Guid Item, decimal Price,
    Guid PersonalDebit, Guid GroupCredit, EventId Record);

/// <summary>Paid proof and dated batches from a private printer. Serials exist only on delivery.
/// One local career holder can buy one copy per run. A purchase never transfers the design.</summary>
public sealed record GoodsRun(Guid Id, OrganizationId Owner, GoodsProof Proof, int Quantity, GoodsRate Rate,
    DateOnly OrderedOn, bool PrivateUse, Guid Debit, EventId Receipt, IReadOnlyList<GoodsDelivery> Lots,
    GoodsCancellation? Stop = null, GoodsSale? Sale = null)
{
    public const string Cost = "Workshop goods", Refund = "Workshop return", Income = "Members counter",
        Wallet = "Memento purchase", Paid = "GoodsOrdered", Delivered = "GoodsReceived",
        Cancelled = "GoodsStopped", Sold = "GoodsCollected";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EventId? Template { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GoodsBench? Bench { get; init; }
    public const string Final="GoodsSettled", Deferred="GoodsDeferred";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GoodsDelay? Delay { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GoodsDeposit? Deposit { get; init; }
    [JsonIgnore] public int Received => Lots.Sum(l => l.Items.Count);
    [JsonIgnore] public int Stock => Received - (Sale == null ? 0 : 1);
    [JsonIgnore] public bool Open => Stop == null && Received < Quantity;
    [JsonIgnore] public bool Awaiting => Deposit is { Paid:null } && Stop==null;
    [JsonIgnore] public DateOnly Start => Deposit?.Paid?.On ?? Deposit?.Due ?? OrderedOn;
    [JsonIgnore] public DateOnly Ready => DeliveryOn(Rate.Days(Quantity));
    public DateOnly DeliveryOn(int lotNumber)
    {
        var day = Start.AddDays(lotNumber);
        return Delay is { } delay && day > delay.On ? day.AddDays(1) : day;
    }
    [JsonIgnore] public decimal Initial => Deposit==null ? Rate.Total(Quantity) : Rate.Total(1);
    [JsonIgnore] public decimal Outstanding => Awaiting ? Rate.Total(Quantity)-Initial : 0;
    [JsonIgnore] public decimal Returnable => Open ? (Awaiting ? 1 : Quantity-Received)*Rate.Unit : 0;
    [JsonIgnore] public decimal NetCost => Initial+(Deposit?.Paid?.Amount ?? 0)-(Stop?.Returned ?? 0);
    [JsonIgnore] public GoodsStopQuote? StopQuote => Open
        ? new(Id,Owner,Receipt,Awaiting,Deposit?.Paid?.Record,Quantity,Received,Lots.Count,
            Lots.LastOrDefault()?.Record,Sale?.Record,Delay?.Record,Returnable)
        : null;

    // Keep the approved caption and dimensions bound to the private voucher. Avoid copying
    // player lettering into counterparty labels or using locale-dependent money strings.
    [JsonIgnore] public string Voucher
    {
        get
        {
            var p = Proof;
            var caption = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(p.Caption)));
            return FormattableString.Invariant($"Print/{Id:N}/{p.Design.Value:N}/{p.Revision}/{(int)p.Kind}/{p.Large}/{(int)p.Field}/{(int)p.Band}/{caption}/{Rate.Tariff}/{Quantity}")+
                (Deposit==null ? "" : FormattableString.Invariant($"/hold/{Deposit.Due.DayNumber}"));
        }
    }

    public Guid[] OrderLinks(StandDesignRevision source) =>
        [Id, Owner.Value, Debit, Proof.Design.Value, source.HistoryId.Value, Proof.Maker.Value,
         .. Proof.Fixture is { } match ? new[] { match.Value } : Array.Empty<Guid>(),
         .. Proof.Issue is { } issue ? new[] { issue.Value } : Array.Empty<Guid>(),
         .. Template is { } template ? new[] { template.Value } : Array.Empty<Guid>(),
         .. Bench is { } room ? new[] { room.Tenancy.Value } : Array.Empty<Guid>(),
         .. Bench?.Fit is { } fit ? new[] { fit.Value } : Array.Empty<Guid>()];
    public Guid[] BalanceLinks(Guid debit) => [Id, Owner.Value, Debit, Receipt.Value, debit];
    private Guid[] Settlement() => Deposit?.Paid is { } paid ? [paid.Debit,paid.Record.Value] : [];
    public Guid[] DelayLinks(EventId lastDelivery, EventId duty) =>
        [Id, Owner.Value, Receipt.Value, Proof.Maker.Value, ..Settlement(), lastDelivery.Value, duty.Value];
    public Guid[] DeliveryLinks(IReadOnlyList<Guid> items, DateOnly on) =>
        [Id, Owner.Value, Receipt.Value, ..Settlement(),
         .. Delay is { } d && on > d.On ? new[] { d.Record.Value } : Array.Empty<Guid>(), ..items];
    public Guid[] RefundLinks(Guid credit) =>
        [Id, Owner.Value, Debit, Receipt.Value, credit, ..Settlement(),
         .. Delay is { } d ? new[] { d.Record.Value } : Array.Empty<Guid>(), ..Lots.Select(l => l.Record.Value)];
    public Guid[] SaleLinks(GoodsSale sale) => [Id, Owner.Value, Receipt.Value, sale.Item, sale.Buyer.Value,
        sale.PersonalDebit, sale.GroupCredit];
}

public sealed partial class WorldState
{
    public List<GoodsRun> GoodsRuns { get; } = new();

    public bool ValidGoodsSubject(OrganizationId owner, GoodsProof proof, DateOnly at)
    {
        if (!Organizations.TryGetValue(owner, out var group) || !proof.IsValid() ||
            !Characters.ContainsKey(proof.Maker)) return false;
        if (proof.Fixture is { } id && !Fixtures.Any(f => f.Id == id && f.Date <= at && f.Result != null &&
            f.Kind != FootballFixtureKind.NationalFriendly && (f.HomeClubId == group.ClubId || f.AwayClubId == group.ClubId))) return false;
        return proof.Issue is not { } issue || FanzineIssues.Any(i => i.Id == issue && i.OrganizationId == owner && i.PublishedOn <= at);
    }
}
