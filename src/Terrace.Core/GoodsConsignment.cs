using System.Text.Json.Serialization;

namespace Terrace.Core;

// A paid listing in the local shop for an announced exchange. No foreign
// branch, rights transfer or presumed visitor is created by the listing.
public sealed record ExchangeListing(EventId Invitation, EventId Terms, DateOnly Match)
{
    public const decimal Cost=2m;
    public const int Limit=2;
    private static bool Open(CoastAgreement? report) =>
        report is {Entry:VisitorRule.Facilitated,ClubAccord:true};

    public static ExchangeListing? Offer(WorldState world,OrganizationId owner,DateOnly on)
    {
        if(world.CoastOn(on,on) is not {} rules || !Open(rules)) return null;
        foreach(var project in world.InternationalPrograms.Where(p=>p.OrganizerId==owner && p.AgreedOn<on &&
            p.Kind==InternationalProgramKind.HostExchange && world.IsHarbourPartner(p.PartnerId)))
        {
            if(world.Fixtures.FirstOrDefault(f=>f.Id==project.FixtureId) is not {} game ||
                game.Date.DayNumber-on.DayNumber is <1 or >7 || !Open(world.CoastOn(game.Date,on))) continue;
            return new(project.AgreementHistoryId,rules.Record,game.Date);
        }
        return null;
    }

    public int Reach(WorldState world)
    {
        var task=world.InternationalPrograms.FirstOrDefault(p=>p.AgreementHistoryId==Invitation);
        return task?.Outcome is {} show && show.On==Match && Open(world.CoastOn(Match,Match))
            ? Math.Min(Limit,show.Participants.Count) : 0;
    }
}

public enum StallPrice { Neighbours, Standard, Premium }

