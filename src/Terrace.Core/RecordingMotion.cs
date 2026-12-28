using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

// A pair of local records can support a reading alongside a single new
// interview. Only a willing witness at both earlier meetings can read it.
public enum ReadingSubject { Food, Heritage, Art, Stewardship, Sport }
public sealed record GroupReading(ReadingSubject Subject,CharacterId Witness,EventId Earlier,EventId Later)
{
    public const decimal Supplies=3m;

    public static IEnumerable<GroupReading> Options(WorldState world,OrganizationId owner,
        DateOnly signed,IEnumerable<CharacterId> speakers)
    {
        var year=world.CommunityEvents.Where(e=>e.OrganizationId==owner && e.EventDate<=signed &&
            signed.DayNumber-e.EventDate.DayNumber<365 && e.Outcome!=null)
            .OrderByDescending(e=>e.EventDate).ThenBy(e=>e.Id.Value).ToArray();
        if(year.Length<2) yield break;
        foreach(var person in speakers.Distinct().OrderBy(p=>p.Value))
        {
            var present=year.Where(e=>e.Outcome is {Result:CommunityEventResult.Completed} report &&
                report.Participants.Contains(person)).ToArray();
            if(present.Length<2) continue;
            bool Assigned(CommunityEvent e)=>e.Team?.Jobs.Any(j=>j.Worker==person)==true;
            bool Art(CommunityEvent e)=>e.Kind==CommunityEventKind.Culture && Assigned(e);
            bool Kept(CommunityEvent e)=>Assigned(e) && e.Team!.Jobs.All(j=>e.Outcome!.Participants.Contains(j.Worker));
            var missed=year.FirstOrDefault(e=>Assigned(e) &&
                (e.Outcome!.Result!=CommunityEventResult.Completed || !Kept(e)));
            foreach(var topic in Enum.GetValues<ReadingSubject>())
            {
                bool Evidence(CommunityEvent item)=>topic switch
                {
                    ReadingSubject.Food=>item.Kind==CommunityEventKind.Charity,
                    ReadingSubject.Sport=>item.Kind==CommunityEventKind.Tournament,
                    ReadingSubject.Heritage=>item.Kind==CommunityEventKind.Culture,
                    ReadingSubject.Art=>Art(item),
                    ReadingSubject.Stewardship=>Kept(item) && (missed==null || item.EventDate>missed.EventDate),
                    _=>false
                };
                var later=present.FirstOrDefault(Evidence);
                if(later==null || topic==ReadingSubject.Heritage &&
                    later.Outcome is {TraditionHistoryId:null,Lineage:null}) continue;
                var earlier=present.FirstOrDefault(e=>later.EventDate.DayNumber-e.EventDate.DayNumber>=7 && Evidence(e) &&
                    (topic!=ReadingSubject.Stewardship || e.Kind!=later.Kind));
                if(earlier!=null)
                    yield return new(topic,person,earlier.Outcome!.HistoryId,later.Outcome!.HistoryId);
            }
        }
    }
}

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
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public GroupReading? Reading { get; init; }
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
    public decimal Cost()=>Both ? 15m : 8m+(Reading==null ? 0m : GroupReading.Supplies);
    public bool ReadAloud(EventTeam team,IReadOnlyCollection<CharacterId> present)=>
        Reading is {} piece && present.Contains(piece.Witness) && Delivered(team,present)>0;
    public int AddedStories(EventTeam team,IReadOnlyCollection<CharacterId> present)=>
        Delivered(team,present)+(ReadAloud(team,present) ? 1 : 0);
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
        if(Reading is {} piece) links=[..links,piece.Earlier.Value,piece.Later.Value,piece.Witness.Value];
        var total=report?.Result==CommunityEventResult.Completed ? Delivered(team,report.Participants) : 0;
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new {links,Motion=this,closing,total,impact=report?.Impact});
        var id=new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0,16)));
        var text=closing ? $"Stand interviews · {total} recorded" :
            $"Stand interviews · {Rule} · {Present()}/{Roll.Length} · {Yes()} for · {Result()}";
        return new HistoricalEvent(id,report?.Date ?? On,closing?Closed:Minutes,text,links)
            { RestrictedTo=[meeting.OrganizationId] };
    }
}
