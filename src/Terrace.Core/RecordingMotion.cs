using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

public enum RecordingRule { Circle, Members, Council, Trust }
public enum RecordingVoice { Away, KeepFunds, Support }
public enum RecordingResult { NoQuorum, Declined, Carried }
public sealed record RecordingVoter(CharacterId Person,RecordingVoice Vote);

/// <summary>One binding supplies motion for a real stand story evening.
/// The record freezes the electorate. A later change of chair cannot recast a ballot.</summary>
public sealed record RecordingMotion(RecordingRule Rule,CharacterId Chair,CharacterId Delegate,
    DateOnly On,bool Both,RecordingVoter[] Roll,EventId? Seat,Guid? Payment)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CrewProposal? Archive { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CrewProposal? Aid { get; init; }
    public const string Order="StoryRecordingSupplies", Minutes="StoryRecordingBallot", Closed="StoryRecordingResult";
    public int Quorum()=> Rule switch
    {
        RecordingRule.Circle=>Roll.Length,
        RecordingRule.Council=>(2*Roll.Length+2)/3,
        _=>Roll.Length/2+1
    };
    public int Present()=>Roll.Count(v=>v.Vote!=RecordingVoice.Away);
    public int Yes()=>Roll.Count(v=>v.Vote==RecordingVoice.Support);
    public RecordingResult Result()
    {
        if(Present()<Quorum() || !Roll.Any(v=>v.Person==Delegate && v.Vote!=RecordingVoice.Away))
            return RecordingResult.NoQuorum;
        return Yes()>=Quorum() && (Rule!=RecordingRule.Trust || Roll.Any(v=>v.Person==Delegate && v.Vote==RecordingVoice.Support))
            ? RecordingResult.Carried : RecordingResult.Declined;
    }

    public int Stories()=>Both ? 2 : 1;
    public decimal Cost()=>Both ? 15m : 8m;
    public int Delivered(EventTeam team,IReadOnlyCollection<CharacterId> present)=>
        Payment!=null && team.Jobs.All(j=>present.Contains(j.Worker)) ? Stories() : 0;
    public FinancialTransaction Invoice(OrganizationId group)=>new(Payment!.Value,On,-Cost(),
        group.Value.ToString(),"Stand interviews",Order);

    public HistoricalEvent Paper(CommunityEvent meeting,bool closing)
    {
        var team=meeting.Team!;
        var report=closing ? meeting.Outcome! : null;
        Guid[] links=[meeting.OrganizationId.Value,meeting.Id.Value,meeting.SchedulingHistoryId.Value,
            team.Jobs[0].Materials,team.Jobs[1].Materials,Chair.Value,Delegate.Value,
            ..Seat.HasValue ? new[]{Seat.Value.Value} : Array.Empty<Guid>(),
            ..Payment.HasValue ? new[]{Payment.Value} : Array.Empty<Guid>(),
            ..report==null ? Array.Empty<Guid>() : new[]{report.HistoryId.Value}];
        foreach(var pair in new[]{Archive,Aid})
            if(pair!=null) links=[..links,pair.First.Value,pair.Second.Value,pair.Earlier.Value,pair.Later.Value];
        var total=report?.Result==CommunityEventResult.Completed ? Delivered(team,report.Participants) : 0;
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new {links,Motion=this,closing,total,impact=report?.Impact});
        var id=new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
        var text=closing ? $"Stand interviews · {total} recorded" :
            $"Stand interviews · {Rule} · {Present()}/{Roll.Length} · {Yes()} for · {Result()}";
        return new HistoricalEvent(id,report?.Date ?? On,closing?Closed:Minutes,text,links)
            { RestrictedTo=[meeting.OrganizationId] };
    }
}
