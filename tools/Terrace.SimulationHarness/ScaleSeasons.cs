using System.Diagnostics;
using System.Globalization;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

internal static partial class ScaleSample
{
    // One campaign per density. Compare a running simulator to a newly constructed
    // simulator loaded at the season boundary, including every saved history id.
    public static int Seasons(int seed, string directory)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            if (Path.Exists(directory)) throw new IOException("Scale seasons require a new directory.");
            Directory.CreateDirectory(directory);
            Console.WriteLine($"Synthetic two-season pilot | seed {seed} | milliseconds | verified cash, roster, fixtures and replay");
            Console.WriteLine("groups,roster,people,year,ms,members,admitted,exits,plans,stamps,history,cash,save_bytes,replay_sha256");
            foreach (var scenario in new Scenario[]{new(2,200),new(10,10),new(50,10),new(200,10)})
            {
                var world = Populate(scenario, seed);
                var game = CampaignSimulator.ForLivePilot(world);
                var funds = world.Organizations.ToDictionary(pair => pair.Key, pair => pair.Value.Cash);
                var store = new JsonCampaignStore();
                WorldState? restored = null;
                string prefix = Path.Combine(directory,$"g{scenario.Groups}-r{scenario.Roster}");
                foreach (int year in new[] {2027,2028})
                {
                    var date = new DateOnly(year,7,1);
                    var watch = Stopwatch.StartNew();
                    game.AdvanceTo(date);
                    watch.Stop();
                    Require(world.Seasons.Count(s => s.IsComplete) >= year - 2026, "Missing a season.");
                    var accounts = world.Transactions.GroupBy(t => t.Amount < 0 ? t.Source : t.Destination)
                        .ToDictionary(g => g.Key,g => g.Sum(t => t.Amount));
                    foreach (var (id,balance) in funds)
                        Require(world.Organizations[id].Cash == balance + accounts.GetValueOrDefault(id.Value.ToString()),
                            $"Unbalanced ledger for {id}.");
                    var members = world.Organizations.Values.SelectMany(g => g.Members)
                        .Where(m => WorldState.IsCurrentMember(m.Value)).Select(m => m.Key).ToArray();
                    Require(members.Distinct().Count() == members.Length,"Duplicate active membership.");
                    Require(world.Fixtures.All(f => f.Date > date || f.Result != null),"Unplayed fixture.");
                    var path = $"{prefix}-{year}.json.gz";
                    store.Save(world,path,compress:true);
                    if (restored != null) CampaignSimulator.ForLivePilot(restored).AdvanceTo(date);
                    else restored = store.Load(path);
                    var replay = $"{prefix}-{year}-replay.json.gz";
                    store.Save(restored,replay,compress:true);
                    Require(Digest(path) == Digest(replay),"Save or second season diverged.");
                    if (year == 2028) _ = store.Load(path);
                    int Count(string type) => world.History.Count(e => e.Type == type);
                    Console.WriteLine($"{scenario.Groups},{scenario.Roster},{world.Characters.Count},{year},{watch.Elapsed.TotalMilliseconds:F2}," +
                        $"{members.Length},{Count("CandidateAdmitted")},{Count("NpcAwayMemberLeft")},{world.MatchdayPlans.Count(p => p.Outcome != null)}," +
                        $"{world.PassportStamps.Count},{world.History.Count},{world.Organizations.Values.Sum(g => g.Cash)}," +
                        $"{new FileInfo(path).Length},{Digest(path)}");
                }
            }
            Console.WriteLine("SCALE SEASONS PASS");
            return 0;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or InvalidDataException or ArgumentException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }
}
