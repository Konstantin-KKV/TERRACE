using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    // Match the manager's two transitions, preserving the NPC's own election
    // and nomination processes. Membership survives withdrawal from duties.
    private void ReviewNpcElders(Organization group, LeagueSeason season, IEnumerable<MatchdayPlan> visits)
    {
        var day = _world.CurrentDate;
        if (!_contextualEvents || !_autonomousSuccession || !season.IsComplete || season.CompletedOn != day
            || !season.Participants.Contains(group.ClubId) || !CanSimulateMembershipFor(group)) return;

        var eligible = group.Members.Where(m => m.Key != group.LeaderId
            && m.Value is MembershipStatus.RegularMember or MembershipStatus.ActiveMember
                or MembershipStatus.Organizer or MembershipStatus.Veteran)
            .Select(m => GetCharacter(m.Key)).Where(c => c.Age(day) >= RetirementCrisisAge)
            .OrderBy(c => c.BirthDate).ThenBy(c => c.Id.Value).ToList();
        if (eligible.Count == 0 || LeadershipQuestionPending(group.Id) || OpenDispute(group.Id) != null
            || _world.MatchdayPlans.Any(p => p.OrganizationId == group.Id && p.Outcome == null && p.Cancellation == null)
            || _world.Choreographies.Any(c => c.Involves(group.Id) && c.Outcome == null && c.Cancellation == null)) return;

        // The season review provides only settled visits to this competition's fixtures.
        var paid = visits.Where(p => p.Cost > 0 && p.Cancellation == null && p.Outcome != null).ToList();
        var support = paid.SelectMany(p => p.Outcome!.Attendees).ToLookup(id => id);
        var roster = MatchdayRoster(group).ToHashSet();
        if (!roster.Any(id => GetCharacter(id).Age(day) < RetirementCrisisAge && support.Contains(id))) return;
        var sponsors = _world.MembershipCandidacies.Where(b => b.OrganizationId == group.Id && b.IsOpen
            && b.Recommendation != null).Select(b => b.Recommendation!.RecommenderId).ToHashSet();
        foreach (var person in eligible)
        {
            var id = person.Id;
            if (sponsors.Contains(id) || !support.Contains(id) || person.SteppedBackOn == day) continue;
            bool retiring = group.Members[id] == MembershipStatus.Veteran;
            if (retiring ? person.Age(day) < 75 || roster.Count <= 3
                         : person.SteppedBackOn != null || support[id].Count() < 2) continue;
            var visit = paid.FirstOrDefault(p => (!retiring || p.Venue == MatchdayVenue.Home) && p.Outcome!.Attendees.Contains(id));
            if (visit == null) continue;
            if (retiring)
            {
                ChangeMembershipStatus(group.Id, id, MembershipStatus.InactiveMember);
                roster.Remove(id);
            }
            else
            {
                _world.Characters[id] = person with { SteppedBackOn = day };
                ChangeMembershipStatus(group.Id, id, MembershipStatus.Veteran, retirement: true);
            }
            var note = AddRestrictedHistory(retiring ? SeasonOffice.Retired : SeasonOffice.Veteran,
                retiring ? $"{person.Name} retired from regular duties after a final home season. The register keeps their history."
                    : $"{person.Name} handed over travel duties and stayed to mentor at home.",
                [group.Id], group.Id.Value, id.Value, season.Id.Value, visit.Outcome!.HistoryId.Value);
            AddMemories([id],note,note.Description,3,true);
        }
    }
}
