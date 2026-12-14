using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Live_household_has_grace_then_needs_personal_cash_or_the_players_time()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var career = world.Career!;
        var first = new DateOnly(2026, 8, 3);
        Assert.Null(sim.PreviewHousehold());
        Assert.Throws<InvalidOperationException>(() => sim.DoPersonalActivity(PersonalActionKind.Housework));
        sim.AdvanceTo(first.AddDays(-7));
        Assert.Equal(220m, world.PersonalBalance(Nikita));
        Assert.Equal(new HouseholdForecast(first, 27, 223, 0, 0, false), sim.PreviewHousehold());
        var family = career.FamilySupport;
        sim.DoPersonalActivity(PersonalActionKind.Housework);
        Assert.Equal(4, sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(220m, world.PersonalBalance(Nikita));
        Assert.Equal(new HouseholdForecast(first, 20, 230, 0, 0, true), sim.PreviewHousehold());
        Assert.Empty(sim.PersonalHistory(Mikhail));
        sim.AdvanceTo(first.AddDays(-1));
        Assert.Throws<InvalidOperationException>(() => sim.DoPersonalActivity(PersonalActionKind.Housework));
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        var cash = group.Cash;
        sim.SetPersonalMode(false);
        sim.AdvanceTo(first);
        Assert.Equal(cash, group.Cash);
        Assert.Equal(230m, world.PersonalBalance(Nikita));
        Assert.Equal(family + 5, career.FamilySupport);
        var bill = Assert.Single(world.Transactions, t => t.Category == "Personal: Household essentials");
        Assert.Equal(-20m, bill.Amount);
        Assert.Equal(Nikita.Value.ToString(), bill.Source);
        Assert.Equal(PersonalCareer.HouseholdCategory, bill.Destination);
        sim.SetPersonalMode(true);
        Assert.Null(sim.PersonalActivityUnavailableReason(PersonalActionKind.Housework));
        sim.AdvanceTo(first.AddDays(7));
        Assert.Equal(233m, world.PersonalBalance(Nikita));
    }

    [Fact]
    public void Personal_shortfall_is_visible_without_an_overdraft_or_a_permanent_debt_trap()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.ChangePersonalEmployment(PersonalEmployment.Unemployed);
        var due = new DateOnly(2026, 8, 24);
        sim.AdvanceTo(due.AddDays(-1));
        Assert.Equal(19m, world.PersonalBalance(Nikita));
        Assert.Equal(new HouseholdForecast(due, 27, 0, 8, 0, false), sim.PreviewHousehold());
        sim.AdvanceTo(due);
        Assert.Equal(0m, world.PersonalBalance(Nikita));
        Assert.Equal(95, world.Career!.Health);
        Assert.Equal(0, world.Career.FamilySupport);
        Assert.Equal(new HouseholdForecast(due.AddDays(7), 27, 0, 27, 8, false), sim.PreviewHousehold());
        sim.AdvanceTo(due.AddDays(7));
        Assert.Equal(0m, world.PersonalBalance(Nikita));
        Assert.Equal(4, world.Transactions.Count(t => t.Category == "Personal: Household essentials"));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path, compress: true);
            var loaded = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(loaded);
            Assert.Equal(27m, resumed.PreviewHousehold()!.LastShortfall);
            resumed.DoPersonalActivity(PersonalActionKind.Housework);
            resumed.ChangePersonalEmployment(PersonalEmployment.FullTime);
            Assert.Equal(1, resumed.PersonalFreeHours(loaded.CurrentDate));
            Assert.Equal(new HouseholdForecast(due.AddDays(14), 20, 32, 0, 27, true), resumed.PreviewHousehold());
            resumed.AdvanceTo(due.AddDays(14));
            Assert.Equal(32m, loaded.PersonalBalance(Nikita));
            Assert.Equal(0m, resumed.PreviewHousehold()!.LastShortfall);
            store.Save(loaded, path);
            Assert.Equal(32m, store.Load(path).PersonalBalance(Nikita));
        });
    }

    [Fact]
    public void Non_live_payroll_and_legacy_savings_are_not_billed_retroactively()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        sim.BeginPersonalCareer(Nikita);
        var first = new DateOnly(2026, 9, 7);
        sim.AdvanceTo(first.AddDays(-4));
        Assert.Null(sim.PreviewHousehold());
        Assert.Null(world.Career!.FirstHouseholdBill);
        Assert.Equal(370m, world.PersonalBalance(Nikita));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var legacy = store.Load(path);
            var live = CampaignSimulator.ForLivePilot(legacy);
            Assert.Equal(new HouseholdForecast(first, 27, 373, 0, 0, false), live.PreviewHousehold());
            live.AdvanceTo(first);
            Assert.Equal(373m, legacy.PersonalBalance(Nikita));
            Assert.Equal(first, legacy.Career!.FirstHouseholdBill);
            store.Save(legacy, path);
            var resumed = store.Load(path);
            Assert.Equal(373m, resumed.PersonalBalance(Nikita));
            new CampaignSimulator(resumed).AdvanceTo(first.AddDays(7));
            Assert.Equal(376m, resumed.PersonalBalance(Nikita));
        });
    }

    [Fact]
    public void Household_rejects_tampered_first_week_hours_and_receipts()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.AdvanceTo(new DateOnly(2026, 7, 29));
        sim.DoPersonalActivity(PersonalActionKind.Housework);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var before = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(before);
            Assert.NotNull(resumed.PersonalActivityUnavailableReason(PersonalActionKind.Housework));
            resumed.AdvanceTo(new DateOnly(2026, 8, 3));
            store.Save(before, path);
            Assert.Equal(230m, store.Load(path).PersonalBalance(Nikita));
            string clean = File.ReadAllText(path);
            Assert.Equal(33, JsonNode.Parse(clean)!["FormatVersion"]!.GetValue<int>());
            void Reject(Action<JsonNode> edit)
            {
                var data = JsonNode.Parse(clean)!;
                edit(data);
                File.WriteAllText(path, data.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject(data => data["FormatVersion"] = 32);
            Reject(data => data["PersonalCareer"]!.AsObject().Remove("FirstHouseholdBill"));
            Reject(data => data["PersonalCareer"]!["FirstHouseholdBill"] = "2026-07-27");
            Reject(data => data["PersonalCareer"]!["Activities"]![0]!["Hours"] = 2);
            Reject(data => data["Transactions"]!.AsArray().Single(n => n!["Category"]!.GetValue<string>() == "Personal: Household essentials")!["Amount"] = -27);
        });
    }
}
