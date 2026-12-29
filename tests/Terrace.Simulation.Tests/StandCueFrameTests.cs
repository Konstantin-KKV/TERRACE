using Terrace.Application;

namespace Terrace.Simulation.Tests;

public sealed class StandCueFrameTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Low_motion_holds_the_pose_without_freezing_the_lifetime(bool moving)
    {
        var still = StandCueFrame.At(null, .6f, moving);
        Assert.Equal(new StandCueFrame(.52f, .6f, false), still);
        for (int step=0; step<=1000; step++)
        {
            float t = step/1000f;
            var frame = StandCueFrame.At(t, .6f, moving);
            Assert.Equal(moving ? t : still.Pose, frame.Pose);
            Assert.Equal(moving, frame.Timed);
            Assert.InRange(frame.Strength, 0, .6f);
            Assert.Equal(step is 0 or 1000, frame.Sites(1008)==0);
            if (step is >= 120 and <= 780) Assert.Equal(.6f, frame.Strength);
            if (step==0) continue;
            var prev = StandCueFrame.At((step-1)/1000f, .6f, moving);
            Assert.InRange(Math.Abs(frame.Strength-prev.Strength), 0, .008f);
            if (step <= 120) Assert.True(frame.Strength>=prev.Strength);
            if (step >= 781) Assert.True(frame.Strength<=prev.Strength);
        }
    }

    [Fact]
    public void A_crowd_never_grants_an_unbounded_budget_or_a_source_to_an_empty_bank()
    {
        var full = StandCueFrame.At(.5f, 4, true);
        Assert.Equal(1, full.Strength);
        foreach (int people in new[] {-1, 0, 1, 2, 200, 600, 1008, int.MaxValue})
        {
            Assert.InRange(full.Sites(people), 0, Math.Clamp(people,0,10));
            Assert.InRange(full.Sites(people) * StandCueFrame.MaxMotesPerSite, 0, 40);
            Assert.Equal(0, StandCueFrame.At(.48f, 0, true).Sites(people));
            Assert.Equal(0, StandCueFrame.At(1.05f, 1, false).Sites(people));
        }
    }
}
