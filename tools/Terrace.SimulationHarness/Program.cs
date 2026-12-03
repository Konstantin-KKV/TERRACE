using Terrace.Application;

// Baselines: --month (default), --year, or --season (runs the pilot league season to completion).
// The run itself lives in Terrace.Application so automated tests can verify the same baselines.
var mode = args.SingleOrDefault() ?? "--month";
Console.Write(HeadlessCampaignRun.Run(mode));
