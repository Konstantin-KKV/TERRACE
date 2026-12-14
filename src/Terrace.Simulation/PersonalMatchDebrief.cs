using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>One place beside the sponsor per paid match. The group retains every role and office decision.</summary>
public sealed record MatchDebrief(MatchdayPlan Plan, CharacterId Learner, MembershipStatus NextRole, int Completed);

public sealed partial class CampaignSimulator
{
    private IEnumerable<MatchDebrief> DebriefOpportunities(PersonalCareer career, Organization group)
    {
        if (!group.Members.TryGetValue(career.CharacterId, out var host)
            || host is not (MembershipStatus.Organizer or MembershipStatus.Veteran)) yield break;
        var today = _world.CurrentDate;
        var plans = _world.MatchdayPlans.Where(p => p.OrganizationId == group.Id && p.Cost > 0
            && p.Outcome is { } result && result.ResolvedOn < today
            && today.DayNumber - result.ResolvedOn.DayNumber <= PersonalCareer.DebriefDays
            && result.Attendees.Contains(career.CharacterId)).OrderBy(p => p.Outcome!.ResolvedOn).ToArray();
        if (plans.Length == 0) yield break;

        var reviews = career.Commitments.Where(c => c.Kind == CareerCommitmentKind.MatchDebrief
            && c.OrganizationId == group.Id).ToArray();
        var used = reviews.Select(c => c.Subject).ToHashSet();
        var admitted = _world.MembershipCandidacies.Where(b => b.OrganizationId == group.Id
            && b.Status == CandidacyStatus.Admitted && b.Recommendation?.RecommenderId == career.CharacterId)
            .ToDictionary(b => b.Id.Value);
        foreach (var pledge in career.Commitments.Where(c => c.Kind == CareerCommitmentKind.VouchForTrainee
                     && c.OrganizationId == group.Id))
        {
            if (pledge.Subject is not { } id || !admitted.TryGetValue(id, out var bid) || bid.ResolvedOn is not { } since
                || !group.Members.TryGetValue(bid.CharacterId, out var role)
                || role is not (MembershipStatus.RegularMember or MembershipStatus.ActiveMember)) continue;
            var count = reviews.Count(c => c.Counterpart == bid.CharacterId);
            // Never overwrite an independent promotion or demotion in organization mode.
            if (count >= 2 * DutiesPerRole || (count < DutiesPerRole) != (role == MembershipStatus.RegularMember)) continue;
            var plan = plans.FirstOrDefault(p => !used.Contains(p.Id.Value) && p.Outcome!.ResolvedOn > since
                && p.Outcome.Attendees.Contains(bid.CharacterId) && GetFixture(p.FixtureId).Kind == FootballFixtureKind.Club);
            if (plan is not null)
                yield return new MatchDebrief(plan, bid.CharacterId,
                    role == MembershipStatus.RegularMember ? MembershipStatus.ActiveMember : MembershipStatus.Organizer, count % DutiesPerRole);
        }
    }

    private string ReviewMatchWithTrainee(PersonalCareer career, Organization group, CharacterId learner, out Guid? subject)
    {
        var offer = DebriefOpportunities(career, group).Single(d => d.Learner == learner);
        var plan = offer.Plan;
        subject = plan.Id.Value;
        var promoted = offer.Completed + 1 == DutiesPerRole;
        var report = $"{Name(learner)} reviewed {FixtureLabel(GetFixture(plan.FixtureId))} with {Name(career.CharacterId)}.";
        if (promoted)
        {
            ChangeMembershipStatus(group.Id, learner, offer.NextRole);
            report += offer.NextRole == MembershipStatus.ActiveMember
                ? " The group entrusted them with active duties." : " The group gave them an organizing role.";
        }
        var record = AddRestrictedHistory("MatchdayDebrief", report, [group.Id],
            learner.Value, career.CharacterId.Value, group.Id.Value, plan.Id.Value, plan.Outcome!.HistoryId.Value);
        AddMemories([learner, career.CharacterId], record, report, promoted ? 4 : 2, true);
        return report;
    }
}
