using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>A private reservation in the next six days. The two hours become
/// ordinary rest only when that day arrives with enough time left.</summary>
public sealed record PlannedRest(int Number,DateOnly Booked,DateOnly On)
{
    public const int Hours = 2;
    public const int Recovery = 18;
    public const string Evidence = "PersonalRestReserved";
    public const string Released = "PersonalRestReleased";
    public const string Missed = "PersonalRestDisplaced";
    public const string JobConflict = "This schedule would use time set aside for rest. Release it in My week first.";
    public DateOnly? Closed { get; init; }
    public RestOutcome? Result { get; init; }
    public int? Before { get; init; }
    public int? After { get; init; }
    public static int Recover(int value) => Math.Min(100,value+Recovery);

    public HistoricalEvent Reservation(PersonalCareer career) =>
        new(career.PersonalNoteId(Evidence,Number,Booked),Booked,Evidence,
            FormattableString.Invariant($"{On:yyyy-MM-dd} · {Hours} h"),[career.CharacterId.Value])
            {RestrictedTo=[],Provenance=DataProvenance.Simulated};

    public HistoricalEvent? Receipt(PersonalCareer career)
    {
        if (Result==null || Closed is not { } day) return null;
        var kind = Result switch
        {
            RestOutcome.Taken => "PersonalActivity", RestOutcome.Released => Released, _ => Missed
        };
        var id=career.PersonalNoteId("rest/"+kind,Number,day);
        var text=Result==RestOutcome.Taken
            ? FormattableString.Invariant($"Rest · {Hours} h · {Before} → {After}")
            : FormattableString.Invariant($"{On:yyyy-MM-dd} · {kind}");
        return new HistoricalEvent(id,day,kind,text,[career.CharacterId.Value,Reservation(career).Id.Value])
            {RestrictedTo=[],Provenance=DataProvenance.Simulated};
    }
}

public enum RestOutcome { Taken, Released, Displaced }

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<PlannedRest>? RestPlans { get; set; }
    public PlannedRest? PendingRest() => RestPlans?.LastOrDefault() is {Result:null} next ? next : null;
}
