using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

public enum SeasonPath { Readers, Road, Gate, Letters, End, Rotation, Personal }
public enum SeasonState { Proposed, Following, Paused, Ready, Filed, Left, Expired }
public sealed record SeasonNote(bool Personal,Guid Owner,SeasonPath Path,CareerAim Aim,EventId Anchor,
    ChapterAction Action,DateOnly Day,EventId? Previous,EventId[] Receipts)
{
    public const string Evidence="TwoSeasonLog";
    public HistoricalEvent Paper()
    {
        var id=new EventId(new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(this)).AsSpan(0,16)));
        Guid[] links=[Owner,Anchor.Value,..Previous is {} prior ? new[]{prior.Value} : Array.Empty<Guid>(),
            ..Receipts.Select(r=>r.Value)];
        return new HistoricalEvent(id,Day,Evidence,FormattableString.Invariant(
            $"Two seasons · {Path} · {Aim} · {Action} · {Day:yyyy-MM-dd}"),links)
            { RestrictedTo=Personal ? [] : [new OrganizationId(Owner)] };
    }
}

public sealed record SeasonProject(bool Personal,Guid Owner,SeasonPath Path,CareerAim Aim,EventId Anchor,
    EventId? Latest,DateOnly AsOf,DateOnly Start,DateOnly Deadline,SeasonState State,EventId[] Receipts,bool LostGate)
{
    public bool Permits(ChapterAction action)=>action switch
    {
        ChapterAction.Begin=>State==SeasonState.Proposed,
        ChapterAction.Leave=>State is SeasonState.Following or SeasonState.Paused or SeasonState.Ready or SeasonState.Expired,
        ChapterAction.Pause=>State==SeasonState.Following,
        ChapterAction.Resume=>State==SeasonState.Paused,
        ChapterAction.File=>State==SeasonState.Ready,
        _=>false
    };

    public SeasonNote Decide(ChapterAction action,DateOnly day)
    {
        if(AsOf!=day || !Permits(action)) throw new InvalidOperationException("Recheck this project.");
        return new(Personal,Owner,Path,Aim,Anchor,action,day,Latest,action==ChapterAction.File?Receipts:[]);
    }

    // Replay uses the position in the actual journal, even for several edits on
    // the same date. A pause suspends credit, never the league calendar.
    public static SeasonProject? Read(WorldState w,bool personal,DateOnly day,int before,
        IReadOnlyList<SeasonNote> entries,Dictionary<EventId,int>? positions=null)
    {
        if(w.Opening is not {} start || day.Year>=9998 || personal && w.Career==null) return null;
        var last=entries.LastOrDefault();
        var opening=entries.FirstOrDefault();
        var who=personal ? w.Career!.CharacterId.Value : start.Group.Value;
        var began=opening?.Day ?? day;
        var deadline=new DateOnly(LifeChapter.Season(began)+2,6,30);
        var path=personal ? SeasonPath.Personal : start.Kind switch
        {
            OpeningKind.Lock or OpeningKind.Pause=>SeasonPath.Readers,OpeningKind.Drummers=>SeasonPath.Road,
            OpeningKind.Berlin=>SeasonPath.Letters,OpeningKind.NorthBank=>SeasonPath.Gate,
            OpeningKind.FirstSeason=>SeasonPath.End,_=>SeasonPath.Rotation
        };
        // A later assembly cannot change the question we accepted. A late
        // starter can still collect accounts of the old stand after the vote.
        if(path==SeasonPath.Gate && (opening?.Path==SeasonPath.Readers ||
            opening==null && w.OldEnd?.Settlement is {} decided && (decided.On<day ||
                decided.On==day && (positions==null || positions.GetValueOrDefault(decided.Record)<before))))
            path=SeasonPath.Readers;
        var anchor=start.Paper().Id;
        var field=CareerAim.None;
        if(personal)
        {
            var selected=w.Career!.Aims?.LastOrDefault(a=>a.On<=day && (positions==null ||
                positions.TryGetValue(a.Record,out int n) && n<before));
            if(opening==null && (selected==null || !InterestSession.Related(selected.Aim))) return null;
            anchor=opening?.Anchor ?? selected!.Record;
            field=opening?.Aim ?? selected!.Aim;
        }
        var state=last?.Action switch
        {
            null=>SeasonState.Proposed,ChapterAction.File=>SeasonState.Filed,ChapterAction.Leave=>SeasonState.Left,
            ChapterAction.Pause=>SeasonState.Paused,_=>SeasonState.Following
        };
        bool lost=path==SeasonPath.Gate && w.OldEnd?.Settlement is {} closed && closed.On<=day &&
            closed.Review.Decision!=HeritageDecision.Protected;
        SeasonProject View(SeasonState stage,EventId[] receipts)=>new(personal,who,path,field,anchor,
            last?.Paper().Id,day,began,deadline,stage,receipts,lost);
        if(state==SeasonState.Filed) return View(state,last!.Receipts);
        if(state is SeasonState.Left or SeasonState.Proposed) return View(state,[]);
        if(positions==null)
        {
            positions=new Dictionary<EventId,int>();
            var firstNote=opening!.Paper().Id;
            for(int i=w.History.Count-1;i>=0;i--)
            {
                var id=w.History[i].Id;
                positions[id]=i;
                if(id==firstNote) break;
            }
        }
        var actions=entries.Select(e=>(At:positions[e.Paper().Id],e.Action)).ToArray();
        bool Counts(DateOnly on,EventId source)=>on>=began && on<=day && on<=deadline &&
            positions.TryGetValue(source,out int n) && n<before && n>actions[0].At &&
            actions.Last(a=>a.At<n).Action is ChapterAction.Begin or ChapterAction.Resume;
        var dates=new List<(DateOnly Day,EventId Id,Guid[] People)>();
        void Mark(DateOnly on,EventId source,params Guid[] people)
        {
            if(Counts(on,source)) dates.Add((on,source,people));
        }
        if(personal)
        {
            foreach(var s in w.Career!.InterestExamples().Where(s=>s.Aim==field))
                Mark(s.Day,s.Source,s.Subject);
        }
        else if(path==SeasonPath.Rotation)
        {
            foreach(var s in EventTeam.Credits(w,start.Group,day))
                Mark(s.Day,s.Report,s.Job.Worker.Value);
        }
        else if(path==SeasonPath.Gate)
        {
            if(w.OldEnd?.Settlement is {} vote)
            {
                Mark(vote.On,vote.Record);
                if(lost)
                {
                    foreach(var e in w.CommunityEvents.Where(e=>e.OrganizationId==start.Group && e.Kind==CommunityEventKind.Culture
                        && e.Outcome?.Result==CommunityEventResult.Completed && e.EventDate>vote.On))
                        Mark(e.EventDate,e.Outcome!.HistoryId);
                }
                else
                {
                    foreach(var p in w.MatchdayPlans.Where(p=>p.OrganizationId==start.Group && p.Venue==MatchdayVenue.Home &&
                        p.Outcome is {Attendance:>0} o && o.ResolvedOn>vote.On))
                        Mark(p.Outcome!.ResolvedOn,p.Outcome.HistoryId);
                }
            }
        }
        else if(path is SeasonPath.End or SeasonPath.Road)
        {
            // The amateur opening cannot always afford rail before the last
            // away fixture. A local reading can form the travelling party, but
            // can never take the place of next season's trip.
            if(path==SeasonPath.Road)
                foreach(var meeting in w.CommunityEvents.Where(e=>e.OrganizationId==start.Group &&
                    e.Kind==CommunityEventKind.Culture && LifeChapter.Season(e.EventDate)==LifeChapter.Season(began) &&
                    e.Outcome is { Result:CommunityEventResult.Completed, Participants.Count:>=2 }))
                    Mark(meeting.EventDate,meeting.Outcome!.HistoryId,meeting.Outcome.Participants.Select(a=>a.Value).ToArray());
            foreach(var p in w.MatchdayPlans.Where(p=>p.OrganizationId==start.Group && p.Outcome is {Attendance:>=2} &&
                p.Cost>0 && (path!=SeasonPath.Road || p.Venue==MatchdayVenue.Away)))
                Mark(p.Outcome!.ResolvedOn,p.Outcome.HistoryId,p.Outcome.Attendees.Select(a=>a.Value).ToArray());
        }
        else
        {
            foreach(var e in w.CommunityEvents.Where(e=>e.OrganizationId==start.Group && e.Kind==CommunityEventKind.Culture &&
                e.Outcome?.Result==CommunityEventResult.Completed))
                Mark(e.EventDate,e.Outcome!.HistoryId,e.Outcome.Participants.Select(a=>a.Value).ToArray());
        }
        var ordered=dates.OrderBy(e=>e.Day).ThenBy(e=>e.Id.Value).ToArray();
        var early=ordered.Where(e=>LifeChapter.Season(e.Day)==LifeChapter.Season(began) &&
            (path!=SeasonPath.Gate || e.Id==w.OldEnd?.Settlement?.Record)).ToArray();
        foreach(var b in ordered.Where(e=>LifeChapter.Season(e.Day)>LifeChapter.Season(began)))
        foreach(var a in early)
        {
            if(path==SeasonPath.Gate || (path is SeasonPath.Rotation or SeasonPath.Personal
                ? a.People[0]!=b.People[0] : a.People.Intersect(b.People).Any()))
                return View(SeasonState.Ready,[a.Id,b.Id]);
        }
        if(day>deadline || early.Length==0 && LifeChapter.Season(day)>LifeChapter.Season(began))
            state=SeasonState.Expired;
        return View(state,early.Length==0 ? [] : [early[0].Id]);
    }
}

public sealed partial class WorldState
{
    public List<SeasonNote> SeasonNotes { get; }=[];
}
