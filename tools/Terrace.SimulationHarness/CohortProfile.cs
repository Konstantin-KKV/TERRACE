using System.Diagnostics;
using System.Security.Cryptography;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

internal static class CohortProfile
{
    // Time only gameplay. Digest whole compressed campaigns, including hidden contacts, after reload.
    public static int Run(string directory)
    {
        if (Path.Exists(directory)) return 1;
        Directory.CreateDirectory(directory);
        using var csv=File.CreateText(Path.Combine(directory,"cost.csv"));
        csv.WriteLine("seed,years,people,cohorts,meetings,members,history,cpu_ms,wall_ms,allocated_mb,save_bytes,digest");
        var store=new JsonCampaignStore();
        using var process=Process.GetCurrentProcess();
        foreach (var seed in new[]{7,99})
        {
            var world=CivicPilot.Create(seed,coast:CoastStart.Application);
            var start=world.CurrentDate;
            var sim=CampaignSimulator.ForLivePilot(world);
            sim.FollowRegionalCrisis(world.SelectedOrganizationId!.Value);
            foreach (var years in new[]{1,5,10,25,50,100})
            {
                var until=start.AddYears(years);
                var time=process.TotalProcessorTime;
                var allocation=GC.GetTotalAllocatedBytes(true);
                var clock=Stopwatch.StartNew();
                sim.AdvanceTo(until);
                clock.Stop();
                var mb=(GC.GetTotalAllocatedBytes(true)-allocation)/1e6;
                var cpu=process.TotalProcessorTime-time;
                var summary=ResidenceRegister.Read(world);
                var arrivals=world.History.Count(h=>h.Type==SupporterIntake.HistoryType);
                var meetings=world.History.Count(h=>h.Type==CampaignSimulator.NpcIntroductionType);
                var members=world.Organizations.Values.Sum(g=>g.Members.Values.Count(WorldState.IsCurrentMember));
                if (world.Cities.Keys.Sum(id=>summary.NewAdults(id))!=arrivals ||
                    summary.Residents.Values.Sum()!=world.Characters.Count || summary.Changes(DepotPlacement.Origin)!=(1,1)
                    || world.CurrentDate!=until || sim.SupporterIntakeProblem!=null)
                    throw new InvalidDataException("Population or move mismatch.");
                var path=Path.Combine(directory,$"city-{seed}-{years}.json.gz");
                store.Save(world,path,compress:true);
                var copy=store.Load(path);
                store.Save(copy,path+".next",compress:true);
                string Digest(string file)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
                var hash=Digest(path);
                if (hash!=Digest(path+".next")) throw new InvalidDataException("Cohort reload changed the campaign.");
                csv.WriteLine(FormattableString.Invariant($"{seed},{years},{world.Characters.Count},{arrivals},{meetings},{members},{world.History.Count},{cpu.TotalMilliseconds:F2},{clock.Elapsed.TotalMilliseconds:F2},{mb:F2},{new FileInfo(path).Length},{hash}"));
                csv.Flush();
            }
        }
        return 0;
    }
}
