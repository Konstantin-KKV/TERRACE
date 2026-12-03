using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class PersonalCareerPersistenceTests
{
    private static readonly CharacterId Nikita = new(Guid.Parse("30000000-0000-0000-0000-000000000005"));
    private static readonly CharacterId Mikhail = new(Guid.Parse("30000000-0000-0000-0000-000000000001"));

    [Fact]
    public void Personal_tickets_share_the_calendar_and_passport_but_use_a_separate_budget()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var simulator = new CampaignSimulator(world);
        var originalSeason = Assert.Single(world.Seasons).FixtureIds.ToArray();
        simulator.BeginPersonalCareer(Nikita);
        var home = simulator.UpcomingPersonalFixtures().First();
        var away = simulator.UpcomingPersonalFixtures().First(fixture => fixture.AwayClubId == world.Characters[Nikita].ClubAffinity);
        simulator.DoPersonalActivity(PersonalActionKind.Family);
        simulator.DoPersonalActivity(PersonalActionKind.Study);
        Assert.Equal(1, simulator.PersonalFreeHours(world.CurrentDate));
        Assert.Throws<InvalidOperationException>(() => simulator.DoPersonalActivity(PersonalActionKind.Rest));
        simulator.BookPersonalTrip(home.Id, PersonalTravel.HomeTicket);
        simulator.BookPersonalTrip(away.Id, PersonalTravel.AwayRail);
        Assert.Equal(15m, world.PersonalBalance(Nikita));
        Assert.Equal(1000m, world.Organizations[group].Cash);
        Assert.Equal(originalSeason, Assert.Single(world.Seasons).FixtureIds);

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var snapshot = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            snapshot["FormatVersion"] = 15;
            snapshot["PersonalCareer"]!.AsObject().Remove("Commitments");
            File.WriteAllText(path, snapshot.ToJsonString());
            var loaded = store.Load(path);
            Assert.True(loaded.Career!.IsPersonalMode);
            var resumed = new CampaignSimulator(loaded);
            resumed.AdvanceTo(away.Date);
            Assert.Equal(1, resumed.IndividualPassport(Nikita).HomeMatches);
            Assert.Equal(1, resumed.IndividualPassport(Nikita).AwayMatches);
            Assert.Equal(0, resumed.OrganizationPassport(group).Matches);
            Assert.All(loaded.PassportStamps, stamp => Assert.NotNull(stamp.PersonalTripId));
            Assert.Equal(105m, loaded.PersonalBalance(Nikita));
            resumed.SetPersonalMode(false);
            store.Save(loaded, path);
            var restored = store.Load(path);
            Assert.False(restored.Career!.IsPersonalMode);
            Assert.Equal(2, restored.PassportStamps.Count);
            Assert.Equal(originalSeason, Assert.Single(restored.Seasons).FixtureIds);
        });
    }

    [Fact]
    public void A_later_work_schedule_can_cause_a_paid_trip_to_be_missed_and_group_attendance_is_stamped_once()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var simulator = new CampaignSimulator(world);
        simulator.BeginPersonalCareer(Mikhail);
        var home = simulator.UpcomingPersonalFixtures().First();
        var away = simulator.UpcomingPersonalFixtures().First(fixture => fixture.AwayClubId == world.Characters[Mikhail].ClubAffinity);
        simulator.SetPersonalMode(false);
        simulator.ConfirmMatchdayPlan(group, home.Id, MatchdayPlanCatalog.HomeBanner);
        simulator.SetPersonalMode(true);
        simulator.BookPersonalTrip(home.Id, PersonalTravel.HomeTicket);
        simulator.BookPersonalTrip(away.Id, PersonalTravel.AwayRail);
        Assert.Null(simulator.PersonalEmploymentUnavailableReason(PersonalEmployment.FullTime));
        simulator.ChangePersonalEmployment(PersonalEmployment.FullTime);
        Assert.NotNull(simulator.PersonalEmploymentUnavailableReason(PersonalEmployment.FullTime));
        Assert.Equal("You can change your work schedule once a day.",
            simulator.PersonalEmploymentUnavailableReason(PersonalEmployment.PartTime));
        Assert.Equal(-3, simulator.PersonalHoursBalance(away.Date));
        Assert.Equal(0, simulator.PersonalFreeHours(away.Date));
        simulator.AdvanceTo(away.Date);
        Assert.Equal(PersonalTripResult.AttendedWithGroup, world.Career!.Trips[0].Result);
        Assert.Equal(PersonalTripResult.TimeConflict, world.Career.Trips[1].Result);
        var passport = simulator.IndividualPassport(Mikhail);
        Assert.Equal(group, Assert.Single(passport.Entries).OrganizationId);
        Assert.Equal(46m, world.Career.Trips[1].Cost);

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            Assert.All(store.Load(path).PassportStamps, stamp => Assert.Null(stamp.PersonalTripId));
        });
    }

    private static void WithSave(Action<string> run)
    {
        var directory = Directory.CreateTempSubdirectory("terrace-career-");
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
