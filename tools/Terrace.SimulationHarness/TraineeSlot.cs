using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

/// <summary>Two attended home games and two meetings. The lesson and the decision are left to the native client.</summary>
internal static class TraineeSlot
{
    public static int Run(string path)
    {
        try
        {
            if (Path.Exists(path)) throw new IOException("Supply a new file for the trainee slot.");
            var world = CampaignFactory.CreateNewCampaign();
            var group = new OrganizationId(Guid.Parse("20000000-0000-0000-0000-000000000002"));
            var host = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000003"));
            world.SelectOrganization(group);
            var game = CampaignSimulator.ForLivePilot(world);
            var initial = world.Characters.Keys.ToHashSet();
            game.AdvanceTo(new DateOnly(2027, 7, 10));
            game.BeginPersonalCareer(host);
            var club = world.Organizations[group].ClubId;
            var guest = world.Characters.Values.Single(c => !initial.Contains(c.Id) && c.ClubAffinity == club);
            var home = world.Fixtures.Where(f => f.HomeClubId == club && f.Date > world.CurrentDate)
                .OrderBy(f => f.Date).Take(2).ToList();
            foreach (var fixture in home)
            {
                game.BookPersonalTrip(fixture.Id, PersonalTravel.HomeTicket);
                game.AdvanceTo(fixture.Date);
                game.DoCareerChoice(CareerCommitmentKind.MeetSupporter, group, guest.Id);
            }
            game.AdvanceTo(world.CurrentDate.AddDays(1));
            if (!game.PersonalProgressionChoices(group).Any(choice => choice.Kind == CareerCommitmentKind.Mentor
                && choice.Counterpart == guest.Id && choice.UnavailableReason == null))
                throw new InvalidDataException("A lesson was not available after the meetings.");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            Console.WriteLine($"Ready {loaded.CurrentDate:yyyy-MM-dd} | mentor {loaded.Characters[host].Name} | learner {guest.Name}");
            return 0;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }
}
