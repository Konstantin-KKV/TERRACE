using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>One physical card edition of the exact picture carried at a real
/// fixture. Ordinary club and match cards make no claim of a stand performance.</summary>
public sealed record GoodsTribute(FixtureId Game, DateOnly On, EventId Result, EventId Display,
    EventId Edition, int HomeGoals, int AwayGoals, Guid Seal)
{
    internal Guid[] Copies() => [Game.Value,Result.Value,Display.Value,Edition.Value,Seal];

    public static GoodsTribute? Resolve(WorldState w, OrganizationId owner, GoodsProof proof, DateOnly on,
        Func<EventId,HistoricalEvent?>? history = null, Func<Guid,FinancialTransaction?>? payment = null)
    {
        if (proof is not { Kind: GoodsKind.Card, Fixture: { } id, Imprint: null } || !proof.IsValid() ||
            !w.Organizations.TryGetValue(owner,out var group) ||
            w.Fixtures.FirstOrDefault(f => f.Id == id) is not { Result: { } score } game ||
            game.Kind == FootballFixtureKind.NationalFriendly || game.Date > on || on > w.CurrentDate ||
            score.HomeGoals < 0 || score.AwayGoals < 0 || group.ClubId != game.HomeClubId && group.ClubId != game.AwayClubId ||
            w.Choreographies.Where(c => c.FixtureId == id && c.OrganizationId == owner && c.Cancellation == null)
                .Take(2).ToArray() is not [var lift] || lift.Design is not { } signed ||
            signed.DesignId != proof.Design || signed.Revision != proof.Revision ||
            lift.LayoutId != FormattableString.Invariant($"{ChoreographyDesignTerms.LayoutPrefix}{proof.Design.Value:D}@{proof.Revision}") ||
            lift.ConfirmedOn >= game.Date || lift.Cost <= 0 ||
            lift.Outcome is not { Result: ChoreographyResult.Complete, OrganizerParticipants.Count: > 0 } show ||
            show.ResolvedOn != game.Date || show.Participants < lift.MinimumParticipants ||
            w.StandDesigns.FirstOrDefault(d => d.OwnerId == owner && d.Id == proof.Design) is not { } art ||
            art.Revisions.FirstOrDefault(r => r.Number == signed.Revision) is not { } cut || cut.SavedOn > lift.ConfirmedOn ||
            signed.SectorId != cut.SectorId || !lift.Pattern.SequenceEqual(StandDesignGeometry.Pattern(cut.Rows,cut.Columns,cut.Layers)) ||
            cut.Layers.Any(l => SymbolRegistry.Resolve(l.StencilId) is { } mark && !SymbolRegistry.CanPrint(w,owner,mark,on))) return null;

        // Snapshot replay passes its indexed lookups. A live review reads only
        // identified receipts and never treats the latest drawing as evidence.
        history ??= key => w.History.Where(h => h.Id == key).Take(2).ToArray() is [var record] ? record : null;
        payment ??= key => w.Transactions.Where(t => t.Id == key).Take(2).ToArray() is [var line] ? line : null;
        bool Paid(Guid debit, OrganizationId payer, decimal cost) => debit != Guid.Empty && cost > 0 &&
            payment(debit) is { Category: "Choreography" } t && t.Amount == -cost &&
            t.Date == lift.ConfirmedOn && t.Source == payer.Value.ToString();
        Guid[] order = [lift.Id.Value,owner.Value,id.Value,lift.TransactionId,
            .. lift.Partner is { } p ? new[]{p.OrganizationId.Value,p.ProposalId.Value,p.TransactionId} : Array.Empty<Guid>()];
        if (!Paid(lift.TransactionId,owner,lift.Cost) ||
            lift.Partner is { } other && !Paid(other.TransactionId,other.OrganizationId,other.Cost) ||
            history(cut.HistoryId) is not { RestrictedTo:null } issued || issued.Date != cut.SavedOn ||
            issued.Type != (cut.Number == 1 ? "StandDesignCreated" : "StandDesignRevised") ||
            issued.RelatedEntityIds == null || !issued.RelatedEntityIds.Take(2).SequenceEqual([art.Id.Value,owner.Value]) ||
            history(lift.ConfirmationHistoryId) is not { Type:"ChoreographyConfirmed", RestrictedTo:null } paid ||
            paid.Date != lift.ConfirmedOn || paid.RelatedEntityIds == null || !paid.RelatedEntityIds.SequenceEqual(order) ||
            history(show.HistoryId) is not { Type:"ChoreographyOutcome", RestrictedTo:null } display ||
            display.Date != game.Date || display.RelatedEntityIds is not { Count: >= 5 } ids ||
            !ids.Take(3).SequenceEqual([lift.Id.Value,owner.Value,id.Value])) return null;
        var result = new EventId(ids.ElementAt(3));
        if (history(result) is not { Type:"FixtureResult", RestrictedTo:null } report || report.Date != game.Date ||
            report.RelatedEntityIds == null || !report.RelatedEntityIds.SequenceEqual([id.Value,game.HomeClubId.Value,game.AwayClubId.Value]) ||
            report.Description?.EndsWith(FormattableString.Invariant($": {score.HomeGoals}-{score.AwayGoals}"),StringComparison.Ordinal) != true ||
            !ids.Skip(4).SequenceEqual([.. lift.Partner is { } partner ? new[]{partner.OrganizationId.Value} : Array.Empty<Guid>(),
                art.Id.Value, .. lift.Edition is { } extra ? new[]{extra.Receipt,extra.Payment} : Array.Empty<Guid>()])) return null;
        var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
        {
            owner, game.HomeClubId, game.AwayClubId, game.Date, score.HomeGoals, score.AwayGoals,
            result, lift.Id, lift.TransactionId, lift.ConfirmationHistoryId, display = display.Id,
            proof.Design, art.DesignerId, cut
        });
        return new(id,game.Date,result,display.Id,cut.HistoryId,score.HomeGoals,score.AwayGoals,
            new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
    }
}

