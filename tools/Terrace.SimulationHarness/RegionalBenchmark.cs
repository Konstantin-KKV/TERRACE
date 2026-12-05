using System.Diagnostics;
using System.Security.Cryptography;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

internal static class RegionalBenchmark
{
    internal static int Run(int seasons, int seed, bool pyramid)
    {
        var clock = Stopwatch.StartNew();
        var world = RegionalCircuitCampaign.Create(seed, pyramid);
        var creation = clock.ElapsedMilliseconds;
        var regions = RegionalLeagueCatalog.Enrolled(world);
        var clubs = regions.SelectMany(item => item.Clubs).ToHashSet();
        Console.WriteLine($"{(pyramid ? "Serrandia pyramid" : "Regional circuit")} · seed {seed} · {seasons} seasons");
        Console.WriteLine($"Creation {creation} ms · {regions.Count} regional leagues · {clubs.Count} clubs · " +
            $"{world.Organizations.Values.Count(group => clubs.Contains(group.ClubId))} groups · " +
            $"{world.Characters.Values.Count(member => clubs.Contains(member.ClubAffinity))} founding supporters");
        var live = CampaignSimulator.ForLivePilot(world);
        var store = new JsonCampaignStore();
        var scratch = Directory.CreateTempSubdirectory("terrace-regional-benchmark-");
        try
        {
            var path = Path.Combine(scratch.FullName, "regional.json");
            var firstYear = world.CurrentDate.Year;
            WorldState? restored = null;
            CampaignSimulator? replay = null;
            for (var index = 0; index < seasons; index++)
            {
                var end = new DateOnly(firstYear + index, 12, 31);
                clock.Restart();
                var result = live.AdvanceTo(end);
                var elapsed = clock.ElapsedMilliseconds;
                replay?.AdvanceTo(end);
                Console.WriteLine($"{end.Year} · {result.DaysAdvanced} days · {result.FixturesResolved} matches · " +
                    $"{result.SeasonsCompleted} competitions completed · {elapsed} ms");
                if (pyramid)
                {
                    var decision = world.History.LastOrDefault(record => record.Type == SerrandiaPyramid.DecisionHistoryType && record.Date.Year == end.Year);
                    if (decision is null) return 1;
                    Console.WriteLine($"  {decision.Description}");
                }
                if (index != 0) continue;
                clock.Restart();
                store.Save(world, path, compress: true);
                var save = clock.ElapsedMilliseconds;
                clock.Restart();
                restored = store.Load(path);
                Console.WriteLine($"Checkpoint · {new FileInfo(path).Length} bytes gzip · save {save} ms · load {clock.ElapsedMilliseconds} ms");
                replay = CampaignSimulator.ForLivePilot(restored);
            }
            byte[] Digest(WorldState campaign)
            {
                store.Save(campaign, path);
                using var stream = File.OpenRead(path);
                return SHA256.HashData(stream);
            }
            var replayMatches = restored is not null && Digest(world).SequenceEqual(Digest(restored));
            Console.WriteLine($"Full save after independent checkpoint replay · {(replayMatches ? "identical" : "different")}");
            var comparison = RegionalCircuitCampaign.Create(seed, pyramid);
            new CampaignSimulator(comparison, recurringPilotSeasons: true).AdvanceTo(world.CurrentDate);
            foreach (var campaign in new[] { world, comparison })
            {
                var mode = ReferenceEquals(campaign, world) ? "Live" : "Without NPC planning";
                var groups = campaign.Organizations.Values.Where(item => clubs.Contains(item.ClubId)).Select(group => group.Id).ToHashSet();
                var plans = campaign.MatchdayPlans.Count(item => groups.Contains(item.OrganizationId));
                var programs = campaign.InternationalPrograms.Count(item => groups.Contains(item.OrganizerId));
                Console.WriteLine($"{mode} · paid matchdays {plans} · exchanges {programs} · " +
                    $"community bookings {campaign.CommunityEvents.Count(item => groups.Contains(item.OrganizationId))} · " +
                    $"supporters {campaign.Characters.Values.Count(person => clubs.Contains(person.ClubAffinity))}");
            }
            return replayMatches && live.SupporterIntakeProblem is null && live.RegionalSeasonPlanningProblems.Values.All(reason => reason is null) ? 0 : 1;
        }
        finally
        {
            scratch.Delete(recursive: true);
        }
    }
}
