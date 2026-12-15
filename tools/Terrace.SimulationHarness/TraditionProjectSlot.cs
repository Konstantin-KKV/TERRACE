using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

/// <summary>Two gatherings, recorded participants and a still-open council choice for native QA.</summary>
internal static class TraditionProjectSlot
{
    internal static int Run(string path)
    {
        if (Path.Exists(path)) return 1;
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.RecruitMember(group,new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000005")));
        sim.RecruitMember(group,new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000006")));
        for (int i = 0; i < 2; i++)
        {
            var date = world.CurrentDate.AddDays(2);
            sim.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,date,null);
            sim.AdvanceTo(date);
        }
        var offer = sim.PendingPlayerEvents().Single(e => e.DefinitionId == TraditionProject.Key);
        var store = new JsonCampaignStore();
        store.Save(world,path);
        if (!store.Load(path).TriggeredEvents.Any(e => e.Id == offer.Id && e.SelectedChoiceId == null)) return 1;
        Console.WriteLine($"Ready {world.CurrentDate:yyyy-MM-dd} · council offer {offer.Id.Value}");
        return 0;
    }
}
