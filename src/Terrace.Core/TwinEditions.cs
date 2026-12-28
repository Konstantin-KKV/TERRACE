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

// A failed visit can bring an existing pair of editors back to the table.
// Their two local evenings are not a crossing, a refund or club clearance.
public sealed record CoastReply(EventId Missed,EventId Terms)
{
    public static CoastReply? Source(WorldState world,OrganizationId home,OrganizationId peer,
        DateOnly day,TwinEdition? last)
    {
        if(last is not {Result:ReadingResult.Exchanged} || last.Home.Group!=home || last.Guest.Group!=peer ||
            world.CoastAgreements.Count==0 || !world.IsHarbourPartner(peer)) return null;
        var visit=world.InternationalPrograms.Where(p=>p.OrganizerId==home && p.PartnerId==peer &&
            p.Kind==InternationalProgramKind.VisitAbroad && p.Outcome is {} r && r.On<day).MaxBy(p=>p.Outcome!.On);
        if(visit?.Outcome is not {Participants.Count:0} missed || missed.On<=last.On ||
            world.CoastOn(missed.On,missed.On) is not {} terms ||
            terms.Issued<=visit.AgreedOn || terms.Entry!=VisitorRule.Closed && terms.ClubAccord ||
            world.CoastProgramBlock(visit.AgreedOn,missed.On)!=null ||
            world.MatchdayPlans.Any(p=>p.OrganizationId==home && p.FixtureId==visit.FixtureId && p.Cancellation==null) ||
            world.TwinEditions.Any(i=>i.Reply?.Missed==missed.HistoryId)) return null;
        return new(missed.HistoryId,terms.Record);
    }
}

/// <summary>Local rival editors can open an exchange after an actual joint report
/// or successful mediation. The first reading carries separate credits. A returning
/// pair earns a joint title only through a delivered edition and mutual consent.</summary>
public sealed record ColumnLetter(EventId Record,FixtureId Fixture,EventId? Delivery)
{
    public static DateOnly Deadline(DateOnly since,bool returning) =>
        DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber,since.DayNumber+(returning ? 365 : 90)));

    public static ColumnLetter? Source(WorldState w,OrganizationId a,OrganizationId b,DateOnly day)
    {
        if (w.StandDebates.Count==0 || GateCollection.Contact(w,a,b)!=null) return null;
        var debate=w.StandDebates.FindLast(d=>d.Column is {Exchange:null} &&
            (d.Owner==a && d.Other==b || d.Owner==b && d.Other==a) && d.Latest().On<day);
        if (debate?.Latest() is not {Reply:StandReply.JointReport or StandReply.Reconciled} text) return null;
        var delivery=w.TwinEditions.FindLast(i=>i.Connects(a,b) && i.Column?.Record==text.Record &&
            i.Result==ReadingResult.Exchanged && i.On<day);
        if (day>Deadline(delivery?.On ?? text.On,delivery!=null)) return null;
        return new(text.Record,debate.Column!.Fixture,delivery?.Receipt);
    }

    public bool Author(WorldState w,OrganizationId group,CharacterId writer)
    {
        var file=w.StandDebates.Find(d=>d.Latest().Record==Record);
        return file!=null && (group==file.Owner || group==file.Other) && file.Latest().People.Contains(writer) &&
            StandDebate.Reporter(w,writer,w.Organizations[group].ClubId);
    }

    public bool Returning(WorldState w,EditionDesk home,EditionDesk guest) =>
        Delivery is { } record && w.TwinEditions.Exists(i=>i.Receipt==record &&
            (i.Home.Editor==home.Editor && i.Guest.Editor==guest.Editor ||
             i.Home.Editor==guest.Editor && i.Guest.Editor==home.Editor));
}

public sealed record LetterOrigins(EventId Home,EventId Guest);

public sealed record TwinEdition(EditionDesk Home, EditionDesk Guest, DateOnly Booked, DateOnly On,
    PressCredit Credit, EventId Agreement, EventId? Previous, EventId? Receipt=null,
    ReadingResult Result=ReadingResult.Pending)
{
    public const string Opened="TwinEditionAgreed", Done="TwinEditionReported";
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public LetterOrigins? Origins {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CoastReply? Reply {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ColumnLetter? Column {get;init;}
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
        if(Reply is {} noteSource) refs.AddRange([noteSource.Missed.Value,noteSource.Terms.Value]);
        if(Column is { } local)
        {
            refs.AddRange([local.Record.Value,local.Fixture.Value]);
            if (local.Delivery is { } letter) refs.Add(letter.Value);
        }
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
        if(Reply!=null) text+=" · Earlier reading after a missed crossing";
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
