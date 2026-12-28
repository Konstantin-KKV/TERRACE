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

/// <summary>The joint booking links two hosts, a trip and three gatherings, plus two shared home visits when a year was skipped.</summary>
public static class CommunityHosting
{
    public const string Learned = "NpcCommunityHostTrained";

    public static bool WithHomeVisit(HistoricalEvent note) =>
        // An anniversary edition also has twelve links, but carries a founding-day marker in the season slot.
        note.Type == "CommunityEventScheduled" && note.RelatedEntityIds.Count == 12 && !AnniversaryOffer.Tagged(note);

    // Last year must still be represented. Only one intervening year
    // without an event can be linked by repeat attendance that season.
    public static int? MissingYear(IReadOnlyList<CommunityEvent> recent, int year)
    {
        if (recent.Count != 3 || recent[0].EventDate.Year != year-1 ||
            recent[2].EventDate.Year != year-4) return null;
        int middle = recent[1].EventDate.Year;
        return middle == year-2 ? year-3 : middle == year-3 ? year-2 : null;
    }

    public static bool TryPair(HistoricalEvent booking, out CharacterId newcomer, out CharacterId regular)
    {
        newcomer = regular = default;
        if (booking.Type != "CommunityEventScheduled" || (booking.RelatedEntityIds.Count != 10 && !WithHomeVisit(booking))) return false;
        newcomer = new CharacterId(booking.RelatedEntityIds.ElementAt(4));
        regular = new CharacterId(booking.RelatedEntityIds.ElementAt(5));
        return true;
    }
}
