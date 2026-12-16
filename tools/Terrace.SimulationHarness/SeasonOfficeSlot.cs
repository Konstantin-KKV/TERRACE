using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

// Stop a real growing campaign before a council decision. No injected status, date, place or balance.
internal static class SeasonOfficeSlot
{
    internal static int Prepare(string source, string destination, string task)
    {
        if (Path.Exists(destination)) return 1;
        var store = new JsonCampaignStore();
        var world = store.Load(source);
        var id = world.SelectedOrganizationId!.Value;
        var group = world.Organizations[id];
        var sim = CampaignSimulator.ForLivePilot(world);
        void Answer()
        {
            foreach (var e in sim.PendingPlayerEvents())
            {
                var choice = world.EventDefinitions[e.DefinitionId].Choices
                    .FirstOrDefault(c => sim.ChoiceUnavailableReason(e.Id, c.Id) == null);
                if (choice != null) sim.ResolveEvent(e.Id, choice.Id);
            }
        }
        if (task == "handover")
        {
            var birthday = world.Characters[group.LeaderId!.Value].BirthDate.AddYears(65);
            while (world.CurrentDate.AddMonths(1) < birthday)
            {
                Answer();
                sim.AdvanceTo(world.CurrentDate.AddMonths(1));
            }
            sim.AdvanceTo(birthday.AddDays(-1));
            Answer();
            sim.AdvanceTo(birthday);
            if (!sim.PendingPlayerEvents().Any(e => e.DefinitionId.Value == "leadership-crisis")
                || world.Organizations[id].LeaderId != null) return 1;
        }
        else if (task == "capacity")
        {
            var game = sim.UpcomingMatchdays(id).First(f => f.AwayClubId == group.ClubId);
            sim.AdvanceTo(game.Date.AddDays(-2));
            Answer();
            var candidates = sim.AvailableDelegates(id);
            if (sim.TravelDelegate(id) is not { } lead || !candidates.Contains(lead)) return 1;
            var quote = sim.PreviewMatchdayOptions(id,game.Id).Where(q => q.UnavailableReason == null
                && q.Option.Capacity > q.ProjectedAttendance && q.ProjectedAttendance < q.EligibleRoster)
                .OrderBy(q => q.Option.Cost).FirstOrDefault();
            if (quote == null) return 1;
            var work = sim.TravelWorkload(id, game.Id);
            if (work.Result != SeasonOffice.Delivered || work.Capacity <= work.Council) return 1;
            sim.ConfirmMatchdayPlan(id, game.Id,quote.Option.Id);
            Console.WriteLine($"{game.Date:yyyy-MM-dd} paid={quote.Option.Cost} seats={quote.Option.Capacity} eligible={quote.EligibleRoster} confirmed={quote.ProjectedAttendance} council={work.Council} delegate={work.LeadExtra} paired={work.Sections*2}");
        }
        else if (task == "travel")
        {
            var away = sim.UpcomingMatchdays(id).Where(f => f.AwayClubId == group.ClubId).Take(2).ToArray();
            foreach (var game in away)
            {
                sim.AdvanceTo(game.Date.AddDays(-2));
                Answer();
                var quote = sim.PreviewMatchdayOptions(id, game.Id).Where(q => q.UnavailableReason == null)
                    .OrderByDescending(q => q.Option.Capacity ?? int.MaxValue).ThenBy(q => q.Option.Cost).First();
                if (quote.Option.Capacity < quote.EligibleRoster) return 1;
                sim.ConfirmMatchdayPlan(id, game.Id, quote.Option.Id);
                Console.WriteLine($"{game.Date:yyyy-MM-dd} paid={quote.Option.Cost} eligible={quote.EligibleRoster} confirmed={quote.ProjectedAttendance}");
                if (game != away.Last()) sim.AdvanceTo(game.Date);
            }
            if (sim.AvailableDelegates(id).Count == 0) return 1;
        }
        else return 1;
        store.Save(world, destination);
        Console.WriteLine($"OFFICE SLOT PASS {task} {store.Load(destination).CurrentDate:yyyy-MM-dd}");
        return 0;
    }
}
