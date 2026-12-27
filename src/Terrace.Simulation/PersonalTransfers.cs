using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public CareerCommitment LeaveGroup(OrganizationId group,DepartureReason? reason)
    {
        var c=ActiveCareer();
        if(reason is { } why && (!Enum.IsDefined(why) ||
            GetOrganization(group).Members.GetValueOrDefault(c.CharacterId)==MembershipStatus.Candidate))
            throw new InvalidOperationException("Only a current member may note a personal reason for leaving.");
        EventId? minutes = null;
        if (reason == DepartureReason.Mandate)
            minutes = DepartureNote.Disagreed(_world,group)
                ?? throw new InvalidOperationException("No opposing personal vote on the current stand rule.");
        DoCareerChoice(CareerCommitmentKind.Resign,group);
        var exit=c.Commitments[^1];
        if(reason==null) return exit;
        exit=exit with {Reason=reason};
        c.Commitments[^1]=exit;
        _world.History.Add(DepartureNote.Entry(c,exit,minutes));
        return exit;
    }

    // A reference travels only between a parent and its current branch. It helps
    // someone the receiving member has already met. It is never a membership waiver.
    public Organization? ServiceReference(OrganizationId target)
    {
        if (_world.Career is not { IsPersonalMode: true } career || _world.IsDissolved(target)) return null;
        var last = career.Commitments.LastOrDefault(c => c.Kind == CareerCommitmentKind.Resign);
        if (last?.OrganizationId is not { } old || last.Reason is DepartureReason.Independent or DepartureReason.Mandate ||
            old == target || _world.IsDissolved(old) ||
            !_world.RegionalBranches.Any(b => b.IsAffiliated &&
                (b.ParentId == old && b.BranchOrganizationId == target || b.ParentId == target && b.BranchOrganizationId == old)))
            return null;
        var group = GetOrganization(old);
        if (group.Members.GetValueOrDefault(career.CharacterId) != MembershipStatus.FormerMember ||
            !career.Commitments.Any(c => c.Kind == CareerCommitmentKind.HelpGroup && c.OrganizationId == old &&
                c.On <= last.On && _world.CurrentDate.DayNumber - c.On.DayNumber <= 90)) return null;
        return group;
    }

    private bool RecognizesService(Organization group, CharacterId applicant, Relationship? tie)
    {
        return _world.Career?.CharacterId == applicant &&
            tie is { IsKnown:true, Trust: >= 12 and < GovernancePolicy.RecommendationTrust } &&
            ServiceReference(group.Id) != null;
    }
}
