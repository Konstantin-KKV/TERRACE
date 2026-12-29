using System.Diagnostics;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.SimulationHarness;

// Baselines: --month (default), --year, or --season (runs the pilot league season to completion).
// Long-horizon diagnostic: --years 5|10|25|50 --seed <integer> [--metrics] [--recurring | --two-divisions | --veyland].
// Strategy playtest: --strategy-season [--veyland | --northern-circuit] (one founding season, seeds 2026 and 99, three strategies
// plus a baseline for the primary and the lowest-cash group). It exits 1 when a command was rejected or a consistency check failed.
// The report on standard output is deterministic;
// --metrics adds elapsed time, memory and the validated save size on standard error only.
// The baseline and long-horizon runs live in Terrace.Application so automated tests can verify the same output; the strategy
// playtest lives in this tool (StrategySeasonComparison.cs) and has no automated test yet.
if (args.FirstOrDefault()=="--regional-readiness")
    return CareerHorizon.RegionalReadiness(args);
if (args.FirstOrDefault()=="--regional-budget")
    return CareerHorizon.RegionalBudget(args);
if (args is ["--cohort-profile", var cohortDirectory])
    return CohortProfile.Run(cohortDirectory);
if (args.FirstOrDefault() == "--resident-profile")
    return args.Length==3 && int.TryParse(args[2],out var profileRuns)
        ? ResidentProfile.Run(args[1],profileRuns) : Fail("Use --resident-profile <new directory> <1–10 measured repetitions>.");
if (args is ["--travel-week",var horizons,var travelDirectory])
    return TravelWeek.Inspect(horizons,travelDirectory);
if (args.FirstOrDefault() == "--group-horizon")
    return args.Length is 4 or 5 && int.TryParse(args[1], out var groupSeed)
        ? StrategySeasonComparison.Horizon(groupSeed, args[2], args[3], args.ElementAtOrDefault(4))
        : Fail("Use --group-horizon <seed> <new directory> <strategy> [teach|decline].");

if (args.FirstOrDefault() == "--contribution-slot")
    return args.Length == 4 ? ContributionSlot.Prepare(args[1],args[2],args[3]) : Fail("Use --contribution-slot <source> <new file> <Journey|Edition|Archive>.");
if (args.FirstOrDefault() == "--office-slot")
    return args.Length == 4 ? SeasonOfficeSlot.Prepare(args[1], args[2], args[3]) : Fail("Use --office-slot <source> <new file> <travel|handover|capacity>.");
if (args.FirstOrDefault() == "--circuit-accounts")
    return args.Length==3 && int.TryParse(args[2],out var auditSeed)
        ? CircuitAccounts.Run(args[1],auditSeed) : Fail("Use --circuit-accounts <new directory> <seed>.");
if (args.FirstOrDefault() == "--grant-slot")
    return args.Length==3 && args[2] is "away" or "home"
        ? RegionalReserveSlot.Grant(args[1],args[2]=="away") : Fail("Use --grant-slot <new file> <home|away>.");
if (args.FirstOrDefault() == "--reserve-slot")
    return args.Length==3 && args[2] is "hold" or "spend"
        ? RegionalReserveSlot.Run(args[1],args[2]=="spend") : Fail("Use --reserve-slot <new file> <hold|spend>.");
if (args.FirstOrDefault() == "--practice-slot")
    return args.Length == 2 ? PracticeSlot.Run(args[1]) : Fail("Use --practice-slot <new file>.");
if (args.FirstOrDefault() == "--service-slot")
    return args.Length == 3 ? ServiceSlot.Run(args[1], args[2]) : Fail("Use --service-slot <expansion-5.json> <new file>.");
if (args.FirstOrDefault() == "--return-slot")
    return args.Length == 2 ? StandReturnSlot.Run(args[1]) : Fail("Use --return-slot <new file>.");
if (args.FirstOrDefault() == "--organization-contrast")
    return args.Length == 2 ? OrganizationContrast.Run(args[1]) : Fail("Use --organization-contrast <new directory>.");

if (args.FirstOrDefault() == "--scale-seasons")
    return args.Length == 3 && int.TryParse(args[1], out var seasonSeed)
        ? ScaleSample.Seasons(seasonSeed, args[2]) : Fail("Use --scale-seasons <integer seed> <new directory>.");

if (args.FirstOrDefault() == "--scale-sample")
    return args.Length == 3 && int.TryParse(args[1], out var scaleSeed)
        ? ScaleSample.Run(scaleSeed, args[2]) : Fail("Use --scale-sample <integer seed> <new directory>.");

