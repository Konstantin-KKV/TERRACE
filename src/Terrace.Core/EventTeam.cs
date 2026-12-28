using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

public enum CrewTask { Artwork, Camera, Dispatch, Table, Host, Accounts }
public enum TaskResult { Delivered, Absent, ShortCrew }
public sealed record CrewTerms(int Hours,decimal Materials,int Yield,CharacterSkill Skill);
public sealed record CrewJob(CharacterId Worker,CrewTask Task,DateOnly Accepted,Guid Materials,int Experience,
    int Missed,bool Skilled)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DivisionAppeal? Appeal { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SeasonSheet? Supplement { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EventId? CameraOnly { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public AidReturn? FollowUp { get; init; }

    public bool KeptByBoth(CommunityEvent meeting)=>CameraOnly!=null &&
        meeting.Team is {} team && team.Jobs.Any(j=>j.Worker==team.Lead && j.Task==CrewTask.Artwork) &&
        meeting.Outcome is {Result:CommunityEventResult.Completed} outcome &&
        outcome.Participants.Contains(Worker) && outcome.Participants.Contains(team.Lead);
    public decimal Cost()=>Terms(Task).Materials+(Appeal?.ExtraCost() ?? 0)+(Supplement?.Price() ?? 0);
    public const string Bought="EventTeamSupplies",Assigned="EventTeamBooked",Closed="EventTeamResult";
    public const int Limit=4;
    public static CrewTask[] Roles(CommunityEventKind kind)=>kind switch
    {
        CommunityEventKind.Culture=>[CrewTask.Artwork,CrewTask.Camera],
        CommunityEventKind.Charity=>[CrewTask.Dispatch,CrewTask.Table],
        CommunityEventKind.Tournament=>[CrewTask.Host,CrewTask.Accounts],
        _=>[]
    };

    public static CrewTerms Terms(CrewTask task)=>task switch
    {
        CrewTask.Artwork=>new(3,5,2,CharacterSkill.CulturalWork),
        CrewTask.Camera=>new(2,4,1,CharacterSkill.CulturalWork),
        CrewTask.Dispatch=>new(3,6,4,CharacterSkill.Logistics),
        CrewTask.Table=>new(2,3,2,CharacterSkill.CommunityWork),
        CrewTask.Host=>new(3,5,2,CharacterSkill.Strategy),
        CrewTask.Accounts=>new(2,2,1,CharacterSkill.Finance),
        _=>throw new ArgumentOutOfRangeException(nameof(task))
    };
    public int Output()=>Terms(Task).Yield+(Skilled || Experience>=2 ? 1 : 0)+(Appeal?.ExtraUnits() ?? 0)+(Supplement?.Stories() ?? 0);
    public TaskResult Status(IReadOnlyCollection<CharacterId> people,bool completed)=>
        !people.Contains(Worker) ? TaskResult.Absent : !completed ? TaskResult.ShortCrew : TaskResult.Delivered;

    public FinancialTransaction Invoice(OrganizationId owner)=>new(Materials,Accepted,-Cost(),
        owner.Value.ToString(),"Community supplies · "+Task,Bought);

    public HistoricalEvent Paper(CommunityEvent item,CharacterId lead,bool close)
    {
        var end=close ? item.Outcome ?? throw new InvalidOperationException("The team is still at work.") : null;
        Guid[] links=[item.OrganizationId.Value,item.Id.Value,lead.Value,Worker.Value,item.SchedulingHistoryId.Value,
            Materials,..end!=null ? new[]{end.HistoryId.Value} : Array.Empty<Guid>()];
        if(Appeal is {} request)
        {
            links=[..links,request.Decision.Value,request.PriorShift.Value,request.Club.Value];
            if(request.Second is {} second) links=[..links,second.Value];
            if(request.Third is {} third) links=[..links,third.Value];
        }
        if(Supplement is { } sheet) links=[..links,..sheet.Sources()];
        if(FollowUp is {} follow)
        {
            links=[..links,follow.Ballot.Value,follow.Evening.Value];
            if(close && follow.WorkedTogether(item,Worker))
                links=[..links,item.Team!.Jobs.Single(j=>j.Worker==lead).Materials];
        }
        if(CameraOnly is {} decision)
        {
            links=[..links,decision.Value];
            if(close && KeptByBoth(item)) links=[..links,item.Team!.Jobs.Single(j=>j.Worker==lead).Materials];
        }
        var day=end?.Date ?? Accepted;
        var kind=close ? Closed : Assigned;
        var state=end==null ? "Accepted" : Status(end.Participants,end.Result==CommunityEventResult.Completed).ToString();
        var body=JsonSerializer.SerializeToUtf8Bytes(new {kind,links,day,item.EventDate,state,Task,Accepted,Experience,Missed,Skilled,Total=end?.Impact});
        var id=new EventId(new Guid(SHA256.HashData(body).AsSpan(0,16)));
        return new HistoricalEvent(id,day,kind,FormattableString.Invariant(
            $"Event crew · {Task} · {state} · {item.EventDate:yyyy-MM-dd} · {Terms(Task).Hours} h"),links)
            { RestrictedTo=[item.OrganizationId] };
    }
}

// A named aid volunteer responds to the latest evening they witnessed.
// One subsequent shift settles that person's request, including a missed shift.
public sealed record AidReturn(EventId Ballot,EventId Evening,bool Split)
{
    public const int Days=56;
    public bool WorkedTogether(CommunityEvent meeting,CharacterId person)=>
        meeting.Team is { } team && team.Jobs.Any(j=>j.Worker==team.Lead) &&
        meeting.Outcome is {Result:CommunityEventResult.Completed} outcome &&
        outcome.Participants.Contains(person) && outcome.Participants.Contains(team.Lead);

    public static AidReturn? From(WorldState world,OrganizationId owner,CharacterId chair,CharacterId worker,
        DateOnly signed,DateOnly due)
    {
        if(chair==worker) return null;
        var last=world.CommunityEvents.Where(e=>e.OrganizationId==owner && e.Kind==CommunityEventKind.Culture &&
            e.EventDate<=signed && due.DayNumber-e.EventDate.DayNumber is >0 and <=Days &&
            e.Outcome is {Result:CommunityEventResult.Completed} done && done.Participants.Contains(worker) &&
            done.Participants.Contains(chair) && e.Team?.Recording is {Archive:not null,Aid:{} aid} vote &&
            vote.Chair==chair && aid.Includes(worker)).MaxBy(e=>e.EventDate);
        if(last?.Team?.Recording is not {} motion) return null;
        var split=motion.Both && motion.Result()==RecordingResult.Declined &&
            motion.Roll.Any(v=>v.Person==worker && v.Vote==RecordingVoice.KeepFunds);
        var agreement=!motion.Both && motion.Result()==RecordingResult.Carried &&
            motion.Roll.Any(v=>v.Person==worker && v.Vote==RecordingVoice.Support) &&
            motion.Delivered(last.Team,last.Outcome!.Participants)>0;
        return split || agreement ? new(motion.Paper(last,false).Id,last.Outcome!.HistoryId,split) : null;
    }
}

public sealed record FinishedShift(CommunityEvent Meeting,CrewJob Job,EventId Report)
{
    public DateOnly Day=>Meeting.EventDate;
    public EventId Project=>Meeting.Outcome!.HistoryId;
}

public sealed record EventTeam(CharacterId Lead,CrewJob[] Jobs)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public RecordingMotion? Recording { get; init; }

    // Private group attribution. A booking, a missed day or even attendance
    // at a cancelled event is not evidence that the worker produced anything.
    public static IEnumerable<FinishedShift> Credits(WorldState world,OrganizationId group,DateOnly through)
    {
        foreach(var meeting in world.CommunityEvents)
        {
            if(meeting.OrganizationId!=group || meeting.EventDate>through || meeting.Team is not {} team ||
                meeting.Outcome is not {Result:CommunityEventResult.Completed} outcome) continue;
            foreach(var job in team.Jobs)
                if(outcome.Participants.Contains(job.Worker))
                    yield return new(meeting,job,job.Paper(meeting,team.Lead,true).Id);
        }
    }

    // A project cannot avoid the weekly cap by signing a later job first.
    public static int Load(IEnumerable<(DateOnly Day,CrewJob Job)> jobs,DateOnly day, IEnumerable<DateOnly>? orders = null)
    {
        var near=jobs.Where(j=>Math.Abs(day.DayNumber-j.Day.DayNumber)<7).ToArray();
        var hours=orders?.Where(d=>Math.Abs(day.DayNumber-d.DayNumber)<7).ToArray();
        return Enumerable.Range(0,7).Max(i=>near.Where(j=>j.Day.DayNumber>=day.DayNumber-i &&
            j.Day.DayNumber<=day.DayNumber+6-i).Sum(j=>CrewJob.Terms(j.Job.Task).Hours) +
            (hours?.Count(d=>d.DayNumber>=day.DayNumber-i && d.DayNumber<=day.DayNumber+6-i) ?? 0));
    }

    public int Extra(IReadOnlyCollection<CharacterId> roster)=>
        Jobs.Where(job=>roster.Contains(job.Worker)).Sum(job=>job.Output());
    public IEnumerable<HistoricalEvent> Reports(CommunityEvent item)=>
        Jobs.Select(job=>job.Paper(item,Lead,true));
}
