using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Monthly_share_is_included_in_the_group_receipt_once_unless_it_would_cost_essentials(bool shortOfCash)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(Mikhail, CareerOpening.Trainee);
        if (shortOfCash)
        {
            game.ChangePersonalEmployment(PersonalEmployment.Unemployed);
            game.DoPersonalActivity(PersonalActionKind.Study);
        }
        game.AdvanceTo(new(2026, 7, 31));
        var forecast = game.PreviewMemberDues()!;
        Assert.Equal(10m, forecast.Assessed);
        Assert.Equal(shortOfCash ? 0m : 10m, forecast.Paid);
        var bill = game.PreviewHousehold()!;
        var before = world.PersonalBalance(Mikhail);
        game.SetPersonalMode(false);
        game.AdvanceTo(forecast.Day);
        var entry = Assert.Single(world.Career!.Contributions!);
        Assert.Equal(forecast.Paid, entry.Paid);
        Assert.Equal(before - entry.Paid, world.PersonalBalance(Mikhail));
        var receipt = Assert.Single(world.Transactions.Where(t => t.Category == "Membership dues"
            && t.Destination == entry.Group.Value.ToString() && t.Date == entry.Day));
        Assert.Equal((entry.Payers - 1) * 10m + entry.Paid, receipt.Amount);
        Assert.Equal(shortOfCash ? 0 : 1, world.Transactions.Count(t => t.Category == MemberContribution.Ledger));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var replay = store.Load(path);
            var sim = CampaignSimulator.ForLivePilot(replay);
            sim.AdvanceTo(bill.Due);
            Assert.Equal(bill.Remaining, replay.PersonalBalance(Mikhail));
            sim.SetPersonalMode(true);
            sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
            sim.AdvanceTo(new(2027, 3, 1));
            Assert.Equal(10m, replay.Career!.Contributions!.Last().Paid);
            store.Save(replay, path);
            Assert.Equal(replay.PersonalBalance(Mikhail), store.Load(path).PersonalBalance(Mikhail));
            var original = File.ReadAllText(path);
            foreach (var change in new[] { "paid", "date", "income", "debit", "count", "duplicate" })
            {
                var j = JsonNode.Parse(original)!;
                var list = j["PersonalCareer"]!["Contributions"]!.AsArray();
                var t = j["Transactions"]!.AsArray();
                if (change == "paid") list[0]!["Paid"] = 1;
                if (change == "date") list[0]!["Day"] = "2026-08-03";
                if (change == "count") list[0]!["Payers"] = 4;
                if (change == "duplicate") list.Add(list[0]!.DeepClone());
                if (change == "income") t.Single(a => a!["Id"]!.GetValue<Guid>() == receipt.Id)!["Amount"] = 1;
                if (change == "debit") t.Last(a => a!["Category"]!.GetValue<string>() == MemberContribution.Ledger)!["Amount"] = -1;
                File.WriteAllText(path, j.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
        });
    }
}
