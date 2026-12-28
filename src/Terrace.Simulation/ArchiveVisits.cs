using Terrace.Core;

namespace Terrace.Simulation;

public sealed record ReadingInvitation(OrganizationId Room,DateOnly Today,DateOnly On,decimal Cost,EventId Reply)
{
    public EventId? EarlierVisit {get;init;}
}
public enum VisitBlock { None, Closed, NoTime, Away, Cash }

public sealed partial class CampaignSimulator
{
    // A cultural visit has its own travel window. Permission for organized
    // match attendance is neither a prerequisite nor a result.
    private bool FreeToVisit(OrganizationId room,DateOnly day)
    {
        if(_world.OverseasRoom() is not {IsAffiliated:true} branch || branch.BranchOrganizationId!=room ||
           _world.IsDissolved(room) || _world.IsDissolved(ArchiveVisit.Host) ||
           !AtDesk(ArchiveLetter.Editor,ArchiveVisit.Host) ||
           ArchiveVisit.Visitors.Any(id=>!AtDesk(id,room) || LocalityOf(GetCharacter(id))!="Berlin" ||
               _world.Career?.CharacterId==id)) return false;
        for(int i=-1;i<=1;i++)
        {
            var date=day.AddDays(i);
            if(_world.FootballOn(ArchiveLetter.Club,date) ||
               _world.CommunityEvents.Any(e=>e.OrganizationId==room && e.EventDate==date) ||
               ArchiveVisit.Visitors.Any(id=>ResidentBusy(id,date) || _world.SectionDuty(id,date) ||
                   _world.CourtDuty(id,date) || _world.PassportStamps.Any(s=>s.CharacterId==id && s.Date==date) ||
                   _world.Career?.Commitments.Any(a=>a.On==date && (a.Counterpart==id || a.OpeningPair?.Peer==id))==true))
                return false;
        }
        return true;
    }

    public ReadingInvitation? InviteReaders() => InvitationWindow(null);

    // Prior work opens an earlier window. The full notice period and the decision
    // whether to pay for the journey remain available to the two separate desks.
    public ReadingInvitation? InviteReturningReaders()
    {
        if (_world.ArchiveVisits.LastOrDefault() is not { Result:VisitOutcome.Shared } last ||
            !ArchiveVisit.CanRecall(last,last.Room,_world.CurrentDate)) return null;
        var host = ArchiveVisit.Host;
        var room = last.Room;
        bool GoodStanding(OrganizationId a,OrganizationId b) =>
            _world.OrganizationRelationships.Any(r => r.From == a && r.To == b && r.Trust > 0 && r.Reliability > 0);
        if (!GoodStanding(host,room) || !GoodStanding(room,host) ||
            ArchiveVisit.Visitors.Any(id =>
                TieOf(id,ArchiveLetter.Editor) is not { Known:true, Trust:>0 } ||
                TieOf(ArchiveLetter.Editor,id) is not { Known:true, Trust:>0 })) return null;
        var night = _world.CommunityEvents.Single(e => e.Id == last.Night);
        return InvitationWindow(last.Paper(night,ArchiveVisit.Report).Id);
    }

    private ReadingInvitation? InvitationWindow(EventId? earlier)
    {
        var host=ArchiveVisit.Host;
        if(!IsPlayerControlled(host) || _world.ArchiveLetters is not [_,_,{Edition:LetterEdition.Reply} reply] ||
            _world.OverseasRoom() is not {IsAffiliated:true} branch ||
            _world.ArchiveVisits.Any(v=>v.Result==null || v.Day.Year>=_world.CurrentDate.Year)) return null;
        var room=branch.BranchOrganizationId;
        var first = earlier == null ? ArchiveVisit.Notice : ArchiveVisit.ShortNotice;
        var limit = earlier == null ? CommunityEventCatalog.MaximumPlanningDays : ArchiveVisit.Notice-1;
        for(var i=first;i<=limit &&
            _world.CurrentDate.DayNumber<DateOnly.MaxValue.DayNumber-i;i++)
        {
            var day=_world.CurrentDate.AddDays(i);
            if(CommunityCalendarReason(GetOrganization(host),CommunityEventKind.Culture,day,2)!=null ||
                !FreeToVisit(room,day)) continue;
            var quote=PreviewCommunityEvent(host,CommunityEventKind.Culture,CommunityEventScale.Local,day);
            return new(room,_world.CurrentDate,day,quote.Cost,
                reply.Paper(_world.CommunityEvents.Single(e=>e.Id==reply.Source)).Id) { EarlierVisit=earlier };
        }
        return null;
    }

