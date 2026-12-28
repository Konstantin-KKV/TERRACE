namespace Terrace.Core;

// Recruitment, beliefs, policy disputes, and leadership decisions (master specification sections 17-27, 36, 39).
//
// As in the Relationship Iceberg, truth and knowledge are kept apart:
//  * Truth: SupporterBackground ties, CharacterBelief values, and HiddenMotive records describe what is actually the case.
//    A tie or belief carries its own flag saying whether it is openly known.
//  * Knowledge: a PolicyDispute stores only the stances members have declared; a MembershipCandidacy stores only what was
//    asked and answered. Player-facing views are projected from declared and known inputs; votes and consent use the truth.
// Authority and factions are never stored: they are derived from these inputs and the membership on every read.

public readonly record struct CandidacyId(Guid Value);

public readonly record struct PolicyDisputeId(Guid Value);

public readonly record struct LeadershipDecisionId(Guid Value);

/// <summary>How a supporter came to the organization's attention (master specification section 25).</summary>
public enum RecruitmentSource
{
    FriendOfMember,
    MatchGoingSupporter,
    YoungSupporter,
    CommunityActivity,
    UniversityNetwork,
    FormerMember,
    OtherOrganization
}

/// <summary>
/// A personal tie that predates the campaign. It becomes an ordinary <see cref="Relationship"/> edge when the supporter is
/// nominated to an organization; until then it is only read to show known acquaintances.
/// </summary>
public sealed record BackgroundTie(CharacterId From, CharacterId To, int Trust, int Affinity, bool IsKnown);

/// <summary>
/// What is on record about an unaffiliated supporter. <see cref="PublicRecord"/> is what anyone on the stand could tell you and
/// <see cref="StatedMotivation"/> is what the supporter says when asked; neither is a private motive.
/// </summary>
public sealed record SupporterBackground(CharacterId CharacterId, RecruitmentSource Source, string PublicRecord, string StatedMotivation)
{
    public IReadOnlyList<BackgroundTie> Ties { get; init; } = Array.Empty<BackgroundTie>();
    public DataProvenance Provenance { get; init; } = DataProvenance.Fictional;
}

/// <summary>A subset of the belief dimensions of master specification section 36. They are independent axes, not one slider.</summary>
public enum BeliefDimension { SupporterIndependence, Traditionalism, InstitutionalTrust, PoliticalActivism }

/// <summary>
/// One character's view on one dimension, -100..100. <see cref="IsDeclared"/> says whether the character is openly known to hold
/// it; an undeclared belief is private until the character states a position.
/// </summary>
public sealed record CharacterBelief(CharacterId CharacterId, BeliefDimension Dimension, int Value, bool IsDeclared)
{
    public DataProvenance Provenance { get; init; } = DataProvenance.Fictional;
}

public enum CandidacyStatus { Open, Admitted, Declined }

/// <summary>The ways a bid for membership can qualify. Each has a different cost; see the simulation's admission rule.</summary>
public enum AdmissionRoute { Recommendation, TrialMatchday, Waiver }

/// <summary>A member put their name to the bid.</summary>
public sealed record CandidacyRecommendation(CharacterId RecommenderId, DateOnly RecordedOn, EventId HistoryId)
{
    public HomeReference? Home { get; init; }
}

/// <summary>A member was asked to vouch and did not. The same member is not asked again for the same bid.</summary>
public sealed record RecommendationRefusal(CharacterId MemberId, DateOnly On, EventId HistoryId);

/// <summary>The leader in office set the admission rule aside for this bid, on their own responsibility.</summary>
public sealed record AdmissionWaiver(CharacterId LeaderId, DateOnly On, EventId HistoryId);

/// <summary>The settlement in force at nomination. Older bids keep their original terms.</summary>
public sealed record AdmissionArticle(EventId Motion, PolicyPosition Rule)
{
    public const string Policy = "open-terrace-admission";
}

/// <summary>
/// One bid for membership, from nomination to the decision. Everything asked and answered is appended here, so a reloaded
/// campaign continues from the same state and cannot ask, waive, or admit twice.
/// </summary>
public sealed record MembershipCandidacy(
    CandidacyId Id,
    OrganizationId OrganizationId,
    CharacterId CharacterId,
    DateOnly NominatedOn,
    EventId NominationHistoryId)
{
    public AdmissionArticle? Article { get; init; }
    public bool NominatedByNpc { get; init; }
    public CandidacyRecommendation? Recommendation { get; init; }
    public IReadOnlyList<RecommendationRefusal> Refusals { get; init; } = Array.Empty<RecommendationRefusal>();
    public AdmissionWaiver? Waiver { get; init; }
    public CandidacyStatus Status { get; init; } = CandidacyStatus.Open;
    /// <summary>The route the admission was recorded under; null unless admitted.</summary>
    public AdmissionRoute? AdmittedBy { get; init; }
    public DateOnly? ResolvedOn { get; init; }
    public EventId? ResolutionHistoryId { get; init; }

    public bool IsOpen => Status == CandidacyStatus.Open;

    // A career may start after a group-mode trial, even on the same day.
    public bool AppliedInPerson(PersonalCareer? career) => career?.CharacterId == CharacterId &&
        career.Commitments.Any(c => c.Kind == CareerCommitmentKind.Apply && c.Subject == Id.Value);
}

