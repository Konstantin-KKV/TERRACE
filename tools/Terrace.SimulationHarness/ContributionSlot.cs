using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

// Stop at a live choice, then exercise the same branch on a disposable copy.
// Preserve the original player's role, money, appointments and existing career.
internal static class ContributionSlot
{
    internal static int Prepare(string source, string destination, string kind)
    {
        if (Path.Exists(destination) || !Enum.TryParse<ContributionKind>(kind,out var topic)) return 1;
        var store = new JsonCampaignStore();
        var world = store.Load(source);
        var owner = world.SelectedOrganizationId!.Value;
        var game = CampaignSimulator.ForLivePilot(world);
        for (var days = 0; days <= 14; days++)
        {
            var options = game.PersonalContributions(owner);
            foreach (var o in options)
                Console.WriteLine($"{world.CurrentDate:yyyy-MM-dd} {o.Source.Kind} {world.Characters[o.Guest].Name} requested={o.Requested} block={o.Block} source={o.Source.Date:yyyy-MM-dd} {o.Source.Title}");
            if (options.FirstOrDefault(o => o.Source.Kind == topic && o.Block == null) is { } choice)
            {
                var old = world.Career!;
                var bills = world.Transactions.Count;
                var minutes = world.History.Count;
                var role = world.Organizations[owner].Members[old.CharacterId];
                var before = game.PersonalFreeHours(world.CurrentDate);
                store.Save(world,destination,compress:true);
                world = store.Load(destination);
                game = CampaignSimulator.ForLivePilot(world);
                game.CompleteContribution(owner,choice);
                var used = before - game.PersonalFreeHours(world.CurrentDate);
                if (world.Transactions.Count != bills || world.History.Count != minutes + 2 ||
                    world.Organizations[owner].Members[old.CharacterId] != role || used != 2 ||
                    world.Career!.Commitments.Count != old.Commitments.Count + 1 ||
                    !world.Characters[choice.Guest].Skills.Contains(choice.Source.Skill)) return 1;
                var branch = destination+".accepted";
                if (Path.Exists(branch)) return 1;
                store.Save(world,branch,compress:true);
                world = store.Load(branch);
                game = CampaignSimulator.ForLivePilot(world);
                if (game.PersonalContributions(owner).Any(o => o.Guest == choice.Guest)) return 1;
                Console.WriteLine($"CONTRIBUTION SLOT PASS {kind} {world.CurrentDate:yyyy-MM-dd} hours={used} role={role} requests={choice.Requested} skill={choice.Source.Skill}");
                return 0;
            }
            game.AdvanceTo(world.CurrentDate.AddDays(1));
        }
        return 1;
    }
}
