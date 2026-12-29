using Terrace.Core;

namespace Terrace.Simulation;

// Include the four names in offer equality. A changed shift has to be reviewed again.
public sealed record FoodShift(CharacterId LocalLead,CharacterId Local,CharacterId VisitingLead,CharacterId Visitor)
{
    public CharacterId[] Crew() => [LocalLead,Local,VisitingLead,Visitor];
}

public sealed record DebateOffer(OrganizationId Owner, OrganizationId Other, EventId Meeting, EventId Previous,
    DateOnly Today, StandReply Reply, DateOnly? Due=null, FixtureId? Match=null, decimal Price=0m, FoodShift? Shift=null, RivalColumn? Column=null)
{
    public BylinePair? Editors { get; init; }
    public BylinePair? Replacement { get; init; }
    public CommunityEventId? ClashesWith { get; init; }
}

// An invitation to edit together concerns this byline only. It never
// disqualifies a participant from a match, mediation or a sporting entry.
public sealed record BylinePair(CharacterId Editor, CharacterId Guest, bool PublicDifference,
    bool WillSign, bool Alternate=false);

public sealed partial class CampaignSimulator
{
    private BylinePair Editors(CharacterId editor,CharacterId guest,bool alternate=false)
    {
        var local=CampaignView(editor);
        var visitor=CampaignView(guest);
        int? side=local.Statement()?.Direction;
        bool opposed=side is 1 or -1 && visitor.Statement()?.Direction==-side;
        bool Accepts(CharacterId author,CharacterId partner,CivicOpinion own)
        {
            var tie=TieOf(author,partner);
            if(tie is {Known:true,Trust:<0}) return false;
            return !opposed || !FirmConcern(own) ||
                tie is {Known:true,Trust:>=GovernancePolicy.RecommendationTrust};
        }
        // Only the two public statements and the joint answer leave this method.
        return new(editor,guest,opposed,Accepts(editor,guest,local) && Accepts(guest,editor,visitor),alternate);
    }

    private BylinePair? OtherEditors(StandDebate file,BylinePair first,FixtureId game)
    {
        IEnumerable<CharacterId> Present(OrganizationId group,CharacterId original)
        {
            var attendees=MatchdayPlanFor(group,game)?.Outcome?.Attendees;
            if(attendees==null) return [];
            var club=GetOrganization(group);
            return MatchdayRoster(club).Where(id=>id!=original && attendees.Contains(id) &&
                EligibleReporter(id,false,club.ClubId) && id!=_world.Career?.CharacterId &&
                !_world.OutOfStandDuty(group,id,_world.CurrentDate)).OrderBy(id=>id.Value);
        }
        var locals=Present(file.Owner,first.Editor);
        var guests=Present(file.Other,first.Guest).ToArray();
        // Keep both original representatives clear of the alternative.
        foreach(var host in locals)
            foreach(var visitor in guests)
                if(host!=visitor && Editors(host,visitor,true) is {WillSign:true} pair) return pair;
        return null;
    }

    private bool EligibleReporter(CharacterId id,bool community,ClubId? team=null) =>
        StandDebate.Reporter(_world,id,team) && GetCharacter(id).Age(_world.CurrentDate)>=18 &&
        (!community || GetCharacter(id).Skills.Contains(CharacterSkill.CommunityWork));

    private CharacterId[] DebateDelegates(OrganizationId group, bool community=false)
    {
        if (_world.IsDissolved(group)) return [];
        return MatchdayRoster(GetOrganization(group)).Where(id => EligibleReporter(id,community,GetOrganization(group).ClubId) &&
            !(_world.Career is {IsPersonalMode:true} career && career.CharacterId==id)).Take(2).ToArray();
    }

    private CharacterId[] Spokespeople(OrganizationId owner,OrganizationId other,bool community=false)
    {
        var hosts=DebateDelegates(owner,community);
        var guests=DebateDelegates(other,community);
        foreach (var host in hosts)
            foreach (var guest in guests)
                if (host!=guest) return [host,guest];
        return [];
    }

