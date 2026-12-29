using Terrace.Core;

namespace Terrace.Simulation;

// Read the original minutes. Later trips, refunds and new delegates must not
// change what was on the council's books when this vote closed.
public sealed record InheritedTravel(FixtureId Fixture,decimal Cost,EventId Receipt);
public sealed record AwayHandover(CharacterId? Previous,CharacterId Leader,
    IReadOnlyList<InheritedTravel> Paid,EventId? ReturnedList);

public sealed partial class CampaignSimulator
{
    public bool ReturnsTravelList(OrganizationId owner,CharacterId incoming) =>
        ManagementSeason(GetOrganization(owner)) && TravelDelegate(owner)==incoming;

    public AwayHandover? ReadAwayHandover(LeadershipDecisionId decision)
    {
        if (_world.SelectedOrganizationId is not { } owner || !IsPlayerControlled(owner)) return null;
        var motion = _world.LeadershipDecisions.FirstOrDefault(d=>d.Id==decision && d.OrganizationId==owner);
        if (motion?.Outcome is not { SuccessionHistoryId: { } appointed } result) return null;
        var entries = _world.History;
        var position = entries.FindLastIndex(h=>h.Id==appointed);
        if (position<0) return null;
        var day = result.ConcludedOn;
        // A date alone cannot distinguish payment before the vote from a new
        // booking on the same afternoon. Use the append order within that day.
        bool Earlier(DateOnly when,EventId source) => when<day ||
            (when==day && entries.FindLastIndex(position,h=>h.Id==source)>=0);
        var paid = _world.MatchdayPlans.Where(p=>p.OrganizationId==owner && p.Cost>0 &&
            p.Venue==MatchdayVenue.Away && (p.Outcome is not {} visit || !Earlier(visit.ResolvedOn,visit.HistoryId)) &&
            (p.Cancellation is not {} cancelled || !Earlier(cancelled.CancelledOn,cancelled.HistoryId)) &&
            Earlier(p.ConfirmedOn,p.ConfirmationHistoryId))
            .Select(p=>new InheritedTravel(p.FixtureId,p.Cost,p.ConfirmationHistoryId)).ToArray();
        EventId? returned = null;
        if (position+1<entries.Count && entries[position+1] is {Type:SeasonOffice.Withdrawn} note &&
            note.Date==day && entries.FindLastIndex(h=>h.Id==result.HistoryId)>position+1 && note.RelatedEntityIds.First()==owner.Value &&
            note.RelatedEntityIds.ElementAt(1)==result.LeaderId.Value)
            returned=note.Id;
        if (paid.Length==0 && returned==null) return null;
        CharacterId? previous = result.Election?.InOffice is {} prior ? new CharacterId(prior) : null;
        return new(previous,result.LeaderId,paid,returned);
    }
}
