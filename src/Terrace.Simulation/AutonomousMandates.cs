using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    // Use the ordinary electorate and the legal ballot. A second departure
    // needs a new pair of causes. A new officeholder inherits neither blame
    // nor a predecessor's renewal. The player's group is never polled here.
    private void ReviewNpcMandate(Organization group, LeagueSeason season, bool departure)
    {
        if (!_contextualEvents || group.LeaderId is not { } leader || _world.IsDissolved(group.Id)) return;
        var date = _world.CurrentDate;
        if (OutstandingMandate(group) is { } pledge)
        {
            if (pledge.Date == date) return;
            var trip = SuccessfulTrip(group.Id, pledge.Date);
            var kept = trip != null;
            var proof = new List<Guid> { group.Id.Value, pledge.Id.Value, leader.Value, season.Id.Value };
            if (trip != null) proof.Add(trip.Outcome!.HistoryId.Value);
            RecordInternal(group, kept ? TravelMandate.Kept : TravelMandate.Missed, kept
                ? $"{Name(leader)} delivered a paid away trip for all {trip!.Outcome!.Attendance} available members. Members with fewer journeys now have priority for spare seats."
                : $"{Name(leader)} ended the season without getting everyone to an away match together.",
                null, proof.ToArray());
            // Only those who travelled or personally missed a place judge it.
            var affected = trip?.Outcome?.Attendees ?? _world.History
                .Where(h => h.Type == SeatShortage && h.Date > pledge.Date && h.RelatedEntityIds.First() == group.Id.Value)
                .SelectMany(h => h.RelatedEntityIds.Skip(3)).Distinct().Select(id => new CharacterId(id)).ToArray();
            foreach (var voter in affected.Where(id => id != leader && id != _world.Career?.CharacterId
                         && WorldState.IsCurrentMember(group.Members.GetValueOrDefault(id))).OrderBy(id => id.Value))
                ShiftPersonalTie(voter, leader, kept ? GovernancePolicy.BackingTrustShift : GovernancePolicy.DissentTrustShift,
                    0, knownIfNew: kept);
            return;
        }

        if (!_autonomousSuccession || !_autonomousMatchdayPlanning || group.Governance == GovernanceKind.SingleLeader
            || !CanSimulateMembershipFor(group) || LeadershipQuestionPending(group.Id)
            || OpenDispute(group.Id) != null) return;
        var renewal = _world.TriggeredEvents.LastOrDefault(e => e.OrganizationId == group.Id
            && e.DefinitionId == LeadershipCrisisDefinition && e.SelectedChoiceId == "renew-confidence"
            && e.ResolvedOn is { } day && day < date && date.Year - day.Year <= 2
            && GetCharacter(leader).Age(day) < RetirementCrisisAge);
        if (!departure && renewal == null) return;
        if (LeadershipReviewBlockedReason(group) != null || Electorate(Politics(group)).Count < 2) return;
        var exits = new List<Guid>();
        bool renewed = false;
        for (int i = _world.History.Count - 1; i >= 0; --i)
        {
            var h = _world.History[i];
            if (h.Date.Year <= date.Year - SeatReviewYears) break;
            if (!h.RelatedEntityIds.Contains(group.Id.Value)) continue;
            if (h.Type is "LeadershipSuccession" or "LeadershipDecisionOpened" or "LeadershipVacated") break;
            if (departure && h.Type == "NpcAwayMemberLeft" && exits.Count < 2) exits.Add(h.Id.Value);
            if (renewal != null && renewal.TriggeringHistoryId == h.Id && h.Type == "LeadershipCrisisDetected")
                renewed = true;
        }
        if (!renewed && exits.Count != 2) return;
        var candidates = EventSuccessors(group, leader).Where(id => id != _world.Career?.CharacterId
            && GetCharacter(id).Age(date) < RetirementCrisisAge).Take(2).ToList();
        if (candidates.Count == 0) return;
        var reason = exits.Count == 2 ? "two departures over away places" : "the earlier confidence crisis";
        OpenLeadership(group, LeadershipDecisionCause.CalledByOrganization, null,
            $"{group.Name} called a vote after {reason}.");
        var ballot = Vote(group, [leader, .. candidates]);
        var outcome = ballot.Outcome!;
        Guid[] causes = exits.Count == 2 ? exits.ToArray() : [renewal!.Id.Value];
        RecordInternal(group, exits.Count == 2 ? TravelMandate.Exits : TravelMandate.Renewal,
            $"After {reason}, {Name(outcome.LeaderId)} leads the group following the vote. The group will save for a trip together before inviting new members.",
            null, [group.Id.Value, season.Id.Value, ballot.Id.Value, outcome.HistoryId.Value,
                outcome.LeaderId.Value, .. causes]);
    }

    private HistoricalEvent? OutstandingMandate(Organization group)
    {
        if (!_contextualEvents || group.LeaderId is not { } leader ||
            !_world.LeadershipDecisions.Any(d => d.OrganizationId == group.Id && d.Outcome != null
                && _world.CurrentDate.Year - d.OpenedOn.Year <= 1)) return null;
        for (var i = _world.History.Count - 1; i >= 0; --i)
        {
            var h = _world.History[i];
            if (_world.CurrentDate.Year - h.Date.Year > 1) break;
            if (!h.RelatedEntityIds.Contains(group.Id.Value)) continue;
            if (h.Type is "LeadershipSuccession" or "LeadershipVacated" or "LeadershipDecisionOpened"
                or TravelMandate.Kept or TravelMandate.Missed) return null;
            if (h.Type is TravelMandate.Renewal or TravelMandate.Exits)
                return h.RelatedEntityIds.ElementAt(4) == leader.Value ? h : null;
        }
        return null;
    }

    private MatchdayPlan? SuccessfulTrip(OrganizationId group, DateOnly after) => _world.MatchdayPlans
        .FirstOrDefault(p => TravelMandate.Covers(p, group, after));

    private bool SavingForTrip(Organization group) => OutstandingMandate(group) is { } pledge
        && CanSimulateMembershipFor(group) && SuccessfulTrip(group.Id, pledge.Date) == null;

    // Protect the live quote only until it is booked. Never debit a reserve,
    // double-count a paid seat or override a player's spending controls.
    private decimal TravelReserve(Organization group)
    {
        if (!SavingForTrip(group)) return 0m;
        var next = _world.Fixtures.Where(f => f.Kind == FootballFixtureKind.Club && f.Date > _world.CurrentDate
                && f.Date.Year <= _world.CurrentDate.Year + 1 && f.AwayClubId == group.ClubId && f.Result == null
                && CancelledMatchdayPlanFor(group.Id, f.Id) == null)
            .OrderBy(f => f.Date).ThenBy(f => f.Id.Value).FirstOrDefault();
        if (next == null || MatchdayPlanFor(group.Id, next.Id) != null) return 0m;
        var count = FixtureRoster(group, next).Count;
        if (count == 0) return 0m;
        return AvailableMatchdayOptions(group, next, MatchdayVenue.Away)
            .Select(o => QuoteMatchdayOption(group, o, next))
            .Where(o => SeatsFor(o.Capacity, count) == count).Select(o => o.Cost).DefaultIfEmpty().Min();
    }
}
