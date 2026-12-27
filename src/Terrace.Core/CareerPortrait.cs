using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>Stable IDs in the original alternate illustration catalogue.
/// Zero ends a dated choice. Never load a path from a player document.</summary>
public sealed record CareerPortrait(int Sequence,DateOnly Day,int Number)
{
    public const string Evidence="PrivateCareerPortrait";
    public const int First=265,Last=312;
    public static bool Available(Character person)=>person.Provenance is DataProvenance.Fictional or DataProvenance.Simulated;
    public bool Follows(PersonalCareer career,DateOnly today,CareerPortrait? last)=>
        (Number==0 || Number is >=First and <=Last) && Number!=(last?.Number??0) &&
        Sequence==(last?.Sequence??-1)+1 && Day>=(last?.Day??career.StartedOn) && Day<=today;
    public HistoricalEvent Entry(PersonalCareer career)
    {
        var key=FormattableString.Invariant($"terrace/portrait/1/{career.StartedId.Value:D}/{Sequence}/{Day.DayNumber}/{Number}");
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))),Day,Evidence,
            Number==0?"Original portrait restored.":FormattableString.Invariant($"Illustration P-{Number:D3} selected."),
            [career.CharacterId.Value]) {RestrictedTo=[],Provenance=DataProvenance.Simulated};
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<CareerPortrait>? Portraits {get;set;}
    [JsonIgnore] public int PortraitNumber=>Portraits?.LastOrDefault()?.Number??0;
}
