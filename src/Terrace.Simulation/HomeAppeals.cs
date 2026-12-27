using Terrace.Core;

namespace Terrace.Simulation;

public sealed record HomePriceMotion(OrganizationId Group,FixtureId Game,Guid Booking,DateOnly On,
    int Reduction,decimal Standard,decimal Proposed,EventId? Reference)
{
    public bool? InstructedSupport {get;init;}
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
        return new(owner,id,paid.TransactionId,now,reduction,rate.Quote(HomeBook.Single,false),
            rate.Quote(HomeBook.Single-reduction,false),HomeAppeal.Precedent(_world,owner,now))
            { InstructedSupport=instruction };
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
        var proposal=new HomeAppeal(motion.On,motion.Reduction,group.Governance,votes,required,motion.Reference);
        var (plan,index)=IndexedPlans(game.Id).Single(p=>p.Plan.OrganizationId==group.Id);
        _world.MatchdayPlans[index]=plan with {AdmissionVote=proposal};
        _world.HomePricePlans.Add(game.Id,index);
        if(proposal.Mandate) _world.OpenHomeAppeals.Add(game.Id);
        _world.History.Add(proposal.Evidence(plan,game,false));
        return proposal;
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
