using Terrace.Core;

namespace Terrace.Simulation;

public enum ContactStance { Busy, WaitingForReply, NeedsReunion, WillTalk, Rebuilding, Reconnected }
public sealed record ContactResponse(ContactStance Stance,ContactRepair Conversation,bool HasTime);

public sealed partial class CampaignSimulator
{
    public ContactResponse? ContactAfterBreach(CharacterId reader)
    {
        var person=ActiveCareer();
        if(person.LastBreach(reader) is not { } last) return null;
        var day=_world.CurrentDate;
        var source=PersonalCareer.BreachId(person,last);
        var done=person.ContactRepairs?.FindLast(r=>r.Breach==source);
        var me=person.CharacterId;
        var after=done?.Day ?? last.Missed!.Value;
        var mine=_world.PassportStamps.Where(s=>s.CharacterId==me && s.Date>after && s.Date<day)
            .Select(s=>s.FixtureId).ToHashSet();
        var shared=_world.PassportStamps.Where(s=>s.CharacterId==reader && mine.Contains(s.FixtureId))
            .OrderByDescending(s=>s.Date).ThenBy(s=>s.FixtureId.Value).FirstOrDefault();
        var choice=new ContactRepair(reader,source,day,shared?.FixtureId);
        ContactResponse Reply(ContactStance state) => new(state,choice,PersonalHoursBalance(day)>=ContactRepair.Hours);
        if(done!=null) return Reply(shared==null?ContactStance.Rebuilding:ContactStance.Reconnected);
        var repeated=person.LettersHome!.Count(l=>l.Request.Reader==reader && l.Missed!=null)>1;
        if(last.Sent==null && day.DayNumber-last.Request.Due.DayNumber<=7)
            return Reply(ContactStance.WaitingForReply);
        if(shared==null && (last.Sent==null || repeated || TieOf(reader,me) is not {Known:true,Trust:>0}))
            return Reply(ContactStance.NeedsReunion);
        if(day<=last.Sent || _world.PassportStamps.Any(s=>s.CharacterId==reader && s.Date==day) ||
           _world.CommunityEvents.Any(e=>e.Outcome is {Result:CommunityEventResult.Completed} o &&
                o.Date==day && o.Participants.Contains(reader)) ||
           person.Commitments.Any(c=>c.Counterpart==reader && c.On==day) ||
           person.ContactRepairs?.Any(c=>c.Day==day)==true) return Reply(ContactStance.Busy);
        return Reply(ContactStance.WillTalk);
    }

    public HistoricalEvent DiscussBrokenPromise(ContactRepair choice)
    {
        if(choice==null || ContactAfterBreach(choice.Reader) is not {Stance:ContactStance.WillTalk,HasTime:true} current ||
            choice!=current.Conversation) throw new InvalidOperationException("Recheck both schedules and the invitation.");
        var person=ActiveCareer();
        var note=choice.Entry(person);
        (person.ContactRepairs??=[]).Add(choice);
        _world.History.Add(note);
        ShiftPersonalTie(choice.Reader,person.CharacterId,choice.Reunion==null?2:3,1,true);
        return note;
    }
}
