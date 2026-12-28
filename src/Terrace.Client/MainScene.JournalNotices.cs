using Godot;
using System.Collections.Generic;
using System.Linq;
using Terrace.Simulation;

public partial class MainScene
{
    private const int QuietNotices = int.MaxValue - 2, RestoreNotices = int.MaxValue - 3;
    private readonly HashSet<DecisionEntry> _dismissedNotices = new();
    private object _noticeOwner;
    private bool? _urgentOnly;

    // Preferences affect presentation only. The simulator still checks the
    // complete journal when advancing, including on an automatic clock tick.
    private bool UrgentOnly()
    {
        if (_urgentOnly.HasValue) return _urgentOnly.Value;
        using var settings = new ConfigFile();
        _urgentOnly = settings.Load(LanguageSettingsPath) == Error.Ok &&
            settings.GetValue("journal", "urgent_only", false).AsBool();
        return _urgentOnly.Value;
    }

    private void ConfigureNotices(long id)
    {
        if (id == RestoreNotices)
        {
            _dismissedNotices.Clear();
            _statusLabel.Text = BiographyText("Reminders restored.", "Напоминания возвращены.");
            return;
        }
        var enabled = !UrgentOnly();
        using var settings = new ConfigFile();
        var error = settings.Load(LanguageSettingsPath);
        if (error is Error.Ok or Error.FileNotFound)
        {
            settings.SetValue("journal", "urgent_only", enabled);
            error = settings.Save(LanguageSettingsPath);
        }
        _urgentOnly = enabled;
        _statusLabel.Text = error != Error.Ok
            ? BiographyText("Filter applied for this session only.", "Фильтр применён только на этот сеанс.")
            : enabled ? BiographyText("Showing deadlines and results.", "Показаны сроки и итоги.")
            : BiographyText("Showing routine reminders too.", "Показаны также обычные напоминания.");
    }

    private static bool Routine(DecisionEntry entry) =>
        entry.Priority is DecisionPriority.Commitment or DecisionPriority.Opportunity;

    private void AddJournalNotices(PopupMenu menu)
    {
        // Practice retains its guided menu and never consumes personal preferences.
        if (_study != null)
        {
            for (var i = 0; i < _clockEntries.Count; i++)
                menu.AddItem(DecisionLine(_clockEntries[i]), CampaignSimulator.DecisionWindowDays + 1 + i);
            if (_clockEntries.Count == 0)
            {
                menu.AddItem(BiographyText("No known deadlines", "Известных сроков нет"), 0);
                menu.SetItemDisabled(menu.ItemCount - 1, true);
            }
            return;
        }
        object owner = _world.Career is { IsPersonalMode: true } career ? career : GetSelectedOrganization();
        if (!ReferenceEquals(_noticeOwner, owner))
        {
            _noticeOwner = owner;
            _dismissedNotices.Clear();
        }
        _dismissedNotices.IntersectWith(_clockEntries);
        bool quiet = UrgentOnly();
        var regular = new List<int>();
        var urgent = 0;
        void Link(PopupMenu target, int index) =>
            target.AddItem(DecisionLine(_clockEntries[index]), CampaignSimulator.DecisionWindowDays + 1 + index);
        for (int i = 0; i < _clockEntries.Count; i++)
        {
            var item = _clockEntries[i];
            if (Routine(item))
            {
                if (!_dismissedNotices.Contains(item)) regular.Add(i);
                continue;
            }
            Link(menu, i);
            urgent++;
        }
        if (!quiet && regular.Count == 1) Link(menu, regular[0]);
        else if (!quiet && regular.Count > 1)
        {
            var scheduled = new PopupMenu { Name = "journal-scheduled" };
            scheduled.IdPressed += SelectDecision;
            foreach (var index in regular) Link(scheduled, index);
            var first = OverviewDate(_clockEntries[regular[0]].On);
            menu.AddSubmenuNodeItem(BiographyText($"Reminders · {regular.Count}   /   from {first}",
                $"Напоминания · {regular.Count}   /   с {first}"), scheduled, 0);
        }
        else if (urgent == 0)
        {
            menu.AddItem(BiographyText("No known deadlines", "Известных сроков нет"), 0);
            menu.SetItemDisabled(menu.ItemCount - 1, true);
        }
        menu.AddCheckItem(BiographyText("Deadlines and results only", "Только сроки и итоги"), QuietNotices);
        menu.SetItemChecked(menu.ItemCount - 1, quiet);
        if (quiet) return;
        if (regular.Count > 0)
        {
            var dismiss = new PopupMenu { Name = "journal-dismiss" };
            foreach (var index in regular) Link(dismiss, index);
            dismiss.IdPressed += id =>
            {
                int index = (int)id - CampaignSimulator.DecisionWindowDays - 1;
                if (index < 0 || index >= _clockEntries.Count) return;
                var entry = _clockEntries[index];
                if (!Routine(entry) || !_simulator.DecisionJournal().Contains(entry)) return;
                _dismissedNotices.Add(entry);
                _statusLabel.Text = BiographyText("Reminder hidden for this session. The plan is unchanged.",
                    "Напоминание скрыто на этот сеанс. План не изменён.");
            };
            menu.AddSubmenuNodeItem(BiographyText("Hide a reminder for this session", "Скрыть напоминание на этот сеанс"), dismiss, 0);
        }
        if (_dismissedNotices.Count > 0)
            menu.AddItem(BiographyText("Restore reminders", "Вернуть напоминания") + " · " + _dismissedNotices.Count, RestoreNotices);
    }
}
