using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum PrintSupplier { CopyShop, Express, Cooperative, StandPress }
public sealed record PrintContract(PrintSupplier Supplier, EventId? PriorDelivery, decimal Discount)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public StandPressSlip? Shop { get; init; }
}

public enum PrintAction { Order, OpeningSale, Markdown, LastSale, Draw, Close, Handover }
public enum PrintBlock { Share, Morning, Stale, AlreadyPrinted, InProgress, Rest, Time, Funds, Calendar, Capacity, ShopClosed, ShopStock, TradeCapacity }
public sealed record PrintEstimate(int Readers, int RecentSales, decimal Setup, decimal Printer, decimal Stall, decimal Required,
    DateOnly? Delivery, int Low, int High, PrintBlock? Block)
{
    public SerialIssue? Series { get; init; }
    public TradeBatch? Trade { get; init; }
    public StandPressState? Shop { get; init; }
    public decimal Cost => Setup + Printer + Stall + (Series?.Cost ?? 0m);
    public PrintContract? Contract { get; init; }
}

// A financial journal, not a balance that can be trusted independently. The
// publication is a sole trader working at home with a prepaid local stall.
// Transfer is from the owner's perspective. The shop gets the opposite side.
public sealed record PrintEntry(EventId Id, FixtureId Fixture, DateOnly Day, PrintAction Action,
    int Quantity, int Price, int Readers, int RecentSales, DateOnly? Due, int Demand, int Sold, int Stock, int Discarded,
    int Reputation, decimal Transfer, decimal Expense, decimal Revenue, decimal Till)
{
    // Format 62's original shop never carries a supplier override. Only
    // an alternate order persists the terms and its repeat-business proof.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PrintContract? Contract { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TradeBatch? Trade { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JointCover? Cover { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SerialIssue? Series { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PrintDeed? Deed { get; init; }
    [JsonIgnore] public decimal Royalty => Cover == null ? 0 : Revenue * JointCover.Fraction;
    [JsonIgnore] public int Hours => Action switch { PrintAction.Order => Trade?.Labour ?? 2, PrintAction.Markdown or PrintAction.Handover => 1, _ => 0 };
    [JsonIgnore] public bool CanDiscount => Action == PrintAction.OpeningSale && Stock > 0 && Price > 2;
    [JsonIgnore] public bool Closed => Action == PrintAction.Close || Deed != null && Due == null;

    public FinancialTransaction? Payment(PersonalCareer career)
    {
        if (Transfer == 0) return null;
        var account = IndependentPublication.Account(career);
        var owner = career.CharacterId.Value.ToString();
        return new(PressBook.Key(career.StartedId,Fixture,Day,"PrintPayment/" + Action).Value, Day,
            Transfer, Transfer < 0 ? owner : account, Transfer < 0 ? account : owner,
            "Personal: " + IndependentPublication.TransferLabel);
    }

    public HistoricalEvent Evidence(PersonalCareer career, Dispatch author) =>
        new(Id, Day, IndependentPublication.RecordType,
            FormattableString.Invariant($"{Action} · {author.Byline} · {author.Citation} · {Quantity} × {Price} · {Sold} sold · {Discarded} recycled · {Till:0.00}") +
                (Contract is { } deal ? FormattableString.Invariant($" · {deal.Supplier} · {deal.Discount:0.00}") : "") +
                (Cover!=null ? FormattableString.Invariant($" · Joint cover · {Royalty:0.00}") : "") +
                (Deed is { } deed ? FormattableString.Invariant($" · Successor · {deed.Inventory} · {deed.Settled:0.00}") : "") +
                (Trade is { } job ? FormattableString.Invariant($" · {job.Plan.Line} · {job.Plan.Site} · {job.Equipment:0.00} + {job.Materials:0.00} + {job.Rent:0.00}") : "") +
                (Series is { } issue ? FormattableString.Invariant($" · {issue.Plan.Title} #{issue.Number} · {issue.Receipt:N}") : ""),
            [career.CharacterId.Value, Fixture.Value, author.Published!.Id.Value, author.Post!.Id.Value,
                .. Deed is { } signed ? new[] { signed.Successor.Value,signed.Letter.Value } : Array.Empty<Guid>(),
                .. Deed is { } held && Id!=held.Signature ? new[] { held.Signature.Value } : Array.Empty<Guid>(),
                .. Deed?.Payment(career,this) is { } final ? new[] { final.Id } : Array.Empty<Guid>(),
                .. Trade is { } release ? new[] { release.Source.Value, release.Club.Value } : Array.Empty<Guid>(),
                .. Cover is { } art ? new[] {art.Brief.Value,art.Design.Value,art.Performance.Value,art.Partner.Value} : Array.Empty<Guid>(),
                .. Cover?.Share(career,this) is { } share ? new[] {share.Id} : Array.Empty<Guid>(),
                .. Series?.Plan.Letter is { } letter ? new[] {letter.Value} : Array.Empty<Guid>(),
                .. Series?.Plan.SecondPost is { } page ? new[] {page.Value} : Array.Empty<Guid>(),
                .. Series?.Payment(career,this) is { } column ? new[] {column.Id} : Array.Empty<Guid>(),
                .. Contract?.Shop?.Referral is { } referral ? new[] { referral.Value } : Array.Empty<Guid>(),
                .. Contract?.PriorDelivery is { } prior ? new[] { prior.Value } : Array.Empty<Guid>(),
                .. Payment(career) is { } transfer ? new[] { transfer.Id } : Array.Empty<Guid>()])
            { RestrictedTo = [], Provenance = DataProvenance.Simulated };
}

