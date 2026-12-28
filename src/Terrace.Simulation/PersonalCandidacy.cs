using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private const string PersonalForecast = "CareerChallengeForecast";
    private const string PersonalLead = "CareerChallengeFavoured";

    // The projected vote uses declared stances and known ties only. Never inspect a hidden
    // preference to decide whether a player can stand. The actual ballot is still independent.
    private (CharacterId[] Supporters, bool Leading) VisibleBacking(Organization group, CharacterId challenger)
    {
        var context = Politics(group);
        var candidates = ChallengerBallot(LeadershipCandidates(group), challenger);
        var letters=LettersFor(context,candidates);
        var projected = Electorate(context).Select(v => new LeadershipBallot(v.Id,
            VoteOf(context, v.Id, candidates, true,letters), v.Weight)).ToArray();
        return (projected.Where(b => b.ChoiceId == challenger).Select(b => b.VoterId).ToArray(),
            VoteWinner(context, candidates, projected) == challenger);
    }

    private void RecordPersonalBacking(Organization group, CharacterId challenger, LeadershipDecision decision)
    {
        if (group.Governance == GovernanceKind.SingleLeader && group.LeaderId != null) return;
        var (supporters, leading) = VisibleBacking(group, challenger);
        // Store the forecast alongside the decision. Reloading must not turn a disappointing
        // result caused by private preferences into an unlimited supply of identical attempts.
        var related = new[] { group.Id.Value, decision.Id.Value }.Concat(supporters.Select(s => s.Value)).ToArray();
        AddRestrictedHistory(leading ? PersonalLead : PersonalForecast,
            $"{Name(challenger)} had {supporters.Length} projected votes from known support when the challenge opened.",
            new[] { group.Id }, related);
    }

    private string? PersonalRematchBlock(PersonalCareer career, Organization group)
    {
        if (group.LeaderId == null) return null;
        var bid = career.Commitments.LastOrDefault(c => c.Kind == CareerCommitmentKind.StandForOffice
            && c.OrganizationId == group.Id);
        if (bid == null) return null;
        var previous = _world.LeadershipDecisions.LastOrDefault(d => d.Id.Value == bid.Subject);
        var challenger = career.CharacterId;
        if (previous?.Outcome is not { } result
            || result.LeaderId == challenger || result.LeaderId != group.LeaderId || result.Governance != group.Governance)
            return null;
        if (result.Approach == LeadershipApproach.DecideByOffice)
            return "The sitting leader alone decides. A challenge needs an election or a vacancy.";
        if (result.Approach != LeadershipApproach.Vote) return null;

        var electorate = Electorate(Politics(group));
        if (!result.Ballots.Select(b => b.VoterId).ToHashSet().SetEquals(electorate.Select(e => e.Id)))
            return null;
        var record = _world.History.LastOrDefault(h => h.Type is PersonalForecast or PersonalLead
            && h.RelatedEntityIds.Contains(previous.Id.Value));
        // Older careers have only the published tally. No individual private ballot is revealed.
        int previousSupport = record == null ? result.Ballots.Count(b => b.ChoiceId == challenger)
            : record.RelatedEntityIds.Count - 2;
        var (supporters, leading) = VisibleBacking(group, challenger);
        if (supporters.Length > previousSupport || leading && record?.Type != PersonalLead) return null;
        return "Your last challenge lost. Gain visible support or a stronger tie-break, or wait for a change of voters or leader.";
    }
}
