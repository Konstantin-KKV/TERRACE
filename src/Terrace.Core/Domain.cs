namespace Terrace.Core;

public enum DataProvenance { Verified, Fictional, Unverified, Simulated }

public sealed record Character(CharacterId Id, string Name, DateOnly BirthDate, ClubId ClubAffinity)
{
    public HashSet<CharacterSkill> Skills { get; init; } = new();
    public DataProvenance Provenance { get; init; } = DataProvenance.Unverified;

    public int Age(DateOnly date) => date.Year - BirthDate.Year - (date.Month < BirthDate.Month || (date.Month == BirthDate.Month && date.Day < BirthDate.Day) ? 1 : 0);
}

public sealed record Membership(CharacterId CharacterId, OrganizationId OrganizationId, MembershipStatus Status);

public enum MembershipStatus { Candidate, NewMember, RegularMember, ActiveMember, Organizer, Veteran, InactiveMember, FormerMember, ExpelledMember }

public enum CharacterSkill { CulturalWork, Logistics, Finance, CommunityWork, Strategy, Mentorship }

public sealed record Organization(OrganizationId Id, string Name, ClubId ClubId, decimal Cash, GovernanceKind Governance)
{
    public Dictionary<CharacterId, MembershipStatus> Members { get; } = new();
    public List<string> Principles { get; init; } = new();
    public CharacterId? LeaderId { get; init; }
    public int LeadershipConfidence { get; init; } = 100;
    public DataProvenance Provenance { get; init; } = DataProvenance.Unverified;
}

public enum GovernanceKind { SingleLeader, CollectiveCouncil, Democratic }

public sealed record FootballClub(ClubId Id, string Name, string City)
{
    public DataProvenance Provenance { get; init; } = DataProvenance.Unverified;
}

public sealed record Fixture(FixtureId Id, ClubId HomeClubId, ClubId AwayClubId, DateOnly Date)
{
    public (int HomeGoals, int AwayGoals)? Result { get; init; }
    public DataProvenance Provenance { get; init; } = DataProvenance.Unverified;
}

public sealed record Relationship(CharacterId From, CharacterId To, int Trust, int Affinity, bool IsKnown)
{
    public Relationship WithDelta(int trustDelta, int affinityDelta, bool known = true) =>
        new(From, To, (int)Math.Clamp((long)Trust + trustDelta, -100L, 100L),
            (int)Math.Clamp((long)Affinity + affinityDelta, -100L, 100L), IsKnown || known);
}

public sealed record HistoricalEvent(EventId Id, DateOnly Date, string Type, string Description, IReadOnlyCollection<Guid> RelatedEntityIds)
{
    public DataProvenance Provenance { get; init; } = DataProvenance.Simulated;
}

public sealed record FinancialTransaction(Guid Id, DateOnly Date, decimal Amount, string Source, string Destination, string Category);

public sealed record PersonalMemory(
    MemoryId Id,
    CharacterId CharacterId,
    DateOnly Date,
    EventId HistoricalEventId,
    string Summary,
    int Significance,
    bool IsKnown);

public enum EventTriggerKind { FixtureResolved, MembershipIncome, LeadershipCrisis }

public enum EventEligibilityKind { OrganizationMembers, ActiveMembers, OrganizersAndVeterans, CurrentLeader }

public enum EventEffectKind { RelationshipChange, LeadershipConfidence, OrganizationFinance, LeadershipSuccession }

public sealed record EventEffect(
    EventEffectKind Kind,
    int TrustDelta = 0,
    int AffinityDelta = 0,
    int ConfidenceDelta = 0,
    decimal FinancialDelta = 0);

public sealed record EventChoice(string Id, string Label, IReadOnlyList<EventEffect> Effects);

public sealed record EventDefinition(
    EventDefinitionId Id,
    string Title,
    EventTriggerKind Trigger,
    EventEligibilityKind Eligibility,
    IReadOnlyList<EventChoice> Choices,
    bool Repeatable = false);

public sealed record TriggeredEvent(
    TriggeredEventId Id,
    EventDefinitionId DefinitionId,
    OrganizationId OrganizationId,
    DateOnly TriggeredOn,
    EventId TriggeringHistoryId,
    IReadOnlyList<CharacterId> EligibleCharacters,
    string? SelectedChoiceId,
    DateOnly? ResolvedOn);

public enum OrganizationFactionKind { Skill, Organizers, Veterans }

public sealed record OrganizationFaction(
    OrganizationId OrganizationId,
    OrganizationFactionKind Kind,
    CharacterSkill? Skill,
    IReadOnlyList<CharacterId> Members);
