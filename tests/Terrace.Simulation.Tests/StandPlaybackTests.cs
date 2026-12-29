using Terrace.Application;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class StandPlaybackTests
{
    [Fact]
    public void Holders_have_time_to_join_the_call_without_letting_go_early_on_quiet_days()
    {
        const double seconds = .36;
        for (var n=0; n<=100; n++)
        {
            float level = n/100f;
            float released = StandChorus.ReleaseBy(level, 4, seconds);
            Assert.InRange(released,.31f,.42f);
            Assert.True(StandChorus.PlayPosition(released,level) <= (4-.75)*seconds + .00001);
            Assert.Equal(.42f, StandChorus.ReleaseBy(level, 0, seconds));
        }
    }

    [Theory]
    [InlineData(-.1f)]
    [InlineData(0)]
    [InlineData(.3f)]
    [InlineData(.8f)]
    [InlineData(1)]
    [InlineData(1.1f)]
    public void One_source_position_after_a_seek_or_a_different_number_of_frames(float intensity)
    {
        var rate = StandChorus.Rate(intensity);
        Assert.InRange(rate,.81f,1.141f);
        Assert.Equal(0, StandChorus.PlayPosition(-1, intensity));
        Assert.Equal(MatchdaySequence.PlaySeconds * rate, StandChorus.PlayPosition(1.1f, intensity), 5);
        var target = StandChorus.PlayPosition(.48f, intensity);
        foreach (var frames in new[] { 12, 24, 60, 120 })
        {
            double elapsed = 0;
            for (int i = 1; i <= frames; i++)
            {
                elapsed += .48 * MatchdaySequence.PlaySeconds * rate / frames;
                Assert.Equal(elapsed, StandChorus.PlayPosition(.48f * i / frames, intensity), 4);
            }
            Assert.Equal(target, elapsed, 5);
        }
    }
}
