using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

internal static class PracticeSlot
{
    internal static int Run(string file)
    {
        if (Path.Exists(file)) return 1;
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        var team = world.Organizations[world.SelectedOrganizationId!.Value];
        for (int year=2026; year<=2027; year++)
        {
            sim.AdvanceTo(new DateOnly(year,7,1));
            foreach (var match in sim.UpcomingMatchdays(team.Id).Take(year == 2026 ? 2 : 1))
            {
                sim.ConfirmMatchdayPlan(team.Id,match.Id,match.HomeClubId == team.ClubId
                    ? MatchdayPlanCatalog.HomeBanner : MatchdayPlanCatalog.AwayRail);
                sim.PrepareChant(team.Id,match.Id,ChantCatalog.NorthBankPulse);
                sim.AdvanceTo(match.Date);
            }
        }
        var student = team.LeaderId!.Value;
        sim.BeginPersonalCareer(student);
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,team.Id,team.Members.Keys.Single(id => id != student));
        sim.AdvanceTo(world.CurrentDate.AddDays(ServiceRecord.Gap));
        var option = sim.ServicePractices().Single();
        var store = new JsonCampaignStore();
        store.Save(world,file);
        return CampaignSimulator.ForLivePilot(store.Load(file)).ServicePractices().Single() == option ? 0 : 1;
    }
}