public static class IndependentPublication
{
    public const string TransferLabel = "Independent publication";
    public const string RecordType = "IndependentPrint";
    public const int ShelfDays = 28;
    public const int Interval = 14;
    public const int StallDays = 6;
    public const int RepeatDays = 90;
    public static bool CanSupply(PrintSupplier supplier, int quantity) => supplier != PrintSupplier.Express || quantity <= 20;
    public static string Account(PersonalCareer career) => $"Publication/{career.StartedId.Value:N}";

    private static (decimal Fee, int Days, PrintContract? Contract) SupplierTerms(
        IReadOnlyList<PrintEntry> ledger, DateOnly day, int quantity, EconomyRates rates, PrintSupplier supplier)
    {
        if (supplier == PrintSupplier.StandPress)
            return (StandPrinter.Fee(rates,quantity),(quantity == 40 ? 4 : 3) + (rates.Materials > 1.15m ? 1 : 0),
                new(supplier,null,0));
        if (supplier == PrintSupplier.CopyShop)
            return (rates.Quote(2m + .85m * quantity, false),
                (quantity == 40 ? 4 : 2) + (rates.Materials > 1.15m ? 1 : 0), null);
        if (!Enum.IsDefined(supplier)) throw new ArgumentOutOfRangeException(nameof(supplier));

        // Returning-customer terms need an actual completed delivery at the
        // same shop. A cancelled order or a quote never establishes credit.
        var orders = ledger.Where(e => e.Contract?.Supplier == supplier).Select(e => e.Fixture).ToHashSet();
        var prior = ledger.LastOrDefault(e => e.Action == PrintAction.OpeningSale &&
            day.DayNumber - e.Day.DayNumber is > 0 and <= RepeatDays && orders.Contains(e.Fixture));
        bool rush = supplier == PrintSupplier.Express;
        var discount = prior == null ? 0 : rates.Quote(rush ? 1m : 2m, rush);
        var fee = rates.Quote(rush ? 2m + quantity : 4.5m + .4m * quantity, false)
            + rates.Quote(1.5m, true) - discount;
        var days = rush ? (rates.Transport > 1.30m ? 2 : 1)
            : 5 + (rates.Materials > 1.15m ? 1 : 0) + (rates.Transport > 1.15m ? 2 : 0);
        return (fee, days, new(supplier, prior?.Id, discount));
    }

