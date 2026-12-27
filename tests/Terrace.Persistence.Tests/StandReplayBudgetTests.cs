using Terrace.Application;

namespace Terrace.Persistence.Tests;

public sealed class StandReplayBudgetTests
{
    [Fact]
    public void A_cold_draw_and_spaced_hitches_do_not_lower_replay_fidelity()
    {
        var meter = new StandReplayBudget();
        for (var i = 0; i < 180; i++) meter.Observe(i % 3 == 0 ? 120_000UL : 7_000UL);
        Assert.Equal(60, meter.RedrawHz);
        Assert.Equal(2, meter.Effects(2));
    }

    [Fact]
    public void Sustained_overrun_reduces_sampling_without_removing_effects_and_recovers_in_steps()
    {
        var meter = new StandReplayBudget();
        void Draw(ulong duration, int count) { for (var i = 0; i < count; i++) meter.Observe(duration); }
        Draw(9_000, 7);
        Assert.Equal(60, meter.RedrawHz);
        Draw(9_000, 60);
        Assert.Equal(30, meter.RedrawHz);
        Assert.Equal(1, meter.Effects(2));
        Assert.Equal(0, meter.Effects(0));
        Draw(14_001, 8);
        Assert.Equal(20, meter.RedrawHz);
        Draw(6_000, 35);
        Assert.Equal(20, meter.RedrawHz);
        Draw(6_000, 200);
        Assert.Equal(30, meter.RedrawHz);
        Draw(5_250, 35);
        Assert.Equal(30, meter.RedrawHz);
        Draw(5_251, 1);
        Draw(5_250, 36);
        Assert.Equal(60, meter.RedrawHz);
        Assert.Equal(1, meter.Effects(1));
        Draw(22_000, 16);
        Assert.Equal(20, meter.RedrawHz);
        meter.Reset();
        Assert.Equal(60, meter.RedrawHz);
    }

    [Fact]
    public void A_trace_can_only_tighten_the_default_limit()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new StandReplayBudget(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StandReplayBudget(7_001));
    }
}