    // The original delegate must still represent the same side. Switching the UI
    // between personal and organization mode is not itself a calendar conflict.
    private bool DelegateAvailable(CharacterId person,OrganizationId group,DateOnly date,bool community,
        CommunityEventId? ownCup=null) =>
        !_world.IsDissolved(group) && EligibleReporter(person,community,GetOrganization(group).ClubId) &&
        MatchdayRoster(GetOrganization(group)).Contains(person) &&
        !(_world.Career is { } career && career.CharacterId==person && (career.CourtHours(date)>0 ||
            career.OtherSportDay(date) || career.AwayDays?.Any(d=>d.Day==date)==true)) &&
        !_world.CommunityEvents.Any(e=>e.OrganizationId==group && e.Id!=ownCup && e.EventDate==date);

    private bool CanSharePage(StandDebate d) =>
        !_world.IsDissolved(d.Owner) && !_world.IsDissolved(d.Other) &&
        OpenDispute(d.Other)==null && !LeadershipQuestionPending(d.Other) &&
        !_world.RelationshipFacts.Any(f=>f.Kind==RelationshipFactKind.Grievance && f.IsOpen &&
            (f.From==d.Owner && f.To==d.Other || f.From==d.Other && f.To==d.Owner)) &&
        !_world.OrganizationRelationships.Any(r=>r.From==d.Other && r.To==d.Owner && r.Trust<0);

    private bool CanSendSide(OrganizationId group,DateOnly date) =>
        !_world.CommunityEvents.Any(e=>e.OrganizationId==group && e.EventDate==date) &&
        !_world.StandDebates.Any(d=>(d.Owner==group || d.Other==group) &&
            d.Latest() is {Reply:StandReply.Sport or StandReply.Drive} cup && cup.Due==date);

    // These are two shifts at the depot, with one experienced volunteer on each side.
    // The guest supplies labour only. The meeting does not give either side a new mandate.
    private DebateOffer? FoodDrive(StandDebate file)
    {
        var owner=GetOrganization(file.Owner);
        var other=GetOrganization(file.Other);
        var template=CommunityEventCatalog.Find(CommunityEventKind.Charity);
        if (owner.Cash<template.Cost || _world.IsDissolved(other.Id)) return null;
        var day=_world.CurrentDate;
        CharacterId[] Pair(Organization side,DateOnly date,CharacterId[] taken) =>
            MatchdayRoster(side).Except(taken).Where(id=>DelegateAvailable(id,side.Id,date,false) &&
                !(_world.Career is {IsPersonalMode:true} career && career.CharacterId==id))
                .OrderByDescending(id=>GetCharacter(id).Skills.Contains(template.Skill)).Take(2).ToArray();
        for (int wait=template.LeadDays;wait<=CommunityEventCatalog.MaximumPlanningDays;wait++)
        {
            var date=day.AddDays(wait);
            if (!CanSendSide(owner.Id,date) || !CanSendSide(other.Id,date) ||
                CommunityCalendarReason(owner,template.Kind,date,template.LeadDays)!=null ||
                CommunityCalendarReason(other,template.Kind,date,template.LeadDays)!=null) continue;
            var a=Pair(owner,date,[]);
            if (a.Length<2 || !EligibleReporter(a[0],true)) continue;
            var b=Pair(other,date,a);
            if (b.Length<2 || !EligibleReporter(b[0],true)) continue;
            return new(owner.Id,other.Id,file.Meeting,file.Latest().Record,day,StandReply.Drive,
                date,null,template.Cost,new(a[0],a[1],b[0],b[1]));
        }
        return null;
    }

