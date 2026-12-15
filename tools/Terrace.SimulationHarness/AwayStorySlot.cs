using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.SimulationHarness;

/// <summary>First day of an eligible away lesson. The native client makes the actual choice.</summary>
internal static class AwayStorySlot
{
    public static int Run(string path)
    {
        try
        {
            if (Path.Exists(path)) throw new IOException("Supply a new file for the away story slot.");
            var group = new OrganizationId(Guid.Parse("20000000-0000-0000-0000-000000000002"));
            var veteran = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000003"));
            var junior = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000004"));
            var world = CampaignFactory.CreateNewCampaign();
            world.SelectOrganization(group);
            var game = new CampaignSimulator(world);
            var club = world.Organizations[group].ClubId;

            // Both plans and the roster changes precede the personal career.
            var away = game.UpcomingMatchdays(group).First(f => f.AwayClubId == club);
            game.ChangeMembershipStatus(group, junior, MembershipStatus.InactiveMember);
            game.ConfirmMatchdayPlan(group, away.Id, MatchdayPlanCatalog.AwayRail);
            game.AdvanceTo(away.Date);
            game.ChangeMembershipStatus(group, junior, MembershipStatus.RegularMember);
            var shared = game.UpcomingMatchdays(group).First(f => f.HomeClubId == club);
            game.ConfirmMatchdayPlan(group, shared.Id, MatchdayPlanCatalog.HomeBanner);
            var anniversary = away.Date.AddYears(5);
            game.AdvanceTo(anniversary.AddDays(-1));
            game.SetRelationship(new(veteran, junior, 40, 35, true));
            game.BeginPersonalCareer(veteran);
            game.DoCareerChoice(CareerCommitmentKind.Retire, group);
            bool Offered(CampaignSimulator sim) => sim.PersonalProgressionChoices(group).Any(c =>
                c.Kind == CareerCommitmentKind.ShareHistory && c.Counterpart == junior && c.UnavailableReason == null
                && c.Story is { Skill: CharacterSkill.Logistics } story && story.FixtureId == away.Id);
            if (Offered(game)) throw new InvalidDataException("Away lesson became available before five years.");
            game.AdvanceTo(anniversary);
            if (!Offered(game) || world.Characters[junior].Skills.Contains(CharacterSkill.Logistics))
                throw new InvalidDataException("Expected an untaught logistics lesson on the anniversary.");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            if (!Offered(new CampaignSimulator(loaded)))
                throw new InvalidDataException("The away lesson disappeared on reload.");
            Console.WriteLine($"Ready {loaded.CurrentDate:yyyy-MM-dd} | away {away.Date:yyyy-MM-dd} | shared {shared.Date:yyyy-MM-dd}"
                + $" | mentor {loaded.Characters[veteran].Name} | learner {loaded.Characters[junior].Name} | logistics");
            return 0;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }
}
