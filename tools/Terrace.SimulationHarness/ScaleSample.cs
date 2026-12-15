using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

/// <summary>
/// Opt-in load sample. Populate a new fictional pilot, never a supplied save.
/// Change one axis at a time and verify the actual paid trip in each sample.
/// </summary>
internal static partial class ScaleSample
{
    private const int Repeats = 3;
    private const int Queries = 10;
    private sealed record Scenario(int Groups, int Roster);
    private sealed record Measures(double CreateMs, double EligibilityMs, double CouncilMs, double IcebergsMs,
        double AdvanceMs, long AdvanceAllocatedBytes, double SaveMs, double LoadMs);
    private sealed record Outcome(int Characters, int MembersBefore, int MembersAfter, int Voters,
        decimal FullFare, bool FullFareAvailable, int Travelled, int Missed, decimal Paid,
        decimal OwnStart, decimal OwnEnd, decimal AllStart, decimal AllEnd, int SettledPlans,
        int Stamps, int Transactions, long GzipBytes, string CheckpointSha256, string ReplaySha256);
    private sealed record Sample(Outcome Facts, Measures Timings);

    public static int Run(int seed, string directory)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            if (Path.Exists(directory)) throw new IOException("Scale samples require a new directory.");
            Directory.CreateDirectory(directory);
            Console.WriteLine($"Synthetic scale | seed {seed} | {RuntimeInformation.FrameworkDescription} {RuntimeInformation.ProcessArchitecture} | {Repeats} trials after pilot warmup");
            _ = Measure(new Scenario(2, 2), seed, Path.Combine(directory, "warmup"));
            Scenario[] scenarios = [new(2, 2), new(2, 10), new(2, 50), new(2, 200), new(10, 10), new(50, 10), new(200, 10)];
            Console.WriteLine("groups roster people | create eligibility council contacts advance save load (median ms) | paid seats missed | own cash | gzip bytes");
            foreach (var scenario in scenarios)
            {
                var name = $"g{scenario.Groups}-r{scenario.Roster}";
                var trials = Enumerable.Range(1, Repeats).Select(i => Measure(scenario, seed, Path.Combine(directory, $"{name}-{i}"))).ToArray();
                var facts = trials[0].Facts;
                Require(trials.All(s => s.Facts == facts), $"Repeated state or digest mismatch in {name}.");
                double Median(Func<Measures, double> metric) => trials.Select(t => metric(t.Timings)).Order().ElementAt(Repeats / 2);
                var median = new Measures(Median(t => t.CreateMs), Median(t => t.EligibilityMs), Median(t => t.CouncilMs),
                    Median(t => t.IcebergsMs), Median(t => t.AdvanceMs), (long)Median(t => t.AdvanceAllocatedBytes),
                    Median(t => t.SaveMs), Median(t => t.LoadMs));
                File.WriteAllText(Path.Combine(directory, name + ".json"), JsonSerializer.Serialize(new
                {
                    seed, scenario, runtime = RuntimeInformation.FrameworkDescription, cpu = RuntimeInformation.ProcessArchitecture.ToString(),
                    facts, median, trials = trials.Select(t => t.Timings)
                }, new JsonSerializerOptions { WriteIndented = true }));
                Console.WriteLine($"{scenario.Groups,6} {scenario.Roster,6} {facts.Characters,6} | " +
                    $"{median.CreateMs:F3} {median.EligibilityMs:F4} {median.CouncilMs:F3} {median.IcebergsMs:F3} {median.AdvanceMs:F3} {median.SaveMs:F3} {median.LoadMs:F3} | " +
                    $"{facts.Paid} {facts.Travelled} {facts.Missed} | {facts.OwnStart}->{facts.OwnEnd} | {facts.GzipBytes}");
            }
            Console.WriteLine("SCALE SAMPLE PASS | all checkpoint hashes reproduced and all resumed campaigns matched uninterrupted play");
            return 0;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Scale sample failed: {ex.Message}");
            return 1;
        }
    }

    private static Sample Measure(Scenario scenario, int seed, string folder)
    {
        Directory.CreateDirectory(folder);
        var clock = Stopwatch.StartNew();
        var world = Populate(scenario, seed);
        var game = CampaignSimulator.ForLivePilot(world);
        double creation = clock.Elapsed.TotalMilliseconds;
        var owner = world.SelectedOrganizationId!.Value;
        var initial = world.Organizations[owner];
        var trip = world.Fixtures.Where(f => f.AwayClubId == initial.ClubId).MinBy(f => f.Date)!;
        var opening = world.Organizations.ToDictionary(p => p.Key, p => p.Value.Cash);
        int Members() => world.Organizations.Values.Sum(g => g.Members.Values.Count(WorldState.IsCurrentMember));
        int membersBefore = Members();
        var sequence = world.IdentifierSequence;
        var offers = game.PreviewMatchdayOptions(owner, trip.Id);
        var full = offers.Where(o => o.ProjectedAttendance == scenario.Roster).MinBy(o => o.Option.Cost)!;
        var rail = offers.Single(o => o.Option.Id == MatchdayPlanCatalog.AwayRail);
        clock.Restart();
        for (int i = 0; i < Queries; i++)
        {
            Require(game.ProjectedMatchdayMembers(owner, trip.Id).Count == scenario.Roster, "Roster projection changed.");
            Require(game.PreviewMatchdayOptions(owner, trip.Id).Count == offers.Count, "Quote count changed.");
        }
        var eligibility = clock.Elapsed.TotalMilliseconds / Queries;
        clock.Restart();
        int voters = game.AuthorityOf(owner).Count;
        var council = clock.Elapsed.TotalMilliseconds;
        Require(voters == scenario.Roster, "Incomplete council roster.");
        clock.Restart();
        foreach (var other in world.Organizations.Keys)
            if (other != owner) Require(game.ViewIceberg(owner, other).SubjectId == other, "Wrong iceberg subject.");
        var contacts = clock.Elapsed.TotalMilliseconds;
        Require(sequence == world.IdentifierSequence, "A projection allocated a campaign ID.");
        var booking = game.ConfirmMatchdayPlan(owner, trip.Id, rail.Option.Id);
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        clock.Restart();
        var advanced = game.AdvanceTo(new DateOnly(2026, 8, 2));
        var simulation = clock.Elapsed.TotalMilliseconds;
        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Require(advanced.DaysAdvanced == 32 && advanced.FixturesResolved == 4, "Unexpected calendar coverage.");
        var receipt = world.MatchdayPlans.Single(p => p.Id == booking.Id);
        var result = receipt.Outcome ?? throw new InvalidDataException("Trip did not settle.");
        Require(result.Attendance == rail.ProjectedAttendance && result.EligibleRoster == scenario.Roster
                && result.Attendance + result.LeftBehind.Count == scenario.Roster
                && world.PassportStamps.Count(s => s.PlanId == receipt.Id) == result.Attendance
                && world.Transactions.Single(t => t.Id == receipt.TransactionId).Amount == -booking.Cost,
            "Published roster, payment, outcome and stamps disagree.");
        foreach (var (group, start) in opening)
        {
            var account = group.Value.ToString();
            var delta = world.Transactions.Where(t => t.Source == account || t.Destination == account).Sum(t => t.Amount);
            Require(world.Organizations[group].Cash == start + delta, $"Cash does not match the ledger for {account}.");
        }

        var store = new JsonCampaignStore();
        var checkpoint = Path.Combine(folder, "checkpoint.json.gz");
        clock.Restart();
        store.Save(world, checkpoint, compress: true);
        var save = clock.Elapsed.TotalMilliseconds;
        clock.Restart();
        var restored = store.Load(checkpoint);
        var load = clock.Elapsed.TotalMilliseconds;
        var facts = new Outcome(world.Characters.Count, membersBefore, Members(), voters, full.Option.Cost, full.UnavailableReason is null,
            result.Attendance, result.LeftBehind.Count, booking.Cost, initial.Cash, world.Organizations[owner].Cash, opening.Values.Sum(),
            world.Organizations.Values.Sum(g => g.Cash), world.MatchdayPlans.Count(p => p.Outcome is not null), world.PassportStamps.Count,
            world.Transactions.Count, new FileInfo(checkpoint).Length, Digest(checkpoint), "");
        var end = new DateOnly(2026, 8, 9);
        game.AdvanceTo(end);
        CampaignSimulator.ForLivePilot(restored).AdvanceTo(end);
        string ContinueDigest(WorldState campaign, string file)
        {
            var path = Path.Combine(folder, file);
            store.Save(campaign, path, compress: true);
            return Digest(path);
        }
        var replay = ContinueDigest(restored, "resumed.json.gz");
        Require(replay == ContinueDigest(world, "uninterrupted.json.gz"), "Resumed play diverged after the next round.");
        return new Sample(facts with { ReplaySha256 = replay },
            new Measures(creation, eligibility, council, contacts, simulation, allocated, save, load));
    }

    private static WorldState Populate(Scenario scenario, int seed)
    {
        var world = CampaignFactory.CreateNewCampaign(seed);
        var owner = world.Organizations[world.SelectedOrganizationId!.Value];
        var clubs = world.Seasons.Single(s => s.Id == CampaignFactory.PilotSeasonId).Participants;
        Require(world.Organizations.Count == 2 && owner.Members.Count == 2, "Pilot founders changed. Review sample assumptions.");
        Fill(owner, 0, scenario.Roster);
        for (int i = 2; i < scenario.Groups; ++i)
        {
            var club = clubs[(i - 2) % clubs.Count];
            var group = new Organization(new OrganizationId(Guid.Parse($"ee000000-0000-0000-0000-{i:x12}")),
                $"Synthetic section {i}", club, 1000m, GovernanceKind.Democratic)
            {
                LeaderId = MemberId(i, 0), Locality = world.Clubs[club].City, Provenance = DataProvenance.Fictional
            };
            Fill(group, i, 10);
            world.Organizations.Add(group.Id, group);
        }
        return world;

        static CharacterId MemberId(int group, int n) => new(Guid.Parse($"ee000001-0000-0000-{group:x4}-{n:x12}"));
        void Fill(Organization group, int slot, int count)
        {
            for (int n = group.Members.Count; n < count; ++n)
            {
                var id = MemberId(slot, n);
                world.Characters.Add(id, new Character(id, $"Synthetic supporter {slot}-{n}", new DateOnly(1990 + n % 12, 1, 1), group.ClubId)
                {
                    Locality = world.Clubs[group.ClubId].City, Provenance = DataProvenance.Fictional,
                    Skills = [n == 0 ? CharacterSkill.Logistics : CharacterSkill.CulturalWork]
                });
                group.Members.Add(id, n == 0 ? MembershipStatus.Organizer : MembershipStatus.RegularMember);
            }
        }
    }

    private static string Digest(string path)
    {
        using var input = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(input));
    }

    private static void Require(bool valid, string message)
    {
        if (!valid) throw new InvalidDataException(message);
    }
}
