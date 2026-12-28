using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    // An effective club change can open a question. Once the group has
    // resolved it, the same notice cannot manufacture another mandate.
    public IEnumerable<HomeMandate> HomeQuestions(OrganizationId id,bool ownConsent=false)
    {
        if(!IsPlayerControlled(id) || _world.IsDissolved(id) || _world.CollectivePaused(id) ||
            OpenLeadershipDecision(id)!=null) yield break;
        var now=_world.CurrentDate;
        var group=GetOrganization(id);
        var last=_world.HomeMandates.LastOrDefault(m=>m.Owner==id);
        if(last!=null && now.DayNumber-last.On.DayNumber<7) yield break;
        var pause=_world.HomePause(id,now);
        if(pause==null && !_world.HomeGrievances(id,now,_=>true).Any()) yield break;
        var (deciders,required)=ConsentRule(Politics(group));
        if(deciders.Count==0 || required<1) yield break;
        HomeMandate Count(StandGround grounds,HomeTerm term,CommunityEventOutcome? gathering)
        {
            bool Agrees(CharacterId voter)
            {
                if(_world.Career is {} actor && actor.CharacterId==voter)
                    return ownConsent && !actor.IsRetired && (gathering==null || gathering.Participants.Contains(voter));
                var beliefs=new CivicProfile(_world,voter);
                var stance=beliefs.Opinion(CivicTopic.Boycotts).Weight??0;
                var independence=beliefs.Opinion(CivicTopic.SupporterIndependence).Weight??0;
                var principle=grounds.Cause switch
                {
                    StandCause.Ownership=>CivicTopic.PrivateOwnership,
                    StandCause.GroundMove=>CivicTopic.Traditionalism,
                    StandCause.TicketPrice=>CivicTopic.Commercialization,
                    _=>CivicTopic.InstitutionalTrust
                };
                int objection=(beliefs.Opinion(principle).Weight??0)*(principle==CivicTopic.Traditionalism?1:-1);
                int support=stance+independence+objection/2;
                if(gathering==null)
                    return support>=(term==HomeTerm.SixWeeks?20:35);
                // Only those who actually took part in the hearing can vouch
                // for resumption. A change of rule alone does not end a vote.
                if(!gathering.Participants.Contains(voter)) return false;
                var changed=grounds.Cause is StandCause.Admission or StandCause.Federation &&
                    !_world.HomeGrievances(id,now,_=>true).Any(g=>g.Cause==grounds.Cause);
                return support<(changed?90:55);
            }
            var roll=deciders.OrderBy(s=>s.Id.Value).Select(s=>new GuestVote(s.Id,s.Weight,Agrees(s.Id))).ToArray();
            return new(id,group.ClubId,now,grounds,term,group.Governance,roll,last?.Paper().Id,gathering?.HistoryId);
        }

        if(pause==null)
        {
            foreach(var grounds in _world.HomeGrievances(id,now,_=>true)
                .Where(g=>!_world.HomeMandates.Any(m=>m.Owner==id && m.Grounds==g && m.Passed()))
                .GroupBy(g=>g.Cause).Select(g=>g.MaxBy(s=>s.Since)!).OrderByDescending(s=>s.Since))
            {
                yield return Count(grounds,HomeTerm.SixWeeks,null);
                yield return Count(grounds,HomeTerm.UntilReview,null);
            }
        }
        else if(now.DayNumber-pause.On.DayNumber>=HomeMandate.ReviewDays &&
            group.LeaderId!=null && group.LeadershipConfidence>=40)
        {
            var meeting=_world.CommunityEvents.Where(e=>e.OrganizationId==id && e.Kind==CommunityEventKind.Culture &&
                e.Cost>0 && e.EventDate>pause.On && now.DayNumber-e.EventDate.DayNumber is >0 and <=42 &&
                e.Outcome is {Result:CommunityEventResult.Completed,Participants.Count:>=2} result &&
                !_world.HomeMandates.Any(m=>m.Hearing==result.HistoryId))
                .MaxBy(e=>e.EventDate);
            if(meeting!=null) yield return Count(pause.Grounds,HomeTerm.Reopen,meeting.Outcome);
        }
    }

    // The ending of a collective pause is not permission to put every
    // former volunteer on the next crew sheet. The original decision and
    // the invitation are both required. Individual tickets stay separate.
    private (HomeMandate Vote, HashSet<CharacterId> Waiting, HashSet<CharacterId> Hosts,
        HashSet<CharacterId> Returned)? HomeContacts(Organization group,DateOnly day)
    {
        if(_world.HomeMandates.Count==0) return null;
        var last=_world.HomeMandates.LastOrDefault(v=>v.Owner==group.Id && v.On<=day && v.Passed());
        if(last is not {Term:HomeTerm.Reopen}) return null;
        var initial=_world.HomeMandates.Last(v=>v.Owner==group.Id && v.On<last.On && v.Passed());
        var crew=MatchdayRoster(group).ToHashSet();
        var yes=last.Ballot.Where(b=>b.Supports).Select(b=>b.Person).ToHashSet();
        var reluctant=initial.Ballot.Where(b=>b.Supports && crew.Contains(b.Person) && !yes.Contains(b.Person)
            && b.Person!=_world.Career?.CharacterId).Select(b=>b.Person).ToHashSet();
        if(reluctant.Count==0) return null;
        // A later actual home appearance is conclusive. Membership or a
        // paid order without attendance cannot anchor a new introduction.
        var seen=_world.MatchdayPlans.Where(p=>p.OrganizationId==group.Id && p.Venue==MatchdayVenue.Home &&
            p.Outcome is {} r && r.ResolvedOn>last.On && r.ResolvedOn<day)
            .SelectMany(p=>p.Outcome!.Attendees).ToHashSet();
        var hosts=yes.Concat(seen).Where(p=>crew.Contains(p) && _world.TakesGroupPlace(group.Id,p)).ToHashSet();
        var nights=_world.CommunityEvents.Where(e=>e.OrganizationId==group.Id && e.Kind==CommunityEventKind.Culture &&
            e.EventDate>last.On && e.EventDate<day && e.Cost>0 &&
            e.Outcome is {Result:CommunityEventResult.Completed}).ToArray();
        bool WillReturn(CharacterId member)
        {
            if(seen.Contains(member)) return true;
            foreach(var pair in nights.Where(e=>e.Outcome!.Participants.Contains(member))
                .SelectMany(e=>e.Outcome!.Participants.Where(p=>p!=member && hosts.Contains(p)).Select(p=>(p,e.EventDate)))
                .GroupBy(x=>x.p))
            {
                var tie=TieOf(member,pair.Key);
                if(tie is {Known:true,Trust:<0}) continue;
                if(tie is {Known:true,Trust:>=GovernancePolicy.RecommendationTrust} ||
                    pair.Select(x=>x.EventDate).Distinct().Take(2).Count()==2) return true;
            }
            return false;
        }
        var returned=reluctant.Where(WillReturn).ToHashSet();
        reluctant.ExceptWith(returned);
        return (last,reluctant,hosts,returned);
    }

    private IReadOnlyList<CharacterId> WillingParty(Organization group,Fixture game)
    {
        var crew=MatchdayRoster(group);
        if(_world.HomeMandates.Count==0 || game.Kind!=FootballFixtureKind.Club || game.HomeClubId!=group.ClubId ||
            HomeContacts(group,game.Date) is not {} status || status.Waiting.Count==0) return crew;
        // An existing order predating the initial vote remains vested.
        var first=_world.HomeMandates.Last(v=>v.Owner==group.Id && v.On<status.Vote.On && v.Passed());
        if(_world.MatchdayPlans.Any(p=>p.OrganizationId==group.Id && p.FixtureId==game.Id && p.ConfirmedOn<=first.On)
            || _world.Choreographies.Any(c=>c.FixtureId==game.Id && c.ConfirmedOn<=first.On &&
                (c.OrganizationId==group.Id || c.Partner?.OrganizationId==group.Id))) return crew;
        return crew.Where(p=>!status.Waiting.Contains(p)).ToArray();
    }

    public sealed record HomeFollowUp(EventId Record,int Waiting,int Ready,DateOnly? Booked,EveningDraft? Offer);
    public HomeFollowUp? HomeInvitation(OrganizationId id)
    {
        if(!IsPlayerControlled(id) || _world.IsDissolved(id) || _world.CurrentDate==DateOnly.MaxValue ||
            HomeContacts(GetOrganization(id),_world.CurrentDate.AddDays(1)) is not {} desk) return null;
        var pending=_world.CommunityEvents.FirstOrDefault(e=>e.OrganizationId==id && e.Kind==CommunityEventKind.Culture && e.Outcome==null);
        EveningDraft? offer=null;
        if(desk.Waiting.Count>0 && pending==null && desk.Hosts.Count>0 && NextStoryEvening(id) is {} draft)
        {
            var invited=CommunityVenueRoster(GetOrganization(id),CommunityEventKind.Culture,draft.Preview.Date,
                draft.Scale,_world.CurrentDate,out _).Roster;
            if(invited.Any(person=>desk.Waiting.Contains(person) && invited.Any(p=>desk.Hosts.Contains(p) &&
                p!=person && TieOf(person,p) is not {Known:true,Trust:<0}))) offer=draft;
        }
        return new(desk.Vote.Paper().Id,desk.Waiting.Count,desk.Returned.Count,pending?.EventDate,offer);
    }

    public void InviteAfterMandate(EveningDraft offer)
    {
        if(HomeInvitation(offer.Owner)?.Offer is not {} current || current.Preview.Date!=offer.Preview.Date ||
            current.Preview.Cost!=offer.Preview.Cost || current.Funding.FundId!=offer.Funding.FundId ||
            current.Scale!=offer.Scale)
            throw new InvalidOperationException("The readers, date or funds changed.");
        ScheduleCommunityEvent(current.Owner,CommunityEventKind.Culture,current.Scale,current.Preview.Date,current.Funding.FundId);
    }
    public bool HasHomeVote(HomeMandate v)=>_world.Career is {IsRetired:false,IsPersonalMode:false} actor &&
        v.Ballot.Any(b=>b.Person==actor.CharacterId) && (v.Hearing is not {} hearing ||
            _world.CommunityEvents.Any(e=>e.Outcome is {} show && show.HistoryId==hearing &&
                show.Participants.Contains(actor.CharacterId)));

    public HomeMandate DecideHomeMandate(HomeMandate choice,bool ownConsent=false)
    {
        var count=HomeQuestions(choice.Owner,ownConsent).FirstOrDefault(m=>m.Grounds==choice.Grounds && m.Term==choice.Term);
        if(count==null || count.Paper().Id!=choice.Paper().Id)
            throw new InvalidOperationException("The club notice, hearing or voter roll has changed.");
        _world.HomeMandates.Add(count);
        _world.History.Add(count.Paper());
        return count;
    }
}
