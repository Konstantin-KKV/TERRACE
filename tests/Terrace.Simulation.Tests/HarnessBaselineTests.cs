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
            // A long-horizon run first must leave no state behind that changes the legacy baselines.
            HeadlessCampaignRun.RunLongHorizon(5, 99);
            Assert.Equal(expected.ReplaceLineEndings("\n"), HeadlessCampaignRun.Run(mode).ReplaceLineEndings("\n"));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Long_horizon_report_is_repeatable_and_independent_of_culture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var invariant = HeadlessCampaignRun.RunLongHorizon(5, 2026);
            Assert.Equal(invariant, HeadlessCampaignRun.RunLongHorizon(5, 2026));
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.Equal(invariant, HeadlessCampaignRun.RunLongHorizon(5, 2026));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Long_horizon_uses_the_explicit_seed_and_its_first_year_matches_the_legacy_year_run()
    {
        var report = HeadlessCampaignRun.RunLongHorizon(5, 2026);
        var lines = report.Split('\n');
        Assert.StartsWith("TERRACE long-horizon diagnostic (--years 5 --seed 2026): 2026-07-01 -> 2031-07-01; seed=2026;", report, StringComparison.Ordinal);
        Assert.Equal(6, lines.Count(line => line.StartsWith("Year ", StringComparison.Ordinal) || line.StartsWith("Start ", StringComparison.Ordinal)));

        // Year 01 is the same single AdvanceTo as --year, so its counters must agree with the legacy report.
        var legacy = HeadlessCampaignRun.Run("--year").Split('\n');
        var legacyCounters = legacy.Single(line => line.StartsWith("Organizations=", StringComparison.Ordinal));
        var yearOne = Array.FindIndex(lines, line => line.StartsWith("Year 01 2027-07-01: ", StringComparison.Ordinal));
        Assert.Contains("period days=365; fixtures=12; seasonsCompleted=1; membershipIncome=480.00", lines[yearOne]);
        Assert.Contains(legacyCounters[(legacyCounters.IndexOf("history=", StringComparison.Ordinal))..].TrimEnd('\r'),
            lines.Skip(yearOne).First(line => line.StartsWith("  cash: ", StringComparison.Ordinal)));

        var otherSeed = HeadlessCampaignRun.RunLongHorizon(5, -7);
        Assert.Contains("(--years 5 --seed -7)", otherSeed);
        Assert.Contains("; seed=-7;", otherSeed);
        Assert.Equal(otherSeed, HeadlessCampaignRun.RunLongHorizon(5, -7));
    }

    [Fact]
    public void Long_horizon_report_shows_football_stopping_when_the_pilot_calendar_ends()
    {
        var lines = HeadlessCampaignRun.RunLongHorizon(5, 2026).Split('\n');
        Assert.Contains("fixtures=12;", lines.Single(line => line.StartsWith("Year 01 ", StringComparison.Ordinal)));
        foreach (var year in new[] { "02", "03", "04", "05" })
            Assert.Contains("fixtures=0;", lines.Single(line => line.StartsWith($"Year {year} ", StringComparison.Ordinal)));

        Assert.Contains(lines, line => line.StartsWith("Football: pilot calendar 2026-07-10 to 2026-09-18; fixtures played 12/12; fixtures added during run=0; seasons added during run=0", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.StartsWith("Football: STOPPED after 2026-09-18 (pilot calendar ended); fixtures after it=0; ", StringComparison.Ordinal)
            && line.Contains("first year with no fixtures=Year 02", StringComparison.Ordinal));
        Assert.Single(lines, line => line.StartsWith("  SeasonCompleted=1;", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains("elapsed", StringComparison.OrdinalIgnoreCase) || line.Contains("bytes", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Long_horizon_can_compare_live_seasons_with_the_frozen_pilot()
    {
        var recurring = HeadlessCampaignRun.RunLongHorizon(5, 2026, recurringPilotSeasons: true);
        Assert.Contains("fixtures=60; seasonsCompleted=5", recurring);
        Assert.Contains("played after the original calendar=48; completed seasons=5", recurring);
        Assert.DoesNotContain("STOPPED", recurring);
        Assert.Equal(recurring, HeadlessCampaignRun.RunLongHorizon(5, 2026, recurringPilotSeasons: true));
    }

    [Theory]
    [InlineData(5, "--years", "5", "--seed", "2026")]
    [InlineData(50, "--seed", "0", "--years", "50")]
    [InlineData(10, "--years", "10", "--seed", "-2147483648")]
    [InlineData(25, "--years", "25", "--seed", "2147483647")]
    public void Long_horizon_arguments_accept_the_supported_spans_and_any_32_bit_seed(int years, params string[] args)
    {
        var options = HeadlessCampaignRun.ParseLongHorizon(args);
        Assert.Equal(years, options.Years);
        Assert.Equal(int.Parse(args[Array.IndexOf(args, "--seed") + 1], CultureInfo.InvariantCulture), options.Seed);
    }

    [Theory]
    [InlineData("--years", "5")]
    [InlineData("--years", "7", "--seed", "1")]
    [InlineData("--years", "-5", "--seed", "1")]
    [InlineData("--years", "five", "--seed", "1")]
    [InlineData("--years", "5", "--seed", "abc")]
    [InlineData("--years", "5", "--seed", "2147483648")]
    [InlineData("--years", "5", "--seed", " 1")]
    [InlineData("--years", "5", "--seed", "1,000")]
    [InlineData("--years", "5", "--years", "10")]
    [InlineData("--seed", "1", "--seed", "2")]
    [InlineData("--years", "5", "--decade", "1")]
    [InlineData("--years", "5", "--seed", "1", "--year")]
    public void Long_horizon_arguments_reject_invalid_input(params string[] args)
    {
        Assert.Throws<ArgumentException>(() => HeadlessCampaignRun.ParseLongHorizon(args));
    }

    [Fact]
    public void Long_horizon_run_rejects_unsupported_spans()
    {
        Assert.Throws<ArgumentException>(() => HeadlessCampaignRun.RunLongHorizon(1, 2026));
        Assert.Throws<ArgumentException>(() => HeadlessCampaignRun.RunLongHorizon(100, 2026));
    }
}
