using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum ReaderReaction { Thanks, OtherVoices }

/// <summary>A signed reply or a private comparison of two accounts. Public readers
/// receive only the published line. The witness, stamp and appointment stay separate.</summary>
public sealed record ReaderResponse(EventId Letter, EventId Post, DateOnly Day, EventId? Correction,
    string? Copy, EventId? Meeting, EventId Record)
{
    public const string Evidence="LetterAnswered";
    public const int Days=7;
    public const int RotationDays=28;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ReaderReaction? Reaction { get; init; }

    public string Caption()=>Reaction switch
    {
        ReaderReaction.Thanks => "Thanked the witness",
        ReaderReaction.OtherVoices => "Asked for another voice",
        _ => Copy ?? "Compared accounts in person"
    };
    public bool Applies(DateOnly on)=>Reaction!=null && on.DayNumber-Day.DayNumber is >0 and <=RotationDays;
    public Guid[] References(Dispatch report)=>
        [report.Reporter.Value,report.Fixture.Value,report.Result.Value,Post.Value,Letter.Value,
            ..Correction is { } fix ? new[]{fix.Value} : [],..Meeting is { } meet ? new[]{meet.Value} : []];
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<ReaderResponse>? Responses {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<CharacterId>? MutedReaders {get;set;}

    public ReaderResponse? ResponseTo(EventId letter)=>Responses?.Find(r=>r.Letter==letter);
    public bool Muted(CharacterId id)=>MutedReaders?.Contains(id)==true;
}
