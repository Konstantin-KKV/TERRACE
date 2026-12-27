using System.Diagnostics;
using System.Security.Cryptography;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

internal static class ResidentProfile
{
    // Same applicant and clock, with a second full circuit present on alternate runs.
    // Time only the advance and the read-only queries. Check full saves outside the clock.
    public static int Run(string directory,int repeats)
    {
        if(Path.Exists(directory) || repeats<1 || repeats>10) return 1;
        Directory.CreateDirectory(directory);
        var group=CircuitStarts.LinkedOptions().First(c=>c.City.Name=="Dresden").Group;
        var store=new JsonCampaignStore();
        var hashes=new Dictionary<bool,string>();
        for(var i=0;i<=repeats;i++)
        foreach(var linked in new[]{i%2==1,i%2==0})
        {
            var w=linked?CircuitStarts.CreateLinked(99,group):CircuitStarts.CreateCountry(CircuitStarts.Germany,99,group);
            var sim=CampaignSimulator.ForLivePilot(w);
            var actor=sim.CareerChoices().First(p=>w.Organizations[group].Members.ContainsKey(p.Id));
            sim.BeginPersonalCareer(actor.Id);
            var start=w.CurrentDate;
            var tick=new Stopwatch();
            var queries=new List<double>();
            for(var month=1;month<=12;month++)
            {
                tick.Start();
                sim.AdvanceTo(start.AddMonths(month));
                tick.Stop();
                for(var j=0;j<20;j++)
                {
                    var clock=Stopwatch.GetTimestamp();
                    _=sim.NeighbourhoodBulletin();
                    _=sim.PersonalFreeHours(w.CurrentDate);
                    _=sim.PersonalProgressionChoices(group);
                    queries.Add(Stopwatch.GetElapsedTime(clock).TotalMilliseconds);
                }
            }
            var path=Path.Combine(directory,$"countries-{(linked?2:1)}-{i}.json.gz");
            store.Save(w,path,compress:true);
            var reload=store.Load(path);
            store.Save(reload,path+".next",compress:true);
            string Digest(string file)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
            var checksum=Digest(path);
            if(checksum!=Digest(path+".next") || hashes.TryGetValue(linked,out var last) && last!=checksum)
                throw new InvalidDataException("Profile replay changed a campaign.");
            hashes[linked]=checksum;
            queries.Sort();
            Console.WriteLine(FormattableString.Invariant($"run={i} countries={(linked?2:1)} actor={actor.Id.Value:N} residents={w.Characters.Count} groups={w.Organizations.Count} played={w.Fixtures.Count(f=>f.Result!=null)} history={w.History.Count} year_ms={tick.Elapsed.TotalMilliseconds:F2} reads_p50_ms={queries[119]:F4} reads_p95_ms={queries[227]:F4} save={checksum}"));
        }
        return 0;
    }
}
