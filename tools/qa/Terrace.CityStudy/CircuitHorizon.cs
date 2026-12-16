using System.Diagnostics;
using System.Security.Cryptography;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

// A passive observer, alternating the selected club each July. No synthetic cash or attendance.
internal static class CircuitHorizon
{
    internal static void Run(string directory, int seed, int years)
    {
        if (years is < 1 or > 100 || Directory.Exists(directory) || File.Exists(directory))
            throw new ArgumentException("Use an unused output directory and 1–100 full seasons.");
        Directory.CreateDirectory(directory);
        var starts = CircuitStarts.LinkedOptions();
        var a = starts.First(s=>s.City.Name=="Niš").Group;
        var b = starts.First(s=>s.City.Name=="Dresden").Group;
        var world = CircuitStarts.CreateLinked(seed,a);
        var store = new JsonCampaignStore();
        Console.WriteLine("seed,season,active,results,moves,members,original_members,groups,nonpositive_cash,travelled,passports,allocations,waiting,history,memories,advance_ms,write_ms,read_ms,gzip_bytes,sha256");
        var initial = world.Characters.Keys.ToHashSet();
        for (int year=1;year<=years;year++)
        {
            var then = world.CurrentDate;
            var target = then.AddYears(1);
            var active = world.ActiveCircuit!.Key;
            var clock = Stopwatch.StartNew();
            CampaignSimulator.ForLivePilot(world).AdvanceTo(target);
            long cost = clock.ElapsedMilliseconds;
            var results = world.Fixtures.Count(f=>f.Date>then && f.Date<=target && f.Result!=null);
            var movements = world.History.Count(e=>e.Type==LeagueCalendar.MoveRecord && e.Date>then);
            var clubs = world.Organizations.Values.Where(o=>world.RegisterFor(o.ClubId)!=null).ToDictionary(o=>o.Id);
            var people = clubs.Values.SelectMany(o=>o.Members.Where(m=>WorldState.IsCurrentMember(m.Value)).Select(m=>m.Key)).ToHashSet();
            var played = world.Fixtures.Where(f=>f.Result!=null && f.Date>then).Select(f=>f.Id).ToHashSet();
            var tickets = world.GuestSectors.Values.Where(g=>played.Contains(g.Match)).ToArray();
            if (movements!=2 || tickets.Any(t=>t.Availability(target).Claimed>t.Capacity) ||
                results!=world.History.Count(h=>h.Date>then && h.Type=="FixtureResult"))
                throw new InvalidDataException($"Season {year} lost a fixture, movement or capacity constraint.");
            int travel = world.MatchdayPlans.Where(p=>played.Contains(p.FixtureId) && clubs.ContainsKey(p.OrganizationId)
                && p.Venue==MatchdayVenue.Away).Sum(p=>p.Outcome?.Attendance??0);
            int stamps = world.PassportStamps.Count(s=>s.Date>then && s.OrganizationId is { } id && clubs.ContainsKey(id));
            world.SelectOrganization(year%2==1 ? b : a);
            string[] measurements = ["","","",""];
            if (year is 1 or 5 or 10 or 25 or 50 or 100 || year==years)
            {
                string path=Path.Combine(directory,$"year-{year}.json.gz");
                clock.Restart();
                store.Save(world,path,compress:true);
                measurements[0] = clock.ElapsedMilliseconds.ToString();
                clock.Restart();
                var copy = store.Load(path);
                measurements[1] = clock.ElapsedMilliseconds.ToString();
                measurements[2] = new FileInfo(path).Length.ToString();
                using (var saved = File.OpenRead(path)) measurements[3] = Convert.ToHexString(SHA256.HashData(saved));
                if (copy.CircuitOrigin!=world.CircuitOrigin || copy.LinkedCircuit!=world.LinkedCircuit
                    || copy.ActiveCircuit?.Key==active || copy.SelectedOrganizationId!=world.SelectedOrganizationId
                    || !copy.Fixtures.SequenceEqual(world.Fixtures) || !copy.Memories.SequenceEqual(world.Memories)
                    || !copy.Transactions.SequenceEqual(world.Transactions)
                    || !copy.History.Select(e=>e.Id).SequenceEqual(world.History.Select(e=>e.Id))
                    || clubs.Values.Any(o=>copy.Organizations[o.Id].Cash!=o.Cash ||
                        !copy.Organizations[o.Id].Members.OrderBy(k=>k.Key.Value).SequenceEqual(o.Members.OrderBy(k=>k.Key.Value))))
                    throw new InvalidDataException($"Changed records on reload in season {year}.");
                world=copy;
            }
            Console.WriteLine(string.Join(",",seed,year,active,results,movements,people.Count,people.Count(initial.Contains),
                clubs.Count,clubs.Values.Count(o=>o.Cash<=0),travel,stamps,tickets.Length,
                tickets.Sum(t=>t.Availability(target).TotalWaiting),world.History.Count,world.Memories.Count,cost,string.Join(",",measurements)));
        }
    }
}
