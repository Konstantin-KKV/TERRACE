using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>A conversation after a breach. It never erases a missed deadline
/// or turns a late account into an on-time one.</summary>
public sealed record ContactRepair(CharacterId Reader,EventId Breach,DateOnly Day,FixtureId? Reunion)
{
    public const string Evidence="PrivateContactRepair";
    public const int Hours=2;
    public HistoricalEvent Entry(PersonalCareer career)
    {
        var bytes=JsonSerializer.SerializeToUtf8Bytes(this);
        var hash=SHA256.HashData([..career.StartedId.Value.ToByteArray(),..bytes]);
        return new(new EventId(new Guid(hash.AsSpan(0,16))),Day,Evidence,Reunion!=null?"SharedVisit":"Letter",
            [career.CharacterId.Value,Reader.Value,Breach.Value,..Reunion is { } match?new[]{match.Value}:Array.Empty<Guid>()])
            {RestrictedTo=[],Provenance=DataProvenance.Simulated};
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<ContactRepair>? ContactRepairs {get;set;}

    public static EventId BreachId(PersonalCareer career,PromisedAccount broken) =>
        broken.Entries(career).Single(e=>e.Description==nameof(AccountStep.Missed)).Id;

    public PromisedAccount? LastBreach(CharacterId reader)=>LettersHome?.FindLast(l=>l.Request.Reader==reader && l.Missed!=null);
}
