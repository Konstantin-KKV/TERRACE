using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    // Break the stable-ID tie at the edge of a full vehicle. No office, admission,
    // voluntary offer or higher rank is ever traded for a place in this queue.
    private IReadOnlyList<CharacterId> RotateWaitingPeers(Organization group, DateOnly day,
        IReadOnlyList<CharacterId> ready, int seats, CharacterId leader, out PeerTravel? turn)
    {
        turn = null;
        var rank = group.Members[ready[seats]];
        if (day.Year <= 1 || rank is not (MembershipStatus.NewMember or MembershipStatus.RegularMember or MembershipStatus.ActiveMember)
            || group.Members[ready[seats - 1]] != rank) return ready;
        var contact = TravelDelegate(group.Id);
        bool Peer(CharacterId id) => id != leader && id != contact && group.Members[id] == rank
            && GetCharacter(id).SteppedBackOn == null && TieOf(leader, id) is not { Trust: < 0 }
            && TieOf(id, leader) is not { Trust: < 0 };
        var reservists = ready.Skip(seats).Where(Peer).ToArray();
        var riders = ready.Take(seats).Reverse().Where(Peer).ToArray();
        if (riders.Length == 0 || reservists.Length == 0) return ready;

        // Only two different full paid trips with recorded vehicle shortages count.
        // Another journey, including one with no shortage at all, resets the wait.
        var since = day.AddYears(-1);
        var incidents = new List<HistoricalEvent>();
        var lostSeasons = new Dictionary<CharacterId, HashSet<Guid>>();
        for (var i = _world.History.Count - 1; i >= 0; --i)
        {
            var h = _world.History[i];
            if (h.Date.Year <= day.Year - SeatReviewYears) break;
            if (h.Type != SeatShortage || h.Date >= day || h.RestrictedTo is not { Count: 1 }
                || !h.RestrictedTo.Contains(group.Id) || h.RelatedEntityIds.FirstOrDefault() != group.Id.Value) continue;
            if (h.Date >= since) incidents.Add(h);
            foreach (var id in h.RelatedEntityIds.Skip(3).Select(value => new CharacterId(value)))
            {
                if (!lostSeasons.TryGetValue(id, out var years)) lostSeasons[id] = years = [];
                years.Add(h.RelatedEntityIds.ElementAt(1));
            }
        }
        if (incidents.Count < 2) return ready;
        var trips = _world.MatchdayPlans.Where(p => p.OrganizationId == group.Id && p.Cost > 0
                && p.Venue == MatchdayVenue.Away && p.Cancellation == null && p.Outcome is { } o
                && o.ResolvedOn < day && o.ResolvedOn >= since)
            .Select(p => p.Outcome!).ToDictionary(o => o.HistoryId.Value);
        bool Missed(HistoricalEvent h, CharacterId id) => h.RelatedEntityIds.Skip(3).Contains(id.Value);
        bool Rode(HistoricalEvent h, CharacterId id) => trips.TryGetValue(h.RelatedEntityIds.ElementAt(2), out var trip)
            && trip.ResolvedOn == h.Date && trip.Attendees.Contains(id);

        var queue = reservists.Select(id =>
        {
            var last = trips.Values.Where(t => t.Attendees.Contains(id)).Select(t => t.ResolvedOn).DefaultIfEmpty().Max();
            var misses = incidents.Where(h => h.Date > last && Missed(h, id)).DistinctBy(h => h.Date).ToArray();
            return (Id: id, Last: last, Misses: misses);
        }).Where(x => x.Misses.Length >= 2).OrderByDescending(x => x.Misses.Length).ThenBy(x => x.Last);
        foreach (var (member, _, misses) in queue)
        foreach (var rider in riders)
        {
            // Never make this exchange the third season of denials that
            // could itself trigger an exit under the existing annual review.
            if (lostSeasons.TryGetValue(rider, out var lost) && lost.Count >= RepeatedShortageSeasons - 1) continue;
            if (!Rode(misses[0], rider) || !Rode(misses[1], rider)
                || incidents.Any(h => h.Date > misses[0].Date && Missed(h, rider))
                || TieOf(rider, member) is { Trust: < 0 } || TieOf(member, rider) is { Trust: < 0 }) continue;
            turn = new PeerTravel(member, rider, misses[0].Id, misses[1].Id);
            return ready.Select(id => id == member ? rider : id == rider ? member : id).ToArray();
        }
        return ready;
    }
}
