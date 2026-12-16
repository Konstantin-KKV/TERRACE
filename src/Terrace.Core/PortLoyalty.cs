using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>Original character affinity remains the historical identity. This
/// private, dated declaration changes active support, never past attendance.</summary>
public sealed record PortLoyalty(ClubId Original, EventId Ruling, FixtureId LastMatch, DateOnly Gathering,
    EventId Memory, PortAllegiance? Change=null)
{
    public const string Remembered="PrivateHarbourRemembrance", Declared="PrivatePortAllegiance";
    public const int MeetingHours=2, ChoiceHours=1;
    public int Hours(DateOnly on)=>Gathering==on ? MeetingHours : Change?.Day==on ? ChoiceHours : 0;
    public static bool Private(string type)=>type is Remembered or Declared;

    public HistoricalEvent Entry(CharacterId owner,bool declaration)
    {
        var ids=new List<Guid>{owner.Value,Original.Value,Ruling.Value,LastMatch.Value};
        var line="At Harbour Field I marked Northport Athletic's last match. The club is still mine.";
        if (declaration)
        {
            var choice=Change!;
            ids.AddRange([Memory.Value,choice.Next.Value,choice.Filing.Value]);
            line="I chose a new primary club in Northport. I kept my original match history.";
        }
        return new(declaration ? Change!.Record : Memory,declaration ? Change!.Day : Gathering,
            declaration ? Declared : Remembered,line,ids) {RestrictedTo=[],Provenance=DataProvenance.Simulated};
    }
}

public sealed record PortAllegiance(ClubId Next,EventId Filing,DateOnly Day,EventId Record);

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PortLoyalty? Port {get;set;}
}

public sealed partial class WorldState
{
    public ClubId PrimaryClub(CharacterId id) => Career is {Port.Change:{ } change} && Career.CharacterId==id
        ? change.Next : Characters[id].ClubAffinity;

    // Earlier decisions on the filing day, including resigning, stay attached to the original group.
    public ClubId ClubAtEntry(PersonalCareer career,DateOnly on,EventId entry) =>
        career.Port?.Change is { } change && (on>change.Day || on==change.Day &&
            History.FindIndex(h=>h.Id==entry)>History.FindIndex(h=>h.Id==change.Record))
        ? change.Next : Characters[career.CharacterId].ClubAffinity;
}
