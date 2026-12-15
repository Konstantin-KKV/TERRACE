using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

/// <summary>Two active witnesses, two paid group visits, one open return invitation and one paid practice fixture.</summary>
internal static class StandReturnSlot
{
    internal static int Run(string path)
    {
        if (Path.Exists(path)) return 1;
        var world = CampaignFactory.CreateNewCampaign(99);
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        group.Members[world.Characters.Values.Single(c => c.Name == "Aida Karimova").Id] = MembershipStatus.ActiveMember;
        var sim = new CampaignSimulator(world,recurringPilotSeasons:true,boundRecurringAgenda:true,contextualEvents:true);
        var first = sim.UpcomingMatchdays(group.Id).First();
        sim.ConfirmMatchdayPlan(group.Id,first.Id,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(first.Date);
        sim.ResolveEvent(sim.PendingPlayerEvents().Single(e => e.DefinitionId.Value == "fixture-reflection").Id,"share-support");
        sim.AdvanceTo(new DateOnly(2027,7,1));
        foreach (var away in sim.UpcomingMatchdays(group.Id).Where(f => f.AwayClubId == group.ClubId))
        {
            sim.ConfirmMatchdayPlan(group.Id,away.Id,MatchdayPlanCatalog.AwayRail);
            sim.AdvanceTo(away.Date);
            if (sim.PendingPlayerEvents().Any(e => StandReturn.Applies(e.DefinitionId))) break;
        }
        foreach (var e in sim.PendingPlayerEvents().Where(e => e.DefinitionId.Value is "dues-review" or "fixture-reflection"))
            sim.ResolveEvent(e.Id,e.DefinitionId.Value == "dues-review" ? "record-only" : "share-support");
        var offer = sim.PendingPlayerEvents().Single();
        var next = sim.UpcomingMatchdays(group.Id).First(f => f.AwayClubId == group.ClubId);
        sim.ConfirmMatchdayPlan(group.Id,next.Id,MatchdayPlanCatalog.AwayRail);
        var store = new JsonCampaignStore();
        store.Save(world,path);
        if (offer.DefinitionId != StandReturn.Trip || !store.Load(path).TriggeredEvents.Any(e => e.Id == offer.Id
            && e.ResolvedOn == null)) return 1;
        Console.WriteLine($"Ready {world.CurrentDate:yyyy-MM-dd} · return invitation {offer.Id.Value}");
        return 0;
    }
}
