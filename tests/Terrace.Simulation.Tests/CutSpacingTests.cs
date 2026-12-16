using Terrace.Application;

namespace Terrace.Simulation.Tests;

public sealed class CutSpacingTests
{
    [Fact]
    public void Movement_respects_direction_and_does_not_trap_the_cut_on_a_guide()
    {
        Assert.Equal(6,CutSpacing.Snap(4,5,4,16,0));
        Assert.Equal(7,CutSpacing.Snap(6,7,4,16,0));
        Assert.Equal(1,CutSpacing.Snap(3,2,4,16,1));
        Assert.Equal(11,CutSpacing.Snap(9,10,4,16,1));
        Assert.Equal(0,CutSpacing.Snap(1,0,4,16,1));
        Assert.Equal(1,CutSpacing.Snap(0,1,16,16,0));
        Assert.Equal(4,CutSpacing.Snap(4,4,5,16,0));
    }

    [Fact]
    public void Distribution_keeps_spatial_order_and_balances_remaining_whole_cells()
    {
        Assert.Equal(new[]{11,1,6},CutSpacing.Spread([(8,4),(1,3),(4,3)],16,1));
        Assert.Equal(new[]{1,4,8},CutSpacing.Spread([(0,2),(0,2),(0,3)],12,1));
        Assert.Null(CutSpacing.Spread([(0,3),(3,3)],6,1));
        Assert.Null(CutSpacing.Spread([(0,3)],16,1));
        Assert.Null(CutSpacing.Spread([(0,0),(2,1)],12,0));
    }
}
