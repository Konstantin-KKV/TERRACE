using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class GeographyPersistenceTests
{
    private static readonly OrganizationId NorthStand = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly FixtureId PilotHome = new(Guid.Parse("40000000-0000-0000-0000-000000000001"));

    [Fact]
    public void A_club_exchange_and_national_friendly_use_actual_attendance_and_preserve_the_league()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var originalClub = world.Organizations[NorthStand].ClubId;
        var exchange = simulator.ArrangeInternationalProgram(NorthStand, InternationalProgramKind.VisitAbroad);
        var national = simulator.ArrangeInternationalProgram(NorthStand, InternationalProgramKind.NationalMatch);
        Assert.Equal(PilotWorldGeography.NorthportAssembly, exchange.PartnerId);
        Assert.Equal(MatchdayVenue.Away, simulator.MatchdayVenueFor(NorthStand, exchange.FixtureId));
        Assert.Equal(MatchdayVenue.Home, simulator.MatchdayVenueFor(NorthStand, national.FixtureId));
        Assert.Single(world.InternationalPrograms, item => item.Kind == InternationalProgramKind.NationalMatch);
        Assert.Equal(12, Assert.Single(world.Seasons).FixtureIds.Count);
        Assert.Equal(915m, world.Organizations[NorthStand].Cash);
        Assert.Throws<InvalidOperationException>(() => simulator.ConfirmMatchdayPlan(NorthStand, exchange.FixtureId, MatchdayPlanCatalog.AwayRail));
        Assert.Throws<InvalidOperationException>(() => simulator.ArrangeInternationalProgram(NorthStand, InternationalProgramKind.VisitAbroad));
        Assert.Equal(915m, world.Organizations[NorthStand].Cash);
        simulator.ConfirmMatchdayPlan(NorthStand, exchange.FixtureId, MatchdayPlanCatalog.InternationalRail);
        simulator.ConfirmMatchdayPlan(NorthStand, national.FixtureId, MatchdayPlanCatalog.NationalStand);

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var resumed = new CampaignSimulator(loaded);
            Assert.All(loaded.InternationalPrograms, item => Assert.Null(item.Outcome));
            resumed.AdvanceTo(loaded.Fixtures.Single(fixture => fixture.Id == exchange.FixtureId).Date);
            Assert.Equal(originalClub, loaded.Organizations[NorthStand].ClubId);
            Assert.Equal((4, 0), loaded.Fixtures.Single(fixture => fixture.Id == PilotHome).Result);
            Assert.Equal(new[] { "Russia", "Norhaven" }, resumed.OrganizationPassport(NorthStand).Countries);
            Assert.Equal("Harbour Field", resumed.OrganizationPassport(NorthStand).Entries.Last().Ground);
            Assert.Equal(5, resumed.OrganizationRelationshipBetween(NorthStand, PilotWorldGeography.NorthportAssembly)!.Trust);
            Assert.Equal(6, resumed.OrganizationRelationshipBetween(PilotWorldGeography.NorthportAssembly, NorthStand)!.Trust);
            Assert.Equal(660m, loaded.Organizations[NorthStand].Cash);
            store.Save(loaded, path);
            Assert.Equal(2, store.Load(path).InternationalPrograms.Count(item => item.Outcome is not null));
        });
    }

    [Fact]
    public void A_version_eleven_campaign_can_activate_expansion_without_migrating_its_history()
    {
        var original = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(original);
        simulator.ConfirmMatchdayPlan(NorthStand, PilotHome, MatchdayPlanCatalog.HomeBanner);
        simulator.AdvanceTo(new DateOnly(2026, 7, 10));

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(original, path);
            var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            LegacySaveShape.Downgrade(json, 11);
            File.WriteAllText(path, json.ToJsonString());
            var loaded = store.Load(path);
            Assert.Empty(loaded.Countries);
            Assert.All(loaded.PassportStamps, stamp => Assert.Null(stamp.Country));
            var historyBefore = loaded.History.ToArray();
            new CampaignSimulator(loaded).ArrangeInternationalProgram(NorthStand, InternationalProgramKind.VisitAbroad);
            Assert.Equal(historyBefore, loaded.History.Take(historyBefore.Length));
            Assert.Equal(2, loaded.Countries.Count);
            Assert.All(loaded.PassportStamps, stamp => Assert.Null(stamp.Country));
        });
    }

    private static void WithSave(Action<string> run)
    {
        var directory = Directory.CreateTempSubdirectory("terrace-geography-");
        try
        {
            run(Path.Combine(directory.FullName, "campaign.json"));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
