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
