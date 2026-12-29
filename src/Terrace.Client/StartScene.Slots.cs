using System;
using Godot;
using Terrace.Persistence;

public partial class StartScene
{
    internal static void RecordFailedCopy(int slot, int copy)
    {
        var path = JsonCampaignStore.CheckpointPath(ProjectSettings.GlobalizePath(MainScene.SavePathFor(slot)), copy);
        if (FileAccess.FileExists(path)) FailedLoads[path] = FileAccess.GetModifiedTime(path);
    }

    private static bool FailedCopy(string path) => FailedLoads.TryGetValue(path, out var stamp) &&
        FileAccess.FileExists(path) && FileAccess.GetModifiedTime(path) == stamp;

    private static bool NeedsRecovery(string path) =>
        FailedCopy(JsonCampaignStore.CheckpointPath(path,1)) || FailedCopy(JsonCampaignStore.CheckpointPath(path,2)) ||
        FailedCopy(JsonCampaignStore.CheckpointPath(path,JsonCampaignStore.FormatCopy));

    private static string SlotNameKey(int slot) => "name_" + slot;

    private static string ReadSlotName(int slot)
    {
        using var settings = new ConfigFile();
        if (settings.Load(LanguageSettingsPath) != Error.Ok) return "";
        var title = settings.GetValue(SlotSection, SlotNameKey(slot), "");
        return title.VariantType == Variant.Type.String ? title.AsString().Replace("\n"," ").Replace("\r"," ").Trim() : "";
    }

