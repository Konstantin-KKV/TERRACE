using System.Globalization;

namespace Terrace.Core;

public enum PressCredit { Separate, Shared }
public enum ReadingResult { Pending, Exchanged, HomeMissed, GuestMissed, BothMissed }
public enum PressRhythm { FirstLetter, InTouch, Irregular, Dormant }

/// <summary>One named volunteer agrees to exchange material. Other people can help at
/// their own local meeting without agreeing to sign a joint masthead.</summary>
public sealed record EditionDesk(OrganizationId Group, CharacterId Editor, CommunityEventId Meeting,
    int Consulted, int SeparateOnly)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public AwayByline? Reservation {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PrintConcern? Concern {get;init;}
}

// A concern about speaking for people who missed a trip, regardless of why they
// stayed home. Only counts are filed. Old issues keep their original wording.
public sealed record AwayByline(EventId Matchday,int Readers)
{
    public static MatchdayOutcome? LastReturn(WorldState world,OrganizationId group,DateOnly day) =>
        world.MatchdayPlans.Where(p=>p.OrganizationId==group && p.Venue==MatchdayVenue.Away &&
                p.Cancellation==null && p.Outcome is { } o && day.DayNumber-o.ResolvedOn.DayNumber is >0 and <=180)
            .MaxBy(p=>p.Outcome!.ResolvedOn)?.Outcome;
}

public sealed record LetterOrigins(EventId Home,EventId Guest);

public sealed record TwinEdition(EditionDesk Home, EditionDesk Guest, DateOnly Booked, DateOnly On,
    PressCredit Credit, EventId Agreement, EventId? Previous, EventId? Receipt=null,
    ReadingResult Result=ReadingResult.Pending)
{
    public const string Opened="TwinEditionAgreed", Done="TwinEditionReported";
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public LetterOrigins? Origins {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Announced => Origins!=null && Result==ReadingResult.Exchanged && Credit==PressCredit.Shared;
    public static bool Recent(DateOnly source,DateOnly invitation) =>
        source<invitation && invitation.DayNumber-source.DayNumber<=365;
    public bool Connects(OrganizationId a,OrganizationId b) =>
        Home.Group==a && Guest.Group==b || Home.Group==b && Guest.Group==a;
    public static bool Signed(CommunityEvent meeting,EditionDesk desk) =>
        meeting.Outcome is {Result:CommunityEventResult.Completed} done && done.Participants.Contains(desk.Editor);

    public static ReadingResult Assess(CommunityEvent home,CommunityEvent guest,EditionDesk a,EditionDesk b) =>
        (Signed(home,a),Signed(guest,b)) switch
        {
            (true,true)=>ReadingResult.Exchanged, (true,false)=>ReadingResult.GuestMissed,
            (false,true)=>ReadingResult.HomeMissed, _=>ReadingResult.BothMissed
        };

    public HistoricalEvent Paper(CommunityEvent home,CommunityEvent guest,bool outcome)
    {
        List<Guid> refs=[Home.Group.Value,Guest.Group.Value,Home.Editor.Value,Guest.Editor.Value,
            home.Id.Value,guest.Id.Value];
        if(Previous is { } past) refs.Add(past.Value);
        if(Origins is { } source) refs.AddRange([source.Home.Value,source.Guest.Value]);
        if(outcome) refs.AddRange([Agreement.Value,home.Outcome!.HistoryId.Value,guest.Outcome!.HistoryId.Value]);
        else refs.AddRange([home.SchedulingHistoryId.Value,guest.SchedulingHistoryId.Value,
            home.TransactionId,guest.TransactionId]);
        string text=string.Create(CultureInfo.InvariantCulture,
            $"Two local readings · {On:yyyy-MM-dd} · {Credit} · separate credit requested {Home.SeparateOnly}/{Home.Consulted} and {Guest.SeparateOnly}/{Guest.Consulted}");
        foreach(var desk in new[]{Home,Guest})
            if(desk.Reservation is { } note)
            {
                refs.Add(note.Matchday.Value);
                text+=string.Create(CultureInfo.InvariantCulture,
                    $" · {(desk==Home ? "home" : "guest")} readers missing from last trip {note.Readers}");
            }
        foreach(var desk in new[]{Home,Guest})
            if(desk.Concern is { } view)
            {
                refs.Add(view.Display.Value);
                if (view.Neutrality is { } rule) refs.Add(rule.Value);
                text+=string.Create(CultureInfo.InvariantCulture,
                    $" · {(desk==Home ? "home" : "guest")} after appeal {view.Readers}, neutrality {view.Neutrality!=null}");
            }
        if(outcome) text+=" · "+Result;
        return new HistoricalEvent(outcome ? Receipt!.Value : Agreement, outcome ? On : Booked,
            outcome ? Done : Opened,text,refs){RestrictedTo=[Home.Group,Guest.Group]};
    }
}

public readonly record struct PressLink(int Exchanges,DateOnly? LastShared,PressRhythm Rhythm,
    DateOnly? Reopen,bool Pending,int Missed)
{
    public bool Friends => Exchanges>=2;
    public int Lead => Rhythm==PressRhythm.InTouch ? 3 : Rhythm==PressRhythm.Irregular ? 5 : 7;

    public static PressLink From(IEnumerable<TwinEdition> chain,DateOnly day)
    {
        int count=0,misses=0;
        DateOnly? last=null;
        TwinEdition? head=null;
        foreach(var issue in chain)
        {
            head=issue;
            if(issue.Result==ReadingResult.Exchanged){ count++; last=issue.On; misses=0; }
            else if(issue.Result!=ReadingResult.Pending) misses++;
        }
        int gap=last==null ? 0 : day.DayNumber-last.Value.DayNumber;
        var rhythm=last==null ? PressRhythm.FirstLetter :
            gap>=365 || misses>=2 ? PressRhythm.Dormant :
            gap>=180 || misses>0 ? PressRhythm.Irregular : PressRhythm.InTouch;
        int wait=head?.Result==ReadingResult.Exchanged ? 28 : 42;
        var reopen=head==null ? (DateOnly?)null :
            DateOnly.FromDayNumber(Math.Min(head.On.DayNumber+wait,DateOnly.MaxValue.DayNumber));
        return new(count,last,rhythm,reopen,head?.Result==ReadingResult.Pending,misses);
    }
}

public sealed partial class WorldState
{
    public List<TwinEdition> TwinEditions { get; } = new();
    public IEnumerable<TwinEdition> EditionsOf(OrganizationId a,OrganizationId b) =>
        TwinEditions.Where(i=>i.Connects(a,b));
}
