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
