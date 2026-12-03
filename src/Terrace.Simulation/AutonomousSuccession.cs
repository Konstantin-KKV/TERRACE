using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private const int RetirementCrisisAge = 65;

    /// <summary>Step back if the normal vacancy process already has a prepared member first in line.</summary>
    private bool TryStepBackNpcLeader(Organization organization, Character leader, DateOnly date)
    {
        if (!_autonomousSuccession || date.Year < SupporterIntake.FirstIntakeYear
            || leader.Age(date) < RetirementCrisisAge
            || organization.Members[leader.Id] is not (MembershipStatus.ActiveMember or MembershipStatus.Organizer)
            || !CanSimulateMembershipFor(organization))
            return false;

        if (!_world.Seasons.Any(season => season.CompetitionId == PilotLeagueCalendar.CompetitionId
                && season.Id != PilotLeagueCalendar.FoundingSeasonId && season.Participants.Contains(organization.ClubId)))
            return false;

        // A pending crisis or a formal review already owns the transition.
        if (OpenLeadershipDecision(organization.Id) is not null
            || _world.TriggeredEvents.Any(item => item.OrganizationId == organization.Id && item.ResolvedOn is null
                && _world.EventDefinitions.TryGetValue(item.DefinitionId, out var definition)
                && definition.Trigger == EventTriggerKind.LeadershipCrisis))
            return false;

        var successors = SuccessionCandidates(organization);
        if (successors.Count == 0) return false;
        var successor = successors[0];
        if (organization.Members[successor] is not (MembershipStatus.ActiveMember or MembershipStatus.Organizer)
            || GetCharacter(successor).Age(date) >= RetirementCrisisAge)
            return false;

        _world.Characters[leader.Id] = leader with { SteppedBackOn = date };
        RecordInternal(organization, "NpcLeaderSteppedBack",
            $"{leader.Name} stepped back from leading {organization.Name} and stays on as a veteran.",
            new[] { leader.Id }, leader.Id.Value, organization.Id.Value);
        ChangeMembershipStatus(organization.Id, leader.Id, MembershipStatus.Veteran);
        return true;
    }
}
