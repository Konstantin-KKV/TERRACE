using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;

/// <summary>Local QA counters for a practice visit. No text, device ID, attempt ID or slot path in the trace.</summary>
internal sealed class StudyObservation
{
    internal enum Action { Start, Opening, Restored, Unavailable, Progress, Complete, MissedPrint,
        Locate, Saved, SaveFailed, ExitIncomplete, ExitComplete, Interrupted }
    private readonly string _module;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly HashSet<string> _routes = [];
    private string _lastRoute;
    private int _clicks, _keys, _buttons, _returns;
    private bool _missed, _closed, _unavailable;

    private StudyObservation(string module) => _module = module;

    internal static StudyObservation Start(string module, bool resume)
    {
        if (OS.GetEnvironment("TERRACE_QA_STUDY_TRACE") != "1" ||
            Array.IndexOf(OS.GetCmdlineUserArgs(), "--qa-draw") < 0 ||
            Array.IndexOf(StudyBookmark.Modules, module) < 0) return null;
        var observation = new StudyObservation(module);
        observation.Record(resume ? Action.Opening : Action.Start, 0);
        return observation;
    }

    internal void Input(InputEvent input)
    {
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) ++_clicks;
        if (input is InputEventKey { Pressed: true, Echo: false }) ++_keys;
    }

    internal void Press(string control)
    {
        ++_buttons;
        if (control == _lastRoute || !(control.StartsWith("nav-", StringComparison.Ordinal) ||
            control.StartsWith("read-", StringComparison.Ordinal))) return;
        _lastRoute = control;
        if (!_routes.Add(control)) ++_returns;
    }

    internal void Record(Action action, int step)
    {
        if (_closed) return;
        if (action == Action.MissedPrint)
        {
            if (_missed) return;
            _missed = true;
        }
        if (action == Action.Unavailable)
        {
            if (_unavailable) return;
            _unavailable = true;
        }
        if (action is Action.ExitComplete or Action.ExitIncomplete or Action.Interrupted) _closed = true;
        GD.Print(FormattableString.Invariant(
            $"P9 LESSON {_module} {action} step={step} ms={_clock.ElapsedMilliseconds} clicks={_clicks} keys={_keys} presses={_buttons} returns={_returns}"));
    }
}
