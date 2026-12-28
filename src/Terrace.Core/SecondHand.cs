using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>Turnstile's buying table, separate from the primary rack. Books are derived
/// from dated match results, receipts and the shop's earlier purchases. No daily save rows.</summary>
public sealed record TurnstileBook(int Gates,int Margin,int Space,int Outlay,int Cash,bool Reserved)
{
    public const int Capital=14, MonthlyPitch=4;
    public static bool Trading(DateOnly day)=>day.DayOfWeek is DayOfWeek.Wednesday or DayOfWeek.Saturday;
    public static TurnstileBook At(WorldState world,PersonalCareer career,DateOnly day,
        IEnumerable<ShirtTransfer> previous)
    {
        var club=world.Characters[career.CharacterId].ClubAffinity;
        int Month(DateOnly d)=>d.Year*12+d.Month;
        // A completed home game pays a small net match-stall margin the following day.
        // One third of a primary sale can fund the next day's second-hand purchases.
        var home=world.Fixtures.Where(f=>f.HomeClubId==club && f.Result!=null && f.Date<day &&
            f.Kind==FootballFixtureKind.Club).Select(f=>f.Date.AddDays(1)).ToList();
        var opening=world.Fixtures.Where(f=>f.HomeClubId==club && f.Kind==FootballFixtureKind.Club)
            .Select(f=>Month(f.Date)).DefaultIfEmpty(Month(day)).Min();
        var primary=(career.ShirtSlips??[]).Where(s=>s.Action==ShirtAction.Purchase && s.On<day)
            .Select(s=>(Month(s.On.AddDays(1)),s.Piece.Ask/3)).ToArray();
        var buys=previous.Where(t=>t.On<=day).ToArray();
        var moves=home.Select(d=>(Month(d),8)).Concat(primary)
            .Concat(buys.Select(b=>(Month(b.On),-b.Paid))).ToLookup(e=>e.Item1,e=>e.Item2);
        // No debt accrues during closure. Do not lose later opening income to imaginary back rent.
        int cash=Capital,rent=0;
        for (int month=Math.Min(opening,Month(day));month<=Month(day);month++)
        {
            if (month>opening)
            {
                var fee=Math.Clamp(cash,0,MonthlyPitch);
                rent+=fee; cash-=fee;
            }
            cash+=moves[month].Sum();
        }
        return new(home.Count*8,primary.Sum(p=>p.Item2),rent,buys.Sum(t=>t.Paid),cash,buys.Any(t=>t.On==day));
    }
}

// Only a completed transfer to this counter occupies a place. A player's
// own purchase, guide lookup or failed offer never changes the buying price.
public sealed record ShirtShelf(int Recent,EventId? Reference,DateOnly? ReviewOn)
{
    public const int Window=90;
    public static readonly ShirtShelf Clear = new(0,null,null);
    public static ShirtShelf At(ShirtPiece item,DateOnly on,IEnumerable<ShirtTransfer> transfers,
        IReadOnlyDictionary<EventId,ShirtSlip> titles)
    {
        var same=transfers.Where(t=>t.Serial!=item.Serial && t.On<=on && on.DayNumber-t.On.DayNumber<Window &&
            titles.TryGetValue(t.Purchase,out var title) && title.Piece.Claim==item.Claim)
            .OrderBy(t=>t.On).ToArray();
        if (same.Length==0) return Clear;
        var expires=same[0].On.DayNumber+Window;
        return new(same.Length,same[^1].Receipt,
            expires<=DateOnly.MaxValue.DayNumber ? DateOnly.FromDayNumber(expires) : null);
    }

    public int Guide(int price)=>Recent==0 || price<=0 ? price : Math.Max(1,price*(Recent==1 ? 3 : 2)/4);
    public int Offer(int price)=>Recent>=2 ? 0 : Guide(price);
}

public sealed record ShirtTransfer(Guid Serial,EventId Purchase,EventId Search,DateOnly On,int Paid,
    int TillBefore,EventId? Auction,Guid Credit,EventId Receipt)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public EventId? Comparison { get; init; }

    public const string Evidence="ShirtTransferredToDealer", Income="Second-hand shirt sale";
    public static int Price(ShirtPiece item,DateOnly day,ShirtDocument document,TicketStub ticket,StubSettlement? market,KitReport? report=null)
    {
        var (low,high)=item.Guide(day,document,ticket.Decisive,market,report);
        // A trace without complete evidence is admitted at the bottom of the range.
        return item.Assess(document,report) switch
        {
            ShirtFinding.Supported=>Math.Max(1,(low+high)*2/5),
            ShirtFinding.Inconclusive=>Math.Max(1,low-1),
            _=>0
        };
    }

    public string Text()=>FormattableString.Invariant($"Turnstile · {Serial:N} · {TillBefore} - {Paid} · 1 h")+
        (Comparison is { } prior ? $" · 90d / {prior.Value:N}" : "");
    public Guid[] References(CharacterId owner)=>[owner.Value,Serial,Purchase.Value,Search.Value,Credit,
        ..Auction.HasValue ? new[]{Auction.Value.Value} : [],
        ..Comparison.HasValue ? new[]{Comparison.Value.Value} : []];
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<ShirtTransfer>? ShirtTransfers {get;set;}
    public ShirtTransfer? Transferred(Guid serial)=>ShirtTransfers?.Find(t=>t.Serial==serial);
}
