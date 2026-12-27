namespace Terrace.Core;

/// <summary>A public activity with an internal sign-up and a separate roll call.
/// The paired receipts use the existing history stream. A notice alone grants no credit.</summary>
public sealed record CityOuting(DateOnly Posted,FixtureId First,FixtureId Latest,CareerAim Interest,CharacterId[] Crew)
{
    public const string Notice="CityOutingProposed", Held="CityOutingHeld", Lapsed="CityOutingLapsed";
    public const int Lookback=90;
    public DateOnly Due=>Posted.AddDays(7);
    public static readonly IReadOnlyList<CareerAim> Topics=Array.AsReadOnly(new[]
        {CareerAim.Photography,CareerAim.Press,CareerAim.LocalSport,CareerAim.Collecting});

    private HistoricalEvent Row(string type,DateOnly day,Guid[] refs)
    {
        var key=FormattableString.Invariant($"terrace/city/1/{type}/{day.DayNumber}/{Interest}/")+string.Join("/",refs.Select(g=>g.ToString("N")));
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))),day,type,Interest.ToString(),refs)
            {RestrictedTo=[],Provenance=DataProvenance.Simulated};
    }

    public HistoricalEvent Announcement()=>Row(Notice,Posted,[First.Value,Latest.Value,..Crew.Select(c=>c.Value)]);
    public HistoricalEvent Result(CharacterId[] present,IReadOnlyList<HistoricalEvent>? shifts=null)
    {
        var result=Row(present.Length<2?Lapsed:Held,Due,[Announcement().Id.Value,..present.Select(c=>c.Value)]);
        if(shifts==null || shifts.Count==0) return result;
        var key="terrace/roll/2/"+result.Id.Value.ToString("N")+"/"+string.Join("/",shifts.Select(h=>h.Id.Value.ToString("N")));
        return result with { Id=new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))) };
    }

    public static CityOuting Read(HistoricalEvent e)
    {
        if(e.Type!=Notice || e.Date.Day!=1 || DateOnly.MaxValue.DayNumber-e.Date.DayNumber<7 ||
           e.RelatedEntityIds is not {Count:4 or 5} || !Enum.TryParse<CareerAim>(e.Description,out var topic) ||
           !Topics.Contains(topic)) throw new InvalidDataException("Invalid neighbourhood notice.");
        var ids=e.RelatedEntityIds.ToArray();
        return new(e.Date,new(ids[0]),new(ids[1]),topic,ids.Skip(2).Select(id=>new CharacterId(id)).ToArray());
    }

    public static bool Same(HistoricalEvent actual,HistoricalEvent expected) =>
        actual.Type==expected.Type && actual.Id==expected.Id && actual.Date==expected.Date &&
        actual.Description==expected.Description && actual.Provenance==expected.Provenance &&
        actual.RestrictedTo is {Count:0} && actual.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds);
}
