using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>A private edition is one meeting, including the holder's editing time.
/// It cites two signed pages and never contains a copy of the correspondence.</summary>
public sealed record WitnessFolio(CharacterId Reader,OrganizationId Circle,EventId First,EventId Second,
    DateOnly Day,CharacterId Editor)
{
    public const string Prefix="Witness folio / ";
    public const int Window=14, Separation=21;
    [JsonIgnore] public int Hours => Editor==Reader ? 2 : 3;
    public HistoricalEvent Entry(PersonalCareer career)
    {
        var key=FormattableString.Invariant($"terrace/folio/1/{career.StartedId.Value:N}/{Day.DayNumber}/{Reader.Value:N}/{Circle.Value:N}/{First.Value:N}/{Second.Value:N}/{Editor.Value:N}");
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))),Day,"CareerCommitment",
            Prefix+(Editor==Reader?"Guest":"Holder"),[career.CharacterId.Value,Circle.Value,Reader.Value])
            {RestrictedTo=[],Provenance=DataProvenance.Simulated};
    }

    // A later solo decision interrupts a run of co-signatures. A used page
    // cannot be recycled for a second meeting, even after a change of editor.
    public static (WitnessPage First,WitnessPage Second)? Pair(PersonalCareer c,CharacterId reader,DateOnly day)
    {
        if(c.WitnessPages==null) return null;
        var pages=c.WitnessPages.AsEnumerable().Reverse().Where(p=>p.Day<day && p.Reader==reader).Take(2).ToArray();
        if(pages is not [{Joint:true} second,{Joint:true} first] ||
           day.DayNumber-second.Day.DayNumber>Window || second.Day.DayNumber-first.Day.DayNumber<Separation ||
           c.Folios?.Any(f=>f.Day<day && (f.First==first.Page || f.Second==first.Page ||
               f.First==second.Page || f.Second==second.Page))==true) return null;
        return (first,second);
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<WitnessFolio>? Folios { get; set; }
}
