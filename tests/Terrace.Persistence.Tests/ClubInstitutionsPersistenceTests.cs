using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class ClubInstitutionsPersistenceTests
{
    private static readonly OrganizationId NorthStand = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly CharacterId Dmitri = new(Guid.Parse("30000000-0000-0000-0000-000000000007"));
    private static readonly FixtureId PilotHome = new(Guid.Parse("40000000-0000-0000-0000-000000000001"));

    [Fact]
    public void An_ownership_transfer_applies_admission_and_federation_rules_independently_across_reload()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var plan = simulator.ConfirmMatchdayPlan(NorthStand, PilotHome, MatchdayPlanCatalog.HomeBanner);
        var transition = simulator.FollowClubTransition(NorthStand);
        Assert.Throws<InvalidOperationException>(() => simulator.RequestSupporterCredentials(NorthStand));
        simulator.AdvanceTo(transition.TransferOn);
        Assert.NotNull(Assert.Single(world.ClubTransitions).TransferId);
        Assert.NotNull(simulator.PreviewInternationalProgram(NorthStand, InternationalProgramKind.VisitAbroad).UnavailableReason);
        Assert.Null(simulator.PreviewInternationalProgram(NorthStand, InternationalProgramKind.NationalMatch).UnavailableReason);
        simulator.RequestFederationReview(NorthStand);

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var original = File.ReadAllText(path);
            var invalid = JsonNode.Parse(original)!.AsObject();
            invalid["FormatVersion"] = 12;
            File.WriteAllText(path, invalid.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            File.WriteAllText(path, original);

            var loaded = store.Load(path);
            var resumed = new CampaignSimulator(loaded);
            resumed.AdvanceTo(Assert.Single(loaded.ClubTransitions).Federation!.DecisionOn);
            Assert.Null(resumed.PreviewInternationalProgram(NorthStand, InternationalProgramKind.VisitAbroad).UnavailableReason);
            var home = loaded.Fixtures.Single(fixture => fixture.Id == PilotHome);
            Assert.NotNull(loaded.StadiumIdentificationOn(home));
            resumed.AdvanceTo(home.Date);
            var outcome = Assert.IsType<MatchdayOutcome>(resumed.MatchdayPlanFor(NorthStand, PilotHome)!.Outcome);
            Assert.Empty(outcome.Attendees);
            Assert.Equal(2, outcome.LeftBehind.Count);
            Assert.Empty(loaded.PassportStamps);
            Assert.Equal(plan.Cost, -Assert.Single(loaded.Transactions, payment => payment.Id == plan.TransactionId).Amount);
            store.Save(loaded, path);
            Assert.NotNull(Assert.Single(store.Load(path).ClubTransitions).Federation!.ClearanceId);
        });
    }

    [Fact]
    public void Registration_restores_places_and_a_supported_boycott_suspends_only_the_stadium_rule()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var transition = simulator.FollowClubTransition(NorthStand);
        simulator.AdvanceTo(transition.TransferOn);
        Assert.False(simulator.ProposeBoycott(NorthStand).Approved);
        Assert.Throws<InvalidOperationException>(() => simulator.ProposeBoycott(NorthStand));
        Assert.NotNull(simulator.MatchdayPlanUnavailableReason(NorthStand, PilotHome, MatchdayPlanCatalog.HomeBanner));
        Assert.Empty(simulator.ProjectedMatchdayMembers(NorthStand, PilotHome));
        Assert.Equal(2, simulator.RequestSupporterCredentials(NorthStand));
        Assert.Equal(2, simulator.ProjectedMatchdayMembers(NorthStand, PilotHome).Count);
        Assert.Throws<InvalidOperationException>(() => simulator.RequestSupporterCredentials(NorthStand));
        Assert.Null(simulator.MatchdayPlanUnavailableReason(NorthStand, PilotHome, MatchdayPlanCatalog.HomeBanner));
        simulator.ConfirmMatchdayPlan(NorthStand, PilotHome, MatchdayPlanCatalog.HomeBanner);
        simulator.RecruitMember(NorthStand, Dmitri);
        Assert.Equal(1, simulator.RequestSupporterCredentials(NorthStand));
        Assert.True(simulator.ProposeBoycott(NorthStand).Approved);
        var expectedAttendee = Assert.Single(simulator.ProjectedMatchdayMembers(NorthStand, PilotHome));
        Assert.NotNull(simulator.BoycottUnavailableReason(NorthStand));

        var home = world.Fixtures.Single(fixture => fixture.Id == PilotHome);
        simulator.AdvanceTo(home.Date);
        var settled = Assert.Single(Assert.Single(world.ClubTransitions).Boycotts, item => item.Approved);
        Assert.True(settled.Result!.AccessSimplified);
        Assert.Equal(2, settled.Result.Participation.Count);
        Assert.Equal(8, world.AdministrationStanding(NorthStand, transition.ClubId));
        Assert.Equal(1, simulator.MatchdayPlanFor(NorthStand, PilotHome)!.Outcome!.Attendance);
        Assert.Equal(expectedAttendee, Assert.Single(simulator.MatchdayPlanFor(NorthStand, PilotHome)!.Outcome!.Attendees));
        Assert.Single(world.PassportStamps);
        Assert.True(world.ClubCompetitionSuspended(transition.ClubId, world.CurrentDate));
        var futureHome = simulator.UpcomingMatchdays(NorthStand).First(fixture => fixture.HomeClubId == transition.ClubId);
        Assert.Null(world.StadiumIdentificationOn(futureHome));

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            Assert.Equal(2, Assert.Single(loaded.ClubTransitions).Boycotts.Count);
            Assert.Equal(3, Assert.Single(loaded.ClubTransitions).Credentials.Count);
            Assert.Null(loaded.StadiumIdentificationOn(futureHome));
        });
    }

    private static void WithSave(Action<string> run)
    {
        var directory = Directory.CreateTempSubdirectory("terrace-institutions-");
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
