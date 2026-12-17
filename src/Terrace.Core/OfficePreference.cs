using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terrace.Core;

/// <summary>A dated instruction for one group. Consent to be considered
/// is separate from ability to vote or readiness to launch a campaign.</summary>
public sealed record OfficePreference(int Order,DateOnly Day,OrganizationId Group,bool Decline)
{
    public const string Evidence="PrivateOfficePreference";
    public HistoricalEvent Entry(PersonalCareer career)
    {
        var bytes=JsonSerializer.SerializeToUtf8Bytes(this);
        var digest=SHA256.HashData([..career.StartedId.Value.ToByteArray(),..bytes]);
        return new(new EventId(new Guid(digest.AsSpan(0,16))),Day,Evidence,Decline?"Declined":"Available",
            [career.CharacterId.Value,Group.Value]) {Provenance=DataProvenance.Simulated,RestrictedTo=[]};
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<OfficePreference>? OfficeChoices {get;set;}
    public bool DeclinedOffice(OrganizationId group) =>
        OfficeChoices?.FindLast(d=>d.Group==group)?.Decline==true;
}
