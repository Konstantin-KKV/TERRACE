namespace Terrace.Application;

/// <summary>Budget for rendering a stand replay. Measures its own work, not the
/// display refresh rate or time spent playing the fixture. No campaign state.</summary>
public sealed class StandReplayBudget
{
    public const int DefaultMicroseconds = 7000;
    private readonly int _target;
    private int _pressure, _relief;
    public int Level { get; private set; }
    public int RedrawHz => Level switch { 0 => 60, 1 => 30, _ => 20 };
    public int Effects(int setting) => Level == 0 ? setting : Math.Min(1, setting);

    public StandReplayBudget(int microseconds = DefaultMicroseconds)
    {
        if (microseconds is < 1 or > DefaultMicroseconds)
            throw new ArgumentOutOfRangeException(nameof(microseconds));
        _target = microseconds;
    }

    public void Reset() => Level = _pressure = _relief = 0;

    public void Observe(ulong microseconds)
    {
        // The intermediate rate permits a more expensive frame. Ignore a cold
        // draw or an isolated hitch. Recover only with sustained headroom.
        var limit = (ulong)_target * (Level > 0 ? 2UL : 1UL);
        var recovery = (ulong)_target * (Level == 2 ? 2UL : 1UL) * 3 / 4;
        _pressure = microseconds > limit && Level < 2 ? _pressure + 1 : Math.Max(0, _pressure - 1);
        _relief = microseconds <= recovery && Level > 0 ? _relief + 1 : 0;
        if (_pressure < 8 && _relief < 36) return;
        Level += _pressure >= 8 ? 1 : -1;
        _pressure = _relief = 0;
    }
}
