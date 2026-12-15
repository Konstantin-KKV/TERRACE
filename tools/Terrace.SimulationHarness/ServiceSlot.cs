using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

// Continue an ordinary expansion-5 slot without editing the roster, event clock or cash.
internal static class ServiceSlot
{
    internal static int Run(string source, string destination)
    {
        if (!File.Exists(source) || Path.Exists(destination)) return 1;
        var store = new JsonCampaignStore();
        var world = store.Load(source);
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        var sim = CampaignSimulator.ForLivePilot(world);
        void AnswerOtherQuestions()
        {
            foreach (var e in sim.PendingPlayerEvents().Where(e => e.DefinitionId != GroupService.Key))
            {
                var choice = world.EventDefinitions[e.DefinitionId].Choices
                    .FirstOrDefault(c => sim.ChoiceUnavailableReason(e.Id, c.Id) == null);
                if (choice != null) sim.ResolveEvent(e.Id, choice.Id);
            }
        }
        for (int year = 2031; year <= 2035; year++)
        {
            sim.AdvanceTo(new DateOnly(year,7,1));
            AnswerOtherQuestions();
            var home = sim.UpcomingMatchdays(group.Id).First(f => f.HomeClubId == group.ClubId);
            sim.ConfirmMatchdayPlan(group.Id, home.Id, MatchdayPlanCatalog.HomeBanner);
            sim.AdvanceTo(home.Date);
            AnswerOtherQuestions();
        }
        var offer = sim.PendingPlayerEvents().Single();
        if (offer.DefinitionId != GroupService.Key || sim.ChoiceUnavailableReason(offer.Id, GroupService.Teach) != null
            || sim.ChoiceUnavailableReason(offer.Id, GroupService.Print) != null) return 1;
        store.Save(world, destination);
        var reloaded = store.Load(destination);
        var terms = GroupService.Describe(reloaded, reloaded.TriggeredEvents.Single(e => e.Id == offer.Id));
        Console.WriteLine($"SERVICE SLOT PASS {terms.Years} {terms.Kind} {terms.Skill} {world.CurrentDate:yyyy-MM-dd} " +
            $"{world.Characters[offer.EligibleCharacters.Single()].Name}");
        return terms.Years == 10 && terms.Kind == ServiceKind.Home ? 0 : 1;
    }
}
