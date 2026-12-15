using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public const string NpcSupporterDutyType = "NpcSupporterMatchdayDuty";
    public const string NpcSupporterRoleType = "NpcSupporterRoleEarned";

    public const int DutiesPerRole = 2;

    /// <summary>A generated, recommended member earns responsibilities by working alongside their sponsor at paid fixtures.</summary>
    private void AdvanceNpcMatchdayRoles(Fixture fixture)
    {
        if (!_autonomousMentorship || fixture.Kind != FootballFixtureKind.Club) return;
        var plans = _world.MatchdayPlans
            .Where(item => item.FixtureId == fixture.Id && item.Cost > 0 && item.Outcome is { Attendance: > 1 })
            .OrderBy(item => item.OrganizationId.Value);
        foreach (var plan in plans)
        {
            var organization = GetOrganization(plan.OrganizationId);
            var retirement = PersonalGroupRetirement(organization);
            if (!retirement && !CanSimulateMembershipFor(organization)) continue;

            var attendees = plan.Outcome!.Attendees.ToHashSet();
            foreach (var bid in _world.MembershipCandidacies.Where(item => item.OrganizationId == organization.Id
                         && item.NominatedByNpc && item.AdmittedBy == AdmissionRoute.Recommendation && attendees.Contains(item.CharacterId))
                     .OrderBy(item => item.CharacterId.Value))
            {
                if (bid.Recommendation is not { } sponsor || !attendees.Contains(sponsor.RecommenderId)
                    || _world.Career?.CharacterId == bid.CharacterId || _world.Career?.CharacterId == sponsor.RecommenderId)
                    continue;
                if (retirement && (sponsor.RecommenderId != organization.LeaderId
                    || organization.Members.GetValueOrDefault(bid.CharacterId) != MembershipStatus.RegularMember
                    || EventSuccessors(organization, organization.LeaderId).Any(id => id != bid.CharacterId)
                    || !IntroducedByLeader(organization, bid.CharacterId))) continue;
                if (!_world.History.Any(item => item.Type == SupporterIntake.HistoryType
                    && item.RelatedEntityIds.Contains(bid.CharacterId.Value)))
                    continue;
                EarnMatchdayResponsibility(organization, fixture, bid, sponsor.RecommenderId, attendees.Count);
            }
        }
    }

    private void EarnMatchdayResponsibility(Organization organization, Fixture fixture, MembershipCandidacy bid, CharacterId mentor, int attendance)
    {
        var member = bid.CharacterId;
        if (!organization.Members.TryGetValue(member, out var role)
            || role is not (MembershipStatus.RegularMember or MembershipStatus.ActiveMember)
            || bid.ResolvedOn is not { } admittedOn || admittedOn >= fixture.Date)
            return;

        bool IsForMember(HistoricalEvent item) =>
            item.RelatedEntityIds.FirstOrDefault() == member.Value && item.RelatedEntityIds.Contains(organization.Id.Value);

        var startingDate = admittedOn;
        if (role == MembershipStatus.ActiveMember)
        {
            // A central coordinator plus one steward per coach-sized section.
            // Duties towards an organizer post resume when attendance grows
            // or a previous steward steps back. Keep all earlier promotions.
            if (_contextualEvents)
            {
                var capacity = MatchdayPlanCatalog.PilotOptions.Single(o => o.Id == MatchdayPlanCatalog.AwayCharter).Capacity!.Value;
                int posts = 1 + (attendance + capacity - 1) / capacity;
                if (organization.Members.Values.Count(status => status == MembershipStatus.Organizer) >= posts) return;
            }
            var firstRole = _world.History.LastOrDefault(item => item.Type == NpcSupporterRoleType && IsForMember(item));
            if (firstRole is null || firstRole.Date >= fixture.Date) return;
            startingDate = firstRole.Date;
        }

        var duties = _world.History.Where(item => item.Type == NpcSupporterDutyType && item.Date > startingDate
            && item.RelatedEntityIds.Contains(mentor.Value) && IsForMember(item)).ToList();
        if (duties.Any(item => item.Date == fixture.Date)) return;
        var dutyText = $"{GetCharacter(member).Name} helped {GetCharacter(mentor).Name} with group duties at {FixtureLabel(fixture)}.";
        var duty = AddRestrictedHistory(NpcSupporterDutyType, dutyText, new[] { organization.Id },
            member.Value, mentor.Value, organization.Id.Value, fixture.Id.Value);
        AddMemories(new[] { member, mentor }, duty, dutyText, 3, true);
        if (duties.Count + 1 < DutiesPerRole) return;

        var next = role == MembershipStatus.RegularMember ? MembershipStatus.ActiveMember : MembershipStatus.Organizer;
        ChangeMembershipStatus(organization.Id, member, next);
        if (next == MembershipStatus.Organizer) GetCharacter(member).Skills.Add(CharacterSkill.Logistics);
        var responsibility = next == MembershipStatus.ActiveMember ? "an active member's duties" : "an organizer's duties";
        AddRestrictedHistory(NpcSupporterRoleType,
            $"{GetCharacter(member).Name} took on {responsibility} after working with {GetCharacter(mentor).Name}.",
            new[] { organization.Id }, member.Value, mentor.Value, organization.Id.Value, fixture.Id.Value, duty.Id.Value);
    }
}
