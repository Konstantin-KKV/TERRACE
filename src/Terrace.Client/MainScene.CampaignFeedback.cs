using System;
using System.IO;
using Godot;
using Terrace.Persistence;

public partial class MainScene
{
    private enum Feedback { Update, Saved, Loaded, Changed, Due, Failed }

    // The short prefix belongs to the margin. Keep the actual message readable
    // and addressable on its own, including in the screen reader.
    private sealed class CampaignFeedback
    {
        private readonly MainScene _game;
        private readonly HBoxContainer _row = new() { Name = "campaign-feedback" };
        private readonly Label _prefix = new() { Name = "campaign-feedback-kind", Visible = false };
        private readonly Label _body = new()
        {
            Name = "campaign-status", AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        private Feedback _kind;

        public CampaignFeedback(MainScene game, Container page)
        {
            _game = game;
            _row.AddThemeConstantOverride("separation", 13);
            page.AddChild(_row);
            _row.AddChild(_prefix);
            _row.AddChild(_body);
            _body.AddThemeColorOverride("font_color", TerracePresentation.QuietText);
        }

        public string Text { get => _body.Text; set => ShowMessage(Feedback.Update, value); }

        public void ShowMessage(Feedback kind, string message)
        {
            _kind = kind;
            var (en, ru, ink) = kind switch
            {
                Feedback.Saved => ("SAVE", "ЗАПИСЬ", TerraceDesign.Success),
                Feedback.Loaded => ("LOAD", "ЗАГРУЗКА", TerraceDesign.Success),
                Feedback.Changed => ("CHECK", "ПРОВЕРИТЬ", TerraceDesign.Focus),
                Feedback.Due => ("DUE", "СРОК", TerraceDesign.Focus),
                Feedback.Failed => ("ERROR", "ОШИБКА", new Color("ffa28b")),
                _ => ("", "", TerracePresentation.QuietText)
            };
            _prefix.Text = _game.BiographyText(en, ru);
            _prefix.Visible = _prefix.Text.Length > 0;
            _prefix.AddThemeColorOverride("font_color", ink);
            _body.SetMeta("feedback", kind.ToString());
            _body.Text = message;
        }

        public void Hide()
        {
            if (_kind is not (Feedback.Failed or Feedback.Changed)) _row.Hide();
        }

        public void Show() => _row.Show();
    }

    private Button _saveElsewhere;
    private int _offeredSlot;
    private bool _saveConflict;
    private static bool SlotFree(int slot)
    {
        var path = ProjectSettings.GlobalizePath(SavePathFor(slot));
        return !File.Exists(path) && !Directory.Exists(path) && !JsonCampaignStore.HasCheckpoint(path)
            && !File.Exists(JsonCampaignStore.CheckpointPath(path, JsonCampaignStore.FormatCopy));
    }

    private void OfferEmptySlot()
    {
        _suspendCheckpoints = _saveConflict = true;
        _offeredSlot = 0;
        for (int slot = 1; slot <= SaveSlotCount; slot++)
            if (slot != _saveSlot && SlotFree(slot)) { _offeredSlot = slot; break; }
        _saveElsewhere.Visible = _offeredSlot > 0;
        if (_offeredSlot == 0)
        {
            _statusLabel.ShowMessage(Feedback.Changed, BiographyText(
                "The file changed outside this game. All other slots are occupied. The current game is still in memory. Reloading discards unsaved play.",
                "Файл изменился вне игры. Свободных ячеек нет. Игра остаётся в памяти. При загрузке несохранённый прогресс пропадёт."));
            return;
        }
        _saveElsewhere.Text = BiographyText($"Save in slot {_offeredSlot}", $"Сохранить в ячейку {_offeredSlot}");
        _saveElsewhere.AccessibilityDescription = _saveElsewhere.TooltipText = BiographyText(
            $"Continue in slot {_offeredSlot}. Leave slot {_saveSlot} untouched.",
            $"Продолжить в ячейке {_offeredSlot}. Запись в ячейке {_saveSlot} останется прежней.");
        _statusLabel.ShowMessage(Feedback.Changed, BiographyText(
            $"Slot {_saveSlot} changed outside this game. Save this day separately or reload the file to discard unsaved play.",
            $"Файл изменился вне игры. Сохраните день отдельно. Загрузка ячейки {_saveSlot} отменит несохранённые действия."));
    }

    private void ClearSaveConflict()
    {
        _saveConflict = false;
        _offeredSlot = 0;
        _saveElsewhere.Hide();
    }

    private bool CompressCampaign() => _world.Memories.Count + (long)_world.History.Count >= 50_000;

    private void SaveElsewhere()
    {
        if (!_saveConflict || _offeredSlot == 0 || _study != null || _pendingCampaign != null) return;
        var slot = _offeredSlot;
        if (!SlotFree(slot)) { OfferEmptySlot(); return; }
        var path = ProjectSettings.GlobalizePath(SavePathFor(slot));
        try
        {
            _manualEdition = _campaignStore.SaveInEmptySlot(_world, path, CompressCampaign());
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            if (!SlotFree(slot)) { OfferEmptySlot(); return; }
            _statusLabel.ShowMessage(Feedback.Failed, BiographyText(
                "Could not write a separate save. Check free space and write access.",
                "Не удалось записать копию. Проверьте свободное место и права на запись."));
            return;
        }
        _saveSlot = slot;
        _suspendCheckpoints = _confirmBeforeReplacingSave = false;
        _checkpointDate = _world.CurrentDate;
        ClearSaveConflict();
        StartScene.RecordSlotCheck(slot, false);
        var remembered = StartScene.RememberSlot(slot);
        foreach (var key in new[] { "campaign-save-command", "campaign-load-command" })
            if (FindChild(key, true, false) is Button action)
                action.AccessibilityDescription = action.TooltipText = Ui("campaign-current-slot", slot);
        _statusLabel.ShowMessage(Feedback.Saved, BiographyText(
            $"Saved separately. Continuing in slot {slot}.", $"Сохранено отдельно. Продолжаем в ячейке {slot}.")
            + (remembered ? "" : BiographyText(" Select it on the next launch.", " При запуске выберите её вручную.")));
        if (FindChild("campaign-save-command", true, false) is Button save) save.GrabFocus();
    }
}
