using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public const string NpcSeatGiven = "NpcAwaySeatGiven";
    public const string NpcSeatKept = "NpcAwaySeatKept";

    private bool UsesTravelRota(Organization group, DateOnly day) => _contextualEvents
        && _world.LeadershipDecisions.Any(d => d.OrganizationId == group.Id)
        && _world.History.Any(h => h.Type == TravelMandate.Kept && h.RestrictedTo is { Count: 1 }
            && h.RestrictedTo.Contains(group.Id) && h.Date < day);

    private sealed record SeatDelegation(Guid Season, CharacterId Organizer, CharacterId Member, EventId Departure,
        EventId Recent, EventId Previous, EventId? Refusal);

    // The delegate can give up their own place only. An earlier exit must have
    // failed to relieve the pressure for another season before they intervene.
    // This is a projection until settlement, never a promise or a new booking.
    private IReadOnlyList<CharacterId> AssignAwaySeats(Organization group, Fixture fixture, MatchdayPlan? plan,
        IReadOnlyList<CharacterId> eligible, bool transportLimited, out SeatDelegation? choice, out PeerTravel? turn)
    {
        var ranked=RankAwaySeats(group,fixture,plan,eligible,transportLimited,out choice,out turn);
        if(plan is not {Venue:MatchdayVenue.Away,Capacity:>0,OptionId:MatchdayPlanCatalog.AwayCharter} ||
           transportLimited || choice!=null || turn!=null ||
           !_world.GuestSectors.TryGetValue(fixture.Id,out var sector) ||
           sector.Orders.Find(o=>o.Payment==plan.TransactionId && o.ReturnedOn==null)?.Change is not { } change ||
           group.LeaderId==change.Previous() || TravelDelegate(group.Id)==change.Previous()) return ranked;
        return change.Apply(ranked,Math.Min(plan.Capacity.Value,RotaFor(group,fixture,ranked).Places));
    }

    private IReadOnlyList<CharacterId> RankAwaySeats(Organization group,Fixture fixture,MatchdayPlan? plan,
        IReadOnlyList<CharacterId> eligible,bool transportLimited,out SeatDelegation? choice,out PeerTravel? turn)
        => RankParty(group, fixture, plan?.Capacity, eligible, transportLimited &&
            plan is { Venue: MatchdayVenue.Away, Cost: > 0, Outcome: null, Cancellation: null }, out choice, out turn);

    // Price comparisons and issued bookings use the same rota, without
    // issuing a payment, creating a temporary booking or advancing the RNG.
    private IReadOnlyList<CharacterId> RankParty(Organization group, Fixture fixture, int? places,
        IReadOnlyList<CharacterId> eligible, bool paidVehicle, out SeatDelegation? choice, out PeerTravel? turn)
    {
        choice = null;
        turn = null;
        if (ManagementSeason(group) && fixture.Kind == FootballFixtureKind.Club && fixture.AwayClubId == group.ClubId
            && HasIntake(group))
            return CouncilSeats(group, fixture, places, eligible);
        // The voluntary transfer mandate concerns seats on a paid vehicle, not an admission quota.
        if (!paidVehicle || !_autonomousSeasonReview || !_autonomousMentorship || fixture.Kind != FootballFixtureKind.Club
            || places is not > 0 || places.Value >= eligible.Count || group.LeaderId is not { } leader
            || !CanSimulateMembershipFor(group) || LeadershipQuestionPending(group.Id) || OpenDispute(group.Id) is not null)
            return eligible;
        var capacity = places.Value;
        // A kept pledge gives the group a working rota. Preserve the lead
        // travel contact. Allocate scarce remaining seats first to people who
        // actually travelled less often in the current and preceding season.
        // Ties stay in normal roster order. A volunteer can still swap a seat.
        var rota = UsesTravelRota(group, fixture.Date);
        if (rota)
        {
            var trips = _world.MatchdayPlans.Where(p => p.OrganizationId == group.Id && p.Venue == MatchdayVenue.Away
                    && p.Outcome is { } o && o.ResolvedOn < fixture.Date && o.ResolvedOn.Year >= fixture.Date.Year - 1)
                .SelectMany(p => p.Outcome!.Attendees).GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
            var contact = eligible.FirstOrDefault(id => group.Members[id] == MembershipStatus.Organizer &&
                GetCharacter(id).Skills.Contains(CharacterSkill.Logistics));
            if (contact == default) contact = leader;
            eligible = eligible.OrderByDescending(id => id == contact).ThenBy(id => trips.GetValueOrDefault(id)).ToArray();
        }

        var assigned = ApplySeatDelegation(group, fixture, eligible, capacity, leader, out choice);
        if (rota || choice != null || !_contextualEvents || group.ClubId != fixture.AwayClubId
            || _world.RegisterFor(group.ClubId)?.Key is not ("terrace-rhine" or "terrace-danube")
            || OutstandingMandate(group) != null)
            return assigned;
        return RotateWaitingPeers(group, fixture.Date, assigned, capacity, leader, out turn);
    }

    private IReadOnlyList<CharacterId> ApplySeatDelegation(Organization group, Fixture fixture,
        IReadOnlyList<CharacterId> eligible, int capacity, CharacterId leader, out SeatDelegation? choice)
    {
        choice = null;
        var organizers = eligible.Take(capacity).Where(id => id != leader
            && group.Members[id] == MembershipStatus.Organizer && GetCharacter(id).Skills.Contains(CharacterSkill.Logistics)
            && _world.Relationships.Any(tie => tie.From == leader && tie.To == id && tie.IsKnown
                && tie.Trust >= GovernancePolicy.RecommendationTrust)).ToArray();
        if (organizers.Length == 0) return eligible;
        var season = _world.Seasons.FirstOrDefault(item =>
            item.FixtureIds.Contains(fixture.Id) && IsLiveCompetition(item.CompetitionId));
        if (season is null) return eligible;

        var incidents = new List<HistoricalEvent>();
        HistoricalEvent? exit = null;
        for (int i = _world.History.Count - 1; i >= 0; --i)
        {
            var record = _world.History[i];
            if (record.Date.Year <= fixture.Date.Year - SeatReviewYears) break;
            if (record.RestrictedTo is not { Count: 1 } || !record.RestrictedTo.Contains(group.Id)
                || record.RelatedEntityIds.FirstOrDefault() != group.Id.Value) continue;
            if (record.Type is NpcSeatGiven or NpcSeatKept && record.RelatedEntityIds.ElementAt(1) == season.Id.Value)
                return eligible; // Only one initiative, even if it is declined.
            if (record.Type == "NpcAwayMemberLeft") exit = record;
            if (record.Type == SeatShortage) incidents.Add(record);
        }
        if (exit is null || incidents.Count < 2) return eligible;

        bool Missed(HistoricalEvent incident, CharacterId id) => incident.RelatedEntityIds.Skip(3).Contains(id.Value);
        bool Witnessed(HistoricalEvent incident, CharacterId id) => _world.MatchdayPlans.Any(p =>
            p.OrganizationId == group.Id && p.Outcome is { } result && result.ResolvedOn == incident.Date
            && result.HistoryId.Value == incident.RelatedEntityIds.ElementAt(2) && result.Attendees.Contains(id));
        var candidates = eligible.Skip(capacity)
            .Where(id => group.Members[id] is MembershipStatus.RegularMember or MembershipStatus.ActiveMember or MembershipStatus.NewMember)
            .Select(id => (Member: id, Misses: incidents.Where(h => h.Date.Year < fixture.Date.Year && Missed(h, id))
                .DistinctBy(h => h.RelatedEntityIds.ElementAt(1)).ToArray()))
            .Where(item => item.Misses.Length >= 2 && item.Misses[0].Date > exit.Date)
            .OrderByDescending(item => item.Misses.Length).ThenBy(item => item.Member.Value);
        foreach (var (member, misses) in candidates)
        {
            foreach (var organizer in organizers)
            {
                if (!Witnessed(misses[0], organizer) && !Witnessed(misses[1], organizer)) continue;
                // Someone still waiting for a turn cannot be ordered to stay
                // home. Try another witness before settling on a refusal.
                var ownMiss = incidents.FirstOrDefault(h => Missed(h, organizer));
                var decision = new SeatDelegation(season.Id.Value, organizer, member, exit.Id, misses[0].Id, misses[1].Id, ownMiss?.Id);
                if (ownMiss is not null)
                {
                    choice ??= decision;
                    continue;
                }
                choice = decision;
                return eligible.Where(id => id != member).Select(id => id == organizer ? member : id).ToArray();
            }
        }
        return eligible;
    }

    private void RecordSeatDelegation(Organization group, HistoricalEvent result, SeatDelegation decision)
    {
        var (season, organizer, member, departure, recent, previous, refusal) = decision;
        Guid[] proof = [group.Id.Value, season, result.Id.Value, organizer.Value, member.Value,
            departure.Value, recent.Value, previous.Value];
        var record = refusal is { } own
            ? AddRestrictedHistory(NpcSeatKept,
                $"{Name(organizer)} kept their place after missing a trip too. {Name(member)} was still without a seat.",
                [group.Id], [.. proof, own.Value])
            : AddRestrictedHistory(NpcSeatGiven,
                $"{Name(organizer)} gave up their seat for {Name(member)}. Even after a departure, the group had left them out in another season.",
                [group.Id], proof);
        AddMemories([organizer, member], record, record.Description, 3, true);
        if (refusal is null) ShiftPersonalTie(member, organizer, 5, 0, knownIfNew: true);
    }
}
