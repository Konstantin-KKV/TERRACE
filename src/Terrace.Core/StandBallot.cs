using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Terrace.Core;

public enum StandOpinion { Reopen, Wait, Abstain }

/// <summary>One signed statement for a single meeting. It says nothing about a
/// person's other affiliations, beliefs or willingness to buy a ticket.</summary>
public sealed record StandBallot(OrganizationId Group, CommunityEventId Meeting,
    CharacterId Member, DateOnly Signed, [property:JsonRequired] StandOpinion Answer)
{
    public const string Record = "PersonalStandBallot";

    public HistoricalEvent Evidence()
    {
        var key = FormattableString.Invariant($"stand/reply/1/{Group.Value:N}/{Meeting.Value:N}/{Member.Value:N}/{Signed.DayNumber}/{(int)Answer}");
        var id = new EventId(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0, 16)));
        return new(id, Signed, Record, "Stand review · " + Answer, [Group.Value, Meeting.Value, Member.Value])
            { RestrictedTo = [Group], Provenance = DataProvenance.Simulated };
    }
}

public sealed partial record PersonalCareer
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<StandBallot>? StandBallots { get; set; }
}

public sealed partial record StandMinute
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EventId? Reply { get; init; }
}

public sealed partial class WorldState
{
    public StandBallot? StandBallotFor(CommunityEventId meeting) =>
        Career?.StandBallots?.Find(r => r.Meeting == meeting);
}