    public ArchiveVisit BookReadingVisit(ReadingInvitation quote)
    {
        if (quote==null || (quote.EarlierVisit==null ? InviteReaders() : InviteReturningReaders())!=quote)
            throw new InvalidOperationException("Recheck the invitation.");
        var night=ScheduleCommunityEvent(ArchiveVisit.Host,CommunityEventKind.Culture,CommunityEventScale.Local,quote.On,null);
        var visit=new ArchiveVisit(quote.Room,night.Id,quote.Today,quote.On,quote.Reply)
            { EarlierVisit=quote.EarlierVisit };
        _world.ArchiveVisits.Add(visit);
        _world.History.Add(visit.Paper(night,ArchiveVisit.Invite));
        return visit;
    }

    public VisitBlock VisitAnswerBlock(ArchiveVisit visit,bool accept,bool concession=false)
    {
        if(visit==null || visit.Answer!=null || visit.Result!=null || !IsPlayerControlled(visit.Room) ||
            _world.ArchiveVisits.LastOrDefault()!=visit) return VisitBlock.Closed;
        if(visit.Day.DayNumber-_world.CurrentDate.DayNumber<ArchiveVisit.Deadline) return VisitBlock.NoTime;
        if(concession && (!accept || _world.ReadingConcession(visit,_world.CurrentDate)==null)) return VisitBlock.Closed;
        if(!accept) return VisitBlock.None;
        if(!FreeToVisit(visit.Room,visit.Day)) return VisitBlock.Away;
        var charge=concession ? ReadingConcessionProof.Cost : ArchiveVisit.TravelCost;
        return GetOrganization(visit.Room).Cash<charge ? VisitBlock.Cash : VisitBlock.None;
    }

    public ArchiveVisit AnswerReadingVisit(ArchiveVisit visit,bool accept,bool concession=false)
    {
        if(VisitAnswerBlock(visit,accept,concession)!=VisitBlock.None) throw new InvalidOperationException("Recheck the Berlin invitation.");
        var answer=visit with {Answer=new(_world.CurrentDate,accept?_world.NextDeterministicGuid():null)
            {Concession=concession ? _world.ReadingConcession(visit,_world.CurrentDate) : null}};
        if(accept)
        {
            var room=GetOrganization(visit.Room);
            _world.Transactions.Add(answer.Fare());
            _world.Organizations[room.Id]=room with {Cash=room.Cash-answer.PaidFare()};
        }
        _world.ArchiveVisits[^1]=answer;
        _world.History.Add(answer.Paper(_world.CommunityEvents.Single(e=>e.Id==visit.Night),ArchiveVisit.Decision));
        return answer;
    }

    private void ResolveReadingVisit(CommunityEvent night)
    {
        if(_world.ArchiveVisits.LastOrDefault() is not {Result:null} visit || visit.Night!=night.Id) return;
        var result=night.Outcome!.Result!=CommunityEventResult.Completed ? VisitOutcome.NoQuorum :
            visit.Answer?.Payment==null ? VisitOutcome.HostOnly :
            !night.Outcome.Participants.Contains(ArchiveLetter.Editor) || !FreeToVisit(visit.Room,night.EventDate)
                ? VisitOutcome.MissedJourney : VisitOutcome.Shared;
        var finished=visit with {Result=result};
        var paper=finished.Paper(night,ArchiveVisit.Report);
        _world.ArchiveVisits[^1]=finished;
        _world.History.Add(paper);
        if(result!=VisitOutcome.Shared) return;
        var host = GetOrganization(ArchiveVisit.Host);
        var guests = GetOrganization(visit.Room);
        ShiftOrganizationRelationship(host,guests,3,1,3,paper.Id);
        ShiftOrganizationRelationship(guests,host,3,2,2,paper.Id);
        foreach(var reader in ArchiveVisit.Visitors)
        {
            ShiftPersonalTie(reader,ArchiveLetter.Editor,4,2,true);
            ShiftPersonalTie(ArchiveLetter.Editor,reader,4,2,true);
        }
        AddMemories(ArchiveVisit.Visitors.Append(ArchiveLetter.Editor),paper,paper.Description,4,true);
    }
}
