using System;
using Godot;
using Terrace.Simulation;

public partial class MainScene
{
    // Menu commands are separate from dates and journal entry indices.
    private const int RunClock = int.MaxValue - 1, FastClock = int.MaxValue;
    private DateOnly? _clockThrough;
    private int _clockRate, _pacedDays, _pacedFixtures;
    private double _clockDelay;
    private string _normalClockHint = "";

    private void OnDecisionAdvance()
    {
        if (_clockThrough.HasValue) PauseClock();
        else ProtectedAdvance(CampaignSimulator.DecisionWindowDays);
    }

    private void StartClock(int rate)
    {
        if (_pendingCampaign != null || _study != null || _choosingCareer || _clockThrough.HasValue) return;
        var days = Math.Min(CampaignSimulator.DecisionWindowDays, DateOnly.MaxValue.DayNumber - _world.CurrentDate.DayNumber);
        if (days == 0) return;
        if (_simulator.DecisionStop() != null)
        {
            ProtectedAdvance(1);
            return;
        }

        _clockThrough = _world.CurrentDate.AddDays(days);
        _clockRate = rate;
        _pacedDays = _pacedFixtures = 0;
        _clockDelay = 1d / rate;
        _decisionAdvance.Text = BiographyText("Pause", "Пауза") + " ×" + rate;
        _decisionAdvance.AccessibilityDescription = _decisionAdvance.TooltipText =
            BiographyText("Pause here or press Space. The clock stops at decisions.", "Нажмите здесь или пробел. Перед решением время остановится.");
        _decisionAdvance.SetMeta("stop_reason", "Running");
        ClockRunningStatus();
    }

    private void ClockRunningStatus() =>
        _statusLabel.Text = MatchDate(_world.CurrentDate) + "  /  ×" + _clockRate +
            BiographyText("  ·  Space to pause  ·  Until ", "  ·  Пробел для паузы  ·  До ") + MatchDate(_clockThrough!.Value);

    private void PauseClock()
    {
        if (!_clockThrough.HasValue) return;
        _clockThrough = null;
        _decisionAdvance.Text = BiographyText("To decision", "К решению");
        _decisionAdvance.AccessibilityDescription = _decisionAdvance.TooltipText = _normalClockHint;
        _decisionAdvance.SetMeta("stop_reason", "Paused");
        _statusLabel.Text = BiographyText("Paused", "Пауза") + "  /  " + MatchDate(_world.CurrentDate);
    }

    private bool PauseForInput(InputEvent input)
    {
        if (input is not (InputEventKey { Pressed: true, Echo: false } or InputEventMouseButton { Pressed: true }
            or InputEventJoypadButton { Pressed: true } or InputEventScreenTouch { Pressed: true })) return false;
        // A press on Pause must not turn into a second advance when the button is released.
        bool pauseOnly = input is InputEventKey { Keycode: Key.Space or Key.Escape } ||
            (input is InputEventMouseButton mouse && _decisionAdvance.GetGlobalRect().HasPoint(mouse.Position)) ||
            (_decisionAdvance.HasFocus() && input.IsActionPressed("ui_accept"));
        PauseClock();
        if (pauseOnly) GetViewport().SetInputAsHandled();
        return pauseOnly;
    }

    private void TickClock(double delta)
    {
        if (_pendingCampaign != null || _study != null || _choosingCareer ||
            !_decisionAdvance.IsVisibleInTree() || (GetWindow().GetLastExclusiveWindow() is { } modal && modal != GetWindow()))
        {
            PauseClock();
            return;
        }
        _clockDelay -= delta;
        if (_clockDelay > 0) return;
        // No catch-up batch after a slow frame. Each day uses the ordinary settlement,
        // autosave and deadline pipeline, with an input opportunity between days.
        _clockDelay = 1d / _clockRate;
        ProtectedAdvance(1);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut && _clockThrough.HasValue) PauseClock();
    }
}