if (args.FirstOrDefault() == "--transfer-slot")
    return args.Length == 2 ? TransferSlot.Run(args[1]) : Fail("Use --transfer-slot <new save file>.");

if (args.FirstOrDefault() == "--trainee-slot")
    return args.Length == 2 ? TraineeSlot.Run(args[1]) : Fail("Use --trainee-slot <new save file>.");

if (args.FirstOrDefault() == "--archive-custody-slot")
    return args.Length == 3 ? ArchiveCustodySlot.Run(args[1],args[2]) : Fail("Use --archive-custody-slot <25-year save> <new save file>.");

if (args.FirstOrDefault() == "--tradition-project-slot")
    return args.Length == 2 ? TraditionProjectSlot.Run(args[1]) : Fail("Use --tradition-project-slot <new save file>.");

if (args.FirstOrDefault() == "--away-story-slot")
    return args.Length == 2 ? AwayStorySlot.Run(args[1]) : Fail("Use --away-story-slot <new save file>.");

if (args.FirstOrDefault() == "--career-cadence")
{
    if (args.Length != 6 || !int.TryParse(args[1],out var yearsToObserve) || yearsToObserve is not (1 or 5 or 10 or 25 or 50)
        || !int.TryParse(args[2],out var observedSeed) || args[4] is not ("travel" or "crew" or "regular" or "council")
        || args[5] is not ("fortnight" or "week" or "fixture" or "offset"))
        return Fail("Use --career-cadence <1|5|10|25|50> <seed> <fresh directory> <travel|crew|regular|council> <fortnight|week|fixture|offset>.");
    if (new[] { "TERRACE_QA_CONTRIBUTIONS", "TERRACE_QA_REFERRALS", "TERRACE_QA_WITNESS" }
        .Any(key => Environment.GetEnvironmentVariable(key) != null))
        return Fail("Run cadence without other decision probes.");
    return CareerHorizon.Run(yearsToObserve, observedSeed, args[3], args[4], args[5]);
}

if (args.FirstOrDefault() == "--career-horizon")
{
    if (args.Length is not (4 or 5) || !int.TryParse(args[1], out var horizon) || horizon is not (1 or 5 or 10 or 25 or 50)
        || !int.TryParse(args[2], out var horizonSeed) || args.Length == 5 && args[4] is not ("travel" or "council" or "passive" or "handover" or "identity" or "defer" or "crew" or "household" or "press" or "recovery" or "specialist" or "historian" or "regular" or "comeback" or "return-sponsor" or "press-reader" or "press-notes" or "crew-watch" or "crew-cover" or "family-calendar" or "family-city" or "press-city" or "crew-city"))
        return Fail("Use --career-horizon <1|5|10|25|50> <integer seed> <new directory> [travel|council|passive|handover|identity|defer|crew|household|press|recovery|specialist|historian|regular|comeback|return-sponsor|press-reader|press-notes|crew-watch|crew-cover|family-calendar|family-city|press-city|crew-city].");
    return CareerHorizon.Run(horizon, horizonSeed, args[3], args.ElementAtOrDefault(4));
}

if (args.FirstOrDefault() == "--career-comparison")
{
    if (args.Length is not (3 or 5) || (args.Length == 5 && args[3] is not ("--save-press-career" or "--save-council-career")) || !int.TryParse(args[1], out var seasons) || seasons is < 2 or > 5 || !int.TryParse(args[2], out var careerSeed))
        return Fail("Use --career-comparison <2–5 seasons> <integer seed> [--save-press-career|--save-council-career <new file>].");
    return CareerComparison.Run(seasons, careerSeed, args.Length == 5 ? args[4] : null, args.Length == 5 && args[3] == "--save-council-career");
}

if (args.FirstOrDefault() is StrategySeasonComparison.Flag or StrategySeasonComparison.MultiSeasonFlag)
{
    var multiSeason = args[0] == StrategySeasonComparison.MultiSeasonFlag;
    var years = 1;
    if (multiSeason && (args.Length < 2 || !int.TryParse(args[1], out years) || years is < 2 or > 5))
        return Fail("Use --strategy-years <2-5> [--veyland | --northern-circuit].");
    var formatIndex = multiSeason ? 2 : 1;
    var format = args.ElementAtOrDefault(formatIndex);
    if (args.Length > formatIndex + 1 || format is not (null or "--veyland" or "--northern-circuit"))
        return Fail($"Expected an optional --veyland or --northern-circuit after {args[0]}.");
    var comparison = StrategySeasonComparison.Run(format ?? string.Empty, years);
    Console.Write(comparison.Report);
    if (comparison.Passed) return 0;
    Console.Error.WriteLine($"{args[0]}: {comparison.RejectedCommands} rejected command(s) and "
        + $"{comparison.ConsistencyProblems.Count} consistency problem(s); see the end of the report.");
    return 1;
}