    // Only earlier public work and delivered letters contribute. The material
    // and income indices are those of the owner's home market on the actual day.
    public static PrintEstimate Estimate(WorldState world, PersonalCareer career, IReadOnlyList<PrintEntry> ledger,
        Dispatch report, DateOnly day, int quantity, int price, PrintSupplier supplier = PrintSupplier.CopyShop, bool joint = false, SeriesPlan? series = null, TradePlan? trade = null)
    {
        if (quantity is not (8 or 20 or 40) || price is not (2 or 3 or 4))
            throw new ArgumentOutOfRangeException(nameof(quantity));
        var cover = joint ? JointCover.Offer(world,career,report.Fixture)
            ?? throw new InvalidOperationException("The joint cover needs the original co-author on the stand.") : null;
        var last = ledger.LastOrDefault();
        var previous = ledger.LastOrDefault(e => e.Action == PrintAction.Order);
        var club = world.Characters[career.CharacterId].ClubAffinity;
        var rates = world.EconomyAt(club, day);
        if (trade != null && (joint || series != null))
            throw new InvalidOperationException("Editorial rights apply to zines only.");
        var venture = trade == null ? null : TradeBatch.Prepare(career,report,trade,quantity,ledger,rates,club);
        var readers = career.Press!.Reports.Where(r => r.Post?.Reply is { } reply &&
            day.DayNumber - reply.Day.DayNumber is >= 0 and <= 90)
            .Select(r => r.Post!.Reply!.Reader).Distinct().Take(6).Count();
        var recentSales = ledger.Where(e => day.DayNumber - e.Day.DayNumber is >= 0 and < 28).Sum(e => e.Sold);
        var setup = last == null || last.Closed ? rates.Quote(4m, false) : 0;
        var shopRates = supplier == PrintSupplier.StandPress ? world.EconomyAt(DepotPlacement.Club,day) : rates;
        var (printer,lead,contract) = SupplierTerms(ledger,day,quantity,shopRates,supplier);
        StandPressState? shop = null;
        if (supplier == PrintSupplier.StandPress)
        {
            shop = StandPrinter.Book(world,career,ledger,day);
            var stock = StandPrinter.Stock(shopRates,quantity);
            contract = contract! with { Shop = new(shop.Cash,stock,printer,shop.Cash-stock+printer,shop.Referral) };
        }
        var stall = rates.Quote(2m + .10m * quantity, true);
        if (venture != null)
        {
            // The partner press only receives its own invoiced fee.
            setup += venture.Equipment;
            printer += venture.Materials;
            stall += venture.Rent;
            lead += venture.ExtraDays;
        }
        if (series?.Delay is not (null or 0 or 2)) throw new InvalidOperationException("Unknown publication delay.");
        lead += series?.Delay ?? 0;
        DateOnly? delivery = DateOnly.MaxValue.DayNumber - day.DayNumber >= lead + StallDays ? day.AddDays(lead) : null;
        var edition = delivery.HasValue ? SerialIssue.Compose(world,career,report,day,ledger,series,delivery.Value) : null;
        var required = Math.Max(0, setup + printer + stall + (edition?.Cost ?? 0m) - (last?.Till ?? 0));
        PrintBlock? block = report.Published == null || report.Post == null || report.Reporter != career.CharacterId ? PrintBlock.Share
            : report.Post.Day >= day ? PrintBlock.Morning
            : day.DayNumber - report.Played.DayNumber > ShelfDays ? PrintBlock.Stale
            : ledger.Any(e => e.Fixture == report.Fixture) ? PrintBlock.AlreadyPrinted
            : last?.Due != null ? PrintBlock.InProgress
            : previous != null && day.DayNumber - previous.Day.DayNumber < Interval ? PrintBlock.Rest
            : trade != null && quantity > TradeBatch.Capacity(trade) ? PrintBlock.TradeCapacity
            : shop is { Open:false } ? PrintBlock.ShopClosed
            : shop != null && quantity > shop.Capacity ? PrintBlock.ShopStock
            : !CanSupply(supplier,quantity) ? PrintBlock.Capacity
            : delivery == null ? PrintBlock.Calendar : null;
        int low = 0, high = 0;
        if (delivery is { } open)
            foreach (var date in new[] { open, open.AddDays(StallDays) })
            {
                var interest = Interest(world, club, report, date, readers, recentSales, last?.Deed != null ? 1 : last?.Reputation ?? 1, price, date == open);
                interest += venture?.Reach(date == open) ?? 0;
                if (date == open) interest += (cover?.OpeningReach ?? 0) + (edition?.Reach ?? 0);
                low += Math.Max(0, interest - 2);
                high += Math.Max(0, interest + 2);
            }
        return new(readers,recentSales,setup,printer,stall,required,delivery,Math.Min(quantity,low),Math.Min(quantity,high),block)
            { Trade = venture, Contract = contract, Series = edition, Shop = shop };
    }

    // Final prices affect a smaller, distinct audience. The kiosk is busier
    // around home games. Empty weeks and low household income reduce demand.
    private static int Interest(WorldState world, ClubId club, Dispatch report, DateOnly date, int readers,
        int recentSales, int reputation, int price, bool opening)
    {
        var near = world.Fixtures.Where(f => date.DayNumber - f.Date.DayNumber is >= 0 and <= 4 &&
            (f.HomeClubId == club || f.AwayClubId == club)).ToArray();
        int traffic = near.Any(f => f.HomeClubId == club) ? 4 : near.Length > 0 ? 1 : -2;
        int quality = report.Desk == PressDesk.InTheEnd ? 2 : 1;
        int stale = Math.Max(0,(date.DayNumber - report.Played.DayNumber) / 7);
        // Good sell-through cannot manufacture a loyal audience on its own.
        // Silent stands saturate sooner, especially on a fortnightly schedule.
        int standing = Math.Min(reputation, 1 + readers);
        int fatigue = Math.Min(4,recentSales / (4 + readers));
        int appeal = 4 + quality + Math.Min(6, readers * 2) + standing + traffic - stale - (price - 2) * 3 - fatigue;
        var income = Math.Clamp(world.EconomyAt(club,date).HouseholdIncome,.5m,1.3m);
        return (int)Math.Floor(appeal * income * (opening ? 1m : .55m));
    }

