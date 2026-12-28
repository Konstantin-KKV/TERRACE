namespace Terrace.Core;

public enum VisitOutcome { Shared, HostOnly, NoQuorum, MissedJourney }
public sealed record ArchiveFare(DateOnly On,Guid? Payment);

/// <summary>One annual invitation to the actual Novopolotsk story evening.
/// A paid seat cannot replace a local participant or earn a football passport stamp.</summary>
public sealed record ArchiveVisit(OrganizationId Room,CommunityEventId Night,DateOnly Invited,DateOnly Day,EventId Reply)
{
    public const string Account="Archive delegation", Invite="ReadingRoomInvitation", Decision="ReadingRoomAnswer",
        Report="ReadingRoomVisit";
    public const decimal TravelCost=60m;
    public const int Notice=10, Deadline=3, ShortNotice=7, ReturnWindow=548;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EventId? EarlierVisit {get;init;}

    public static bool CanRecall(ArchiveVisit? earlier,OrganizationId room,DateOnly today) =>
        earlier is {Result:VisitOutcome.Shared} && earlier.Room==room && earlier.Day.Year<today.Year &&
        today.DayNumber-earlier.Day.DayNumber is >=1 and <=ReturnWindow;
    public static OrganizationId Host=>ArchiveLetter.Home.Group;
    public static IReadOnlyList<CharacterId> Visitors=>[ArchiveLetter.Curator,ArchiveLetter.Printer];
    public ArchiveFare? Answer {get;init;}
    public VisitOutcome? Result {get;init;}
    public bool Window(DateOnly date)=>Math.Abs(date.DayNumber-Day.DayNumber)<=1;

    public FinancialTransaction Fare()=>new(Answer!.Payment!.Value,Answer.On,-TravelCost,Room.Value.ToString(),
        "Berlin to Novopolotsk",Account);

    public HistoricalEvent Paper(CommunityEvent meeting,string kind)
    {
        var day=Invited;
        var ids=new List<Guid>{Host.Value,Room.Value,Night.Value,Reply.Value,meeting.SchedulingHistoryId.Value};
        if (EarlierVisit is { } source) ids.Add(source.Value);
        var text="Invitation to the programme exchange";
        if(kind==Decision)
        {
            day=Answer!.On;
            text=Answer.Payment!=null ? "Two places paid for by the reading room" : "The reading room declined";
            if(Answer.Payment is {} payment) ids.Add(payment);
        }
        else if(kind==Report)
        {
            day=Day;
            ids.Add(meeting.Outcome!.HistoryId.Value);
            if(Answer?.Payment is {} bill) ids.Add(bill);
            text="Programme exchange · "+Result;
        }
        if(kind==Decision && Answer?.Payment!=null || kind==Report && Result==VisitOutcome.Shared)
            ids.AddRange(Visitors.Select(v=>v.Value));
        var key=FormattableString.Invariant($"terrace/reading-visit/1/{kind}/{Invited.DayNumber}/{Day.DayNumber}/{day.DayNumber}/{text}/{string.Join("/",ids)}");
        return new(new EventId(new Guid(CupPartners.Draw(key).AsSpan(0,16))),day,kind,text,ids)
            { RestrictedTo=[Host,Room],Provenance=DataProvenance.Simulated };
    }
}

public sealed partial class WorldState
{
    public List<ArchiveVisit> ArchiveVisits {get;}=[];

    public bool ReadingJourney(CharacterId member,DateOnly day)=>ArchiveVisits.Count!=0 &&
        ArchiveVisit.Visitors.Contains(member) && ArchiveVisits.Any(v=>v.Answer?.Payment!=null && v.Window(day));
}
