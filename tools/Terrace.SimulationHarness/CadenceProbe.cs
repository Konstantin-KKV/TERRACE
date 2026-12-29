using System.Diagnostics;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

/// <summary>Observe offers every day. Only scheduled visits may execute a decision.</summary>
internal sealed class CadenceProbe : IDisposable
{
    private readonly StreamWriter _days;
    private readonly StreamWriter _checks;
    private readonly string _schedule;
    private readonly Stopwatch _elapsed = Stopwatch.StartNew();
    private int _last = -14;
    public int Visits { get; private set; }

    public CadenceProbe(string directory, int seed, string route, string schedule)
    {
        _schedule = schedule;
        _days = new(Path.Combine(directory, "days.csv"));
        _checks = new(Path.Combine(directory, "checks.csv"));
        _days.WriteLine("day,date,visit,tick,retired,job,balance,nextDays,nearby,available,preferred,selection,ticketMin,blocks");
        _checks.WriteLine("seed,route,cadence,years,days,visits,elapsedMs,saveMs,loadMs,inflateMs,parseMs,validateMs,bytes,jsonBytes,format,peakBytes,sha256");
        Seed = seed;
        Route = route;
    }

    private int Seed { get; }
    private string Route { get; }

    public bool Due(int day, WorldState world, CampaignSimulator game) => _schedule switch
    {
        "fortnight" => day % 14 == 0,
        "week" => day % 7 == 0,
        "offset" => day % 14 == 3,
        "fixture" => day - _last >= 14 || game.UpcomingPersonalFixtures()
            .Any(f => f.Date == world.CurrentDate.AddDays(7) && !world.Career!.Trips.Any(t => t.FixtureId == f.Id)),
        _ => throw new ArgumentOutOfRangeException(nameof(_schedule))
    };

    public void Observe(WorldState world, CampaignSimulator game, bool visit, int tick, IEnumerable<string> options,
        IEnumerable<string> priority, string? selected)
    {
        var career = world.Career!;
        int day = world.CurrentDate.DayNumber - career.StartedOn.DayNumber;
        var fixtures = game.UpcomingPersonalFixtures();
        var near = fixtures.TakeWhile(f => f.Date <= world.CurrentDate.AddDays(28)).ToArray();
        var tickets = near.SelectMany(f => game.PersonalTripOffers(f.Id)).ToList();
        var price = tickets.Where(t => t.UnavailableReason == null).Min(t => (decimal?)t.Cost);
        var reasons = string.Join("|", tickets.Select(t => t.UnavailableReason).OfType<string>().Distinct());
        int? next = fixtures.Count == 0 ? null : fixtures[0].Date.DayNumber - world.CurrentDate.DayNumber;
        var preferred = string.Join("|",priority.Intersect(options));
        var quoted = "\"" + reasons.Replace("\"","\"\"") + "\"";
        _days.WriteLine($"{day},{world.CurrentDate:yyyy-MM-dd},{(visit ? 1 : 0)},{tick},{(career.IsRetired ? 1 : 0)}," +
            $"{career.Employment},{world.PersonalBalance(career.CharacterId)},{next},{near.Length},{string.Join("|",options)}," +
            $"{preferred},{selected},{price},{quoted}");
        if (!visit) return;
        _last = day;
        Visits++;
    }

    public void Check(int years, int days, TimeSpan save, CampaignLoadTimings load, string hash)
    {
        using var process = Process.GetCurrentProcess();
        _checks.WriteLine($"{Seed},{Route},{_schedule},{years},{days},{Visits},{_elapsed.ElapsedMilliseconds}," +
            $"{save.TotalMilliseconds:F3},{load.Total.TotalMilliseconds:F3},{load.Decompression.TotalMilliseconds:F3}," +
            $"{load.Deserialize.TotalMilliseconds:F3},{load.ValidateAndMaterialize.TotalMilliseconds:F3}," +
            $"{load.StoredBytes},{load.JsonBytes},{load.FormatVersion},{process.PeakWorkingSet64},{hash}");
        _days.Flush();
        _checks.Flush();
    }

    public void Dispose()
    {
        _days.Dispose();
        _checks.Dispose();
    }
}
