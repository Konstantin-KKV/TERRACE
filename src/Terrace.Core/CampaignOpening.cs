using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

public enum OpeningKind { Lock, Drummers, NorthBank, Berlin, FirstSeason, Tidegate }

/// <summary>Facts at handover. The campaign can change leader, branch status,
/// ground, tier or selected organization without changing its opening record.</summary>
public sealed record CampaignOpening(OpeningKind Kind,OrganizationId Group,ClubId Club,DateOnly Day,
    CharacterId Recorder,int Active,int Inactive,decimal Cash,EventId? Source)
{
    public const string Filed="OpeningAssembly";
    public static bool ActiveMember(MembershipStatus s)=>WorldState.IsCurrentMember(s) && s is not (MembershipStatus.InactiveMember or MembershipStatus.Candidate);
    public HistoricalEvent Paper()
    {
        Guid[] links=[Group.Value,Club.Value,Recorder.Value,..Source is {} source ? new[]{source.Value} : Array.Empty<Guid>()];
        var bytes=JsonSerializer.SerializeToUtf8Bytes(this);
        var id=new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
        return new HistoricalEvent(id,Day,Filed,FormattableString.Invariant(
            $"Opening register · {Kind} · {Day:yyyy-MM-dd} · active {Active} · inactive {Inactive} · cash {Cash:0.00}"),links)
            { RestrictedTo=[Group] };
    }

    public static CampaignOpening Take(WorldState world,OpeningKind kind,EventId? source=null)
    {
        var group=world.Organizations[world.SelectedOrganizationId!.Value];
        return new(kind,group.Id,group.ClubId,world.CurrentDate,group.LeaderId!.Value,
            group.Members.Values.Count(ActiveMember),group.Members.Values.Count(m=>m==MembershipStatus.InactiveMember),
            group.Cash,source);
    }
}

public sealed partial class WorldState
{
    public CampaignOpening? Opening { get; set; }
}
