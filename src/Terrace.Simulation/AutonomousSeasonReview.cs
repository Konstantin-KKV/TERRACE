using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private const string SeatShortage = "NpcAwaySeatShortage";
    private const int RepeatedShortageSeasons = 3;
    private const int SeatReviewYears = 5;
    private const int FamiliarityCeiling = 12;

    // The historical LeftBehind list also includes people barred by entry
    // rules and boycotts. Only the live allocation knows who needed a seat.
    // Never reconstruct this evidence from an old save's aggregate totals.
    private void RecordNpcSeatShortage(Organization group, Fixture fixture, MatchdayPlan plan,
        HistoricalEvent result, IReadOnlyList<CharacterId> excluded)
    {
        if (!_autonomousSeasonReview || excluded.Count == 0 || plan.Venue != MatchdayVenue.Away
            || fixture.Kind != FootballFixtureKind.Club || !CanSimulateMembershipFor(group)) return;
        var season = _world.Seasons.FirstOrDefault(item =>
            item.FixtureIds.Contains(fixture.Id) && IsLiveCompetition(item.CompetitionId));
        if (season is null) return;
        AddRestrictedHistory(SeatShortage,
            $"{group.Name} ran out of seats at {FixtureLabel(fixture)}. Left without a place: {string.Join(", ", excluded.Select(Name))}.",
            [group.Id], [group.Id.Value, season.Id.Value, result.Id.Value, .. excluded.Select(id => id.Value)]);
    }

    // Only seasoned records from paid journeys and completed games can
    // cause a change. Calendar generation and unplayed reservations cannot.
    private void ReviewNpcSeason(DateOnly date)
    {
        if (!_autonomousSeasonReview || date.Year < SupporterIntake.FirstIntakeYear) return;
        foreach (var season in _world.Seasons.Where(item => item.CompletedOn == date && IsLiveCompetition(item.CompetitionId))
                     .OrderBy(item => item.Id.Value))
        {
            var fixtures = season.FixtureIds.ToHashSet();
            var visits = _world.MatchdayPlans
                .Where(plan => fixtures.Contains(plan.FixtureId) && plan.Outcome is { Attendance: > 0 })
                .ToLookup(plan => plan.OrganizationId);
            // Visit each directed pair once. The list is append-only for new edges
            // during this pass. Existing indices remain valid and no cache outlives
            // the review. Sort the opponents once for the whole season.
            var positions = _world.OrganizationRelationships.Select((edge, index) => (edge, index))
                .ToDictionary(x => (x.edge.From, x.edge.To), x => x.index);
            var visitors = visits.OrderBy(item => item.Key.Value).ToArray();
            var witnesses = new SeasonWitnesses(_world);
            foreach (var group in _world.Organizations.Values.Where(item => season.Participants.Contains(item.ClubId))
                         .OrderBy(item => item.Id.Value).ToList())
            {
                bool departed = false;
                if (CanSimulateMembershipFor(group))
                {
                    RecognizeReturningSupporters(group, season, visits[group.Id], visitors, positions, witnesses);
                    int before = _world.History.Count;
                    ReviewAwayPlaces(group, season, date);
                    departed = _world.History.Count > before;
                }
                // A player can take office during an existing mandate. Finish
                // the attendance audit but never call a vote for them.
                ReviewNpcMandate(GetOrganization(group.Id), season, departed);
                ReviewRoomLoss(GetOrganization(group.Id), season);
                ReviewNpcElders(GetOrganization(group.Id), season, visits[group.Id]);
                ReviewVolunteers(GetOrganization(group.Id), season);
            }
            ReviewLostContacts(season, visits, date);
        }
    }

    // Two groups at the same game are not automatically friends. One
    // returning witness on each side must attend both games before the NPC
    // records familiarity. A repeated sighting never repairs a broken promise
    // and never speaks for the other group or creates trust or reliability.
    private void RecognizeReturningSupporters(Organization group, LeagueSeason season,
        IEnumerable<MatchdayPlan> trips, IGrouping<OrganizationId, MatchdayPlan>[] visitors,
        Dictionary<(OrganizationId, OrganizationId), int> positions, SeasonWitnesses witnesses)
    {
        var own = trips.ToDictionary(plan => plan.FixtureId);
        if (own.Count < 2) return;
        foreach (var other in visitors)
        {
            var rival = GetOrganization(other.Key);
            if (rival.Id == group.Id || _world.IsDissolved(rival.Id)) continue;
            var position = positions.GetValueOrDefault((group.Id, rival.Id), -1);
            var edge = position < 0 ? null : _world.OrganizationRelationships[position];
            if (edge is { Trust: < 0 } or { Reliability: < 0 } or { Affinity: < 0 or >= FamiliarityCeiling }) continue;
            var common = other.Where(plan => own.ContainsKey(plan.FixtureId)).OrderBy(plan => plan.FixtureId.Value).ToList();
            // Same-club sections often meet on two trips. Opposing sections
            // must have met in both grounds, once as visitors on each side.
            var sameClub = rival.ClubId == group.ClubId;
            var meeting = (from first in common
                           where first.Venue == MatchdayVenue.Away
                           from second in common
                           where first.FixtureId != second.FixtureId
                               && (sameClub || second.Venue == MatchdayVenue.Home)
                           let a = own[first.FixtureId].Outcome!
                           let b = own[second.FixtureId].Outcome!
                           from witness in witnesses.Returning(own[first.FixtureId], own[second.FixtureId])
                           where witnesses.Returning(first, second).Any(id => id != witness)
                           select new { first, second, a, b, witness }).FirstOrDefault();
            if (meeting is null) continue;
            var record = AddRestrictedHistory("NpcReturningContingent",
                $"{Name(meeting.witness)} recognized supporters of {rival.Name} at two games in {season.DisplayName}.",
                [group.Id], group.Id.Value, rival.Id.Value, season.Id.Value, meeting.witness.Value,
                meeting.a.HistoryId.Value, meeting.b.HistoryId.Value, meeting.first.Outcome!.HistoryId.Value, meeting.second.Outcome!.HistoryId.Value);
            AddMemories([meeting.witness], record, record.Description, 2, true);
            ShiftOrganizationRelationship(group, rival, 0, Math.Min(2, FamiliarityCeiling - (edge?.Affinity ?? 0)), 0, record.Id, position);
        }
    }

    // One ordinary member at most leaves at the close of a season. A
    // shortfall now and in two other seasons within five years is required.
    // Multiple missed trips in one season count once. Preserve all receipts.
    private void ReviewAwayPlaces(Organization group, LeagueSeason season, DateOnly date)
    {
        if (VotingMembers(group).Count < 5 || LeadershipQuestionPending(group.Id) || OpenDispute(group.Id) is not null
            || _world.MatchdayPlans.Any(plan => plan.OrganizationId == group.Id && plan.Outcome is null && plan.Cancellation is null)
            || _world.Choreographies.Any(plan => plan.Involves(group.Id) && plan.Outcome is null && plan.Cancellation is null)) return;

        var incidents = new List<HistoricalEvent>();
        for (var index = _world.History.Count - 1; index >= 0; index--)
        {
            var record = _world.History[index];
            if (record.Date.Year <= date.Year - SeatReviewYears) break;
            if (record.Type == SeatShortage && record.RelatedEntityIds.Count >= 4
                && record.RestrictedTo is { Count: 1 } && record.RestrictedTo.Contains(group.Id)
                && record.RelatedEntityIds.First() == group.Id.Value)
                incidents.Add(record);
        }
        if (incidents.Count < RepeatedShortageSeasons) return;
        // A group that has learned to rotate places weighs a whole season
        // of actual travel. One denied seat cannot cost a member every year
        // when they also went on an equal number of paid trips that season.
        var balance = new Dictionary<(Guid Season, CharacterId Member), int>();
        if (UsesTravelRota(group, date))
        {
            foreach (var incident in incidents)
                foreach (var id in incident.RelatedEntityIds.Skip(3))
                {
                    var key = (incident.RelatedEntityIds.ElementAt(1), new CharacterId(id));
                    balance[key] = balance.GetValueOrDefault(key) + 1;
                }
            // Credit only the same competition season. A friendly or a trip
            // in a different league cannot settle a place owed in this one.
            var relevant = balance.Keys.Select(k => k.Season).ToHashSet();
            var paid = _world.MatchdayPlans.Where(p => p.OrganizationId == group.Id && p.Cost > 0
                && p.Venue == MatchdayVenue.Away && p.Outcome is { } trip && trip.ResolvedOn.Year > date.Year - SeatReviewYears)
                .ToLookup(p => p.FixtureId);
            foreach (var term in _world.Seasons.Where(s => relevant.Contains(s.Id.Value)))
            foreach (var plan in term.FixtureIds.SelectMany(f => paid[f]))
            foreach (var member in plan.Outcome!.Attendees)
            {
                var key = (term.Id.Value, member);
                if (balance.ContainsKey(key)) balance[key]--;
            }
        }
        bool Unresolved(HistoricalEvent incident, CharacterId member) =>
            balance.GetValueOrDefault((incident.RelatedEntityIds.ElementAt(1), member), 1) > 0;
        var direction = StandDirection(group.Id);
        var departure = group.Members
            .Where(item => item.Key != group.LeaderId && item.Key != _world.Career?.CharacterId
                && item.Value is MembershipStatus.RegularMember or MembershipStatus.NewMember or MembershipStatus.ActiveMember)
            .Where(item => !_world.MembershipCandidacies.Any(bid => bid.OrganizationId == group.Id && bid.IsOpen
                && bid.Recommendation?.RecommenderId == item.Key))
            .Select(item => (Member: item.Key, Missed: incidents.Where(record => record.RelatedEntityIds.Skip(3).Contains(item.Key.Value) && Unresolved(record, item.Key))
                .DistinctBy(record => record.RelatedEntityIds.ElementAt(1)).ToArray()))
            .Where(item => item.Missed.Length >= RepeatedShortageSeasons
                && item.Missed[0].RelatedEntityIds.ElementAt(1) == season.Id.Value)
            .OrderByDescending(item => item.Missed.Length)
            .ThenByDescending(item => DeparturePriority(group, direction, item.Member))
            .ThenByDescending(item => VolunteerPressure(group.Id,item.Member,date))
            .ThenBy(item => item.Member.Value)
            .FirstOrDefault();
        if (departure.Missed is null) return;
        RecordInternal(group, "NpcAwayMemberLeft",
            $"{Name(departure.Member)} left {group.Name} after missing out on away seats in {departure.Missed.Length} seasons.",
            [departure.Member], [group.Id.Value, departure.Member.Value, season.Id.Value, .. departure.Missed.Select(item => item.Id.Value)]);
        ChangeMembershipStatus(group.Id, departure.Member, MembershipStatus.FormerMember);
    }
}
