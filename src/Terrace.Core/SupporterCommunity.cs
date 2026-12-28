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
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EventTeam? Team { get; init; }
}

public sealed record CommunityEventOutcome(
    DateOnly Date,
    CommunityEventResult Result,
    IReadOnlyList<CharacterId> Participants,
    int Impact,
    int? TournamentPlace,
    EventId HistoryId,
    CollectibleId? CollectibleId,
    EventId? TraditionHistoryId)
{
    public StoryLineage? Lineage { get; init; }
}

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

/// <summary>Private joint booking. The final six references link the hosts, shared visit and three gatherings.</summary>
public static class CommunityHosting
{
    public const string Learned = "NpcCommunityHostTrained";

    public static bool TryPair(HistoricalEvent booking, out CharacterId newcomer, out CharacterId regular)
    {
        newcomer = regular = default;
        if (booking.Type != "CommunityEventScheduled" || booking.RelatedEntityIds.Count != 10) return false;
        newcomer = new CharacterId(booking.RelatedEntityIds.ElementAt(4));
        regular = new CharacterId(booking.RelatedEntityIds.ElementAt(5));
        return true;
    }
}
