using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

/// <summary>Take the chair for an already booked gathering. Never inject an attendee, booking, item or decision.</summary>
internal static class ArchiveCustodySlot
{
    internal static int Run(string input, string output)
    {
        if (!File.Exists(input) || Path.Exists(output)) return 1;
        var store = new JsonCampaignStore();
        var world = store.Load(input);
        if (world.Career?.IsPersonalMode != true) return 1;
        var sim = CampaignSimulator.ForLivePilot(world);
        var end = world.CurrentDate.AddYears(2);
        while (world.CurrentDate < end)
        {
            var gathering = world.CommunityEvents.FirstOrDefault(m => m.Kind == CommunityEventKind.Culture
                && m.Outcome == null && m.EventDate == world.CurrentDate.AddDays(1)
                && world.Collectibles.Any(c => c.OwnerId == m.OrganizationId && c.AcquiredOn <= m.EventDate.AddYears(-ArchiveCustody.Years)));
            if (gathering != null)
            {
                sim.SetPersonalMode(false);
                world.SelectOrganization(gathering.OrganizationId);
                sim.AdvanceTo(gathering.EventDate);
                if (sim.PendingPlayerEvents().SingleOrDefault(e => e.DefinitionId == ArchiveCustody.Key) is { } offer)
                {
                    store.Save(world,output);
                    if (!store.Load(output).TriggeredEvents.Any(e => e.Id == offer.Id && e.ResolvedOn == null)) return 1;
                    Console.WriteLine($"Ready {world.CurrentDate:yyyy-MM-dd} · archive custody {offer.Id.Value}");
                    return 0;
                }
                sim.SetPersonalMode(true);
            }
            else sim.AdvanceTo(world.CurrentDate.AddDays(1));
        }
        Console.Error.WriteLine("No qualifying programme and pair in the next two seasons.");
        return 1;
    }
}
