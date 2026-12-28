using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private const string ArchiveTabs = "user://archive-tabs.cfg";
    private Button _archivePin, _onlyPinned;
    private bool _pinnedOnly;
    private string _pinOwner;
    private readonly Dictionary<Guid, string> _pinKeys = new();
    private readonly HashSet<EventId> _visiblePins = new();

    // A branch can reuse a deterministic ID for a different outcome. Check
    // observer-safe source text too. Never copy a private article into preferences.
    private static string PinKey(VisibleHistoryEntry item) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            FormattableString.Invariant($"{item.Date.DayNumber}|{item.Type}|{item.Text}"))));

    private void RefreshArchivePins()
    {
        var scope = FormattableString.Invariant($"slot{_saveSlot}_{_world.RandomSeed}_{GetSelectedOrganization().Id.Value:N}");
        if (_pinOwner != scope)
        {
            _pinnedOnly = false;
            _pinOwner = scope;
            _pinKeys.Clear();
            using var pins = new ConfigFile();
            if (_study == null && pins.Load(ArchiveTabs) == Error.Ok && pins.HasSection(scope))
            {
                foreach (var key in pins.GetSectionKeys(scope))
                    if (Guid.TryParseExact(key, "N", out var id) && pins.GetValue(scope, key) is { VariantType: Variant.Type.String } value)
                        _pinKeys[id] = value.AsString();
            }
        }
        _visiblePins.Clear();
        if (_pinKeys.Count == 0) return;
        // Never reconstruct a record outside the active history projection.
        foreach (var item in _archiveEntries)
            if (_pinKeys.TryGetValue(item.Id.Value, out string hash) && PinKey(item) == hash)
                _visiblePins.Add(item.Id);
    }

    private void SetPinFilter()
    {
        _archiveEntryId = _archiveShownId;
        _pinnedOnly = !_pinnedOnly;
        ApplyArchiveFilter();
        if (_archiveMatches.Count > 0) _historyList.GrabFocus();
        else _onlyPinned.GrabFocus();
    }

    private void UpdateArchiveButtons()
    {
        _onlyPinned.Visible = _study == null;
        _onlyPinned.Text = _pinnedOnly ? BiographyText("All records", "Все записи")
            : BiographyText("Bookmarks", "Закладки") + " · " + _visiblePins.Count;
        _onlyPinned.SetMeta("filter_active", _pinnedOnly);
        _archivePin.Visible = _study == null && _archiveShownId != null;
        bool marked = _archiveShownId is { } id && _visiblePins.Contains(id);
        _archivePin.Text = marked ? BiographyText("Remove bookmark", "Убрать закладку") : BiographyText("Bookmark", "В закладки");
        _archivePin.SetMeta("marked", marked);
        _archivePin.AccessibilityDescription = _archivePin.TooltipText =
            BiographyText("Stored on this device for this slot and group.", "На этом устройстве, для этой ячейки и группы.");
    }

    private void ToggleArchivePin()
    {
        if (_study != null || _archiveShownId is not { } id ||
            _archiveEntries.FirstOrDefault(e => e.Id == id) is not { } item) return;
        string key = id.Value.ToString("N");
        string hash = PinKey(item);
        bool remove = _visiblePins.Contains(id);
        using var file = new ConfigFile();
        var error = file.Load(ArchiveTabs);
        if (error is Error.Ok or Error.FileNotFound)
        {
            if (remove)
            {
                if (file.HasSectionKey(_pinOwner, key)) file.EraseSectionKey(_pinOwner, key);
            }
            else file.SetValue(_pinOwner, key, hash);
            error = file.Save(ArchiveTabs);
        }
        if (error != Error.Ok)
        {
            _statusLabel.Text = BiographyText("Could not save this bookmark.", "Не удалось записать закладку.");
            return;
        }
        if (remove)
        {
            _pinKeys.Remove(id.Value);
            _visiblePins.Remove(id);
        }
        else
        {
            _pinKeys[id.Value] = hash;
            _visiblePins.Add(id);
        }
        _archiveEntryId = id;
        if (_pinnedOnly && remove)
        {
            ApplyArchiveFilter();
            if (_archiveMatches.Count > 0) _historyList.GrabFocus();
            else _onlyPinned.GrabFocus();
        }
        else UpdateArchiveButtons();
    }
}
