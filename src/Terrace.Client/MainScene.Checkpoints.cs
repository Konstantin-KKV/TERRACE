using System;
using System.IO;
using Godot;
using Terrace.Persistence;

public partial class MainScene
{
    private int _restoreCopy;
    private DateOnly _checkpointDate;
    private bool _suspendCheckpoints;

    internal void ResumeCheckpoint(int copy)
    {
        if (!_launchResume || copy is not (1 or 2 or JsonCampaignStore.FormatCopy)) throw new InvalidOperationException("Invalid checkpoint selection");
        _restoreCopy = copy;
    }

    private string CampaignReadPath() => _restoreCopy == 0 ? SessionSavePath()
        : JsonCampaignStore.CheckpointPath(SessionSavePath(), _restoreCopy);

    private void ArmCheckpoints(bool resume)
    {
        _checkpointDate = _world.CurrentDate;
        // A new game must never silently displace an existing slot's history.
        _suspendCheckpoints = _study != null || resume || File.Exists(SessionSavePath()) ||
            JsonCampaignStore.HasCheckpoint(SessionSavePath());
    }

    private void SaveWeekIfDue()
    {
        if (_study != null || _suspendCheckpoints || _pendingCampaign != null ||
            _world.CurrentDate.DayNumber - _checkpointDate.DayNumber < JsonCampaignStore.CheckpointDays) return;
        try
        {
            _campaignStore.SaveCheckpoint(_world, SessionSavePath());
            _checkpointDate = _world.CurrentDate;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _suspendCheckpoints = true;
            var notice = new AcceptDialog { Name = "checkpoint-failed",
                Title = BiographyText("Autosave paused", "Автосохранение приостановлено"),
                DialogText = BiographyText(
                    "The automatic copy could not be written. Check free space and save manually to try again.",
                    "Не удалось записать копию. Проверьте свободное место и сохраните игру вручную.") };
            NoticePaper(notice, false);
            AddChild(notice);
            notice.VisibilityChanged += () => { if (!notice.Visible) notice.QueueFree(); };
            notice.PopupCentered();
            notice.GetOkButton().GrabFocus();
        }
    }
}