if (args.FirstOrDefault() is "--regional-benchmark" or "--regional-pyramid-benchmark")
{
    if (args.Length != 3 || !int.TryParse(args[1], out var seasonCount) || seasonCount is < 2 or > 10
        || !int.TryParse(args[2], out var seed))
        return Fail($"Use {args[0]} <seasons 2–10> <integer seed>.");
    return RegionalBenchmark.Run(seasonCount, seed, args[0] == "--regional-pyramid-benchmark");
}

if (args.FirstOrDefault() == "--replay-save")
{
    if (args.Length != 2) return Fail("Provide one existing campaign file to replay.");
    return SaveReplay.Verify(args[1]);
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
var compareEncoding = args.Count(arg => arg == "--compare-save-encoding");
var recurring = args.Count(arg => arg == "--recurring");
var twoDivisions = args.Count(arg => arg == "--two-divisions");
var veyland = args.Count(arg => arg == "--veyland");
var northern = args.Count(arg => arg == "--northern-circuit");
if (compareEncoding > 1 || (compareEncoding == 1 && metrics != 1))
    return Fail("--compare-save-encoding requires --metrics and may be given once.");
if (metrics > 1)
    return Fail($"--metrics may be given once. {HeadlessCampaignRun.LongHorizonUsage} [--metrics]");
if (recurring > 1)
    return Fail($"--recurring may be given once. {HeadlessCampaignRun.LongHorizonUsage} [--recurring]");
if (twoDivisions + recurring + veyland + northern > 1)
    return Fail("Choose at most one recurring format: --recurring, --two-divisions, --veyland or --northern-circuit.");

HeadlessCampaignRun.LongHorizonOptions options;
try
{
    options = HeadlessCampaignRun.ParseLongHorizon(args.Where(arg => arg is not "--metrics" and not "--compare-save-encoding" and not "--recurring" and not "--two-divisions" and not "--veyland" and not "--northern-circuit").ToArray());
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
    var allocated = GC.GetTotalAllocatedBytes();
    var heap = GC.GetTotalMemory(false);
    var plain = MeasureSave(world, compress: false);
    Console.Error.WriteLine($"metrics: elapsedMs={stopwatch.ElapsedMilliseconds}; allocatedBytes={allocated}; "
        + $"managedHeapBytes={heap}; peakWorkingSetBytes={(peak > 0 ? peak.ToString() : "unavailable")}; saveBytes={plain.Bytes}");
    if (compareEncoding == 1)
    {
        var compact = MeasureSave(world, compress: true);
        Console.Error.WriteLine($"save encoding: plainBytes={plain.Bytes}; compactBytes={compact.Bytes}; "
            + $"plainWriteMs={plain.WriteMs}; compactWriteMs={compact.WriteMs}; plainLoadMs={plain.LoadMs}; compactLoadMs={compact.LoadMs}");
    }
}

return 0;

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 2;
}

static (long Bytes, long WriteMs, long LoadMs) MeasureSave(WorldState world, bool compress)
{
    var directory = Directory.CreateTempSubdirectory("terrace-harness-");
    try
    {
        var path = Path.Combine(directory.FullName, "campaign.json");
        var store = new JsonCampaignStore();
        var stopwatch = Stopwatch.StartNew();
        store.Save(world, path, compress: compress);
        var writeMs = stopwatch.ElapsedMilliseconds;
        var length = new FileInfo(path).Length;
        stopwatch.Restart();
        var loaded = store.Load(path);
        var loadMs = stopwatch.ElapsedMilliseconds;
        if (loaded.CurrentDate != world.CurrentDate || loaded.IdentifierSequence != world.IdentifierSequence
            || loaded.Characters.Count != world.Characters.Count || loaded.Fixtures.Count != world.Fixtures.Count
            || loaded.History.Count != world.History.Count || loaded.Seasons.Count != world.Seasons.Count)
            throw new InvalidDataException("Reloaded diagnostic save does not match the final world.");
        return (length, writeMs, loadMs);
    }
    finally
    {
        directory.Delete(recursive: true);
    }
}
