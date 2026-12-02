namespace Terrace.Core;

public sealed record Character(CharacterId Id, string Name, DateOnly BirthDate, ClubId ClubAffinity)
{
    public int Age(DateOnly date) => date.Year - BirthDate.Year - (date.Month < BirthDate.Month || (date.Month == BirthDate.Month && date.Day < BirthDate.Day) ? 1 : 0);
}

public sealed record Membership(CharacterId CharacterId, OrganizationId OrganizationId, MembershipStatus Status);

public enum MembershipStatus { Candidate, NewMember, RegularMember, ActiveMember, Organizer, Veteran, InactiveMember, FormerMember, ExpelledMember }

public sealed record Organization(OrganizationId Id, string Name, ClubId ClubId, decimal Cash, GovernanceKind Governance)
{
    public Dictionary<CharacterId, MembershipStatus> Members { get; } = new();
}

public enum GovernanceKind { SingleLeader, CollectiveCouncil, Democratic }

public sealed record FootballClub(ClubId Id, string Name, string City);

public sealed record Fixture(FixtureId Id, ClubId HomeClubId, ClubId AwayClubId, DateOnly Date)
{
    public (int HomeGoals, int AwayGoals)? Result { get; init; }
}

public sealed record Relationship(CharacterId From, CharacterId To, int Trust, int Affinity, bool IsKnown)
{
    public Relationship WithDelta(int trustDelta, int affinityDelta, bool known = true) =>
        new(From, To, Math.Clamp(Trust + trustDelta, -100, 100), Math.Clamp(Affinity + affinityDelta, -100, 100), IsKnown || known);
}

public sealed record HistoricalEvent(EventId Id, DateOnly Date, string Type, string Description, IReadOnlyCollection<Guid> RelatedEntityIds);

public sealed record FinancialTransaction(Guid Id, DateOnly Date, decimal Amount, string Source, string Destination, string Category);