    public IReadOnlyList<DebateOffer> ProgrammeReplies(OrganizationId owner,OrganizationId other)
    {
        if (!IsPlayerControlled(owner)) return [];
        bool cross=RivalColumn.Pair(_world,owner,other);
        if (!cross && !StandDebate.Pair(_world,owner,other)) return [];
        var day=_world.CurrentDate;
        if (DateOnly.MaxValue.DayNumber-day.DayNumber<35) return [];
        var previous=_world.ProgrammeBetween(owner,other);
        if (previous?.Latest().Due==null)
        {
            if (previous?.Ruling is {Return:null} || previous?.Latest().On.Year==day.Year || _world.IsDissolved(other) ||
                Spokespeople(owner,other).Length!=2) return [];
            var source=_world.History.LastOrDefault(h=>day.DayNumber-h.Date.DayNumber is >=0 and <14 &&
                (previous==null || h.Date>previous.Latest().On) && StandDebate.MeetingProof(_world,h,owner,other));
            if (source==null) return [];
            var column=cross ? RivalColumn.Read(_world,owner,other,source.Date) : null;
            if (cross && column==null) return [];
            return [new(owner,other,source.Id,source.Id,day,StandReply.Invite,day.AddDays(7),Column:column)];
        }
        var latest=previous.Latest();
        if (previous.Owner!=owner || latest.Due<=day) return [];
        var replies=new List<DebateOffer>();
        void Add(StandReply reply,DateOnly? deadline=null,FixtureId? match=null,decimal amount=0) =>
            replies.Add(new(owner,other,previous.Meeting,latest.Record,day,reply,deadline,match,amount,Column:previous.Column));
        if (latest.Waiting())
        {
            if (latest.Reply==StandReply.Invite) Add(StandReply.Postpone,latest.Due!.Value.AddDays(7));
            if (latest.Reply!=StandReply.Postpone || latest.On<day)
            {
                Add(StandReply.Decline);
                Add(StandReply.Discuss);
                if (Spokespeople(owner,other,true).Length==2)
                    Add(StandReply.Mediate,day.AddDays(7));
                if (previous.Column is { } account)
                {
                    Add(StandReply.Accept,day.AddDays(3),account.Fixture);
                    if(CanSharePage(previous) && Spokespeople(owner,other) is [var host,var guest])
                    {
                        var pair=Editors(host,guest);
                        replies[^1]=replies[^1] with {Editors=pair,
                            Replacement=pair.WillSign ? null : OtherEditors(previous,pair,account.Fixture)};
                    }
                }
                else
                {
                    var home=_world.Fixtures.Where(f=>f.HomeClubId==DepotPlacement.Club &&
                        f.Result==null && f.Date>day && f.Date<=day.AddDays(35)).OrderBy(f=>f.Date).FirstOrDefault();
                    if (home!=null) Add(StandReply.Accept,home.Date,home.Id);
                    if (FoodDrive(previous) is { } drive) replies.Add(drive);
                }
                var group=GetOrganization(owner);
                var tournament=CommunityEventCatalog.Find(CommunityEventKind.Tournament);
                if (DebateDelegates(owner).Length==2 && group.Cash>=tournament.Cost && _world.CupHold(other)==null)
                    for (int wait=tournament.LeadDays;wait<=CommunityEventCatalog.MaximumPlanningDays;wait++)
                    {
                        var on=day.AddDays(wait);
                        if (!CanSendSide(other,on) || !CanSendSide(owner,on) ||
                            CommunityCalendarReason(group,tournament.Kind,on,tournament.LeadDays)!=null) continue;
                        Add(StandReply.Sport,on,null,tournament.Cost);
                        break;
                    }
            }
        }
        if (latest.Reply==StandReply.Mediate && latest.ReviewClash(_world, owner, day) is { } clash
            && latest.People is [var first, var second])
        {
            var nextWeek = clash.EventDate.AddDays(7);
            if (DelegateAvailable(first,owner,nextWeek,true) && DelegateAvailable(second,other,nextWeek,true))
                replies.Add(new DebateOffer(owner,other,previous.Meeting,latest.Record,day,
                    StandReply.MoveReview,nextWeek,Column:previous.Column) { ClashesWith=clash.Id });
        }
        if (latest.Reply is StandReply.Accept or StandReply.Postpone || latest.Reviewing()) Add(StandReply.Withdraw);
        return replies;
    }

    public StandDebate ReplyToProgramme(DebateOffer offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        var (owner,other)=(offer.Owner,offer.Other);
        if (!ProgrammeReplies(owner,other).Contains(offer))
            throw new InvalidOperationException("Recheck this meeting, the two sides and the reply date.");
        var file=offer.Reply==StandReply.Invite ? new StandDebate(owner,other,offer.Meeting,[]){Column=offer.Column} :
            _world.ProgrammeBetween(owner,other)!;
        bool mediation=offer.Reply==StandReply.Mediate;
        var people=offer.Reply==StandReply.MoveReview ? file.Latest().People.ToArray() : Spokespeople(owner,other,mediation);
        if (offer.Reply is StandReply.Accept or StandReply.Sport or StandReply.Discuss &&
            (!CanSharePage(file) || people.Length!=2))
            return AddDebateEntry(file,new(StandReply.Refused,offer.Today,default,people));
        if(offer.Reply==StandReply.Accept && offer.Editors is {WillSign:false})
        {
            if(offer.Replacement is not {WillSign:true} pair)
                return AddDebateEntry(file,new(StandReply.Refused,offer.Today,default,people));
            people=[pair.Editor,pair.Guest];
        }
        CommunityEventId? cup=null;
        if (offer.Reply is StandReply.Sport or StandReply.Drive)
        {
            var teams=offer.Shift?.Crew() ?? DebateDelegates(owner).Concat(DebateDelegates(other)).Distinct().ToArray();
            if (teams.Length!=4) return AddDebateEntry(file,new(StandReply.Refused,offer.Today,default,people));
            var kind=offer.Reply==StandReply.Drive ? CommunityEventKind.Charity : CommunityEventKind.Tournament;
            var scheduled=ScheduleCommunityEvent(owner,kind,CommunityEventScale.Local,
                offer.Due!.Value,null);
            cup=scheduled.Id;
            people=teams;
        }
        return AddDebateEntry(file,new(offer.Reply,offer.Today,default,people,offer.Due,offer.Match,cup)
            { NamedOnly=offer.Replacement!=null });
    }

