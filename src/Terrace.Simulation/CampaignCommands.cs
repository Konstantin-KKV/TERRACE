using Terrace.Core;

namespace Terrace.Simulation;

public abstract record CampaignCommand;

public sealed record RecruitMemberCommand(OrganizationId OrganizationId, CharacterId CharacterId) : CampaignCommand;
public sealed record NominateCandidateCommand(OrganizationId OrganizationId, CharacterId CharacterId) : CampaignCommand;
public sealed record ChangeMembershipStatusCommand(OrganizationId OrganizationId, CharacterId CharacterId, MembershipStatus Status) : CampaignCommand;
public sealed record SetRelationshipCommand(CharacterId From, CharacterId To, int Trust, int Affinity, bool IsKnown) : CampaignCommand;
public sealed record DecideGovernanceCommand(OrganizationId OrganizationId, GovernanceKind Governance) : CampaignCommand;
public sealed record SpendCommand(OrganizationId OrganizationId, decimal Amount, string Purpose) : CampaignCommand;
public sealed record SetLeadershipConfidenceCommand(OrganizationId OrganizationId, int Confidence) : CampaignCommand;
public sealed record SetLeaderCommand(OrganizationId OrganizationId, CharacterId CharacterId) : CampaignCommand;
public sealed record ResolveEventCommand(TriggeredEventId EventId, string ChoiceId) : CampaignCommand;
public sealed record ConfirmMatchdayPlanCommand(OrganizationId OrganizationId, FixtureId FixtureId, string OptionId) : CampaignCommand;
/// <summary>Confirms and pays for a choreography the organization prepares on its own.</summary>
public sealed record ConfirmChoreographyCommand(OrganizationId OrganizationId, FixtureId FixtureId, string LayoutId) : CampaignCommand;
public sealed record CancelChoreographyCommand(OrganizationId OrganizationId, FixtureId FixtureId, string Reason) : CampaignCommand;
/// <summary>Proposes a joint choreography to another organization; an accepted proposal confirms and pays for it on both sides.</summary>
public sealed record ProposeJointChoreographyCommand(OrganizationId OrganizationId, FixtureId FixtureId, string LayoutId, OrganizationId PartnerOrganizationId) : CampaignCommand;
/// <summary>The observer pays for discreet inquiries about another organization and learns one new unconfirmed claim.</summary>
public sealed record InquireAboutOrganizationCommand(OrganizationId ObserverId, OrganizationId SubjectId) : CampaignCommand;
/// <summary>The observer pays to host another organization at a public meeting (trust building).</summary>
public sealed record HoldOpenMeetingCommand(OrganizationId ObserverId, OrganizationId SubjectId) : CampaignCommand;
/// <summary>The observer checks one of its own claims with a second source or by asking the subject directly.</summary>
public sealed record CorroborateClaimCommand(OrganizationId ObserverId, KnowledgeClaimId ClaimId, EvidenceMethod Method) : CampaignCommand;
/// <summary>Asks one member to vouch for a candidate's open bid. The answer is recorded either way.</summary>
public sealed record SeekRecommendationCommand(OrganizationId OrganizationId, CharacterId CharacterId, CharacterId MemberId) : CampaignCommand;
/// <summary>The leader in office sets the admission rule aside for one open bid, at a cost in leadership confidence.</summary>
public sealed record WaiveAdmissionRuleCommand(OrganizationId OrganizationId, CharacterId CharacterId) : CampaignCommand;
/// <summary>Admits a candidate whose bid qualifies.</summary>
public sealed record AdmitCandidateCommand(OrganizationId OrganizationId, CharacterId CharacterId) : CampaignCommand;
/// <summary>Turns a candidate's bid down.</summary>
public sealed record DeclineCandidateCommand(OrganizationId OrganizationId, CharacterId CharacterId) : CampaignCommand;
/// <summary>Puts a policy question from the catalog in front of the organization.</summary>
public sealed record RaisePolicyQuestionCommand(OrganizationId OrganizationId, string PolicyId) : CampaignCommand;
/// <summary>Asks members who have not yet spoken where they stand on the open policy question.</summary>
public sealed record ConsultMembersCommand(OrganizationId OrganizationId) : CampaignCommand;
/// <summary>Opens a leadership decision at the organization's own initiative.</summary>
public sealed record CallLeadershipReviewCommand(OrganizationId OrganizationId) : CampaignCommand;
/// <summary>The leader in office of a single-leader organization keeps the office or names a successor alone.</summary>
public sealed record DecideLeadershipByOfficeCommand(OrganizationId OrganizationId, CharacterId CandidateId) : CampaignCommand;
/// <summary>Puts a leadership settlement to those who decide; it stands only with enough consent.</summary>
public sealed record NegotiateLeadershipCommand(OrganizationId OrganizationId, LeadershipSettlementTerms Terms) : CampaignCommand;
/// <summary>Puts two or more eligible candidates to a formal vote of those who decide.</summary>
public sealed record HoldLeadershipVoteCommand(OrganizationId OrganizationId, IReadOnlyList<CharacterId> Ballot) : CampaignCommand;
/// <summary>The founding organization proposes a branch at a catalog site under a local leader; locals and its own deciders must agree.</summary>
public sealed record FoundBranchCommand(OrganizationId ParentId, string SiteId, CharacterId LocalLeaderId, BranchAutonomy Autonomy) : CampaignCommand;
/// <summary>Headquarters changes an affiliated branch's autonomy.</summary>
public sealed record SetBranchAutonomyCommand(OrganizationId ParentId, OrganizationId BranchId, BranchAutonomy Autonomy) : CampaignCommand;
/// <summary>Headquarters gives an affiliated branch money: restricted to a purpose, or (PurposeId null) as ordinary cash.</summary>
public sealed record AllocateBranchBudgetCommand(OrganizationId ParentId, OrganizationId BranchId, decimal Amount, string? PurposeId) : CampaignCommand;
/// <summary>Members give toward one purpose; the money is restricted to it.</summary>
public sealed record HoldFundraiserCommand(OrganizationId OrganizationId, string PurposeId) : CampaignCommand;
/// <summary>Pays a catalog budget expense from a restricted fund, or (FundId null) from ordinary cash.</summary>
public sealed record PayBudgetExpenseCommand(OrganizationId OrganizationId, string ExpenseId, RestrictedFundId? FundId) : CampaignCommand;
/// <summary>A branch asks headquarters to let allocated money be spent on another purpose.</summary>
public sealed record RequestFundRedesignationCommand(OrganizationId BranchId, RestrictedFundId FundId, string PurposeId) : CampaignCommand;
/// <summary>A branch proposes to break away, with terms for unspent allocations.</summary>
public sealed record ProposeBranchIndependenceCommand(OrganizationId BranchId, AllocationSettlement Settlement) : CampaignCommand;
/// <summary>An organization reviews the restricted money it holds and the allocations it made to its branches.</summary>
public sealed record ConductFinancialReviewCommand(OrganizationId OrganizationId) : CampaignCommand;
/// <summary>Saves a new stand design (DesignId null) or the next revision of an existing one. Free; nothing already confirmed changes.</summary>
public sealed record SaveStandDesignCommand(OrganizationId OrganizationId, StandDesignId? DesignId, string Name, string SectorId,
    IReadOnlyList<DesignElement> Layers, CharacterId? DesignerId = null) : CampaignCommand;
