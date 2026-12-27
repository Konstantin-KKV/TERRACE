using Terrace.Core;

namespace Terrace.Simulation;

public sealed record LeavingOffer(LeavingContact Line,LeavingStance Stance,bool Call,bool Thanks,DateOnly Until);

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<LeavingOffer> FormerContacts()
    {
        var c=ActiveCareer();
        var day=_world.CurrentDate;
        var me=c.CharacterId;
        var exit=c.Commitments.LastOrDefault(m=>m.Kind==CareerCommitmentKind.Resign);
        if(exit==null || day.DayNumber-exit.On.DayNumber is <1 or >LeavingContact.Window ||
            c.Farewells?.Any(a=>a.Exit==exit.RecordId)==true) return [];
        var until=DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber,exit.On.DayNumber+LeavingContact.Window));
        var offers=new List<LeavingOffer>();
        foreach(var (line,close) in LeavingContact.Contacts(c,exit,day))
        {
            var id=line.Peer;
            var old=GetOrganization(line.Former);
            if(WorldState.IsCurrentMember(old.Members.GetValueOrDefault(me,MembershipStatus.FormerMember))) continue;
            var trust=TieOf(id,me);
            var wary=ContactAfterBreach(id) is {Stance:not ContactStance.Reconnected} ||
                trust is {Trust:<0} || TieOf(me,id) is {Trust:<0};
            var stance=wary?LeavingStance.NeedsRepair:close && trust is {Known:true,Trust:>0}
                ? LeavingStance.KeepInTouch : LeavingStance.Colleague;
            var available=!wary && !AtCityOuting(id,day) && !_world.SectionDuty(id,day) &&
                !_world.CourtDuty(id,day) && ItineraryAt(c,day)==null &&
                !c.Commitments.Any(m=>m.Counterpart==id && m.On==day) &&
                c.WitnessPages?.Any(w=>w.Reader==id && w.Day==day)!=true &&
                c.ContactRepairs?.Any(r=>r.Reader==id && r.Day==day)!=true &&
                !_world.PassportStamps.Any(s=>s.CharacterId==id && s.Date==day) &&
                !_world.CommunityEvents.Any(e=>e.EventDate==day && e.Outcome?.Participants.Contains(id)==true);
            var hours=available?PersonalFreeHours(day):0;
            var thanks=line.Declaration==null && line.Service!=null && !_world.IsDissolved(old.Id) &&
                VotingMembers(old).Contains(id) && LocalityOf(GetCharacter(id))==LocalityOf(GetCharacter(me));
            offers.Add(new(line,stance,stance==LeavingStance.KeepInTouch && hours>=1,thanks && hours>=2,until));
        }
        return offers.OrderBy(o=>o.Stance).ThenByDescending(o=>o.Thanks || o.Call).ToList();
    }

    public LeavingContact AnswerFormerContact(LeavingOffer offer,bool thankGroup)
    {
        if(offer==null || !FormerContacts().Contains(offer) || !(thankGroup?offer.Thanks:offer.Call))
            throw new InvalidOperationException("Recheck the former group, the speaker and the meeting window.");
        var c=ActiveCareer();
        var reply=offer.Line with {ThankGroup=thankGroup};
        (c.Farewells??=[]).Add(reply);
        _world.History.Add(reply.Entry(c));
        if(thankGroup) _world.History.Add(reply.Entry(c,true));
        ShiftPersonalTie(reply.Peer,c.CharacterId,trust:thankGroup?2:0,affinity:thankGroup?0:3,knownIfNew:false);
        return reply;
    }
}
