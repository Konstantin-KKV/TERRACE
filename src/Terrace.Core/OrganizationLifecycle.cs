namespace Terrace.Core;

// Dissolution and revival of supporter associations (master specification sections 4, 6 and 8; directive 4).
//
// Stage is derived from the dated lifecycle records in
// WorldState.History, which every save already keeps: the latest stage record decides. An organization keeps its ID, roster,
// leader history, cash account, ledger entries, banners, designs, leases, funds and obligations exactly as they were. Dissolving
// moves no money and changes no membership. A voluntary union has separate terms and cannot be revived.
//
// Every lifecycle record names the organization as its first related ID. That convention is what the derived index reads.

/// <summary>Where an organization stands in its life. Never stored: derived from its latest lifecycle record.</summary>
public enum OrganizationLifecycleStage
{
    /// <summary>The default for every organization, and the stage after a lifted notice or a revival.</summary>
    Operating,
    /// <summary>A decline was recorded: nobody is still active and nobody can hold office. It has not dissolved yet.</summary>
    Declining,
    /// <summary>The association dissolved after a recorded decline. Its records are kept; it does nothing until it is revived.</summary>
    Dissolved,
    /// <summary>A completed union seals the former register permanently.</summary>
    Merged
}

/// <summary>
/// Fictional, reversible pilot rules for dissolution and revival. They are placeholders for playtesting, not researched values.
/// </summary>
public static class OrganizationLifecycle
{
    public const string DeclineRecordedHistoryType = "OrganizationDeclineRecorded";
    public const string DeclineLiftedHistoryType = "OrganizationDeclineLifted";
    public const string DissolvedHistoryType = "OrganizationDissolved";
    public const string RevivedHistoryType = "OrganizationRevived";

    public const int DissolutionNoticeDays = 90;
    public const int RevivalCoreSize = 3;
    public const int RevivalTieTrust = 20;
    public const int RevivalLeaderConfidence = 60;

    public static bool IsStageRecord(string type) =>
        type is DeclineRecordedHistoryType or DeclineLiftedHistoryType or DissolvedHistoryType or RevivedHistoryType or AssociationUnion.Accepted;

    /// <summary>The stage an organization is in once a stage record of <paramref name="type"/> is its latest.</summary>
    public static OrganizationLifecycleStage StageAfter(string type) => type switch
    {
        DeclineRecordedHistoryType => OrganizationLifecycleStage.Declining,
        DissolvedHistoryType => OrganizationLifecycleStage.Dissolved,
        AssociationUnion.Accepted => OrganizationLifecycleStage.Merged,
        DeclineLiftedHistoryType or RevivedHistoryType => OrganizationLifecycleStage.Operating,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Not an organization lifecycle stage record.")
    };
}

public sealed partial class WorldState
{
    // Derived, append-only index of each organization's latest stage record. History is append-only, so only records added
    // since the last look are read. A shorter history (a different world loaded into the same instance cannot happen, but a
    // test may clear it) rebuilds the index from the start.
    private readonly Dictionary<OrganizationId, HistoricalEvent> _latestLifecycleStageRecords = new();
    private int _lifecycleRecordsIndexed;

    /// <summary>The latest record that changed the organization's stage, or null when it has always been operating.</summary>
    public HistoricalEvent? LatestLifecycleRecord(OrganizationId organizationId)
    {
        RefreshLifecycleIndex();
        return _latestLifecycleStageRecords.GetValueOrDefault(organizationId);
    }

    public OrganizationLifecycleStage LifecycleStageOf(OrganizationId organizationId) =>
        LatestLifecycleRecord(organizationId) is { } latest
            ? OrganizationLifecycle.StageAfter(latest.Type)
            : OrganizationLifecycleStage.Operating;

    public bool IsDissolved(OrganizationId organizationId) =>
        LifecycleStageOf(organizationId) is OrganizationLifecycleStage.Dissolved or OrganizationLifecycleStage.Merged;

    /// <summary>Every lifecycle record of the organization (notices, dissolutions and revivals), oldest first.</summary>
    public IReadOnlyList<HistoricalEvent> LifecycleRecordsOf(OrganizationId organizationId) =>
        History.Where(item => OrganizationLifecycle.IsStageRecord(item.Type) && NamesFirst(item, organizationId)).ToList();

    private void RefreshLifecycleIndex()
    {
        if (History.Count < _lifecycleRecordsIndexed)
        {
            _latestLifecycleStageRecords.Clear();
            _lifecycleRecordsIndexed = 0;
        }

        for (; _lifecycleRecordsIndexed < History.Count; _lifecycleRecordsIndexed++)
        {
            var item = History[_lifecycleRecordsIndexed];
            if (!OrganizationLifecycle.IsStageRecord(item.Type) || item.RelatedEntityIds.Count == 0) continue;
            _latestLifecycleStageRecords[new OrganizationId(item.RelatedEntityIds.First())] = item;
        }
    }

    private static bool NamesFirst(HistoricalEvent item, OrganizationId organizationId) =>
        item.RelatedEntityIds.Count > 0 && item.RelatedEntityIds.First() == organizationId.Value;
}