/// <summary>Has a member make a banner; the materials are paid for at once and the banner becomes a persistent artifact.</summary>
public sealed record CreateBannerCommand(OrganizationId OrganizationId, BannerSpecification Specification) : CampaignCommand;
/// <summary>Promises one of the organization's banners to an upcoming fixture for which it has a confirmed matchday plan.</summary>
public sealed record BookBannerCommand(OrganizationId OrganizationId, BannerId BannerId, FixtureId FixtureId, bool HandFlag = false) : CampaignCommand;
/// <summary>Takes a banner out of use for good and keeps it, with its record, in the organization's archive.</summary>
public sealed record RestoreBannerCommand(OrganizationId OrganizationId, BannerId BannerId) : CampaignCommand;

public sealed record RetireBannerCommand(OrganizationId OrganizationId, BannerId BannerId) : CampaignCommand;
public sealed record PrepareChantCommand(OrganizationId OrganizationId, FixtureId FixtureId, string MotifId, bool PairPractice = false) : CampaignCommand;
public sealed record ScheduleCommunityEventCommand(OrganizationId OrganizationId, CommunityEventKind Kind, CommunityEventScale Scale,
    DateOnly Date, RestrictedFundId? FundId) : CampaignCommand;
public sealed record SetPlayerTierCommand(OrganizationId OrganizationId, PlayerRankingKind Kind, string TargetId, PlayerTier? Tier) : CampaignCommand;
public sealed record ArrangeInternationalProgramCommand(OrganizationId OrganizationId, InternationalProgramKind Kind,
    OrganizationId? PartnerId = null) : CampaignCommand;
