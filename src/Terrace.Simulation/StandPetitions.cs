using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    // One of the people who objected in the previous minutes can second a
    // fresh request. Only current, public agreement can sustain the circle.
    public StandPetition? PetitionFor(OrganizationId group)
    {
        if (_world.Career is not { IsPersonalMode:true } || PersonalAgendaBlock(group,TerraceMandate.Id)!=null ||
            _world.Decision(group) is not { SettledHistoryId:{ } prior, SettledPosition:{ } result } ruling)
            return null;
        var career=ActiveCareer();
        var proposer=career.CharacterId;
        var voters=VotingMembers(GetOrganization(group)).ToHashSet();
        var side=result==PolicyPosition.For ? PolicyPosition.Against : PolicyPosition.For;
        bool Signs(CharacterId id)=>voters.Contains(id) &&
            BeliefOf(id,BeliefDimension.PoliticalActivism) is { IsDeclared:true } && TrueStance(ruling,id)==side;
        if (career.PersonalView(CivicTopic.PoliticalActivism) is not { Audience:Disclosure.Open } ||
            !Signs(proposer)) return null;
        foreach (var earlier in ruling.DeclaredStances.OrderBy(s=>s.DeclaredOn).ThenBy(s=>s.CharacterId.Value))
        {
            var friend=earlier.CharacterId;
            if (friend==proposer || earlier.Position!=side || !Signs(friend)) continue;
            bool Trusts(CharacterId from,CharacterId to)=>_world.Relationships.Any(t=>t.From==from && t.To==to &&
                t.IsKnown && t.Trust>=GovernancePolicy.RecommendationTrust);
            var pair=new StandPetition(group,prior,proposer,friend,side);
            if (Trusts(friend,proposer) && Trusts(proposer,friend) && pair.Met(career,_world.CurrentDate,_=>true))
                return pair;
        }
        return null;
    }

    public PolicyDispute TablePetition(StandPetition pair)
    {
        ArgumentNullException.ThrowIfNull(pair);
        if (PetitionFor(pair.Group)!=pair)
            throw new InvalidOperationException("Recheck both signers, recent meetings and the current rule.");
        var organization=GetOrganization(pair.Group);
        var question=RecordPolicyQuestion(organization,TerraceMandate.Id,pair);
        RecordDuty(organization,CareerDutyKind.TableQuestion,question.Id.Value,$"Tabled {question.Title} for the members.");
        return question;
    }

    // Only the aggregate ballot is public. A hesitant, undeclared peer may
    // back a trusted delegation. This never approves artwork.
    private bool SupportsDelegation(StandPetition pair,CharacterId voter,PolicyPosition vote,
        IReadOnlySet<CharacterId> voters)
    {
        if (vote!=pair.Side || voter==pair.Proposer || voter==pair.Second ||
            !voters.Contains(pair.Second)) return false;
        if (BeliefOf(voter,BeliefDimension.PoliticalActivism) is not { IsDeclared:false } opinion ||
            Math.Abs(opinion.Value)>=GovernancePolicy.StrongStance) return false;
        return _world.Relationships.Any(t=>t.From==voter && (t.To==pair.Proposer || t.To==pair.Second) &&
            t.IsKnown && t.Trust>=GovernancePolicy.RecommendationTrust);
    }
}
