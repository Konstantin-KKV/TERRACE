using Terrace.Core;

namespace Terrace.Simulation;

public sealed record PaidGateChange(MatchdayPlan Paid,Fixture Match,GateChange Notice,int Missing,int Ready,
    AwayTravelCancellationPreview? Return);

public sealed partial class CampaignSimulator
{
    // Quote the selected group's outstanding paid bookings only. A refusal to
    // travel or a separate licence suspension cannot be cured with an ID.
    public IReadOnlyList<PaidGateChange> PaidAccessChanges(OrganizationId owner)
    {
        if(!IsPlayerControlled(owner) || DomesticInstitutionOf(owner) is not {} policy) return [];
        var group=GetOrganization(owner);
        var list=new List<PaidGateChange>();
        foreach(var plan in _world.MatchdayPlans.Where(p=>p.OrganizationId==owner && p.Outcome==null && p.Cancellation==null))
        {
            var match=GetFixture(plan.FixtureId);
            if(_world.ChangeSinceBooking(policy,plan,match) is not {} change) continue;
            var missing=change.Required ? MatchdayRoster(group).Count(id=>AvailableBeforeGate(group,match,id)
                && AvailableForGroupAway(group,match,id) && !BoycottsFixture(group,match,id)
                && _world.RequiresIdentification(match,id)) : 0;
            var ready=ProjectedMatchdayMembers(owner,match.Id).Count;
            list.Add(new(plan,match,change,missing,ready,plan.Venue==MatchdayVenue.Away
                ? PreviewAwayTravelCancellation(owner,match.Id) : null));
        }
        return list.OrderBy(item=>item.Match.Date).ThenBy(item=>item.Paid.Id.Value).ToList();
    }
}
