namespace Terrace.Core;

public readonly record struct CharacterId(Guid Value)
{
    public static CharacterId New() => new(Guid.NewGuid());
}

public readonly record struct OrganizationId(Guid Value)
{
    public static OrganizationId New() => new(Guid.NewGuid());
}

public readonly record struct ClubId(Guid Value)
{
    public static ClubId New() => new(Guid.NewGuid());
}

public readonly record struct FixtureId(Guid Value)
{
    public static FixtureId New() => new(Guid.NewGuid());
}

public readonly record struct EventId(Guid Value)
{
    public static EventId New() => new(Guid.NewGuid());
}

public readonly record struct MemoryId(Guid Value);

public readonly record struct TriggeredEventId(Guid Value);

public readonly record struct EventDefinitionId(string Value);

public readonly record struct MatchdayPlanId(Guid Value);

/// <summary>A confirmed home-stand choreography of one organizing organization at one fixture.</summary>
public readonly record struct ChoreographyId(Guid Value);

/// <summary>One proposal from an organization to another to join a choreography, including the answer it received.</summary>
public readonly record struct ChoreographyProposalId(Guid Value);

/// <summary>A competition (e.g. a league) that can hold several seasons over a campaign.</summary>
public readonly record struct CompetitionId(Guid Value);

/// <summary>One season of a competition.</summary>
public readonly record struct SeasonId(Guid Value);

/// <summary>A named stand design owned by one organization. Its revisions are append-only.</summary>
public readonly record struct StandDesignId(Guid Value);

/// <summary>One physical banner: a persistent object with an owner, a condition, and a display history.</summary>
public readonly record struct BannerId(Guid Value);
