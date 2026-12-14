using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static readonly CharacterId Nikita = new(Guid.Parse("30000000-0000-0000-0000-000000000005"));
    private static readonly CharacterId Mikhail = new(Guid.Parse("30000000-0000-0000-0000-000000000001"));

    [Fact]
    public void Identity_and_match_keepsakes_survive_reload_without_inferred_fields_or_invented_attendance()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.BeginPersonalCareer(Nikita);
        var career = world.Career!;
        Assert.Null(career.Identity);
        var character = world.Characters[Nikita];
        simulator.SetSupporterIdentity(new SupporterIdentity(["Argentina", "Poland"], ["Polish", "Ukrainian"], ["Spanish"], ""));
        Assert.Equal(character, world.Characters[Nikita]);
        var fixture = simulator.UpcomingPersonalFixtures().First();
        Assert.Throws<InvalidOperationException>(() => simulator.FilePassportKeepsake(fixture.Id, PassportKeepsakeKind.MatchReport, "From the stand."));
        simulator.BookPersonalTrip(fixture.Id, PersonalTravel.HomeTicket);
        simulator.AdvanceTo(fixture.Date.AddDays(1));
        var hours = simulator.PersonalFreeHours(world.CurrentDate);
        simulator.FilePassportKeepsake(fixture.Id, PassportKeepsakeKind.MatchReport, "From the stand.");
        Assert.Equal(hours - 1, simulator.PersonalFreeHours(world.CurrentDate));
        Assert.Throws<InvalidOperationException>(() => simulator.FilePassportKeepsake(fixture.Id, PassportKeepsakeKind.MatchReport, "Duplicate."));
        Assert.Equal(hours - 1, simulator.PersonalFreeHours(world.CurrentDate));
        Assert.DoesNotContain(simulator.PersonalHistory(Mikhail), record => record.Type == "PassportKeepsakeFiled");
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(26, json["FormatVersion"]!.GetValue<int>());
            var restored = store.Load(path);
            Assert.Equal(new[] { "Argentina", "Poland" }, restored.Career!.Identity!.Citizenships);
            Assert.Equal("From the stand.", Assert.Single(restored.Career.Keepsakes!).Caption);
            json["FormatVersion"] = 25;
            File.WriteAllText(path, json.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
        simulator.SetSupporterIdentity(null);
        Assert.Null(career.Identity);
    }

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

    [Fact]
    public void Repeated_away_attendance_earns_a_rail_routine_without_changing_old_tickets()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.BeginPersonalCareer(Nikita);
        var club = world.Characters[Nikita].ClubAffinity;
        var away = simulator.UpcomingPersonalFixtures().Where(item => item.AwayClubId == club).Take(3).ToArray();
        foreach (var fixture in away.Take(2))
        {
            simulator.BookPersonalTrip(fixture.Id, PersonalTravel.AwayRail);
            simulator.AdvanceTo(fixture.Date);
        }

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var resumed = new CampaignSimulator(loaded);
            Assert.True(resumed.CareerPractice().KnowsAwayRoutine);
            Assert.All(loaded.Career!.Trips, trip => Assert.Equal(7, trip.Hours));
            Assert.Equal(6, resumed.PersonalTripOffers(away[2].Id).Single(offer => offer.Travel == PersonalTravel.AwayRail).Hours);
            Assert.Equal(4, resumed.PersonalTripOffers(away[2].Id).Single(offer => offer.Travel == PersonalTravel.AwayExpress).Hours);
        });
    }

    [Fact]
    public void Workshop_routine_requires_practice_across_weeks_and_survives_reload()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.BeginPersonalCareer(Nikita);
        var start = world.CurrentDate;
        simulator.DoPersonalActivity(PersonalActionKind.Volunteer);
        simulator.AdvanceTo(start.AddDays(1));
        simulator.DoPersonalActivity(PersonalActionKind.Volunteer);
        Assert.Equal(1, simulator.CareerPractice().WorkshopWeeks);
        simulator.AdvanceTo(start.AddDays(7));
        simulator.DoPersonalActivity(PersonalActionKind.Volunteer);
        simulator.AdvanceTo(start.AddDays(14));
        simulator.DoPersonalActivity(PersonalActionKind.Volunteer);

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var resumed = new CampaignSimulator(loaded);
            resumed.AdvanceTo(start.AddDays(15));
            var before = loaded.Career!.Health;
            resumed.DoPersonalActivity(PersonalActionKind.Volunteer);
            Assert.Equal(3, before - loaded.Career.Health);
            Assert.False(resumed.CareerPractice().KnowsAwayRoutine);
        });
    }

    [Fact]
    public void A_shorter_workday_cannot_fit_two_prepaid_tickets_on_the_same_date()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var club = world.Characters[Nikita].ClubAffinity;
        var otherClubs = world.Clubs.Keys.Where(item => item != club).Take(2).ToArray();
        var date = world.CurrentDate.AddDays(1);
        foreach (var other in otherClubs)
            world.Fixtures.Add(new Fixture(new FixtureId(world.NextDeterministicGuid()), club, other, date));
        var simulator = new CampaignSimulator(world);
        simulator.BeginPersonalCareer(Nikita);
        foreach (var fixture in simulator.UpcomingPersonalFixtures().Where(item => item.Date == date))
            simulator.BookPersonalTrip(fixture.Id, PersonalTravel.HomeTicket);

        simulator.ChangePersonalEmployment(PersonalEmployment.FullTime);
        simulator.AdvanceTo(date);

        Assert.Single(world.Career!.Trips, trip => trip.Result == PersonalTripResult.Attended);
        Assert.Single(world.Career.Trips, trip => trip.Result == PersonalTripResult.TimeConflict);
        Assert.Equal(56m, world.PersonalBalance(Nikita));
    }

    [Theory]
    [InlineData("independent")]
    [InlineData("away")]
    [InlineData("workshop")]
    [InlineData("leadership")]
    public void Career_paths_continue_for_three_seasons_after_a_compact_save(string pathKind)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var supporter = pathKind == "leadership" ? Mikhail : Nikita;
        var club = world.Characters[supporter].ClubAffinity;
        var start = world.CurrentDate;
        var simulator = CampaignSimulator.ForLivePilot(world);
        simulator.BeginPersonalCareer(supporter);

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            var reviewedAgendas = 0;
            for (var year = 0; year < 3; year++)
            {
                simulator.AdvanceTo(start.AddYears(year));
                if (pathKind == "workshop")
                {
                    for (var week = 0; week < 3; week++)
                    {
                        simulator.AdvanceTo(start.AddYears(year).AddDays(week * 7));
                        simulator.DoPersonalActivity(PersonalActionKind.Volunteer);
                    }
                }
                else if (pathKind == "leadership")
                {
                    simulator.SetPersonalMode(false);
                    var decisionEnd = start.AddYears(year).AddDays(33);
                    while (world.CurrentDate < decisionEnd)
                    {
                        foreach (var pending in simulator.PendingPlayerEvents())
                        {
                            var option = world.EventDefinitions[pending.DefinitionId].Choices
                                .FirstOrDefault(choice => simulator.ChoiceUnavailableReason(pending.Id, choice.Id) is null);
                            if (option is null) continue;
                            simulator.Execute(new ResolveEventCommand(pending.Id, option.Id));
                            reviewedAgendas++;
                        }
                        simulator.AdvanceTo(world.CurrentDate.AddDays(1));
                    }
                    simulator.SetPersonalMode(true);
                }
                else
                {
                    var away = pathKind == "away";
                    var fixture = simulator.UpcomingPersonalFixtures()
                        .First(item => away ? item.AwayClubId == club : item.HomeClubId == club);
                    simulator.BookPersonalTrip(fixture.Id, away ? PersonalTravel.AwayRail : PersonalTravel.HomeTicket);
                    simulator.AdvanceTo(fixture.Date);
                }

                store.Save(world, path, compress: true);
                world = store.Load(path);
                simulator = CampaignSimulator.ForLivePilot(world);
                Assert.Equal(supporter, world.Career!.CharacterId);
                Assert.True(world.Career.IsPersonalMode);
            }

            var passport = simulator.IndividualPassport(supporter);
            switch (pathKind)
            {
                case "independent":
                    Assert.Equal(3, passport.HomeMatches);
                    Assert.DoesNotContain(supporter, world.Organizations[group].Members.Keys);
                    break;
                case "away":
                    Assert.Equal(3, passport.AwayMatches);
                    Assert.True(simulator.CareerPractice().KnowsAwayRoutine);
                    break;
                case "workshop":
                    Assert.Equal(9, simulator.CareerPractice().WorkshopWeeks);
                    Assert.Equal(0, passport.Matches);
                    break;
                case "leadership":
                    Assert.True(reviewedAgendas > 0);
                    Assert.Equal(supporter, world.Organizations[group].LeaderId);
                    break;
            }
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