    private static bool WriteSlotName(int slot, string title)
    {
        using var settings = new ConfigFile();
        if (FileAccess.FileExists(LanguageSettingsPath) && settings.Load(LanguageSettingsPath) != Error.Ok) return false;
        settings.SetValue(SlotSection, SlotNameKey(slot), title.Trim());
        return DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("user://")) == Error.Ok &&
            settings.Save(LanguageSettingsPath) == Error.Ok;
    }

    private string SlotMetadata(CampaignSaveSummary summary)
    {
        var place = !string.IsNullOrWhiteSpace(summary.Location) ? MainScene.KnownCityLabel(summary.Location, _russian) + "   /   " : "";
        return place + (_russian ? "Формат " : "Format ") + summary.FormatVersion;
    }

    private void OpenSlotDetails()
    {
        if (_launching) return;
        string L(string en, string ru) => _russian ? ru : en;
        var slot = _slot;
        string path = ProjectSettings.GlobalizePath(SelectedSavePath);
        var store = new JsonCampaignStore();
        var view = GetViewport();
        var panel = new Window { Name = "start-saved-copies", Transient = true, Exclusive = true,
            Borderless = true, Visible = false, Theme = Theme };
        AddChild(panel);
        var frame = new PanelContainer();
        panel.AddChild(frame);
        frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        TerracePresentation.UseStyle(frame, "panel",
            TerraceDesign.WayfindingStyle(Asphalt, new Color("ac3840"), 9, 0, 27, 21));
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        frame.AddChild(scroll);
        var page = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        page.AddThemeConstantOverride("separation", 13);
        scroll.AddChild(page);
        Label Line(string text, int size, Color tone)
        {
            var line = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill };
            line.AddThemeFontOverride("font", size > 22 ? TerraceKitArt.Typeface("oswald",_sans) : _sans);
            line.AddThemeFontSizeOverride("font_size", size);
            line.AddThemeColorOverride("font_color", tone);
            page.AddChild(line);
            return line;
        }
        Button Action(Container owner, string key, string text)
        {
            var button = new Button { Name = key, Text = text, Alignment = HorizontalAlignment.Left };
            TerraceDesign.Command(button, "secondary", 12, 8);
            owner.AddChild(button);
            return button;
        }
        string Detail(string file)
        {
            if (!System.IO.File.Exists(file)) return L("Empty", "Пусто");
            if (store.ReadSummary(file) is not { } summary)
                return L("No preview. Checked on load.", "Нет описания. Проверка при загрузке.");
            var date = summary.Date.ToString("d MMM yyyy",UiCulture);
            var custom = summary.Modified ? L("Sandbox  /  ", "Песочница  /  ") : "";
            var person = summary.Supporter == null ? "" : "  /  " + summary.Supporter;
            return custom + date + "  /  " + summary.Organization + person + "  /  " + SlotMetadata(summary);
        }
        void Close()
        {
            panel.Hide();
            panel.QueueFree();
            _slotLabel.GrabFocus();
        }

        Line(T("slot-item", slot) + L("   /   CAMPAIGN FILES", "   /   ЗАПИСИ КАМПАНИИ"), 30, Stock);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation",12);
        page.AddChild(row);
        var field = new LineEdit { Name = "slot-name", Text = ReadSlotName(slot), MaxLength = 24,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, ClearButtonEnabled = true,
            PlaceholderText = L("Slot name on this computer", "Имя ячейки на этом компьютере") };
        field.AccessibilityName = field.PlaceholderText;
        field.AddThemeFontSizeOverride("font_size", 20);
        field.AddThemeColorOverride("selection_color", new Color("872b32"));
        field.AddThemeColorOverride("font_selected_color", Colors.White);
        row.AddChild(field);
        var apply = Action(row, "slot-rename", L("Save name", "Сохранить имя"));
        var manual = Line(L("Manual   /   ", "Вручную   /   ") + Detail(path), 20, Stock);
        manual.Name = "slot-manual-detail";
        Line(L("After seven or more days of play, the game keeps a separate copy. Opening one leaves your manual save intact.",
            "Через семь игровых дней игра создаёт отдельную копию. При открытии копии ручная запись остаётся на месте."), 18, TerracePresentation.QuietText);
        var latest = JsonCampaignStore.LatestCheckpoint(path);
        if (latest == 0) Line(L("No autosaves yet.", "Автокопий пока нет."), 19, Stock);
        var copies = latest == 0 ? new[] { JsonCampaignStore.FormatCopy }
            : new[] { JsonCampaignStore.FormatCopy, latest, 3 - latest };
        foreach (var copy in copies)
        {
            var checkpoint = JsonCampaignStore.CheckpointPath(path, copy);
            if (!System.IO.File.Exists(checkpoint)) continue;
            var open = Action(page, "slot-recover-" + copy,
                copy == JsonCampaignStore.FormatCopy ? L("Open copy before the format change", "Открыть копию до смены формата")
                : copy == latest ? L("Open latest autosave", "Открыть последнюю копию")
                               : L("Open previous autosave", "Открыть предыдущую копию"));
            var details = FailedCopy(checkpoint)
                ? L("Could not load. Try another copy or the manual save.",
                    "Не удалось открыть. Попробуйте другую копию или ручную запись.")
                : Detail(checkpoint);
            open.AccessibilityDescription = details;
            Line(details, 18, Stock).Name = "slot-copy-detail-" + copy;
            open.Pressed += () =>
            {
                if (_launching || _slot != slot) return;
                if (!System.IO.File.Exists(checkpoint)) { Close(); ShowError("save-missing"); return; }
                Close();
                // Let the dialog viewport finish dispatching the current key.
                Callable.From(() =>
                {
                    if (IsInsideTree() && !_launching && _slot == slot)
                        Launch(null, true, CampaignFormat.Classic, checkpoint: copy);
                }).CallDeferred();
            };
        }
        var close = Action(page, "slot-details-back", L("Back", "Назад"));
        void Rename()
        {
            if (!WriteSlotName(slot, field.Text)) { Close(); ShowError("slot-failed"); return; }
            ClearError();
            ApplyText();
            Close();
        }
        apply.Pressed += Rename;
        field.TextSubmitted += _ => Rename();
        void Resize()
        {
            var size = view.GetVisibleRect().Size;
            panel.Size = new Vector2I((int)Math.Min(932, size.X-32), (int)Math.Min(574, size.Y-32));
            panel.Position = ((Vector2I)size - panel.Size) / 2;
        }
        close.Pressed += Close;
        panel.CloseRequested += Close;
        panel.WindowInput += input => { if (input.IsActionPressed("ui_cancel")) Close(); };
        view.SizeChanged += Resize;
        panel.TreeExiting += () => view.SizeChanged -= Resize;
        Resize();
        panel.Show();
        field.GrabFocus();
        field.SelectAll();
    }
}
