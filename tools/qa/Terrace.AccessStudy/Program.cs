using System.Diagnostics;
using System.Security.Cryptography;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

if (args is ["--rulings", var policies])
{
    RulingCampaign.Run(policies);
    return;
}

if(args is ["--countries",var horizons])
{
    CountryCampaign.Run(horizons);
    return;
}

if(args is ["--crossings",var route])
{
    CrossingCampaign.Run(route);
    return;
}

if(args is ["--mandates",var destination])
{
    SeatCampaign.Run(destination);
    return;
}

// Holds the match record constant in the calibration arm. Never writes synthetic histories to game saves.
// Live arm advances the same simulator and save codec as Godot, including autonomous activity.
if (args.Length != 1 || Directory.Exists(args[0])) throw new ArgumentException("Supply an unused output directory.");
var folder = Directory.CreateDirectory(args[0]).FullName;
var store = new JsonCampaignStore();
var start = CampaignFactory.CreateNewCampaign().CurrentDate;
var limit = start.AddYears(100);
var timings = Stopwatch.StartNew();

AccessDecision[] Project(int seed, AccessClimate climate, bool filed)
{
    var since = start.AddDays(3);
    var scope = AccessScope.Ground;
    var rule = new EventId(Guid.Empty);
    var date = start;
    var result = new List<AccessDecision>();
    while (date < limit)
    {
        var hearing = new AccessInquiry(date, rule, climate);
        var facts = date == start ? new AccessIndicators(0, 2, 80, 0, filed ? 1 : 0) : new AccessIndicators(0, 0, 0, 0, 0);
        var key = new EventId(new Guid(date.DayNumber, 0, 0, new byte[8]));
        var choice = AccessReview.Decide(seed, PilotWorldGeography.DomesticCountry, since, scope, rule, hearing, facts, key);
        if (choice.EffectiveOn > limit) break;
        result.Add(choice);
        scope = choice.After;
        rule = choice.PolicyId;
        date = choice.RevisitOn ?? limit;
    }
    return result.ToArray();
}

using (var grid = File.CreateText(Path.Combine(folder, "controlled.csv")))
{
    grid.WriteLine("climate,seed,years,implemented,retained,deferrals,unchanged,activeThrough,firstRepeal,restoredAfterRepeal,relaxed,expanded,replaced,suspended,firstRulingChangedByReport");
    foreach (var climate in Enum.GetValues<AccessClimate>())
    {
        var rows = new List<AccessDecision[]>();
        var changed = 0;
        for (var seed = 0; seed < 512; seed++)
        {
            var decisions = Project(seed, climate, true);
            var baseline = Project(seed, climate, false);
            var change = decisions.First().Ruling != baseline.First().Ruling;
            if (change) changed++;
            if (!decisions.SequenceEqual(Project(seed, climate, true))) throw new InvalidDataException("A hearing redrew.");
            rows.Add(decisions);
            foreach (var years in new[] { 5, 10, 25, 50, 100 })
            {
                var cutoff = start.AddYears(years);
                var series = decisions.TakeWhile(d => d.EffectiveOn <= cutoff).ToArray();
                var retained = series.Count(d => d.Ruling == AccessRuling.Retain);
                var first = series.FirstOrDefault(d => d.After == AccessScope.Repealed)?.EffectiveOn;
                bool Any(AccessRuling choice) => series.Any(d => d.Ruling == choice);
                var active = !Any(AccessRuling.Suspend) && !Any(AccessRuling.Repeal);
                var restored = series.Any(d => d.Before == AccessScope.Repealed && d.Ruling == AccessRuling.Restore);
                grid.WriteLine($"{climate},{seed},{years},{series.Length},{retained},{series.Sum(d => d.DeferredCycles)},{retained == series.Length},{active},{first:yyyy-MM-dd},{restored},{Any(AccessRuling.Relax)},{Any(AccessRuling.Expand)},{Any(AccessRuling.Replace)},{Any(AccessRuling.Suspend)},{change}");
            }
        }
        if (changed is < 1 or > 100)
            throw new InvalidDataException("A single report must matter, without dominating first decisions.");
        var events = rows.SelectMany(d => d).Select(d => d.Ruling).Distinct().Count();
        if (events != Enum.GetValues<AccessRuling>().Length) throw new InvalidDataException("An outcome never appeared.");
        Console.WriteLine($"CONTROL {climate} seeds={rows.Count} outcomes={events} decisions={rows.Sum(d => d.Length)}");
    }
}

string Digest(WorldState world, string name)
{
    var path = Path.Combine(folder, name);
    store.Save(world, path, compress: true);
    using var file = File.OpenRead(path);
    return Convert.ToHexString(SHA256.HashData(file));
}

using var live = File.CreateText(Path.Combine(folder, "live.csv"));
live.WriteLine("climate,seed,years,decisions,reports,fixtures,plans,history,scope,issuedToNpc,digest");
foreach (var climate in Enum.GetValues<AccessClimate>())
{
    const int seed = 99;
    var world = CampaignFactory.CreateNewCampaign(seed);
    var id = world.SelectedOrganizationId!.Value;
    var sim = CampaignSimulator.ForLivePilot(world);
    var match = sim.UpcomingMatchdays(id).First();
    var booking = sim.ConfirmMatchdayPlan(id, match.Id, MatchdayPlanCatalog.HomeBanner);
    sim.FollowClubTransition(id, climate);
    sim.AdvanceTo(match.Date);
    sim.SubmitAccessEvidence(id, booking.Id);
    foreach (var years in new[] { 5, 10, 25, 50, 100 })
    {
        sim.AdvanceTo(start.AddYears(years));
        var digest = Digest(world, "running.json.gz");
        var reload = store.Load(Path.Combine(folder, "running.json.gz"));
        var policy = reload.ClubTransitions.Single();
        var cases = policy.AccessReviews!;
        if (digest != Digest(reload, "reloaded.json.gz") ||
            reload.Transactions.Count(t => t.Id == booking.TransactionId && t.Amount == -booking.Cost) != 1 ||
            reload.MatchdayPlans.Single(p => p.Id == booking.Id).Outcome!.Attendance != 0 ||
            cases[0].Submissions.Count(s => s.Plan == booking.Id) != 1)
            throw new InvalidDataException($"Save or historical evidence changed at {climate} {years}.");
        var issued = policy.Credentials.Count(c => c.SponsorId != null && c.SponsorId != id);
        live.WriteLine($"{climate},{seed},{years},{cases.Count(c => c.Decision?.Implemented != null)},{cases.Sum(c => c.Submissions.Count)},{reload.Fixtures.Count(f => f.Result != null)},{reload.MatchdayPlans.Count},{reload.History.Count},{reload.AccessOn(policy, reload.CurrentDate)},{issued},{digest}");
        live.Flush();
        Console.WriteLine($"LIVE {climate} years={years} reviews={cases.Count} events={reload.History.Count} elapsed={timings.Elapsed}");
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        var next = CampaignSimulator.ForLivePilot(reload);
        next.AdvanceTo(world.CurrentDate);
        if (Digest(world, "next.json.gz") != Digest(reload, "continued.json.gz"))
            throw new InvalidDataException($"Next day diverged at {climate} {years}.");
        world = reload;
        sim = next;
    }
}
Console.WriteLine($"ACCESS STUDY PASS elapsed={timings.Elapsed}");
