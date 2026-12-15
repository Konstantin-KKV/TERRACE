using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public const string NpcContactFaded = "NpcContactFaded";

    // Lack of evidence is not evidence of absence. The original witness
    // must actually have travelled in both seasons. One shared fixture,
    // including a home game, is enough to keep the acquaintance alive.
    private void ReviewLostContacts(LeagueSeason season, ILookup<OrganizationId, MatchdayPlan> visits, DateOnly day)
    {
        var candidates = _world.OrganizationRelationships.Where(e =>
                e is { Trust: >= 0, Reliability: >= 0, Affinity: > 0, LastHistoryId: not null }
                && e.LastChangedOn?.Year < day.Year - 1 && visits.Contains(e.From))
            .OrderBy(e => e.From.Value).ThenBy(e => e.To.Value).ToArray();
        if (candidates.Length == 0) return;
        var prior = _world.Seasons.FirstOrDefault(s => s.CompetitionId == season.CompetitionId && s.CompletedOn?.Year == day.Year - 1);
        if (prior is null) return;
        var previousFixtures = prior.FixtureIds.ToHashSet();
        var previous = _world.MatchdayPlans
            .Where(p => previousFixtures.Contains(p.FixtureId) && p.Outcome is { Attendance: > 0 })
            .ToLookup(p => p.OrganizationId);
        var ids = candidates.Select(e => e.LastHistoryId!.Value).ToHashSet();
        var sources = _world.History.Where(h => h.Type == "NpcReturningContingent" && ids.Contains(h.Id)).ToLookup(h => h.Id);
        foreach (var edge in candidates)
        {
            if (sources[edge.LastHistoryId!.Value].FirstOrDefault() is not { } meeting
                || meeting.Date != edge.LastChangedOn || meeting.RestrictedTo is not { Count: 1 }
                || !meeting.RestrictedTo.Contains(edge.From)
                || meeting.RelatedEntityIds.ToArray() is not [var from, var to, _, var person, _, _, _, _]
                || from != edge.From.Value || to != edge.To.Value) continue;
            var group = GetOrganization(edge.From);
            var other = GetOrganization(edge.To);
            var witness = new CharacterId(person);
            if (_world.IsDissolved(other.Id) || !CanSimulateMembershipFor(group)
                || !group.Members.TryGetValue(witness, out var role) || !WorldState.IsCurrentMember(role)
                || !season.Participants.Contains(other.ClubId) || !prior.Participants.Contains(other.ClubId)) continue;

            MatchdayOutcome? MissedContact(ILookup<OrganizationId, MatchdayPlan> games)
            {
                var trips = games[group.Id];
                if (trips.Select(p => p.FixtureId).Intersect(games[other.Id].Select(p => p.FixtureId)).Any()) return null;
                return trips.Where(p => p is { Venue: MatchdayVenue.Away, Cost: > 0 } && p.Outcome!.Attendees.Contains(witness))
                    .OrderBy(p => p.FixtureId.Value).Select(p => p.Outcome).FirstOrDefault();
            }
            if (MissedContact(previous) is not { } first || MissedContact(visits) is not { } second) continue;
            var record = AddRestrictedHistory(NpcContactFaded,
                $"{Name(witness)} travelled in two consecutive seasons without seeing {other.Name}. The groups are less familiar now.",
                [group.Id], from, to, season.Id.Value, person, meeting.Id.Value, prior.Id.Value,
                first.HistoryId.Value, second.HistoryId.Value);
            AddMemories([witness], record, record.Description, 2, true);
            // Only reverse one point once. The replacement history source
            // prevents further decay until a new witnessed reunion.
            ShiftOrganizationRelationship(group, other, 0, -1, 0, record.Id);
        }
    }
}
