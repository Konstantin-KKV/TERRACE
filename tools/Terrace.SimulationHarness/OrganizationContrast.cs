using System.Globalization;
using System.Security.Cryptography;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

/// <summary>One changed opening condition in an isolated fictional campaign. No changes after the first tick.</summary>
internal static class OrganizationContrast
{
    internal static int Run(string directory)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (Path.Exists(directory)) return 1;
        Directory.CreateDirectory(directory);
        Console.WriteLine("seed,control,year,opening,cash,members,office,confidence,trips,attendance,project_date,project,stories,cups,drives,crises,admissions");
        foreach (var seed in new[] {2026,99})
        foreach (var control in new[] {"standard", "reserve90", "no-charity", "extra-founder", "challenge", "endorsed", "unfunded"})
        {
            var world = CampaignFactory.CreateNewCampaign(seed);
            var team = world.SelectedOrganizationId!.Value;
            var north = world.Organizations[team];
            var simulation = CampaignSimulator.ForLivePilot(world);
            var aida = world.Characters.Values.Single(c => c.Name == "Aida Karimova");
            switch (control)
            {
                case "reserve90": world.Organizations[team] = north with { Cash = 90 }; break;
                case "no-charity":
                    if (!aida.Skills.Remove(CharacterSkill.CommunityWork)) throw new InvalidDataException("Founder's role changed.");
                    break;
                case "extra-founder":
                    simulation.RecruitMember(team,world.Characters.Values.Single(c => c.Name == "Nikita Lebedev").Id);
                    break;
                case "challenge": case "endorsed": case "unfunded":
                    world.Organizations[team] = north with { LeadershipConfidence = 30, Cash = control == "unfunded" ? 0 : north.Cash };
                    if (control == "endorsed")
                    {
                        // One alternate opening relationship. Never alter an actual vote.
                        var incumbent = north.LeaderId!.Value;
                        world.Relationships.RemoveAll(t => t.From == incumbent && t.To == aida.Id);
                        world.Relationships.Add(new Relationship(incumbent, aida.Id, 95, 75, true));
                    }
                    break;
            }
            var opening = world.Organizations[team].Cash;
            var railway = world.Organizations.Keys.Single(id => id != team);
            world.SelectOrganization(railway);
            simulation.BeginPersonalCareer(world.Characters.Values.Single(c => c.Name == "Elena Sokolova").Id);
            var store = new JsonCampaignStore();
            var name = Path.Combine(directory,$"{seed}-{control}");
            WorldState? split = null;
            foreach (var year in new[] {2,10})
            {
                var day = new DateOnly(2026 + year, 7, 1);
                simulation.AdvanceTo(day);
                var group = world.Organizations[team];
                var members = group.Members.Values.Count(WorldState.IsCurrentMember);
                var deployed = world.MatchdayPlans.Where(p => p.OrganizationId == team && p.Outcome != null).ToArray();
                var offer = world.TriggeredEvents.SingleOrDefault(e => e.OrganizationId == team && e.DefinitionId == TraditionProject.Key);
                var account = team.Value.ToString();
                var delta = world.Transactions.Where(t => t.Source == account || t.Destination == account).Sum(t => t.Amount);
                if (group.Cash != opening + delta || group.Cash < 0 || simulation.IsPlayerControlled(team))
                    throw new InvalidDataException("Unbalanced or player-controlled comparison.");
                int Events(CommunityEventKind kind) => world.CommunityEvents.Count(item => item.OrganizationId == team &&
                    item.Kind == kind && item.Outcome?.Result == CommunityEventResult.Completed);
                int History(string kind) => world.History.Count(h => h.Type == kind && h.RelatedEntityIds.Contains(team.Value));
                var office = group.LeaderId is { } leader ? world.Characters[leader].Name : "vacant";
                var path = $"{name}-{year}.json.gz";
                store.Save(world,path,compress:true);
                if (split == null) split = store.Load(path);
                else CampaignSimulator.ForLivePilot(split).AdvanceTo(day);
                var continuation = $"{name}-{year}-repeat.json.gz";
                store.Save(split,continuation,compress:true);
                if (!SHA256.HashData(File.ReadAllBytes(path)).SequenceEqual(SHA256.HashData(File.ReadAllBytes(continuation))))
                    throw new InvalidDataException("Replay changed the comparison.");
                Console.WriteLine($"{seed},{control},{year},{opening},{group.Cash},{members},{office},{group.LeadershipConfidence}," +
                    $"{deployed.Length},{deployed.Sum(p => p.Outcome!.Attendance)},{offer?.TriggeredOn:yyyy-MM-dd},{offer?.SelectedChoiceId}," +
                    $"{Events(CommunityEventKind.Culture)},{Events(CommunityEventKind.Tournament)},{Events(CommunityEventKind.Charity)}," +
                    $"{History("LeadershipCrisisDetected")},{History("CandidateAdmitted")}");
            }
        }
        return 0;
    }
}
