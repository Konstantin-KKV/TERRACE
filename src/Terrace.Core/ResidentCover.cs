namespace Terrace.Core;

/// <summary>Two separate calls for relief in five years can lead to a confirmed
/// return shift a month later. No payment before the booked day.</summary>
public sealed record ResidentCover(CharacterId Person,HistoricalEvent First,HistoricalEvent Latest)
{
    public const string Accepted="LocalReliefBooked",Worked="LocalReliefWorked",Released="LocalReliefReleased";
    public DateOnly Due=>Latest.Date.AddMonths(1);
    // Take only the last settled wage. A later agreement cannot be used in
    // advance and a cancelled engagement never replenishes travel money.
    public static decimal Reserve(CharacterId person,DateOnly day,IEnumerable<HistoricalEvent> settlements,
        IEnumerable<HistoricalEvent> shifts)
    {
        var paid=settlements.LastOrDefault(h=>h.Type==Worked && h.RelatedEntityIds.First()==person.Value &&
            day.DayNumber-h.Date.DayNumber is >0 and <=ResidentShift.Window);
        if(paid==null) return 0m;
        var source=paid.RelatedEntityIds.Last();
        return ResidentShift.Credit(shifts.First(h=>h.Id.Value==source));
    }

    public static bool Qualifies(HistoricalEvent first,HistoricalEvent last) =>
        first.Date<last.Date && (first.Date.Year>9994 || first.Date.AddYears(5)>=last.Date) &&
        last.Date is not {Year:9999,Month:12};

    private HistoricalEvent Row(DateOnly date,string type,Guid[] refs)
    {
        var key=FormattableString.Invariant($"terrace/relief/1/{date.DayNumber}/{type}/")
            +string.Join("/",refs.Select(id=>id.ToString("N")));
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))),date,type,"Relief shift",refs)
            { RestrictedTo=[],Provenance=DataProvenance.Simulated };
    }

    public HistoricalEvent Contract()=>Row(Latest.Date,Accepted,[Person.Value,First.Id.Value,Latest.Id.Value]);
    public HistoricalEvent Settlement(bool worked)=>Row(Due,worked?Worked:Released,[Person.Value,Contract().Id.Value,Latest.Id.Value]);
}
