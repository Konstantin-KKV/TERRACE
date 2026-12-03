namespace Terrace.Core;

public readonly record struct CommunityEventId(Guid Value);
public readonly record struct CollectibleId(Guid Value);

public enum CommunityEventKind { Culture, Charity, Tournament }
public enum CommunityEventScale { Local, Open }
public enum CommunityEventResult { Understaffed, Completed }
public enum PlayerRankingKind { TerraceAchievements, FootballSeasons }
public enum PlayerTier { S, A, B, C, D }

public sealed record CommunityEvent(
    CommunityEventId Id,
    OrganizationId OrganizationId,
    CommunityEventKind Kind,
    CommunityEventScale Scale,
    string Name,
    string Locality,
    string Venue,
    DateOnly ScheduledOn,
    DateOnly EventDate,
    int RequiredParticipants,
    decimal Cost,
    RestrictedFundId? FundId,
    Guid TransactionId,
    EventId SchedulingHistoryId)
{
    public CommunityEventOutcome? Outcome { get; init; }
}

public sealed record CommunityEventOutcome(
    DateOnly Date,
    CommunityEventResult Result,
    IReadOnlyList<CharacterId> Participants,
    int Impact,
    int? TournamentPlace,
    EventId HistoryId,
    CollectibleId? CollectibleId,
    EventId? TraditionHistoryId);

public sealed record SupporterCollectible(
    CollectibleId Id,
    OrganizationId OwnerId,
    CommunityEventId SourceEventId,
    DateOnly AcquiredOn,
    string Name,
    string Description,
    EventId HistoryId)
{
    public DataProvenance Provenance { get; init; } = DataProvenance.Simulated;
}

public sealed record PlayerTierEntry(
    OrganizationId OwnerId,
    PlayerRankingKind Kind,
    string TargetId,
    PlayerTier Tier,
    DateOnly LastChangedOn);
