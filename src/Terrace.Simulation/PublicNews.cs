using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public bool CanStartWire => PressWire.Available(_world);

    public void StartWire() => _world.OpenWire();

    public void OpenNewsrooms() =>
        (_world.Wire ?? throw new InvalidOperationException("Open the pilot press first.")).OpenNewsrooms(_world.CurrentDate);

    public void SetWireSubscription(WireScope scope, bool followed)
    {
        if (!Enum.IsDefined(scope)) throw new ArgumentOutOfRangeException(nameof(scope));
        var wire = _world.Wire ?? throw new InvalidOperationException("Open the pilot press first.");
        if (followed) wire.Muted.Remove(scope);
        else if (!wire.Muted.Contains(scope)) wire.Muted.Add(scope);
    }

    public VisibleHistoryEntry? PublishedNewsItem(OrganizationId observer, EventId id)
    {
        if (!_world.Organizations.ContainsKey(observer)) return null;
        var item = _world.History.FirstOrDefault(entry => entry.Id == id);
        return item is not null && item.RestrictedTo is null && PublicHistoryTypes.Contains(item.Type)
            ? new VisibleHistoryEntry(item.Id, item.Date, item.Type, HistoryTextFor(item, observer)) : null;
    }

    /// <summary>Published items only. An explicit audience restriction always excludes a record from the paper.</summary>
    public IReadOnlyList<VisibleHistoryEntry> PublicNews(OrganizationId observer, int limit = 8)
    {
        if (!_world.Organizations.ContainsKey(observer)) throw new ArgumentException("Unknown observer.", nameof(observer));
        return _world.History.AsEnumerable().Reverse().Where(item => item.RestrictedTo is null && PublicHistoryTypes.Contains(item.Type))
            .OrderByDescending(item => item.Date)
            .Take(Math.Clamp(limit, 0, 40))
            .Select(item => new VisibleHistoryEntry(item.Id, item.Date, item.Type, HistoryTextFor(item, observer))).ToArray();
    }
}