    private StandDebate AddDebateEntry(StandDebate file, DebateEntry next)
    {
        var earlier=file.Entries.Count==0 ? file.Meeting : file.Latest().Record;
        var record=AddRestrictedHistory(next.RecordKind(),next.Caption(),[file.Owner,file.Other],next.References(file,earlier));
        var complete=file with {Entries=[..file.Entries,next with {Record=record.Id}]};
        if (file.Entries.Count==0) _world.StandDebates.Add(complete);
        else _world.StandDebates[_world.StandDebates.IndexOf(file)]=complete;
        var home=GetOrganization(file.Owner);
        var guest=GetOrganization(file.Other);
        foreach (var host in new[]{true,false})
        {
            var (trust,affinity,reliability)=next.Effect(host);
            if ((trust,affinity,reliability)!=default)
                ShiftOrganizationRelationship(host ? home : guest,host ? guest : home,trust,affinity,reliability,record.Id);
        }
        return complete;
    }

    // Only the four named volunteers can fill a booked place. A later departure,
    // a personal commitment or another group booking leaves that seat empty.
    private CharacterId[]? DebateEventRoster(CommunityEvent session)
    {
        if (session.Kind is not (CommunityEventKind.Tournament or CommunityEventKind.Charity)) return null;
        var file=_world.StandDebates.FirstOrDefault(d=>d.Latest().Cup==session.Id && d.Latest().Reply is StandReply.Sport or StandReply.Drive);
        if (file==null) return null;
        var players=file.Latest().People;
        return players.Where((person,i)=>DelegateAvailable(person,i<2 ? file.Owner : file.Other,
            session.EventDate,false,session.Id)).ToArray();
    }

    // A reply closes the editorial question. A paid and staffed public activity
    // provides the separate evidence for returning to this particular party.
    public DeskReturn? ReviewTrip(OrganizationId group)
    {
        if(!IsPlayerControlled(group) || _world.Opening is not {Kind:OpeningKind.Pause} start ||
            group!=start.Group || _world.CurrentDate>start.Day.AddDays(16) ||
            _world.PauseCase() is not {ReturnDesk:null} file || !DeskReturn.Closed(file.Latest().Reply) ||
            LeadershipQuestionPending(group) || _world.IsDissolved(group) ||
            GetOrganization(group) is not { LeaderId:{} signer } organization ||
            !MatchdayRoster(organization).Contains(start.Recorder)) return null;
        var reply=file.Latest();
        var job=_world.CommunityEvents.Where(e=>DeskReturn.Worked(e,start,reply,_world.CurrentDate) &&
            (e.Id==reply.Cup || e.ScheduledOn>reply.On ||
                _world.History.FindIndex(h=>h.Id==e.SchedulingHistoryId)>_world.History.FindIndex(h=>h.Id==reply.Record)))
            .OrderBy(e=>e.EventDate).ThenBy(e=>e.Id.Value).FirstOrDefault();
        if(job==null) return null;
        var away=_world.Fixtures.Single(f=>f.Kind==FootballFixtureKind.Club && f.Date==start.Day.AddDays(23) && f.AwayClubId==start.Club);
        if(MatchdayPlanFor(group,away.Id) is not {Cancellation:null,Outcome:null} paid) return null;
        return new(_world.CurrentDate,start.Paper().Id,reply.Record,job.Outcome!.HistoryId,
            paid.ConfirmationHistoryId,away.Id,signer,start.Recorder);
    }

