using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

public enum OpeningKind { Lock, Drummers, NorthBank, Berlin, FirstSeason, Tidegate, Pause }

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

// The venue notice predates this fictional handover. The original recorder
// voluntarily steps back from one group trip. No blame or private diagnosis.
public sealed record DeskReturn(DateOnly Filed,EventId Opening,EventId Reply,EventId Service,EventId Booking,
    FixtureId Away,CharacterId Signer,CharacterId Returning)
{
    public const string Evidence="StandTripReviewed";

    public HistoricalEvent Paper(OrganizationId owner)
    {
        Guid[] links=[owner.Value,Opening.Value,Reply.Value,Service.Value,Booking.Value,Away.Value,Signer.Value,Returning.Value];
        var bytes=JsonSerializer.SerializeToUtf8Bytes(this);
        var id=new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
        return new HistoricalEvent(id,Filed,Evidence,"Group trip reviewed",links){RestrictedTo=[owner]};
    }

    public static bool Closed(StandReply step)=>step is StandReply.Decline or StandReply.Discuss or StandReply.Withdraw
        or StandReply.Reconciled or StandReply.Distributed or StandReply.JointReport or StandReply.SingleReport or StandReply.Played;

    public static bool Worked(CommunityEvent e,CampaignOpening start,DebateEntry response,DateOnly date)=>
        e.OrganizationId==start.Group && e.EventDate<=date && e.EventDate>=response.On &&
        (e.Id==response.Cup || e.ScheduledOn>=response.On) &&
        e.Outcome is {Result:CommunityEventResult.Completed} report && report.Participants.Contains(start.Recorder);
}

public sealed partial class WorldState
{
    public StandDebate? PauseCase()=>Opening is {Kind:OpeningKind.Pause,Source:{} source}
        ? StandDebates.Find(d=>d.Entries[0].Record==source) : null;

    public bool SitsOut(OrganizationId owner,Fixture fixture,CharacterId person)=>
        Opening is {Kind:OpeningKind.Pause} start && start.Group==owner && start.Recorder==person &&
        fixture.Date==start.Day.AddDays(23) && fixture.AwayClubId==start.Club &&
        fixture.Kind==FootballFixtureKind.Club && PauseCase()?.ReturnDesk==null;
}
