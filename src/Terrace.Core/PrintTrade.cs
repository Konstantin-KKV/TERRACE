namespace Terrace.Core;

public enum PrintTrade { Handbill, Souvenir, Photograph, Sticker }
public enum TradePremises { Home, Station }
public sealed record TradePlan(PrintTrade Line,TradePremises Site);

/// <summary>Optional holder-operated alternative to a plain zine. One signed
/// report, one release, the same shop journal and the same rights boundary.</summary>
public sealed record TradeBatch(TradePlan Plan,CharacterId Owner,EventId Source,ClubId Club,
    decimal Equipment,decimal Materials,decimal Rent,int Labour,int ExtraDays,int Opening,int Last)
{
    public int Reach(bool opening)=>opening ? Opening : Last;

    public static bool Available(Dispatch report,PrintTrade line)=>line switch
    {
        PrintTrade.Photograph=>report.Post?.Photo!=null,
        PrintTrade.Souvenir=>report.Stamp.Value!=Guid.Empty,
        PrintTrade.Sticker=>report.Post!=null,
        PrintTrade.Handbill=>report.Published!=null,
        _=>false
    };

    public static int Capacity(TradePlan plan)=>plan.Line switch
    {
        PrintTrade.Photograph=>8,
        PrintTrade.Sticker=>20,
        _=>plan.Site==TradePremises.Home?20:40
    };

    public static TradeBatch Prepare(PersonalCareer career,Dispatch report,TradePlan plan,int quantity,
        IReadOnlyList<PrintEntry> ledger,EconomyRates rates,ClubId club)
    {
        if (!Enum.IsDefined(plan.Line) || !Enum.IsDefined(plan.Site) || !Available(report,plan.Line) ||
            report.Reporter!=career.CharacterId || report.Post==null || report.Published==null)
            throw new InvalidOperationException("The selected business needs a signed, shareable source.");
        bool station=plan.Site==TradePremises.Station;
        var last=ledger.LastOrDefault();
        bool returning=last is {Closed:false,Trade:{ } prior} && prior.Plan==plan;
        // A ticket facsimile is never a genuine visit. Stickers carry the
        // witness's own match facts. The photograph needs an actual shared print.
        var (source,start,unit,hours,days,early,late)=plan.Line switch
        {
            PrintTrade.Handbill=>(report.Published.Id,2m,.05m,2,0,3,-2),
            PrintTrade.Souvenir=>(report.Stamp,3m,.25m,2,1,-1,report.HomeGoals==report.AwayGoals?1:3),
            PrintTrade.Photograph=>(report.Post.Photo!.Moment.Source,6m,.60m,3,2,report.Post.Photo!.Lens==PressLens.Detail?3:2,2),
            PrintTrade.Sticker=>(report.Result,4m,.20m,3,1,1,2),
            _=>throw new ArgumentOutOfRangeException(nameof(plan))
        };
        return new(plan,career.CharacterId,source,club,returning?0:rates.Quote(start,false),
            rates.Quote(unit*quantity,false),station?rates.Quote(4m,true):0m,
            hours,days,early+(station?2:0),late+(station?1:0));
    }
}
