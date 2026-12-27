using Terrace.Core;

namespace Terrace.Simulation;

// Retain the deciding method and count without exposing individual votes.
public sealed record StandMandateHistory(DateOnly Filed, EventId Motion, DateOnly Effective, EventId Decision,
    PolicyPosition Rule, EventId? Previous, bool ByAgreement, int Support, int Cast,
    int Shown, PublicDisplay? Latest, int Partnerships, EventId? LastPartnerRecord);

public sealed partial class CampaignSimulator
{
    // One observer, one selected decision. Link a carried print to the rule at
    // confirmation, even when it took several days to reach the ground.
    public StandMandateHistory? ReadMandate(OrganizationId observer, EventId source)
    {
        if (_world.PolicyDisputes.FirstOrDefault(q=>q.OrganizationId==observer && TerraceMandate.IsPolicy(q) &&
            (q.SettledHistoryId==source || q.RaisedHistoryId==source)) is not
            {Status:PolicyDisputeStatus.Settled,SettledPosition:{ } rule,SettledOn:{ } day,SettledHistoryId:{ } decision} motion ||
            HistoryTextFor(decision,observer)==null || HistoryTextFor(motion.RaisedHistoryId,observer)==null) return null;

        var agreement=_world.LeadershipDecisions.FirstOrDefault(d=>d.OrganizationId==observer && d.DisputeId==motion.Id &&
            d.Outcome is {Approach:LeadershipApproach.Negotiate} result && result.ConcludedOn==day &&
            result.Terms?.PolicyCommitment==rule)?.Outcome;
        var ballot=_world.Career?.Duties?.FirstOrDefault(d=>d.Kind==CareerDutyKind.CouncilBallot &&
            d.Subject==motion.Id.Value && d.Group==observer && d.Day==day && d.Ballot?.Decision==rule)?.Ballot;
        int support,cast;
        if (agreement != null)
        {
            support=agreement.Ballots.Where(b=>b.ChoiceId==agreement.LeaderId).Sum(b=>b.Weight);
            cast=agreement.Ballots.Sum(b=>b.Weight);
        }
        else if (ballot != null)
        {
            support=rule==PolicyPosition.For ? ballot.For : ballot.Against;
            cast=ballot.For+ballot.Against+ballot.Abstentions;
        }
        else return null;

        var decisions=_world.PolicyDisputes.Where(q=>q.OrganizationId==observer &&
            TerraceMandate.IsPolicy(q) && q.Status==PolicyDisputeStatus.Settled).Select(q=>q.SettledHistoryId).ToHashSet();
        var orders=_world.Choreographies.Where(c=>c.OrganizationId==observer && c.Outcome!=null && c.Design!=null)
            .ToLookup(c=>c.ConfirmationHistoryId);
        var partnerRecords=_world.ChoreographyProposals.Where(p=>(p.ProposerId==observer || p.PartnerId==observer) &&
            p.Response==ProposalResponse.Accepted).Select(p=>p.HistoryId).ToHashSet();
        EventId? previous=null,partner=null;
        bool active=false;
        int shown=0,partnerships=0;
        PublicDisplay? last=null;
        foreach (var record in _world.History)
        {
            if (decisions.Contains(record.Id))
            {
                if (active) break;
                if (record.Id==decision) active=true;
                else previous=record.Id;
                continue;
            }
            if (!active) continue;
            if (partnerRecords.Contains(record.Id) && IsHistoryVisibleTo(record,observer))
            {
                partner=record.Id;
                partnerships++;
            }
            foreach (var order in orders[record.Id])
            {
                if (DisplayedPosition(order) is not { } kind || order.Outcome is not { } delivered ||
                    HistoryTextFor(delivered.HistoryId,observer)==null) continue;
                shown++;
                if (last==null || delivered.ResolvedOn>=last.Day)
                    last=new(delivered.ResolvedOn,delivered.HistoryId,kind);
            }
        }
        return !active ? null : new(motion.RaisedOn,motion.RaisedHistoryId,day,decision,rule,previous,
            agreement!=null,support,cast,shown,last,partnerships,partner);
    }
}
