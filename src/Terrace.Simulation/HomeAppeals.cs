using Terrace.Core;

namespace Terrace.Simulation;

public sealed record HomePriceMotion(OrganizationId Group,FixtureId Game,Guid Booking,DateOnly On,
    int Reduction,decimal Standard,decimal Proposed,EventId? Reference)
{
    public bool? InstructedSupport {get;init;}
    public PricePartnership? Partnership { get; init; }
}

public sealed partial class CampaignSimulator
{
    public HomePriceMotion? HomePriceBallot(OrganizationId owner,FixtureId id,int reduction)
    {
        if(reduction is not (2 or 6) || !IsPlayerControlled(owner) || _world.PriceOrder(id)!=null ||
           MatchdayPlanFor(owner,id) is not {Venue:MatchdayVenue.Home,OptionId:MatchdayPlanCatalog.HomeBanner,
              Outcome:null,Cost:>0} paid) return null;
        var game=GetFixture(id);
        var now=_world.CurrentDate;
        var group=GetOrganization(owner);
        if(game.Kind!=FootballFixtureKind.Club || game.HomeClubId!=group.ClubId || game.Result!=null ||
           game.Date.DayNumber-now.DayNumber<2 || VotingMembers(group).Count==0) return null;
        var rate=_world.EconomyAt(group.ClubId,now);
        bool? instruction=null;
        if (_world.Career is { } career && BallotInstruction(career.CharacterId,ticket:true) is { } support &&
            ConsentRule(Politics(group)).Deciders.Any(v=>v.Id==career.CharacterId) &&
            FixtureRoster(group,game).Contains(career.CharacterId))
            instruction=support>=(reduction==6 ? 60 : 1);
        var previous=HomeAppeal.Precedent(_world,owner,now);
        var link=reduction==6 && previous==null ? PricePartnership.Read(_world,owner,game,now) : null;
        if(link!=null && _world.HomePricePlans.Values.Any(i =>
                _world.MatchdayPlans[i].AdmissionVote?.Partnership?.Renewal==link.Renewal))
            link=null;
        return new(owner,id,paid.TransactionId,now,reduction,rate.Quote(HomeBook.Single,false),
            rate.Quote(HomeBook.Single-reduction,false),previous)
            { InstructedSupport=instruction, Partnership=link };
    }

    public HomeAppeal SubmitHomePrice(HomePriceMotion motion)
    {
        if(HomePriceBallot(motion.Group,motion.Game,motion.Reduction)!=motion)
            throw new InvalidOperationException("The paid display, prices or vote changed.");
        var game=GetFixture(motion.Game);
        var group=GetOrganization(motion.Group);
        var (deciders,required)=ConsentRule(Politics(group));
        var present=FixtureRoster(group,game).ToHashSet();
        bool Backs(CharacterId id)
        {
            if(!present.Contains(id)) return false;
            if(id==_world.Career?.CharacterId) return motion.InstructedSupport==true;
            if(FleetbogenPress.Declared(_world,group.Id,id)?.TicketAppeal==true) return true;
            return BeliefOf(id,BeliefDimension.InstitutionalTrust) is not
                {IsDeclared:true,Value: <= -GovernancePolicy.StanceThreshold};
        }
        var votes=deciders.Select(seat=>new GuestVote(seat.Id,seat.Weight,Backs(seat.Id))).ToArray();
        var proposal=new HomeAppeal(motion.On,motion.Reduction,group.Governance,votes,required,motion.Reference)
            { Partnership=motion.Partnership };
        var (plan,index)=IndexedPlans(game.Id).Single(p=>p.Plan.OrganizationId==group.Id);
        _world.MatchdayPlans[index]=plan with {AdmissionVote=proposal};
        _world.HomePricePlans.Add(game.Id,index);
        if(proposal.Mandate) _world.OpenHomeAppeals.Add(game.Id);
        _world.History.Add(proposal.Evidence(plan,game,false));
        return proposal;
    }

    public TicketMeeting? TicketCounter(OrganizationId owner,FixtureId id,CounterRequest request)
    {
        if(!Enum.IsDefined(request) || !IsPlayerControlled(owner) || _world.IsDissolved(owner) ||
           _world.PriceOrder(id) is not { Outcome:null,Cancellation:null,AdmissionVote:
                {Mandate:true,Reduction:6,Meeting:null,Reply:PricingAnswer.EvidenceRequired or PricingAnswer.PrintDeadline} vote } plan ||
           plan.OrganizationId!=owner) return null;
        var game=GetFixture(id);
        var day=_world.CurrentDate;
        if(day<vote.Due || game.Date.DayNumber-day.DayNumber<2 || game.Result!=null) return null;
        var group=GetOrganization(owner);
        var present=FixtureRoster(group,game).ToHashSet();
        var voters=VotingMembers(group).ToHashSet();
        // An instructed personal ballot is not permission to send that character
        // to the office. Prefer the volunteer who can speak from experience.
        return vote.Ballot.Where(v=>v.Supports && v.Person!=_world.Career?.CharacterId &&
                present.Contains(v.Person) && voters.Contains(v.Person))
            .Select(v=>TicketMeeting.Read(_world,plan,game,day,v.Person,request))
            .OrderByDescending(m=>m.Drive!=null).ThenBy(m=>m.Delegate.Value).FirstOrDefault();
    }

    public TicketMeeting MeetTicketOffice(OrganizationId owner,FixtureId id,TicketMeeting offer)
    {
        if(offer==null || TicketCounter(owner,id,offer.Ask)!=offer)
            throw new InvalidOperationException("The delegate, evidence or sales date changed.");
        var i=_world.HomePricePlans[id];
        var plan=_world.MatchdayPlans[i];
        var paper=offer.Evidence(plan,GetFixture(id));
        _world.MatchdayPlans[i]=plan with {AdmissionVote=plan.AdmissionVote! with { Meeting=offer }};
        _world.History.Add(paper);
        return offer;
    }

    private void AnswerHomePrices(DateOnly day)
    {
        if(_world.OpenHomeAppeals.Count==0) return;
        foreach(var id in _world.OpenHomeAppeals.OrderBy(k=>k.Value).ToArray())
        {
            int index=_world.HomePricePlans[id];
            var plan=_world.MatchdayPlans[index];
            if(plan.AdmissionVote is not {Mandate:true,Reply:null} p || p.Due!=day)
                throw new InvalidOperationException("Unresolved admission ballot.");
            var game=GetFixture(id);
            var letter=p with {Reply=p.Decide(game)};
            _world.MatchdayPlans[index]=plan with {AdmissionVote=letter};
            _world.History.Add(letter.Evidence(plan,game,true));
            _world.OpenHomeAppeals.Remove(id);
        }
    }
}
