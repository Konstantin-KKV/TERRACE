using System;
using System.Diagnostics;
using Godot;

/// <summary>Optional synchronous CPU-side phase timings. Layout and drawing are measured in the native route.</summary>
internal readonly struct RouteTiming
{
    private readonly string _page;
    private readonly Stopwatch _watch;

    internal RouteTiming(string page)
    {
        _page = page;
        _watch = System.Environment.GetEnvironmentVariable("TERRACE_LOAD_TIMINGS") == "1" ? Stopwatch.StartNew() : null;
    }

    internal void Mark(string part, int count = 0)
    {
        if (_watch == null) return;
        GD.Print($"ROUTE COST {_page} {part} us={_watch.Elapsed.Ticks / 10} count={count}");
        _watch.Restart();
    }
}