    // Replay the exact dated business rules on load. Only order quantity,
    // cover price and player decisions are inputs. Balances, stock and sales
    // are always computed by the same path used at runtime.
    public static PrintEntry Next(WorldState world, PersonalCareer career, IReadOnlyList<PrintEntry> ledger,
        Dispatch report, DateOnly day, PrintAction action, int quantity = 0, int price = 0,
        PrintSupplier supplier = PrintSupplier.CopyShop, bool joint = false, SeriesPlan? series = null, TradePlan? trade = null)
    {
        var previous = ledger.LastOrDefault();
        var id = PressBook.Key(career.StartedId, report.Fixture, day, RecordType + "/" + action);
        var cash = previous?.Till ?? 0;
        var reputation = previous?.Reputation ?? 1;
        if (day < career.StartedOn || day > world.CurrentDate || day < previous?.Day ||
            previous?.Due < day || previous?.Due == day && action is not (PrintAction.OpeningSale or PrintAction.LastSale))
            throw new InvalidOperationException("The business date or settlement is invalid.");
        if (action == PrintAction.Order)
        {
            if (previous?.Deed != null) reputation = 1;
            var offer = Estimate(world,career,ledger,report,day,quantity,price,supplier,joint,series,trade);
            if (offer.Block != null) throw new InvalidOperationException("This issue is not available for print.");
            return new(id,report.Fixture,day,action,quantity,price,offer.Readers,offer.RecentSales,offer.Delivery,0,0,0,0,reputation,
                -offer.Required,offer.Cost,0,cash + offer.Required - offer.Cost) { Trade = offer.Trade, Contract = offer.Contract, Series = offer.Series, Cover = joint ? JointCover.Offer(world,career,report.Fixture) : null };
        }
        if (previous == null || previous.Closed || previous.Fixture != report.Fixture)
            throw new InvalidOperationException("No matching publication.");
        var deed = previous.Deed;
        if (deed != null && action != PrintAction.LastSale)
            throw new InvalidOperationException("The former owner no longer controls this stall.");
        quantity = previous.Quantity;
        price = previous.Price;
        int sold = 0, demand = 0, discarded = 0, stock = previous.Stock;
        var due = previous.Due;
        decimal transfer = 0;
        switch (action)
        {
            case PrintAction.OpeningSale when due == day && previous.Action == PrintAction.Order:
            case PrintAction.LastSale when due == day && previous.Action is PrintAction.OpeningSale or PrintAction.Markdown or PrintAction.Handover:
                var opening = action == PrintAction.OpeningSale;
                var club = world.Characters[career.CharacterId].ClubAffinity;
                if (opening) stock = quantity;
                // The weather of trade is keyed to the report result, not order
                // size, price or a shared campaign random draw. No reroll on load.
                int swing = report.Result.Value.ToByteArray()[opening ? 1 : 2] % 5 - 2;
                demand = Math.Max(0,Interest(world,club,report,day,previous.Readers,previous.RecentSales,reputation,price,opening) + swing + (previous.Trade?.Reach(opening) ?? 0) +
                    (opening ? (previous.Cover?.OpeningReach ?? 0) + (previous.Series?.Reach ?? 0) : 0));
                sold = Math.Min(stock,demand);
                stock -= sold;
                due = opening && stock > 0 ? day.AddDays(StallDays) : null;
                if (due == null)
                {
                    discarded = stock;
                    stock = 0;
                    reputation = Math.Clamp(reputation + (discarded == 0 ? 1 : discarded * 2 > quantity ? -1 : 0),0,4);
                }
                break;
            case PrintAction.Handover when PrintDeed.Candidate(world,career,report,previous,day) is { } reader:
                transfer = cash;
                deed = new(id,day,career.CharacterId,reader.Reader,reader.Id,stock,cash);
                break;
            case PrintAction.Markdown when previous.CanDiscount:
                price--;
                break;
            case PrintAction.Draw when due == null && cash > 0:
                transfer = cash;
                break;
            case PrintAction.Close:
                discarded = previous.Action == PrintAction.Order ? quantity : stock;
                stock = 0;
                due = null;
                transfer = cash;
                if (discarded > 0) reputation = Math.Max(0,reputation - 1);
                break;
            default: throw new InvalidOperationException("This publication decision is unavailable.");
        }
        return new(id,report.Fixture,day,action,quantity,price,previous.Readers,previous.RecentSales,due,demand,sold,stock,discarded,
            reputation,transfer,0,sold * price,deed != null ? 0 : cash + sold * price * (previous.Cover == null ? 1m : 1m-JointCover.Fraction) - transfer)
            { Deed=deed, Trade=previous.Trade, Cover=previous.Cover, Series=previous.Series };
    }
}
