using System.Diagnostics;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.SimulationHarness;

// Baselines: --month (default), --year, or --season (runs the pilot league season to completion).
// Long-horizon diagnostic: --years 5|10|25|50 --seed <integer> [--metrics] [--recurring | --two-divisions | --veyland].
// Strategy playtest: --strategy-season [--veyland] (one founding season, seeds 2026 and 99, three strategies
// plus a baseline for the primary and the lowest-cash group). It exits 1 when a command was rejected or a consistency check failed.
// The report on standard output is deterministic;
// --metrics adds elapsed time, memory and the validated save size on standard error only.
// The baseline and long-horizon runs live in Terrace.Application so automated tests can verify the same output; the strategy
// playtest lives in this tool (StrategySeasonComparison.cs) and has no automated test yet.
if (args.FirstOrDefault() == StrategySeasonComparison.Flag)
{
    if (args.Length != 1 && (args.Length != 2 || args[1] != "--veyland"))
        return Fail($"Use {StrategySeasonComparison.Flag} [--veyland]. It always runs seeds {string.Join(" and ", StrategySeasonComparison.Seeds)}.");
    var comparison = StrategySeasonComparison.Run(veyland: args.Length == 2);
    Console.Write(comparison.Report);
    if (comparison.Passed) return 0;
    Console.Error.WriteLine($"{StrategySeasonComparison.Flag}: {comparison.RejectedCommands} rejected command(s) and "
        + $"{comparison.ConsistencyProblems.Count} consistency problem(s); see the end of the report.");
    return 1;
}

if (args.FirstOrDefault() == "--validate-content")
{
    if (args.Length != 2) return Fail("Provide one JSON file: --validate-content <path>.");
    try
    {
        using var pack = File.OpenRead(args[1]);
        var staging = CampaignFactory.CreateNewCampaign();
        var counts = (staging.Countries.Count, staging.Cities.Count, staging.Venues.Count);
        var clubs = FootballContentImporter.Import(staging, pack);
        Console.WriteLine($"Content pack valid. Added {staging.Countries.Count - counts.Item1} countries, "
            + $"{staging.Cities.Count - counts.Item2} cities, {staging.Venues.Count - counts.Item3} venues and {clubs.Count} clubs.");
        return 0;
    }
    catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
    {
        return Fail(exception.Message);
    }
}

if (args.Length <= 1)
{
    var mode = args.SingleOrDefault() ?? "--month";
    if (!HeadlessCampaignRun.Modes.Contains(mode))
        return Fail($"Unknown mode '{mode}'. Choose --month, --year, or --season. {HeadlessCampaignRun.LongHorizonUsage} [--metrics] [--recurring]");
    Console.Write(HeadlessCampaignRun.Run(mode));
    return 0;
}

var metrics = args.Count(arg => arg == "--metrics");
var recurring = args.Count(arg => arg == "--recurring");
var twoDivisions = args.Count(arg => arg == "--two-divisions");
var veyland = args.Count(arg => arg == "--veyland");
var northern = args.Count(arg => arg == "--northern-circuit");
if (metrics > 1)
    return Fail($"--metrics may be given once. {HeadlessCampaignRun.LongHorizonUsage} [--metrics]");
if (recurring > 1)
    return Fail($"--recurring may be given once. {HeadlessCampaignRun.LongHorizonUsage} [--recurring]");
if (twoDivisions + recurring + veyland + northern > 1)
    return Fail("Choose at most one recurring format: --recurring, --two-divisions, --veyland or --northern-circuit.");

HeadlessCampaignRun.LongHorizonOptions options;
try
{
    options = HeadlessCampaignRun.ParseLongHorizon(args.Where(arg => arg is not "--metrics" and not "--recurring" and not "--two-divisions" and not "--veyland" and not "--northern-circuit").ToArray());
}
catch (ArgumentException exception)
{
    return Fail(exception.Message);
}

var stopwatch = Stopwatch.StartNew();
var report = HeadlessCampaignRun.RunLongHorizon(options.Years, options.Seed, recurringPilotSeasons: recurring == 1, out var world,
    twoDivisions: twoDivisions == 1, veyland: veyland == 1, northern: northern == 1);
stopwatch.Stop();
Console.Write(report);
if (metrics == 1)
{
    using var process = Process.GetCurrentProcess();
    var peak = process.PeakWorkingSet64;
    Console.Error.WriteLine($"metrics: elapsedMs={stopwatch.ElapsedMilliseconds}; allocatedBytes={GC.GetTotalAllocatedBytes()}; "
        + $"managedHeapBytes={GC.GetTotalMemory(false)}; peakWorkingSetBytes={(peak > 0 ? peak.ToString() : "unavailable")}"
        + $"; saveBytes={MeasureSave(world)}");
}

return 0;

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 2;
}

static long MeasureSave(WorldState world)
{
    var directory = Directory.CreateTempSubdirectory("terrace-harness-");
    try
    {
        var path = Path.Combine(directory.FullName, "campaign.json");
        var store = new JsonCampaignStore();
        store.Save(world, path);
        var length = new FileInfo(path).Length;
        var loaded = store.Load(path);
        if (loaded.CurrentDate != world.CurrentDate || loaded.IdentifierSequence != world.IdentifierSequence
            || loaded.Characters.Count != world.Characters.Count || loaded.Fixtures.Count != world.Fixtures.Count
            || loaded.History.Count != world.History.Count || loaded.Seasons.Count != world.Seasons.Count)
            throw new InvalidDataException("Reloaded diagnostic save does not match the final world.");
        return length;
    }
    finally
    {
        directory.Delete(recursive: true);
    }
}
