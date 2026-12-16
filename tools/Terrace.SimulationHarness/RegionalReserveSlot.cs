using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

// Isolated, real September save just before the first eligible reserve review.
internal static class RegionalReserveSlot
{
    internal static int Run(string file,bool spend)
    {
        if (Path.Exists(file)) return 1;
        var group=RegionalCircuitCampaign.CustomsHouseStand;
        var world=CircuitStarts.Create(99,false,group);
        var game=CampaignSimulator.ForLivePilot(world);
        game.AdvanceTo(new DateOnly(2028,9,30));
        var plan=game.DuesPlan(group,world.CurrentDate.AddDays(1));
        var funds=world.Organizations[group].Cash;
        if (funds<plan.PauseAt) return 1;
        if (spend) game.Spend(group,funds-plan.Floor+1,"Season programmes");
        var person=world.Characters.Values.Single(c=>c.Name=="Inés Calderón");
        game.BeginPersonalCareer(person.Id,CareerOpening.Carer);
        var store=new JsonCampaignStore();
        store.Save(world,file);
        var reopened=store.Load(file);
        var quote=CampaignSimulator.ForLivePilot(reopened).PreviewMemberDues();
        Console.WriteLine($"Regional reserve {world.CurrentDate:yyyy-MM-dd} · cash {world.Organizations[group].Cash} · floor {plan.Floor} · pause {plan.PauseAt} · assessed {quote?.Assessed}");
        return quote!=null && reopened.CurrentDate==world.CurrentDate ? 0 : 1;
    }
}
