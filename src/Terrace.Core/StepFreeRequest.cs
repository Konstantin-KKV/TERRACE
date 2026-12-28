using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

/// <summary>A private request against a real group holding the last step-free
/// position. The ordinary pass remains valid. No seat is moved by the request.</summary>
public sealed record StepFreeRequest(EventId Hearing,EventId Held,DateOnly Filed,DateOnly Deadline)
{
    public const string Asked="WharfStepFreeList";
    public HistoricalEvent Evidence(CharacterId person,PersonalTrip ticket)
    {
        Guid[] links=[person.Value,ticket.FixtureId.Value,ticket.BookedId.Value,ticket.TransactionId,Hearing.Value,Held.Value];
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new {Asked,links,Filed,Deadline});
        var key=new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
        return new HistoricalEvent(key,Filed,Asked,"Step-free request",links) { RestrictedTo=[] };
    }
}
