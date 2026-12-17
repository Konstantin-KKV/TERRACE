using Terrace.Core;

namespace Terrace.Simulation;

public sealed record GuestMotion(FixtureId Match, OrganizationId Owner, Guid Order, DateOnly Day,
    int Waiting, int Requested, decimal Fee, bool Affordable);

public sealed partial class CampaignSimulator
{
    public GuestMotion? PreviewGuestMotion(OrganizationId owner,FixtureId id,int places)
    {
        if(places is not (1 or 2) || !IsPlayerControlled(owner) ||
           !_world.GuestSectors.TryGetValue(id,out var pool) || pool.Petition!=null) return null;
        var fixture=GetFixture(id);
        var group=GetOrganization(owner);
        if(fixture.Result!=null || LeagueCalendar.IsTurnaFinal(fixture) ||
           fixture.Date.DayNumber-_world.CurrentDate.DayNumber<2 ||
           pool.Orders.SingleOrDefault(o=>o.Group==owner && o.ReturnedOn==null) is not { } order) return null;
        var remaining=pool.Availability(_world.CurrentDate,owner);
        if(remaining.Waiting<places || VotingMembers(group).Count==0) return null;
        var fee=GuestPetition.Fee(places);
        return new(id,owner,order.Payment,_world.CurrentDate,remaining.Waiting,places,fee,group.Cash>=fee);
    }

    public GuestPetition PutGuestMotion(GuestMotion motion)
    {
        if(!motion.Affordable || PreviewGuestMotion(motion.Owner,motion.Match,motion.Requested)!=motion)
            throw new InvalidOperationException("The guest queue, treasury or mandate changed.");
        var group=GetOrganization(motion.Owner);
        var fixture=GetFixture(motion.Match);
        var pool=_world.GuestSectors[motion.Match];
        var (deciders,required)=ConsentRule(Politics(group));
        var present=FixtureRoster(group,fixture).ToHashSet();
        // A registered objection to dealings with the club can withhold support.
        // No volunteered testimony or vote is inferred from a personal career.
        bool Backs(CharacterId id)
        {
            if(!present.Contains(id) || _world.Career?.CharacterId==id) return false;
            if(FleetbogenPress.Declared(_world,group.Id,id)?.TicketAppeal==true) return true;
            if(BeliefOf(id,BeliefDimension.InstitutionalTrust) is { IsDeclared:true,Value: <= -GovernancePolicy.StanceThreshold }) return false;
            return motion.Requested==1 || group.Cash>=motion.Fee*2;
        }
        var votes=deciders.Select(seat=>new GuestVote(seat.Id,seat.Weight,Backs(seat.Id))).ToArray();
        var proposal=new GuestPetition(group.Id,motion.Order,motion.Day,motion.Requested,motion.Waiting,
            group.Governance,votes,required,null);
        if(proposal.Mandate)
        {
            proposal=proposal with {Payment=PayInstitution(group,motion.Fee,GuestPetition.Category)};
            _world.PendingGuestPetitions.Add(motion.Match);
        }
        pool.Petition=proposal;
        _world.History.Add(proposal.Evidence(pool,fixture,false));
        return proposal;
    }

    private void AnswerGuestPetitions(DateOnly day)
    {
        if(_world.PendingGuestPetitions.Count==0) return;
        foreach(var id in _world.PendingGuestPetitions.OrderBy(k=>k.Value).ToArray())
        {
            var pool=_world.GuestSectors[id];
            if(pool.Petition is not { Mandate:true, Answer:null } request || request.Due!=day)
                throw new InvalidOperationException("Stale guest hearing.");
            var fixture=GetFixture(id);
            pool.Petition=request with {Answer=request.Decide(pool,fixture)};
            _world.History.Add(pool.Petition.Evidence(pool,fixture,true));
            _world.PendingGuestPetitions.Remove(id);
        }
    }
}