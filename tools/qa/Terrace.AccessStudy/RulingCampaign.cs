using System.Globalization;
using System.Security.Cryptography;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

// Pair two runs of the real pilot at a single saved choice, not at a synthetic
// set of weights. The unfiled arm still permits other groups to speak.
internal static class RulingCampaign
{
    internal static void Run(string folder)
    {
        if (Directory.Exists(folder)) throw new ArgumentException("Supply an unused output directory.");
        Directory.CreateDirectory(folder);
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var store = new JsonCampaignStore();
        string PathFor(string name) => Path.Combine(folder, name + ".json.gz");
        string Digest(WorldState world, string name)
        {
            var path = PathFor(name);
            store.Save(world, path, compress: true);
            using var stream = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(stream));
        }
        using var periods = new StreamWriter(Path.Combine(folder, "horizons.csv")) { AutoFlush = true };
        using var rows = new StreamWriter(Path.Combine(folder, "rulings.csv")) { AutoFlush = true };
        periods.WriteLine("climate,seed,filed,years,date,scope,terms,retained,changed,suspended,repealed,reinstated,continuous,reports,first,settledFixtures,history,digest");
        rows.WriteLine("climate,seed,filed,ordinal,opened,adopted,effective,before,after,ruling,submissions,unserved,deferrals,decision,implementation");
        foreach (var climate in Enum.GetValues<AccessClimate>())
        foreach (int seed in Enumerable.Range(0, 16).Concat(new[] { 83, 99 }))
        {
            var source = CampaignFactory.CreateNewCampaign(seed);
            var start = source.CurrentDate;
            var id = source.SelectedOrganizationId!.Value;
            var initial = CampaignSimulator.ForLivePilot(source);
            var home = initial.UpcomingMatchdays(id).First();
            var ticket = initial.ConfirmMatchdayPlan(id, home.Id, MatchdayPlanCatalog.HomeBanner);
            initial.FollowClubTransition(id, climate);
            initial.AdvanceTo(home.Date);
            if (initial.AccessEvidence(id)?.Id != ticket.Id) throw new InvalidDataException("No attendance evidence.");
            var saved = Digest(source, "fork");
            foreach (bool filed in new[] { false, true })
            {
                var world = store.Load(PathFor("fork"));
                if (Digest(world, "read") != saved) throw new InvalidDataException("Different starting point.");
                var sim = CampaignSimulator.ForLivePilot(world);
                if (filed) sim.SubmitAccessEvidence(id, ticket.Id);
                int done = 0;
                foreach (int years in new[] { 1, 5, 10, 25, 50 })
                {
                    var date = start.AddYears(years);
                    sim.AdvanceTo(date);
                    var checksum = Digest(world, "active");
                    var reload = store.Load(PathFor("active"));
                    var policy = reload.ClubTransitions.Single();
                    var hearings = policy.AccessReviews!;
                    var decisions = hearings.Where(h => h.Decision?.Implemented != null).Select(h => h.Decision!).ToArray();
                    if (reload.CurrentDate != date || Digest(reload, "read") != checksum ||
                        reload.Transactions.Count(t => t.Id == ticket.TransactionId && t.Amount == -ticket.Cost) != 1 ||
                        reload.MatchdayPlans.Single(p => p.Id == ticket.Id).Outcome!.Attendance != 0 ||
                        hearings[0].Submissions.Count(s => s.Plan == ticket.Id) != (filed ? 1 : 0) || decisions.Length < done)
                        throw new InvalidDataException($"Changed history at {climate} {seed} {filed} {years}.");
                    for (int i = 0; i < decisions.Length; i++)
                    {
                        var entry = decisions[i];
                        var applied = entry.Implemented!.Value;
                        var previous = i == 0 ? policy.AnnouncementId : decisions[i-1].PolicyId;
                        if (entry.Predecessor != previous || hearings[i].DecisionOn != entry.AdoptedOn ||
                            entry.EffectiveOn != entry.AdoptedOn.AddDays(AccessInquiry.TransitionDays) ||
                            reload.AccessOn(policy, entry.EffectiveOn.AddDays(-1)) != entry.Before ||
                            reload.AccessOn(policy, entry.EffectiveOn) != entry.After ||
                            !reload.History.Any(e => e.Id == applied && e.Date == entry.EffectiveOn &&
                                e.Type == AccessInquiry.Applied && e.RelatedEntityIds.Contains(entry.Record.Value)))
                            throw new InvalidDataException($"Broken rule at {climate} {seed} {filed} {entry.EffectiveOn}.");
                        if (i >= done)
                            rows.WriteLine($"{climate},{seed},{filed},{i+1},{hearings[i].OpenedOn:yyyy-MM-dd},{entry.AdoptedOn:yyyy-MM-dd},{entry.EffectiveOn:yyyy-MM-dd},{entry.Before},{entry.After},{entry.Ruling},{entry.Indicators.Submissions},{entry.Indicators.Unserved},{entry.DeferredCycles},{entry.Record.Value:N},{applied.Value:N}");
                    }
                    done = decisions.Length;
                    bool Has(AccessRuling ruling) => decisions.Any(d => d.Ruling == ruling);
                    bool restored = decisions.Any(d => d.Before == AccessScope.Repealed && d.Ruling == AccessRuling.Restore);
                    var retained = decisions.Count(d => d.Ruling == AccessRuling.Retain);
                    var changed = decisions.Count(d => d.Before != d.After);
                    var active = !Has(AccessRuling.Suspend) && !Has(AccessRuling.Repeal);
                    periods.WriteLine($"{climate},{seed},{filed},{years},{date:yyyy-MM-dd},{reload.AccessOn(policy,date)},{done},{retained},{changed},{Has(AccessRuling.Suspend)},{Has(AccessRuling.Repeal)},{restored},{active},{hearings.Sum(h=>h.Submissions.Count)},{decisions[0].Ruling},{reload.Fixtures.Count(f=>f.Result!=null)},{reload.History.Count},{checksum}");
                    sim.AdvanceTo(date.AddDays(1));
                    var continued = CampaignSimulator.ForLivePilot(reload);
                    continued.AdvanceTo(date.AddDays(1));
                    if (Digest(world, "next") != Digest(reload, "continued"))
                        throw new InvalidDataException("The next day diverged.");
                    world = reload;
                    sim = continued;
                }
            }
            Console.WriteLine($"PAIRED POLICY {climate} seed={seed}");
        }
        Console.WriteLine("LIVE RULINGS PASS");
    }
}
