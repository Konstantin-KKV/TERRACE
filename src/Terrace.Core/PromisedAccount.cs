using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum AccountStep { Passed, Promised, Missed, Kept, Late }

/// <summary>One private account of an attended match for an acquaintance who
/// either missed it or wants to compare memories. No article, public quotation, group right or ticket is created.</summary>
public sealed record AccountRequest(CharacterId Reader,EventId Contact,FixtureId Game,EventId Stamp,
    FixtureId Next,DateOnly Asked,DateOnly Due,EventId? ReaderStamp);

public sealed record PromisedAccount(AccountRequest Request,bool Accepted,DateOnly? Missed=null,
    DateOnly? Sent=null,string? Copy=null)
{
    public const string Evidence="PrivateAccountPromise";
    public const int Hours=2;
    public const int Length=200;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? Draft {get;init;}
    public static bool ValidDraft(string value) => value.Length<=Length && !value.Any(char.IsControl);
    [JsonIgnore] public AccountStep State=>!Accepted ? AccountStep.Passed :
        Sent!=null ? Missed!=null ? AccountStep.Late : AccountStep.Kept :
        Missed!=null ? AccountStep.Missed : AccountStep.Promised;

    public int HoursOn(DateOnly day) =>
        (State==AccountStep.Promised && Request.Due==day || Sent==day) ? Hours:0;

    public static bool ValidCopy(string? text) => !string.IsNullOrWhiteSpace(text) &&
        text.Trim()==text && ValidDraft(text);

    // Prior entries stay byte-identical after a missed deadline or a late reply.
    public IEnumerable<HistoricalEvent> Entries(PersonalCareer career)
    {
        HistoricalEvent Entry(AccountStep stage,DateOnly on,string? text=null)
        {
            var bytes=JsonSerializer.SerializeToUtf8Bytes(new {Request,stage,on,text});
            var hash=SHA256.HashData([..career.StartedId.Value.ToByteArray(),..bytes]);
            return new(new EventId(new Guid(hash.AsSpan(0,16))),on,Evidence,stage.ToString(),
                [career.CharacterId.Value,Request.Reader.Value,Request.Contact.Value,Request.Game.Value,
                 Request.Stamp.Value,Request.Next.Value]){RestrictedTo=[],Provenance=DataProvenance.Simulated};
        }
        yield return Entry(Accepted?AccountStep.Promised:AccountStep.Passed,Request.Asked);
        if(Missed is { } missed) yield return Entry(AccountStep.Missed,missed);
        if(Sent is { } sent) yield return Entry(State,sent,Copy);
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<PromisedAccount>? LettersHome {get;set;}

    public bool CanAnswer(DateOnly day)=>LettersHome?.LastOrDefault() is { } recent &&
        (recent.State==AccountStep.Promised || recent.State==AccountStep.Missed && day.DayNumber-recent.Request.Due.DayNumber<=7);

    public PromisedAccount? LetterAt(EventId entry) =>
        LettersHome?.FindLast(a=>a.Entries(this).Any(h=>h.Id==entry));
}
