using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    // Voting to hear proposals says nothing about the next print. Only an
    // actual appeal under this rule or a binding ban can create a conflict.
    private int StandDirection(OrganizationId owner) => _world.Decision(owner)?.SettledPosition switch
    {
        PolicyPosition.For => -1,
        PolicyPosition.Against when StandRecordOf(owner).Practice == StandPractice.Campaigning => 1,
        _ => 0
    };

    private static bool FirmConcern(CivicOpinion view) => view.Salience == Importance.High ||
        view.Salience == null && Math.Abs(view.Weight ?? 0) >= GovernancePolicy.StrongStance;

    private CivicOpinion CampaignView(CharacterId person) =>
        new CivicProfile(_world,person).Opinion(CivicTopic.PoliticalActivism);

    // Dossiers can repeat the position, never how strongly it is felt.
    public bool PublicDifference(OrganizationId owner, CharacterId person)
    {
        var direction = StandDirection(owner);
        return direction != 0 && CampaignView(person).Statement()?.Direction == -direction;
    }

    private bool OpenConcern(int direction, CharacterId person)
    {
        if (direction == 0) return false;
        var view = CampaignView(person);
        return view.Statement()?.Direction == -direction && FirmConcern(view);
    }

    // Only rank applications that already qualified. A strong recommendation,
    // a sole sponsor or an urgent succession can still bring someone in.
    private int NominationPriority(int direction, CharacterId person, int trust) =>
        trust - (OpenConcern(direction, person) ? 5 : 0);

    // Where several ordinary members have been excluded equally often,
    // a trusted friend can persuade a dissenter to wait their turn.
    private bool DeparturePriority(Organization group, int direction, CharacterId member) =>
        OpenConcern(direction, member) && !_world.Relationships.Any(tie =>
            tie.From == member && tie.To != member && tie.Trust >= GovernancePolicy.RecommendationTrust &&
            group.Members.TryGetValue(tie.To, out var status) && WorldState.IsCurrentMember(status) &&
            status != MembershipStatus.InactiveMember);

    // A real disagreement with an announced platform can cost a close vote.
    // The forecast must not disclose a player's private level of concern.
    private int PlatformCost(int direction, CharacterId voter, CharacterId candidate, bool knownOnly)
    {
        if (direction == 0 || voter == candidate) return 0;
        var own = CampaignView(voter);
        if (!FirmConcern(own) || own.Direction is not (1 or -1) ||
            knownOnly && (own.Source == StatementSource.Personal || own.Statement() == null)) return 0;
        return CampaignView(candidate).Statement()?.Direction == -own.Direction ? 6 : 0;
    }
}
