using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Shift_week_meals_and_fatigue_offer_independent_tradeoffs(bool cook, bool rest)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.AdvanceTo(new DateOnly(2027, 7, 1));
        var career = world.Career!;
        var due = new DateOnly(2027, 7, 5);
        sim.DoPersonalActivity(PersonalActionKind.Family);
        Assert.False(career.WorkedAfterShift(due));
        sim.DoPersonalActivity(PersonalActionKind.Volunteer);
        Assert.True(career.WorkedAfterShift(due));
        Assert.False(career.WorkedAfterShift(due, (world.CurrentDate, PersonalEmployment.Unemployed)));
        Assert.Equal(4, career.ShiftFatigue(due, 44));
        Assert.Equal(6, career.ShiftFatigue(due, 45));
        Assert.Equal(8, career.ShiftFatigue(due, 60));
        var sameWeek = career.PayWeek(due, 1m);
        Assert.Equal(-1, career.WorkHealth(sameWeek, 44));
        Assert.Equal(-4, career.WorkHealth(sameWeek, 45));
        Assert.Equal(-7, career.WorkHealth(sameWeek, 60));
        Assert.Equal(30.5m, sim.PreviewHousehold()!.Cost);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        if (cook) sim.DoPersonalActivity(PersonalActionKind.Housework);
        if (rest) sim.DoPersonalActivity(PersonalActionKind.Rest);
        var bill = sim.PreviewHousehold()!;
        Assert.Equal(cook ? 20m : 30.5m, bill.Cost);
        var change = sim.PreviewPersonalEmployment(career.Employment).NextPay.HealthChange;
        Assert.Equal(rest ? 3 : -1, change);
        var health = Math.Clamp(career.Health + change, 0, 100);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(loaded);
            Assert.Equal(bill, resumed.PreviewHousehold());
            resumed.AdvanceTo(due);
            Assert.Equal(health, loaded.Career!.Health);
            Assert.Equal(due, loaded.Career.ShiftWeeksFrom);
            Assert.Equal(bill.Remaining, loaded.PersonalBalance(Nikita));
            Assert.Equal(-bill.Cost, Assert.Single(loaded.Transactions, t => t.Date == due
                && t.Category == "Personal: Household essentials").Amount);
            Assert.Equal(27m, resumed.PreviewHousehold()!.Cost);
            store.Save(loaded, path);
            Assert.Equal(loaded.PersonalBalance(Nikita), store.Load(path).PersonalBalance(Nikita));
            var snapshot = JsonNode.Parse(File.ReadAllText(path))!;
            snapshot["PersonalCareer"]!["ShiftWeeksFrom"] = "2026-09-07";
            File.WriteAllText(path, snapshot.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
    }

    [Fact]
    public void Older_receipts_stay_final_and_weekend_volunteering_does_not_count_as_a_shift()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.AdvanceTo(new DateOnly(2026, 12, 4));
        sim.DoPersonalActivity(PersonalActionKind.Volunteer);
        Assert.False(world.Career!.WorkedAfterShift(sim.PreviewHousehold()!.Due));
        sim.AdvanceTo(new DateOnly(2027, 7, 10));
        sim.DoPersonalActivity(PersonalActionKind.Volunteer);
        Assert.False(world.Career.WorkedAfterShift(sim.PreviewHousehold()!.Due));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var legacy = JsonNode.Parse(File.ReadAllText(path))!;
            legacy["PersonalCareer"]!.AsObject().Remove("ShiftWeeksFrom");
            File.WriteAllText(path, legacy.ToJsonString());
            var loaded = store.Load(path);
            var previous = loaded.Transactions.ToArray();
            var resumed = CampaignSimulator.ForLivePilot(loaded);
            resumed.AdvanceTo(new DateOnly(2027, 7, 12));
            Assert.Equal(new DateOnly(2027, 7, 12), loaded.Career!.ShiftWeeksFrom);
            store.Save(loaded, path);
            Assert.Equal(previous, store.Load(path).Transactions.Take(previous.Length));
        });
    }
}