public enum PolicyPosition { For, Against, Uncommitted }

public enum PolicyDisputeStatus { Open, Settled, Lapsed }

/// <summary>What a member has said about a disputed policy. A member with no entry has not said.</summary>
public sealed record DeclaredStance(CharacterId CharacterId, PolicyPosition Position, DateOnly DeclaredOn);

/// <summary>
/// A policy question an organization is arguing about. The wording and the principle each side would write down are copied
/// from the catalog when the question is raised. Only declared stances are stored; what a member really thinks is read from
/// their <see cref="CharacterBelief"/> on <see cref="Dimension"/> when they vote or are asked.
/// </summary>
public sealed record PolicyDispute(
    PolicyDisputeId Id,
    OrganizationId OrganizationId,
    string PolicyId,
    string Title,
    BeliefDimension Dimension,
    bool ForWhenPositive,
    string ForLabel,
    string AgainstLabel,
    string ForPrinciple,
    string AgainstPrinciple,
    DateOnly RaisedOn,
    EventId RaisedHistoryId)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public StandPetition? Petition {get;init;}
    public IReadOnlyList<DeclaredStance> DeclaredStances { get; init; } = Array.Empty<DeclaredStance>();
    public DateOnly? LastConsultedOn { get; init; }
    public PolicyDisputeStatus Status { get; init; } = PolicyDisputeStatus.Open;
    public PolicyPosition? SettledPosition { get; init; }
    // For a lapsed motion these two fields record closure, with no adopted position.
    public const int MaximumInconclusiveBallots = 3;
    public DateOnly? SettledOn { get; init; }
    public EventId? SettledHistoryId { get; init; }

    public bool IsOpen => Status == PolicyDisputeStatus.Open;

    public string Label(PolicyPosition position) => position switch
    {
        PolicyPosition.For => ForLabel,
        PolicyPosition.Against => AgainstLabel,
        _ => "Undecided"
    };
}

public enum LeadershipDecisionCause
{
    /// <summary>The organization chose to review its leadership.</summary>
    CalledByOrganization,
    /// <summary>A bloc opposing the leader on a disputed policy came to outweigh the leader's side.</summary>
    Challenge
}

public enum LeadershipApproach
{
    /// <summary>The leader in office settles it alone. Only a single-leader organization allows this.</summary>
    DecideByOffice,
    /// <summary>A named person and concessions are put to those who decide; it stands only with enough consent.</summary>
    Negotiate,
    /// <summary>Two or more eligible candidates are put to a formal vote of those who decide.</summary>
    Vote
}

public enum LeadershipOutcomeKind { Retained, Succession }

/// <summary>What is offered in a settlement: who would lead, a commitment on the open policy dispute, and a role for one member.</summary>
public sealed record LeadershipSettlementTerms(CharacterId CandidateId, PolicyPosition? PolicyCommitment, CharacterId? RoleOfferedTo);

/// <summary>
/// One decider's recorded answer. In a vote <see cref="ChoiceId"/> is the candidate voted for; in a settlement it is the
/// proposed leader when consent was given and null when it was withheld.
/// </summary>
public sealed record LeadershipBallot(CharacterId VoterId, CharacterId? ChoiceId, int Weight);

/// <summary>
/// A member left dissatisfied by the outcome. <see cref="Voiced"/> is false when the member never said so; an unvoiced
/// disagreement is real (it changes how the member regards the leader) but is not shown to the organization.
/// </summary>
public sealed record LeadershipDisagreement(CharacterId CharacterId, string Reason, bool Voiced);

/// <summary>A settlement that was put to the deciders and did not gather enough consent. The decision stays open.</summary>
public sealed record LeadershipAttempt(
    DateOnly On,
    LeadershipSettlementTerms Terms,
    int ConsentWeight,
    int RequiredWeight,
    int TotalWeight,
    IReadOnlyList<CharacterId> Withheld,
    EventId HistoryId);

/// <summary>How an open leadership decision ended, with everything needed to explain it later.</summary>
public sealed record LeadershipOutcome(
    LeadershipOutcomeKind Kind,
    CharacterId LeaderId,
    LeadershipApproach Approach,
    GovernanceKind Governance,
    int Legitimacy,
    IReadOnlyList<LeadershipBallot> Ballots,
    LeadershipSettlementTerms? Terms,
    IReadOnlyList<LeadershipDisagreement> Disagreements,
    DateOnly ConcludedOn,
    EventId HistoryId,
    EventId? SuccessionHistoryId)
{
    public ElectionSheet? Election { get; init; }
}

/// <summary>
/// A leadership question that is open until it ends in a succession or a completed decision to retain the leader. At most one
/// is open per organization. While one is open, no other route may fill the office.
/// </summary>
public sealed record LeadershipDecision(
    LeadershipDecisionId Id,
    OrganizationId OrganizationId,
    DateOnly OpenedOn,
    LeadershipDecisionCause Cause,
    EventId OpenedHistoryId)
{
    public CharacterId? IncumbentAtOpening { get; init; }
    public CharacterId? ChallengerId { get; init; }
    public PolicyDisputeId? DisputeId { get; init; }
    public IReadOnlyList<LeadershipAttempt> FailedAttempts { get; init; } = Array.Empty<LeadershipAttempt>();
    public LeadershipOutcome? Outcome { get; init; }

    public bool IsOpen => Outcome is null;
}
