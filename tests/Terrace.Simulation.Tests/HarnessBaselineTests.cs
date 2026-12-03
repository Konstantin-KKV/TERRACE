using System.Globalization;
using Terrace.Application;

namespace Terrace.Simulation.Tests;

/// <summary>
/// No-action regression: the files in Baselines/ were captured from the headless harness on the commit before the relationship
/// iceberg milestone (6f37e6f), under the invariant culture. A fresh campaign in which the player takes no new action must still
/// produce byte-identical fixtures, events, balances, history counts, and identifier sequence.
/// </summary>
public class HarnessBaselineTests
{
    [Theory]
    [InlineData("--month")]
    [InlineData("--year")]
    [InlineData("--season")]
    public void Harness_output_without_player_actions_matches_the_pre_iceberg_baseline(string mode)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Baselines", $"harness{mode.TrimStart('-')}.txt");
        var expected = File.ReadAllText(path);
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            Assert.Equal(expected.ReplaceLineEndings("\n"), HeadlessCampaignRun.Run(mode).ReplaceLineEndings("\n"));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
