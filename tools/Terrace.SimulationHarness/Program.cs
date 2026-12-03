using System.Diagnostics;
using Terrace.Application;

// Baselines: --month (default), --year, or --season (runs the pilot league season to completion).
// Long-horizon diagnostic: --years 5|10|25|50 --seed <integer> [--metrics] [--recurring].
// The report on standard output is deterministic;
// --metrics adds elapsed time and memory on standard error only.
// The runs themselves live in Terrace.Application so automated tests can verify the same output.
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
if (metrics > 1)
    return Fail($"--metrics may be given once. {HeadlessCampaignRun.LongHorizonUsage} [--metrics]");
if (recurring > 1)
    return Fail($"--recurring may be given once. {HeadlessCampaignRun.LongHorizonUsage} [--recurring]");

HeadlessCampaignRun.LongHorizonOptions options;
try
{
    options = HeadlessCampaignRun.ParseLongHorizon(args.Where(arg => arg is not "--metrics" and not "--recurring").ToArray());
}
catch (ArgumentException exception)
{
    return Fail(exception.Message);
}

var stopwatch = Stopwatch.StartNew();
var report = HeadlessCampaignRun.RunLongHorizon(options.Years, options.Seed, recurringPilotSeasons: recurring == 1);
stopwatch.Stop();
Console.Write(report);
if (metrics == 1)
{
    using var process = Process.GetCurrentProcess();
    var peak = process.PeakWorkingSet64;
    Console.Error.WriteLine($"metrics: elapsedMs={stopwatch.ElapsedMilliseconds}; allocatedBytes={GC.GetTotalAllocatedBytes()}; "
        + $"managedHeapBytes={GC.GetTotalMemory(false)}; peakWorkingSetBytes={(peak > 0 ? peak.ToString() : "unavailable")}");
}

return 0;

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 2;
}
