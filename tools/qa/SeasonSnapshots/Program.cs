using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

if (args.Length != 1 || Directory.Exists(args[0]) || File.Exists(args[0]))
    throw new ArgumentException("Supply a new directory for the four review saves.");

var output = Directory.CreateDirectory(args[0]);
var league = NorthernCircuitCampaign.Create(2026);
var career = CampaignSimulator.ForLivePilot(league);
// Retain a real supporter so the route can also open the diary after each jump.
career.BeginPersonalCareer(new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000001")));
career.SetPersonalMode(false);
var start = league.CurrentDate;
var store = new JsonCampaignStore();
foreach (var years in new[] { 0, 5, 20, 50 })
{
    var expected = start.AddYears(years);
    if (years > 0) career.AdvanceTo(expected);
    var file = Path.Combine(output.FullName, $"year{years}.json");
    store.Save(league, file, compress: true);
    var saved = store.Load(file);
    if (saved.CurrentDate != expected || saved.Fixtures.Count != league.Fixtures.Count)
        throw new InvalidDataException($"Snapshot did not round-trip at year {years}.");
    Console.WriteLine($"{years} years {saved.CurrentDate:yyyy-MM-dd} seasons {saved.Seasons.Count} fixtures {saved.Fixtures.Count}");
}
