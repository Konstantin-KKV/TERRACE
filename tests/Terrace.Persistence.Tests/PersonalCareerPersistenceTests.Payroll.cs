using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Sunday_shift_does_not_replace_the_week_or_spend_group_money()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        var simulator = new CampaignSimulator(world);
        simulator.BeginPersonalCareer(Nikita);
        var career = world.Career!;
        var firstMonday = new DateOnly(2026, 7, 6);
        var opening = simulator.PreviewPersonalEmployment(PersonalEmployment.PartTime);
        Assert.Equal(new PersonalPayWeek(firstMonday, 3, 0, 3, 30m, 3), opening.NextPay);
        simulator.AdvanceTo(firstMonday.AddDays(-1));
        var quote = simulator.PreviewPersonalEmployment(PersonalEmployment.FullTime);
        Assert.Equal(opening.NextPay, quote.NextPay);
        Assert.Equal(4, quote.WeekdayHours);
        simulator.ChangePersonalEmployment(PersonalEmployment.FullTime);
        Assert.Throws<InvalidOperationException>(() => simulator.ChangePersonalEmployment(PersonalEmployment.Unemployed));
        Assert.Equal(7, simulator.PersonalFreeHours(firstMonday.AddDays(-3)));
        Assert.Equal(4, simulator.PersonalFreeHours(firstMonday));
        Assert.Single(simulator.PersonalHistory(Nikita), item => item.Type == "PersonalShiftChanged");
        Assert.Empty(simulator.PersonalHistory(Mikhail));
        var groupCash = group.Cash;
        simulator.SetPersonalMode(false);
        simulator.AdvanceTo(firstMonday);
        Assert.Equal(groupCash, group.Cash);
        Assert.Equal(130m, world.PersonalBalance(Nikita));
        Assert.Equal(83, career.Health);
        simulator.AdvanceTo(firstMonday.AddDays(7));
        Assert.Equal(182m, world.PersonalBalance(Nikita));
        Assert.Equal(75, career.Health);
    }

    [Fact]
    public void Mixed_week_survives_reload_with_once_rounded_pay_and_health()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.BeginPersonalCareer(Nikita);
        var firstMonday = new DateOnly(2026, 7, 6);
        simulator.AdvanceTo(firstMonday.AddDays(-4));
        simulator.ChangePersonalEmployment(PersonalEmployment.FullTime);
        simulator.AdvanceTo(firstMonday.AddDays(-3));
        var preview = simulator.PreviewPersonalEmployment(PersonalEmployment.Unemployed);
        Assert.Equal(new PersonalPayWeek(firstMonday, 3, 1, 1, 27.33m, -1), preview.NextPay);
        simulator.ChangePersonalEmployment(PersonalEmployment.Unemployed);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path, compress: true);
            var resumed = store.Load(path);
            var sim = new CampaignSimulator(resumed);
            Assert.Equal(preview, sim.PreviewPersonalEmployment(PersonalEmployment.Unemployed));
            sim.AdvanceTo(firstMonday);
            Assert.Equal(127.33m, resumed.PersonalBalance(Nikita));
            Assert.Equal(79, resumed.Career!.Health);
            sim.ChangePersonalEmployment(PersonalEmployment.PartTime);
            sim.AdvanceTo(firstMonday.AddDays(2));
            sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
            Assert.Equal(new PersonalPayWeek(firstMonday.AddDays(7), 5, 3, 2, 43.20m, -4),
                sim.PreviewPersonalEmployment(PersonalEmployment.FullTime).NextPay);
            sim.AdvanceTo(firstMonday.AddDays(7));
            store.Save(resumed, path);
            var restored = store.Load(path);
            Assert.Equal(170.53m, restored.PersonalBalance(Nikita));
            Assert.Equal(75, restored.Career!.Health);
            Assert.Equal(4, new CampaignSimulator(restored).PersonalHistory(Nikita).Count(x => x.Type == "PersonalShiftChanged"));
        });
    }

    [Fact]
    public void Work_cannot_displace_completed_study_but_forecasts_future_travel_shortfall()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.BeginPersonalCareer(Nikita);
        var away = simulator.UpcomingPersonalFixtures().First(f => f.AwayClubId == world.Characters[Nikita].ClubAffinity);
        simulator.BookPersonalTrip(away.Id, PersonalTravel.AwayRail);
        var quote = simulator.PreviewPersonalEmployment(PersonalEmployment.FullTime);
        Assert.Equal(away.Date, quote.ConflictDay);
        Assert.Equal(3, quote.Shortfall);
        simulator.DoPersonalActivity(PersonalActionKind.Study);
        simulator.DoPersonalActivity(PersonalActionKind.Rest);
        Assert.Throws<InvalidOperationException>(() => simulator.ChangePersonalEmployment(PersonalEmployment.FullTime));
        Assert.Equal(1, world.Career!.EducationSessions);
        Assert.Null(world.Career.WorkChanges);
        Assert.Equal(2, simulator.PersonalFreeHours(world.CurrentDate));
        simulator.AdvanceTo(world.CurrentDate.AddDays(1));
        simulator.ChangePersonalEmployment(PersonalEmployment.FullTime);
        simulator.AdvanceTo(away.Date);
        Assert.Equal(PersonalTripResult.TimeConflict, Assert.Single(world.Career.Trips).Result);
        Assert.Empty(simulator.IndividualPassport(Nikita).Entries);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Match_resolution_includes_time_reserved_for_a_duty_or_keepsake(bool duty)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.BeginPersonalCareer(Nikita);
        var career = world.Career!;
        var away = simulator.UpcomingPersonalFixtures().First(f => f.AwayClubId == world.Characters[Nikita].ClubAffinity);
        simulator.BookPersonalTrip(away.Id, PersonalTravel.AwayRail);
        // Isolate match resolution by injecting an already occupied hour on the fixture date.
        if (duty) career.Duties = [new(CareerDutyKind.TableQuestion, world.SelectedOrganizationId!.Value, Guid.NewGuid(), default, away.Date, 1)];
        else career.Keepsakes = [new(away.Id, PassportKeepsakeKind.MatchMemory, "Filed.", away.Date, default)];
        Assert.Equal(-1, simulator.PersonalHoursBalance(away.Date));
        simulator.AdvanceTo(away.Date);
        Assert.Equal(PersonalTripResult.TimeConflict, Assert.Single(career.Trips).Result);
        Assert.Empty(simulator.IndividualPassport(Nikita).Entries);
    }

    [Fact]
    public void Legacy_current_contract_is_preserved_without_reparsing_old_prose_or_repricing_paid_weeks()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.BeginPersonalCareer(Nikita);
        simulator.ChangePersonalEmployment(PersonalEmployment.FullTime);
        simulator.AdvanceTo(new DateOnly(2026, 7, 8));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var data = JsonNode.Parse(File.ReadAllText(path))!;
            data["FormatVersion"] = 16;
            data["PersonalCareer"]!.AsObject().Remove("WorkChanges");
            var old = data["History"]!.AsArray().Single(n => n!["Type"]!.GetValue<string>() == "PersonalShiftChanged")!;
            old["Type"] = "PersonalEmploymentChanged";
            old["Description"] = "Between jobs";
            File.WriteAllText(path, data.ToJsonString());
            var loaded = store.Load(path);
            Assert.Equal(152m, loaded.PersonalBalance(Nikita));
            var sim = new CampaignSimulator(loaded);
            sim.ChangePersonalEmployment(PersonalEmployment.PartTime);
            Assert.Equal(PersonalEmployment.FullTime, Assert.Single(loaded.Career!.WorkChanges!).Before);
            sim.AdvanceTo(new DateOnly(2026, 7, 13));
            store.Save(loaded, path);
            Assert.Equal(190.8m, store.Load(path).PersonalBalance(Nikita));
        });
    }

    [Fact]
    public void Shift_tampering_downgrade_and_changed_receipts_are_rejected()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        simulator.BeginPersonalCareer(Nikita);
        simulator.ChangePersonalEmployment(PersonalEmployment.FullTime);
        simulator.AdvanceTo(new DateOnly(2026, 7, 6));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            string clean = File.ReadAllText(path);
            Assert.Equal(32, JsonNode.Parse(clean)!["FormatVersion"]!.GetValue<int>());
            void Reject(Action<JsonNode> edit)
            {
                var data = JsonNode.Parse(clean)!;
                edit(data);
                File.WriteAllText(path, data.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject(data => data["FormatVersion"] = 31);
            Reject(data => data["PersonalCareer"]!.AsObject().Remove("WorkChanges"));
            Reject(data => data["PersonalCareer"]!["Employment"] = 1);
            Reject(data => data["PersonalCareer"]!["WorkChanges"]![0]!["Before"] = 0);
            Reject(data => data["PersonalCareer"]!["WorkChanges"]![0]!["Day"] = "2026-07-02");
            Reject(data => data["PersonalCareer"]!["WorkChanges"]![0] = null);
            Reject(data => data["Transactions"]!.AsArray().Single(n => n!["Category"]!.GetValue<string>() == "Personal: Weekly pay")!["Amount"] = 100);
        });
    }
}
