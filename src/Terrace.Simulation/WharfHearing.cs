using Terrace.Core;

namespace Terrace.Simulation;

public sealed record WharfConsultation(OrganizationId Owner,FixtureId Match,DateOnly Opens,DateOnly Today,EventId Closure,
    WharfPreference Request,CharacterId? Printer,CharacterId? Delegate);

public sealed partial class CampaignSimulator
{
    public WharfConsultation? ConsultWharf(OrganizationId group,WharfPreference request)
    {
        if (!IsPlayerControlled(group) || _world.OldEnd is not {Hearing:null,Settlement:{} close} site ||
            group!=site.First.Group || GetOrganization(group).LeaderId==null ||
            WharfHearing.Read(_world,site,request,_world.CurrentDate) is not {} paper) return null;
        var match=paper.Match;
        // A booked ticket or a season pass keeps entry. The first actual seat
        // assignment, art order or proposal locks the opening plan.
        if (_world.Choreographies.Any(c=>c.FixtureId==match) || _world.ChoreographyProposals.Any(p=>p.FixtureId==match) ||
            _world.MatchdayPlans.Any(p=>p.FixtureId==match && p.Place!=null) ||
            _world.Career?.Trips.Exists(t=>t.FixtureId==match && t.Place!=null)==true) return null;
        var witness=site.First.Witness;
        var other=site.ReturningParty(_world).Where(id=>id!=witness).Select(id=>(CharacterId?)id).FirstOrDefault();
        return new(group,match,paper.Opens,paper.Filed,close.Record,request,witness,other);
    }

    public WharfHearing FileWharf(WharfConsultation offer)
    {
        if (offer==null || ConsultWharf(offer.Owner,offer.Request)!=offer)
            throw new InvalidOperationException("The section plan is now locked or the mandate changed.");
        var move=_world.OldEnd!;
        var decision=WharfHearing.Read(_world,move,offer.Request,offer.Today)!;
        _world.History.Add(decision.Paper(offer.Owner));
        _world.OldEnd=move with {Hearing=decision};
        return decision;
    }
}
