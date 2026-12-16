using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

// Isolated, real September save just before the first eligible reserve review.
internal static class RegionalReserveSlot
{
    internal static int Grant(string file,bool away)
    {
        if (Path.Exists(file)) return 1;
        var id=RegionalCircuitCampaign.CustomsHouseStand;
        var world=CircuitStarts.Create(99,false,id);
        var game=CampaignSimulator.ForLivePilot(world);
        var fixture=world.Fixtures.Single(f=>f.Kind==FootballFixtureKind.Club &&
            (away?f.AwayClubId:f.HomeClubId)==world.Organizations[id].ClubId &&
            f.Date==new DateOnly(2026,7,away?24:10));
        var booking=game.ConfirmMatchdayPlan(id,fixture.Id,away?MatchdayPlanCatalog.AwayRail:MatchdayPlanCatalog.HomeBanner);
        game.AdvanceTo(fixture.Date);
        var attendance=world.MatchdayPlans.Single(b=>b.Id==booking.Id).Outcome!.Attendance;
        var store=new JsonCampaignStore();
        store.Save(world,file);
        Console.WriteLine($"Regional grant {world.CurrentDate:yyyy-MM-dd} · cash {world.Organizations[id].Cash} · cost {booking.Cost} · attended {attendance}");
        return attendance>0 && store.Load(file).CurrentDate==fixture.Date?0:1;
    }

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
