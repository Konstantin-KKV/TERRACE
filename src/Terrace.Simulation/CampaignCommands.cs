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
/// <summary>Proposes a joint choreography to another organization; an accepted proposal confirms and pays for it on both sides.</summary>
public sealed record ProposeJointChoreographyCommand(OrganizationId OrganizationId, FixtureId FixtureId, string LayoutId, OrganizationId PartnerOrganizationId) : CampaignCommand;
/// <summary>The observer pays for discreet inquiries about another organization and learns one new unconfirmed claim.</summary>
public sealed record InquireAboutOrganizationCommand(OrganizationId ObserverId, OrganizationId SubjectId) : CampaignCommand;
/// <summary>The observer pays to host another organization at a public meeting (trust building).</summary>
public sealed record HoldOpenMeetingCommand(OrganizationId ObserverId, OrganizationId SubjectId) : CampaignCommand;
/// <summary>The observer checks one of its own claims with a second source or by asking the subject directly.</summary>
public sealed record CorroborateClaimCommand(OrganizationId ObserverId, KnowledgeClaimId ClaimId, EvidenceMethod Method) : CampaignCommand;