    public HistoricalEvent FileTripReview(OrganizationId group,DeskReturn review)
    {
        if(review==null || review!=ReviewTrip(group)) throw new InvalidOperationException("Recheck this trip and the two records.");
        var file=_world.PauseCase()!;
        var paper=review.Paper(group);
        _world.StandDebates[_world.StandDebates.IndexOf(file)]=file with {ReturnDesk=review};
        _world.History.Add(paper);
        return paper;
    }

    private void CheckCupOverlap(StandDebate d)
    {
        if (DateOnly.MaxValue.DayNumber-_world.CurrentDate.DayNumber<28 ||
            CupRuling.Clash(_world,d) is not { } conflict) return;
        var hold=new CupRuling(_world.CurrentDate,conflict.Id,default);
        var note=AddRestrictedHistory(CupRuling.Issued,hold.Caption(),[d.Owner,d.Other],CupRuling.Sources(d,conflict.Id));
        _world.StandDebates[_world.StandDebates.IndexOf(d)]=d with {Ruling=hold with {Notice=note.Id}};
    }

    public CupEvidence? CupReview(OrganizationId guest, EventId notice)
    {
        if (!IsPlayerControlled(guest) || _world.CupHold(guest) is not {Ruling:{ } hold} d ||
            hold.Notice!=notice || _world.CurrentDate<hold.ReviewOn() || _world.IsDissolved(guest) ||
            _world.IsDissolved(d.Owner) || !CanSharePage(d) || OpenDispute(d.Owner)!=null ||
            LeadershipQuestionPending(d.Owner) ||
            _world.OrganizationRelationships.Any(r=>r.From==d.Owner && r.To==guest && r.Trust<0)) return null;
        var meeting=_world.History.FindLast(h=>h.Date>hold.On && StandDebate.MeetingProof(_world,h,guest,d.Owner));
        if (meeting==null) return null;
        var shift=_world.CommunityEvents.FindLast(e=>hold.Service(d,e,meeting.Date));
        return shift==null ? null : new(meeting.Id,shift.Id);
    }

    public CupReturn RequestCupReview(OrganizationId guest,EventId notice,CupEvidence proof)
    {
        if (proof==null || CupReview(guest,notice)!=proof)
            throw new InvalidOperationException("Recheck the cup notice, meeting and completed shift.");
        var file=_world.CupHold(guest)!;
        var decision=FinishCupHold(file,proof);
        // Restore only the host's one lost point of confidence in the guest.
        ShiftOrganizationRelationship(GetOrganization(file.Owner),GetOrganization(guest),0,0,1,decision.Record);
        return decision;
    }

    private CupReturn FinishCupHold(StandDebate d,CupEvidence? evidence)
    {
        var result=new CupReturn(_world.CurrentDate,default,evidence);
        var paper=AddRestrictedHistory(result.Kind(),result.Caption(),[d.Other,d.Owner],result.Sources(d));
        result=result with {Record=paper.Id};
        _world.StandDebates[_world.StandDebates.IndexOf(d)]=d with {Ruling=d.Ruling! with {Return=result}};
        return result;
    }

    private void SettleStandDebates(DateOnly day)
    {
        if (_world.StandDebates.Count==0) return;
        for (int i=0;i<_world.StandDebates.Count;i++)
        {
            var file=_world.StandDebates[i];
            if (file.Ruling is {Return:null} hold && day==hold.Ends()) FinishCupHold(file,null);
            var prior=file.Latest();
            if (prior.Due!=day) continue;
            StandReply result;
            CharacterId[] present=[];
            if (prior.Reply==StandReply.Accept)
                (result,present)=file.Reports(_world,prior.Match!.Value);
            else if (prior.Reviewing())
            {
                present=prior.People.Where((id,n)=>DelegateAvailable(id,n==0 ? file.Owner : file.Other,day,true)).ToArray();
                result=present.Length==2 ? StandReply.Reconciled : StandReply.NoMandate;
            }
            else if (prior.Reply is StandReply.Sport or StandReply.Drive)
            {
                var cup=_world.CommunityEvents.Single(e=>e.Id==prior.Cup).Outcome!;
                present=cup.Participants.ToArray();
                result=StandDebate.EventReply(prior.Reply,cup.Result);
            }
            else result=StandReply.Expired;
            var finished=AddDebateEntry(file,new(result,day,default,present,null,prior.Match,prior.Cup));
            if (result==StandReply.Played) CheckStandDuty(finished);
            if (result==StandReply.ShortSide) CheckCupOverlap(finished);
        }
    }
}