public enum GoodsKind { Card, Patch, Scarf, Cover, Poster, Shirt, Sticker, PinBadge }

/// <summary>Artwork credit remains on the original StandDesign. The maker signs only this adaptation.</summary>
public sealed record GoodsProof(StandDesignId Design, int Revision, GoodsKind Kind, bool Large,
    DesignColour Field, DesignColour Band, string Caption, CharacterId Maker, FixtureId? Fixture = null,
    FanzineIssueId? Issue = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EventId? Imprint { get; init; }
    public const int TitleLimit = 28;
    // The limit covers all cuts, lettering and colours of the same product and
    // drawing revision. An adaptation or another operator cannot reopen it.
    public bool SameEdition(GoodsProof other) =>
        Design==other.Design && Revision==other.Revision && Kind==other.Kind;

    // Shirts can be cut individually but only six blanks fit the drying rack.
    // Vinyl sheets and badge press kits are supplied in threes.
    public static bool FitsRun(GoodsKind kind, int quantity) => kind switch
    {
        GoodsKind.Shirt => quantity is 1 or 3 or 6,
        GoodsKind.Sticker or GoodsKind.PinBadge => quantity is 3 or 6 or 12,
        _ => quantity is 1 or 3 or 6 or 12
    };

    public bool RequiresNewStockFormat() => Kind is GoodsKind.Shirt or GoodsKind.Sticker or GoodsKind.PinBadge;
    public bool IsValid() => Enum.IsDefined(Kind) && Enum.IsDefined(Field) && Enum.IsDefined(Band)
        && Field != Band && Caption is { Length: > 0 and <= TitleLimit } && Caption == Caption.Trim()
        && !Caption.Any(char.IsControl) && (Fixture == null || Kind == GoodsKind.Card)
        && (Issue != null) == (Kind == GoodsKind.Cover);
}

/// <summary>Only physical cut and size can cross from the private workshop
/// to the built-in catalogue. Approval inside a save is never art clearance.</summary>
public readonly record struct GoodsBlank(GoodsKind Kind, bool Large)
{
    public GoodsRate Rate => GoodsRate.Stock(Kind,Large);
    public static GoodsBlank From(GoodsProof p) => new(p.Kind,p.Large);
}

