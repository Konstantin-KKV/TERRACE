using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

/// <summary>Open transfer application. The native client must ask for support and wait for the review.</summary>
internal static class TransferSlot
{
    public static int Run(string path)
    {
        try
        {
            if (Path.Exists(path)) throw new IOException("Supply a new file for the transfer slot.");
            var world = CampaignFactory.CreateNewCampaign();
            var game = CampaignSimulator.ForLivePilot(world);
            var parent = world.SelectedOrganizationId!.Value;
            var applicant = world.Organizations[parent].LeaderId!.Value;
            var aida = world.Characters.Values.Single(c => c.Name == "Aida Karimova").Id;
            var vera = CampaignFactory.PilotVeraId;
            game.NominateCandidate(parent, vera);
            if (!game.SeekRecommendation(parent, vera, aida)) throw new InvalidDataException("Founder's bid failed.");
            game.AdmitCandidate(parent, vera);
            if (!game.FoundBranch(parent, BranchPolicy.Kalinovka, vera, BranchAutonomy.Supervised))
                throw new InvalidDataException("The section did not open.");
            var branch = world.RegionalBranches.Single().BranchOrganizationId;
            game.BeginPersonalCareer(applicant);
            game.DoCareerChoice(CareerCommitmentKind.HelpGroup, parent);
            game.AdvanceTo(world.CurrentDate.AddDays(1));
            game.DoCareerChoice(CareerCommitmentKind.Resign, parent);
            game.DoCareerChoice(CareerCommitmentKind.MeetSupporter, branch, vera);
            game.AdvanceTo(world.CurrentDate.AddDays(1));
            game.DoCareerChoice(CareerCommitmentKind.Apply, branch);
            if (game.ServiceReference(branch) is null || game.OpenCandidacy(branch, applicant) is not { Recommendation: null })
                throw new InvalidDataException("Expected an open application with a service reference.");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            Console.WriteLine($"Ready {loaded.CurrentDate:yyyy-MM-dd} | {loaded.Characters[applicant].Name} | {loaded.Organizations[branch].Name} | awaiting sponsor");
            return 0;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }
}
