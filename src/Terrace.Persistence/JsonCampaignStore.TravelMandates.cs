using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateTravelMandates(WorldState world)
    {
        var votes = new Dictionary<Guid, HistoricalEvent>();
        var decisions = new HashSet<Guid>();
        var evidence = new HashSet<Guid>();
        var settled = new HashSet<Guid>();
        foreach (var record in world.History)
        {
            if (record.Type is not (TravelMandate.Renewal or TravelMandate.Exits or TravelMandate.Kept or TravelMandate.Missed))
                continue;
            var ids = record.RelatedEntityIds.ToArray();
            int expected = record.Type switch
            {
                TravelMandate.Renewal => 6, TravelMandate.Exits => 7, TravelMandate.Kept => 5, _ => 4
            };
            if (ids.Length != expected || ids.Distinct().Count() != expected || record.Id.Value == Guid.Empty ||
                record.Date > world.CurrentDate || IndexFor(world).History[record.Id].Count != 1
                || record.RestrictedTo is not { Count: 1 } || !record.RestrictedTo.Contains(new OrganizationId(ids[0])))
                throw new InvalidDataException("A travel mandate lost its private receipt.");
            var owner = new OrganizationId(ids[0]);
            var voting = record.Type is TravelMandate.Renewal or TravelMandate.Exits;
            var season = ids[voting ? 1 : 3];
            if (!world.Organizations.TryGetValue(owner, out var group)
                || !world.Seasons.Any(s => s.Id.Value == season && s.CompletedOn == record.Date && s.Participants.Contains(group.ClubId)))
                throw new InvalidDataException("Travel review outside the group's completed season.");
            if (!voting)
            {
                if (!votes.TryGetValue(ids[1], out var prior) || !settled.Add(ids[1]) || prior.Date >= record.Date
                    || record.Date.Year - prior.Date.Year > 1 || prior.RelatedEntityIds.First() != owner.Value
                    || prior.RelatedEntityIds.ElementAt(4) != ids[2])
                    throw new InvalidDataException("Travel settlement lacks a distinct earlier mandate.");
                var trip = world.MatchdayPlans.FirstOrDefault(p => TravelMandate.Covers(p, owner, prior.Date)
                    && p.Outcome!.ResolvedOn <= record.Date);
                if (record.Type == TravelMandate.Kept
                    ? trip == null || trip.Outcome!.LeftBehind.Count != 0 || !PaidVisit(IndexFor(world), trip, owner, ids[4])
                    : trip != null)
                    throw new InvalidDataException("Travel pledge disagrees with actual attendance.");
                continue;
            }

            var decision = world.LeadershipDecisions.Find(d => d.Id.Value == ids[2] && d.OrganizationId == owner);
            if (decision is not { Cause: LeadershipDecisionCause.CalledByOrganization, IncumbentAtOpening: not null,
                    Outcome: { Approach: LeadershipApproach.Vote } vote }
                || !decisions.Add(ids[2]) || decision.OpenedOn != record.Date || vote.ConcludedOn != record.Date
                || vote.Governance == GovernanceKind.SingleLeader || vote.LeaderId.Value != ids[4] || vote.HistoryId.Value != ids[3]
                || vote.Ballots.Count < 2 || vote.Ballots.Select(b => b.VoterId).Distinct().Count() != vote.Ballots.Count
                || vote.Ballots.Any(b => b.ChoiceId == null || b.Weight != 1)
                || vote.Ballots.GroupBy(b => b.ChoiceId).Max(g => g.Count()) != vote.Ballots.Count(b => b.ChoiceId == vote.LeaderId)
                || (vote.Kind == LeadershipOutcomeKind.Retained) != (decision.IncumbentAtOpening == vote.LeaderId)
                || IndexFor(world).History[vote.HistoryId] is not [{ } result]
                || result.Type != (vote.Kind == LeadershipOutcomeKind.Retained ? "LeadershipRetained" : "LeadershipDecisionConcluded") || result.Date != record.Date
                || !result.RelatedEntityIds.Take(3).SequenceEqual([ids[2], ids[0], ids[4]])
                || !votes.TryAdd(record.Id.Value, record))
                throw new InvalidDataException("Travel mandate lacks its election or named officeholder.");
            if (record.Type == TravelMandate.Renewal)
            {
                if (!evidence.Add(ids[5]) || !world.TriggeredEvents.Any(e => e.Id.Value == ids[5] && e.OrganizationId == owner
                        && e.DefinitionId.Value == "leadership-crisis" && e.SelectedChoiceId == "renew-confidence"
                        && e.ResolvedOn is { } day && day < record.Date && record.Date.Year - day.Year <= 2
                        && IndexFor(world).History[e.TriggeringHistoryId] is [{ Type: "LeadershipCrisisDetected" } cause]
                        && cause.RelatedEntityIds.Contains(owner.Value) && cause.RelatedEntityIds.Contains(decision.IncumbentAtOpening.Value.Value)))
                    throw new InvalidDataException("Confidence ballot has no prior renewal.");
            }
            else
            {
                var last = record.Date;
                for (int i = 5; i <= 6; i++)
                {
                    if (!evidence.Add(ids[i]) || IndexFor(world).History[new EventId(ids[i])] is not [{ Type: "NpcAwayMemberLeft" } exit]
                        || exit.RelatedEntityIds.First() != owner.Value || record.Date.Year - exit.Date.Year >= 5
                        || (i == 5 ? exit.Date != record.Date || exit.RelatedEntityIds.ElementAt(2) != season : exit.Date >= last))
                        throw new InvalidDataException("Travel review needs two separate recent departures.");
                    last = exit.Date;
                }
            }
        }
    }
}