/// <summary>Fictional local printer rate card. Keep rate 1 readable for the life of its receipts.</summary>
public sealed record GoodsRate(int Tariff, int WidthMm, int HeightMm, int DailyCapacity,
    decimal Setup, decimal Material, decimal Labour)
{
    [JsonIgnore] public decimal Unit => Material + Labour;
    public decimal Total(int quantity) => Setup + Unit * quantity;
    public int Days(int quantity) => (quantity + DailyCapacity - 1) / DailyCapacity;

    public static GoodsRate Pilot(GoodsProof p) => Stock(p.Kind,p.Large);

    public static GoodsRate Stock(GoodsKind kind, bool large) => (kind, large) switch
    {
        (GoodsKind.Card, false) => new(1,105,148,4,3,1,1),
        (GoodsKind.Card, true)  => new(1,148,210,3,3,2,1),
        (GoodsKind.Patch,false) => new(1, 75, 75,3,4,2,2),
        (GoodsKind.Patch,true)  => new(1,100,100,2,4,3,3),
        (GoodsKind.Scarf,false) => new(1,1300,160,1,6,6,4),
        (GoodsKind.Scarf,true)  => new(1,1550,190,1,6,8,5),
        (GoodsKind.Cover,false) => new(1,148,210,3,3,2,1),
        (GoodsKind.Cover,true)  => new(1,210,297,2,3,3,2),
        (GoodsKind.Poster,false)=> new(1,297,420,2,5,3,1),
        (GoodsKind.Poster,true) => new(1,420,594,1,7,5,2),
        (GoodsKind.Shirt,false) => new(1,510,710,1,10,9,5),
        (GoodsKind.Shirt,true)  => new(1,580,760,1,12,11,6),
        (GoodsKind.Sticker,false)=> new(1,90,60,6,3,.4m,.2m),
        (GoodsKind.Sticker,true) => new(1,140,90,3,4,.8m,.4m),
        (GoodsKind.PinBadge,false)=> new(1,32,32,3,5,1,.5m),
        (GoodsKind.PinBadge,true) => new(1,56,56,2,6,1.5m,1),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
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
    EventId? Sale, EventId? Deferred, decimal Refund,EventId? MemberOrder=null);

public sealed record MemberRefund(DateOnly On,Guid Credit,EventId Record);
public sealed record MemberReservation(DateOnly On, CharacterId Buyer, decimal Price,
    Guid Debit,EventId Record,MemberRefund? Refund=null)
{
    public const string Held="MemberPrintReserved",Reversed="MemberPrintReleased";
    public const string Charge="Member preorder",Return="Preorder returned";
    public Guid[] Links(GoodsRun job) => [Buyer.Value,job.Id,job.Receipt.Value,Debit];
    public Guid[] ReturnLinks(GoodsRun job,Guid credit) => [..Links(job),Record.Value,credit];
}

public sealed record GoodsThanks(CommunityEventId Drive, CharacterId Recipient, Guid Item, DateOnly On, EventId Record)
{
    public const string Evidence = "FoodDriveWorkshopGift";
    public const int Window = 14;
    public string Text(GoodsRun run) => FormattableString.Invariant(
        $"Volunteer copy · {run.Proof.Kind} · {run.Proof.Revision} · {Item:N} · {On:yyyy-MM-dd}");
    public Guid[] Sources(GoodsRun run, CommunityEvent drive) =>
        [run.Owner.Value,run.Id,run.Receipt.Value,run.Lots[0].Record.Value,Item,run.Proof.Design.Value,
        run.Proof.Maker.Value,run.Stall!.Artist.Value,run.Stall.Receipt.Value,run.Stall.Key("author"),
        drive.Id.Value,drive.Outcome!.HistoryId.Value,drive.TransactionId,Recipient.Value];
}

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
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GoodsTribute? Tribute { get; init; }
    [JsonIgnore] public int Received => Lots.Sum(l => l.Items.Count);
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GoodsConsignment? Stall { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Limited { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MemberReservation? Reservation { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GoodsReturn? Returned { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ShopMarkdown? Markdown { get; init; }
    [JsonIgnore] public int SoldCount => (Sale==null?0:1)+(Returned?.Sold??0);
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GoodsThanks? Thanks { get; init; }
    [JsonIgnore] public int Stock => Received-SoldCount-(Thanks==null ? 0 : 1);
    // The first serial is kept off the public shelf for a member. A gift and
    // a purchase are exclusive paths to the same physical copy.
    public (CharacterId Holder, Guid Item, DateOnly On, EventId Record)? Transfer() =>
        Thanks is { } gift ? (gift.Recipient,gift.Item,gift.On,gift.Record) :
        Sale is { } sale ? (sale.Buyer,sale.Item,sale.On,sale.Record) : null;
    public IEnumerable<Guid> OwnedCopies()
    {
        int position=0;
        foreach (var serial in Lots.SelectMany(l=>l.Items))
        {
            if (position==0 ? Transfer()==null : position>(Returned?.Sold??0)) yield return serial;
            position++;
        }
    }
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
            Lots.LastOrDefault()?.Record,Sale?.Record,Delay?.Record,Returnable,Reservation?.Refund?.Record??Reservation?.Record)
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
                (Limited ? "/limited" : "") +
                (Deposit==null ? "" : FormattableString.Invariant($"/hold/{Deposit.Due.DayNumber}")) +
                (Tribute == null ? "" : $"/tribute/{Tribute.Seal:N}") +
                (p.Imprint is { } mark ? $"/imprint/{mark.Value:N}" : "");
        }
    }

    public Guid[] OrderLinks(StandDesignRevision source) =>
        [Id, Owner.Value, Debit, Proof.Design.Value, source.HistoryId.Value, Proof.Maker.Value,
         .. Proof.Fixture is { } match ? new[] { match.Value } : Array.Empty<Guid>(),
         .. Proof.Issue is { } issue ? new[] { issue.Value } : Array.Empty<Guid>(),
         .. Proof.Imprint is { } mark ? new[]{mark.Value} : Array.Empty<Guid>(),
         .. Template is { } template ? new[] { template.Value } : Array.Empty<Guid>(),
         .. Bench is { } room ? new[] { room.Tenancy.Value } : Array.Empty<Guid>(),
         .. Bench?.Fit is { } fit ? new[] { fit.Value } : Array.Empty<Guid>(),
         .. Tribute is { } t ? new[]{t.Result.Value,t.Display.Value,t.Seal} : Array.Empty<Guid>()];
    public Guid[] BalanceLinks(Guid debit) => [Id, Owner.Value, Debit, Receipt.Value, debit];
    private Guid[] Settlement() => Deposit?.Paid is { } paid ? [paid.Debit,paid.Record.Value] : [];
    public Guid[] DelayLinks(EventId lastDelivery, EventId duty) =>
        [Id, Owner.Value, Receipt.Value, Proof.Maker.Value, ..Settlement(), lastDelivery.Value, duty.Value];
    public Guid[] DeliveryLinks(IReadOnlyList<Guid> items, DateOnly on) =>
        [Id, Owner.Value, Receipt.Value, ..Settlement(),
         .. Delay is { } d && on > d.On ? new[] { d.Record.Value } : Array.Empty<Guid>(), ..items, .. Tribute?.Copies() ?? Array.Empty<Guid>()];
    public Guid[] RefundLinks(Guid credit) =>
        [Id, Owner.Value, Debit, Receipt.Value, credit, ..Settlement(),
         .. Delay is { } d ? new[] { d.Record.Value } : Array.Empty<Guid>(), ..Lots.Select(l => l.Record.Value)];
    public Guid[] SaleLinks(GoodsSale sale) => [Id, Owner.Value, Receipt.Value, sale.Item, sale.Buyer.Value,
        sale.PersonalDebit, sale.GroupCredit, .. Tribute?.Copies() ?? Array.Empty<Guid>()];
}

public sealed partial class WorldState
{
    public List<GoodsRun> GoodsRuns { get; } = new();

    public bool ValidGoodsSubject(OrganizationId owner, GoodsProof proof, DateOnly at)
    {
        if (!Organizations.TryGetValue(owner, out var group) || !proof.IsValid() ||
            !Characters.ContainsKey(proof.Maker)) return false;
        if (proof.Imprint is { } imprint && !GroupMarks.Any(m =>
            m.Owner==owner && m.On<=at && m.Design==proof.Design && m.Revision==proof.Revision &&
            m.Name==proof.Caption && m.Field==proof.Field && m.Ink==proof.Band && m.Accepted && m.Record==imprint))
            return false;
        if (proof.Fixture is { } id && !Fixtures.Any(f => f.Id == id && f.Date <= at && f.Result != null &&
            f.Kind != FootballFixtureKind.NationalFriendly && (f.HomeClubId == group.ClubId || f.AwayClubId == group.ClubId))) return false;
        return proof.Issue is not { } issue || FanzineIssues.Any(i => i.Id == issue && i.OrganizationId == owner && i.PublishedOn <= at);
    }
}