/// <summary>One seven-day mandate at the fictional Turnstile shop. The club, maker and
/// shop do not acquire one another's rights. Copy one stays at the members' counter.
/// The remaining copies travel in delivery order, including when a member buys later.</summary>
public sealed record GoodsConsignment(Guid Run, DateOnly Signed, CharacterId Artist, StallPrice Band,
    decimal Price, decimal Fee, int Quantity, int Recent, int Audience)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ExchangeListing? Listing { get; init; }
    public const string Placed="StockConsigned", Closed="ConsignmentReturned", Cut="ConsignmentDiscount";
    public const string Rent="Stall rent", Income="Stall proceeds", ArtistPay="Personal: Print royalty";
    public const string ShopPay="Stall commission";
    [JsonIgnore] public DateOnly Due => Signed.AddDays(7);
    [JsonIgnore] public int Low => Math.Clamp(Audience-1,0,Quantity);
    [JsonIgnore] public int High => Math.Clamp(Audience+4+(Listing==null?0:ExchangeListing.Limit),0,Quantity);
    public Guid Key(string entry) => new(CupPartners.Draw(FormattableString.Invariant(
        $"terrace/stand-stall/1/{Run:N}/{Signed.DayNumber}/{(int)Band}/{Quantity}/{entry}")).AsSpan(0,16));
    [JsonIgnore] public EventId Approval => new(Key("approval"));
    [JsonIgnore] public EventId Receipt => new(Key("receipt"));
    [JsonIgnore] public string Account => $"Turnstile/{Run:N}";
    [JsonIgnore] public string Till => $"StallSales/{Run:N}";

    public static GoodsConsignment? Terms(WorldState world,GoodsRun job,DateOnly date,StallPrice band,int quantity,bool promote=false)
    {
        if (!Enum.IsDefined(band) || !job.PrivateUse || job.Open || job.Received<2 || job.Lots[^1].On>date ||
            job.Stop?.On>date || date.DayNumber>DateOnly.MaxValue.DayNumber-7 ||
            quantity<1 || quantity>=job.Received || !world.Organizations.TryGetValue(job.Owner,out var owner) ||
            world.StandDesigns.FirstOrDefault(d=>d.Id==job.Proof.Design && d.OwnerId==job.Owner) is not
                { Provenance:DataProvenance.Simulated } art ||
            !art.Revisions.Any(r=>r.Number==job.Proof.Revision && r.SavedOn<=job.OrderedOn)) return null;
        var artist=art.DesignerId ?? job.Proof.Maker;
        if (!world.Characters.ContainsKey(artist)) return null;
        var rates=world.EconomyAt(owner.ClubId,date,owner.Id);
        var recent=world.GoodsRuns.Where(r=>r.Owner==job.Owner && r.Proof.Kind==job.Proof.Kind &&
            r.Returned is { } end && date.DayNumber-end.On.DayNumber is >=1 and <=28).Sum(r=>r.Returned!.Sold);
        var fee=rates.Quote(1.50m+quantity*(job.Proof.Kind is GoodsKind.Shirt or GoodsKind.Scarf ? .5m : .15m),false);
        // Price the full batch, including setup and shelf rent, at four sales per five
        // offered. No windfall for putting only one item on the shelf. A small or
        // interrupted batch may never recover its tooling, even with a sellout.
        decimal regular=Math.Clamp((job.NetCost+fee)/((job.Received-1)*.8m*.75m),
            job.Rate.Unit*1.65m,job.Rate.Unit*2.5m);
        var price=decimal.Ceiling(2*(band switch
        {
            StallPrice.Neighbours=>job.Rate.Unit*1.35m, StallPrice.Standard=>regular, _=>regular*1.4m
        }))/2;
        int traffic=job.Proof.Kind switch
        {
            GoodsKind.PinBadge or GoodsKind.Sticker or GoodsKind.Card=>5,
            GoodsKind.Shirt or GoodsKind.Scarf=>3, _=>4
        };
        int local=Math.Clamp((int)decimal.Floor(traffic*rates.HouseholdIncome),1,7);
        var reputation=world.GoodsRuns.Count(r=>r.Owner==job.Owner && r.Returned is { Sold:>0 } done &&
            done.Sold==r.Stall?.Quantity && date.DayNumber-done.On.DayNumber is >=1 and <=90);
        int audience=local+(job.Tribute==null && job.Proof.Imprint==null?0:1)-Math.Min(6,recent/2)
            +(reputation>=2?1:0)-(band switch { StallPrice.Neighbours=>0, StallPrice.Standard=>1, _=>4 });
        var listing=promote ? ExchangeListing.Offer(world,job.Owner,date) : null;
        if(promote && listing==null) return null;
        if(listing!=null) fee+=ExchangeListing.Cost;
        return new(job.Id,date,artist,band,price,fee,quantity,recent,audience){Listing=listing};
    }

    /// <summary>One advertised markdown applies only to the end-of-week sale.
    /// Elapsed display days cannot attract new buyers at a price not yet posted.</summary>
    public ShopMarkdown? OfferCut(DateOnly on)
    {
        if (Band==StallPrice.Neighbours || on<=Signed || on>=Due) return null;
        int remaining=Due.DayNumber-on.DayNumber;
        int extra=(Band==StallPrice.Premium?4:2)*remaining/7;
        decimal lower=decimal.Floor(Price*1.5m)/2m;
        if (extra==0 || lower<=0 || lower>=Price) return null;
        return new(Run,on,new EventId(Key(FormattableString.Invariant($"cut/{on.DayNumber}"))),lower,extra);
    }

    public GoodsConsignment Displayed(ShopMarkdown? change) => change==null
        ? this : this with { Price=change.Price, Audience=Audience+change.Extra };

    public GoodsReturn Settle(WorldState world,GoodsRun job,DateOnly on)
    {
        if (on<Signed || on>Due) throw new InvalidOperationException("Outside the shop window.");
        if (on<Due) return new(on,true,null,0,0,0,0,0);
        var club=world.Organizations[job.Owner].ClubId;
        // Only a home game actually played during the contract benefits footfall.
        var fixture=world.Fixtures.Where(f=>f.HomeClubId==club && f.Result!=null &&
            f.Date>Signed && f.Date<=Due && f.Kind!=FootballFixtureKind.NationalFriendly)
            .OrderBy(f=>f.Date).ThenBy(f=>f.Id.Value).FirstOrDefault();
        var footfall=fixture?.Result is { } score ? score.HomeGoals>score.AwayGoals ? 3 : 2 : 0;
        var variation=CupPartners.Draw(FormattableString.Invariant(
            $"terrace/shop-crowd/1/{world.RandomSeed}/{job.Owner.Value:N}/{job.Proof.Design.Value:N}/{Signed.DayNumber}"))[0]%3-1;
        var terms=Displayed(job.Markdown);
        int ordinary=Math.Clamp(terms.Audience+footfall+variation,0,Quantity);
        int sold=Math.Min(Quantity,ordinary+(Listing?.Reach(world)??0));
        return terms.Split(on,fixture?.Id,sold);
    }

    private GoodsReturn Split(DateOnly on,FixtureId? match,int sold)
    {
        var gross=Price*sold;
        var art=decimal.Round(gross*.10m,2);
        var shop=decimal.Round(gross*.15m,2);
        return new(on,false,match,sold,gross,art,shop,gross-art-shop);
    }

    public decimal Margin(GoodsRun job,int sold) =>
        Split(Due,null,sold).Net-Fee-job.NetCost+(job.Sale?.Price??0);

    public IEnumerable<FinancialTransaction> Payments(GoodsRun job)
    {
        string group=job.Owner.Value.ToString();
        yield return new(Key("rent"),Signed,-Fee,group,Account,Rent);
        if (job.Returned is not { Sold:>0 } end) yield break;
        yield return new(Key("group"),end.On,end.Net,Till,group,Income);
        yield return new(Key("author"),end.On,end.Royalty,Till,Artist.Value.ToString(),ArtistPay);
        yield return new(Key("shop"),end.On,end.Commission,Till,Account,ShopPay);
    }

    public HistoricalEvent Evidence(GoodsRun job,bool closing)
    {
        var end=closing ? job.Returned! : null;
        var note=end==null
            ? FormattableString.Invariant($"Turnstile · {Quantity} × {Price} · {Fee} · {Due:yyyy-MM-dd} · r{job.Proof.Revision}")
            : FormattableString.Invariant($"Turnstile · {end.Withdrawn} · {end.Sold}/{Quantity} · {end.Gross} · {end.Royalty} · {end.Commission} · {end.Net}");
        if(Listing!=null) note+=" · Two Coasts listing";
        return new(closing?Receipt:Approval,end?.On??Signed,closing?Closed:Placed,note,
            [job.Owner.Value,Run,job.Receipt.Value,job.Proof.Design.Value,Artist.Value,job.Proof.Maker.Value,
             .. Listing==null ? Array.Empty<Guid>() : new[]{Listing.Invitation.Value,Listing.Terms.Value},
             .. closing ? new[]{Approval.Value} : Array.Empty<Guid>(),
             .. closing && job.Markdown is { } cut ? new[]{cut.Record.Value} : Array.Empty<Guid>(),
             .. end?.Match is { } match ? new[]{match.Value} : Array.Empty<Guid>(),
             .. Payments(job).Where(p=>closing ? p.Category!=Rent : p.Category==Rent).Select(p=>p.Id),
             .. job.Lots.SelectMany(l=>l.Items).Skip(1).Take(end?.Sold??Quantity)]) {RestrictedTo=[job.Owner]};
    }
}

public sealed record ShopMarkdown(Guid Run,DateOnly On,EventId Record,decimal Price,int Extra)
{
    public HistoricalEvent Evidence(GoodsRun stock) => new(Record,On,GoodsConsignment.Cut,
        FormattableString.Invariant($"Turnstile · {stock.Stall!.Price} → {Price} · {Extra}"),
        [stock.Owner.Value,Run,stock.Stall.Approval.Value,stock.Receipt.Value]) {RestrictedTo=[stock.Owner]};
}

public sealed record GoodsReturn(DateOnly On,bool Withdrawn,FixtureId? Match,int Sold,decimal Gross,
    decimal Royalty,decimal Commission,decimal Net);
