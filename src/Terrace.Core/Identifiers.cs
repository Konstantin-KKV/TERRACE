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

/// <summary>A competition (e.g. a league) that can hold several seasons over a campaign.</summary>
public readonly record struct CompetitionId(Guid Value);

/// <summary>One season of a competition.</summary>
public readonly record struct SeasonId(Guid Value);
