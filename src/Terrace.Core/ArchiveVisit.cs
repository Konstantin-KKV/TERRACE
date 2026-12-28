namespace Terrace.Core;

public enum VisitOutcome { Shared, HostOnly, NoQuorum, MissedJourney }
public sealed record ArchiveFare(DateOnly On,Guid? Payment)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ReadingConcessionProof? Concession {get;init;}
}

// Fictional cultural transport tariff. The two returning readers must have
// held a paid local evening together within 90 days of the exchange. A
// winter application is assessed against the last complete calendar year.
public sealed record ReadingConcessionProof(EventId Exchange,EventId Local)
{
    public const decimal Cost=30m;
    public const int Notice=6;
    public const int FollowUpDays=90;
    public static DateOnly Closes(int year)=>new(year,6,30);

    public static DateOnly Until(ArchiveVisit visit)=>Until(visit.Invited.Year,visit.Day);

    public static DateOnly Until(int year,DateOnly day)
    {
        var latest=day.AddDays(-Notice);
        var closes=Closes(year);
        return latest<closes ? latest : closes;
    }
}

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

    public decimal PaidFare()=>Answer?.Payment==null ? 0m :
        Answer.Concession==null ? TravelCost : ReadingConcessionProof.Cost;

    public FinancialTransaction Fare()=>new(Answer!.Payment!.Value,Answer.On,-PaidFare(),Room.Value.ToString(),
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
        if(kind!=Invite && Answer?.Concession is {} discount)
        {
            ids.Add(discount.Exchange.Value);
            ids.Add(discount.Local.Value);
            text+=" · reading room seasonal rate";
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

    // Match receipt dates against the application, never against today's roster.
    // The same lookup runs during restore before the new visit is inserted.
    public ReadingConcessionProof? ReadingSeason(OrganizationId room,DateOnly date)
    {
        if (date>ReadingConcessionProof.Closes(date.Year)) return null;
        var earlier=ArchiveVisits.FindLast(v=>v.Room==room && v.Day.Year==date.Year-1);
        if(earlier is not {Result:VisitOutcome.Shared}) return null;
        var local=CommunityEvents.FirstOrDefault(e=>e.OrganizationId==room &&
            e.Kind==CommunityEventKind.Culture && e.Scale==CommunityEventScale.Local && e.Locality=="Berlin" &&
            e.Cost>0 && e.FundId==null && e.ScheduledOn>earlier.Day && e.EventDate.Year==earlier.Day.Year &&
            e.EventDate.DayNumber-earlier.Day.DayNumber is >1 and <=ReadingConcessionProof.FollowUpDays &&
            e.Outcome is {Result:CommunityEventResult.Completed} held && held.Date==e.EventDate &&
            ArchiveVisit.Visitors.All(id=>held.Participants.Contains(id)) &&
            Transactions.Any(t=>t.Id==e.TransactionId && t.Date==e.ScheduledOn && t.Amount==-e.Cost &&
                t.Source==room.Value.ToString() && t.Category=="Community event" && t.Destination==e.Name));
        if(local?.Outcome==null) return null;
        var night=CommunityEvents.Single(e=>e.Id==earlier.Night);
        return new(earlier.Paper(night,ArchiveVisit.Report).Id,local.Outcome.HistoryId);
    }

    public ReadingConcessionProof? ReadingConcession(ArchiveVisit visit,DateOnly date) =>
        visit.EarlierVisit==null && date>=visit.Invited && date<=ReadingConcessionProof.Until(visit)
            ? ReadingSeason(visit.Room,date) : null;

    public bool ReadingJourney(CharacterId member,DateOnly day)=>ArchiveVisits.Count!=0 &&
        ArchiveVisit.Visitors.Contains(member) && ArchiveVisits.Any(v=>v.Answer?.Payment!=null && v.Window(day));
}
