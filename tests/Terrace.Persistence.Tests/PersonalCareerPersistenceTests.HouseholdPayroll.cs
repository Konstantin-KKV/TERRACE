using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void First_household_payday_is_verified_even_if_the_first_job_change_is_later_or_absent(bool laterShift)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var live = CampaignSimulator.ForLivePilot(world);
        live.BeginPersonalCareer(Nikita);
        live.AdvanceTo(new DateOnly(2026, 8, 5));
        if (laterShift) live.ChangePersonalEmployment(PersonalEmployment.FullTime);
        live.AdvanceTo(new DateOnly(2026, 8, 10));
        Assert.Equal(new DateOnly(2026, 8, 3), world.Career!.FirstHouseholdBill);

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            Assert.Equal(world.PersonalBalance(Nikita), store.Load(path).PersonalBalance(Nikita));
            var original = File.ReadAllText(path);
            void Reject(Action<JsonArray, JsonNode> edit)
            {
                var data = JsonNode.Parse(original)!;
                var ledger = data["Transactions"]!.AsArray();
                var pay = ledger.Single(t => t!["Category"]!.GetValue<string>() == "Personal: Weekly pay"
                    && t["Date"]!.GetValue<string>() == "2026-08-03")!;
                Assert.Equal(30m, pay["Amount"]!.GetValue<decimal>());
                edit(ledger, pay);
                File.WriteAllText(path, data.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((_, pay) => pay["Amount"] = 52);
            Reject((ledger, pay) => ledger.Remove(pay));
            Reject((ledger, pay) =>
            {
                var extra = pay.DeepClone();
                extra["Id"] = Guid.NewGuid();
                ledger.Insert(ledger.IndexOf(pay) + 1, extra);
            });
        });
    }

    [Fact]
    public void An_imported_contract_verifies_current_pay_without_repricing_pre_budget_weeks()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var previous = new CampaignSimulator(world);
        previous.BeginPersonalCareer(Nikita);
        previous.AdvanceTo(new DateOnly(2026, 7, 7)); // Earlier part-time week paid 30.
        previous.ChangePersonalEmployment(PersonalEmployment.FullTime);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var data = JsonNode.Parse(File.ReadAllText(path))!;
            data["FormatVersion"] = 16;
            data["PersonalCareer"]!.AsObject().Remove("WorkChanges");
            data["History"]!.AsArray().Single(h => h!["Type"]!.GetValue<string>() == "PersonalShiftChanged")!["Type"]
                = "PersonalEmploymentChanged";
            File.WriteAllText(path, data.ToJsonString());

            var imported = store.Load(path);
            var live = CampaignSimulator.ForLivePilot(imported);
            live.AdvanceTo(new DateOnly(2026, 8, 3));
            Assert.Null(imported.Career!.WorkChanges);
            Assert.Equal(130m + 4 * 52m - 27m, imported.PersonalBalance(Nikita));
            store.Save(imported, path);
            Assert.Equal(imported.PersonalBalance(Nikita), store.Load(path).PersonalBalance(Nikita));
        });
    }
}
