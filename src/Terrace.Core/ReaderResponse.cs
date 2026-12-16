using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>A signed reply or a private comparison of two accounts. Public readers
/// receive only the published line. The witness, stamp and appointment stay separate.</summary>
public sealed record ReaderResponse(EventId Letter, EventId Post, DateOnly Day, EventId? Correction,
    string? Copy, EventId? Meeting, EventId Record)
{
    public const string Evidence="LetterAnswered";
    public const int Days=7;
    public string Caption()=>Copy ?? "Compared accounts in person";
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
