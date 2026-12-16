using Terrace.Core;
using Terrace.Persistence;

// Read one synthetic checkpoint at a time. No changes to the observed world.
internal static class PeerStudy
{
    internal static void Measure(string path)
    {
        var world = new JsonCampaignStore().Load(path);
        var end = world.CurrentDate;
        var start = end.AddYears(-1);
        var groups = world.Organizations.Values.Where(o => world.RegisterFor(o.ClubId)?.Key
            is "terrace-rhine" or "terrace-danube").ToDictionary(o => o.Id.Value);
        var history = world.History.Where(h => h.Type is "NpcAwaySeatShortage" or "NpcAwayMemberLeft" or PeerTravel.Evidence
            && groups.ContainsKey(h.RelatedEntityIds.First())).ToList();
        var missed = history.Where(h => h.Type == "NpcAwaySeatShortage" && h.Date > start && h.Date <= end)
            .SelectMany(h => h.RelatedEntityIds.Skip(3).Select(person => (Group: h.RelatedEntityIds.First(), Person: person)))
            .GroupBy(pair => pair).ToList();
        var rides = world.MatchdayPlans.Where(p => groups.ContainsKey(p.OrganizationId.Value) && p.Venue == MatchdayVenue.Away
            && p.Cancellation == null && p.Cost > 0 && p.Outcome is { } o && o.ResolvedOn > start && o.ResolvedOn <= end)
            .SelectMany(p => p.Outcome!.Attendees.Select(id => (Group: p.OrganizationId.Value, Person: id.Value))).ToList();
        var served = rides.ToHashSet();
        int excluded = missed.Count(pair => pair.Count() >= 2 && !served.Contains(pair.Key));
        int turns = history.Count(h => h.Type == PeerTravel.Evidence);
        int exits = history.Count(h => h.Type == "NpcAwayMemberLeft");
        Console.WriteLine($"{Path.GetFileName(Path.GetDirectoryName(path))} seed={world.RandomSeed} through={end:yyyy-MM-dd} " +
            $"groups={groups.Count} nonpositive={groups.Values.Count(o => o.Cash <= 0)} " +
            $"rides={rides.Count} served={served.Count} missed={missed.Sum(g => g.Count())} " +
            $"repeatedWithoutRide={excluded}/{missed.Count} lifetimeTurns={turns} lifetimeAwayExits={exits}");
    }

    internal static void Show(string path, string destination)
    {
        if (Path.Exists(destination)) throw new ArgumentException("Use an unused destination path.");
        var store = new JsonCampaignStore();
        var world = store.Load(path);
        var latest = world.History.Last(h => h.Type == PeerTravel.Evidence);
        world.SelectOrganization(latest.RestrictedTo!.Single());
        store.Save(world, destination, compress: true);
        Console.WriteLine($"{latest.Date:yyyy-MM-dd} {latest.Description}");
    }
}
