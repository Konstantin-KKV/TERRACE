using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(CareerOpening.Trainee, 48, 22, 5, 10)]
    [InlineData(CareerOpening.Carer, 130, 52, 4, 7)]
    [InlineData(CareerOpening.Regular, 100, 30, 7, 10)]
    public void Same_supporter_faces_different_first_weeks(CareerOpening opening, int cash, int wage, int thursday, int saturday)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var group = world.SelectedOrganizationId!.Value;
        var treasury = world.Organizations[group].Cash;
        sim.BeginPersonalCareer(Nikita, opening);
        Assert.Equal(cash, world.PersonalBalance(Nikita));
        Assert.Equal(thursday, sim.PersonalFreeHours(world.CurrentDate.AddDays(1)));
        Assert.Equal(saturday, sim.PersonalFreeHours(world.CurrentDate.AddDays(3)));
        Assert.Equal(treasury, world.Organizations[group].Cash);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var active = store.Load(path);
            Assert.Equal(opening, active.Career!.Opening ?? CareerOpening.Regular);
            CampaignSimulator.ForLivePilot(active).AdvanceTo(new(2026, 7, 6));
            Assert.Equal(cash + wage, active.PersonalBalance(Nikita));
            store.Save(active, path);
            Assert.Equal(cash + wage, store.Load(path).PersonalBalance(Nikita));
        });
    }

    [Theory]
    [InlineData(true, 36)]
    [InlineData(false, 30)]
    public void Study_qualifies_for_a_better_contract_only_after_placement(bool trained, int rate)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita, CareerOpening.Trainee);
        if (trained) for (var i = 0; i < 3; i++)
        {
            sim.DoPersonalActivity(PersonalActionKind.Study);
            sim.AdvanceTo(world.CurrentDate.AddDays(1));
        }
        sim.AdvanceTo(new(2026, 8, 24));
        Assert.Equal(22m, world.Transactions.Last(t => t.Category == "Personal: Weekly pay").Amount);
        sim.AdvanceTo(new(2026, 8, 31));
        Assert.Equal((44m + 3m * rate) / 5, world.Transactions.Last(t => t.Category == "Personal: Weekly pay").Amount);
        Assert.Equal(rate, sim.PreviewPersonalEmployment(PersonalEmployment.PartTime).NextPay.Amount);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var active = store.Load(path);
            var game = CampaignSimulator.ForLivePilot(active);
            game.AdvanceTo(new(2026, 9, 7));
            Assert.Equal(rate, active.Transactions.Last(t => t.Category == "Personal: Weekly pay").Amount);
            game.ChangePersonalEmployment(PersonalEmployment.FullTime);
            store.Save(active, path);
            Assert.Equal(PersonalEmployment.FullTime, store.Load(path).Career!.Employment);
        });
    }

    [Fact]
    public void Home_time_changes_the_same_family_bill_without_touching_group_cash()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita, CareerOpening.Carer);
        sim.AdvanceTo(new(2026, 7, 29));
        var treasury = world.Organizations[world.SelectedOrganizationId!.Value].Cash;
        Assert.Equal(35m, sim.PreviewHousehold()!.Cost);
        sim.DoPersonalActivity(PersonalActionKind.Housework);
        var preview = sim.PreviewHousehold()!;
        Assert.Equal(20m, preview.Cost);
        Assert.Equal(treasury, world.Organizations[world.SelectedOrganizationId!.Value].Cash);
        sim.AdvanceTo(preview.Due);
        Assert.Equal(preview.Remaining, world.PersonalBalance(Nikita));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var original = File.ReadAllText(path);
            Assert.Equal(39, JsonNode.Parse(original)!["FormatVersion"]!.GetValue<int>());
            Assert.Equal(preview.Remaining, store.Load(path).PersonalBalance(Nikita));
            foreach (var key in new[] { "version", "origin", "remove", "schedule", "receipt" })
            {
                var j = JsonNode.Parse(original)!;
                var c = j["PersonalCareer"]!;
                if (key == "version") j["FormatVersion"] = 38;
                if (key == "origin") c["Opening"] = 1;
                if (key == "remove") c.AsObject().Remove("Opening");
                if (key == "schedule") c["Employment"] = 0;
                if (key == "receipt") j["Transactions"]!.AsArray().First(t => t!["Category"]!.GetValue<string>() == "Personal: Weekly pay")!["Amount"] = 1;
                File.WriteAllText(path, j.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Outside_help_is_preventable_and_the_private_receipt_survives_reload(bool help)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.AdvanceTo(new(2026, 10, 4));
        var prior = world.Career!.Health;
        Assert.Equal(40m, sim.PreviewHousehold()!.Cost);
        if (help) sim.DoPersonalActivity(PersonalActionKind.Family);
        var due = sim.PreviewHousehold()!;
        Assert.Equal(help ? 27m : 40m, due.Cost);
        sim.AdvanceTo(due.Due);
        Assert.Equal(due.Remaining, world.PersonalBalance(Nikita));
        Assert.Equal(help ? prior : prior - PersonalCareer.CoverFatigue, world.Career.Health);
        Assert.Equal(help ? 0 : 1, world.Transactions.Count(t => t.Category == "Personal: Home help"));
        Assert.DoesNotContain(sim.PersonalHistory(Mikhail), h => h.Type == PersonalCareer.CoverStarted);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            CampaignSimulator.ForLivePilot(loaded).AdvanceTo(due.Due.AddDays(7));
            Assert.Equal(help ? 0 : 1, loaded.Transactions.Count(t => t.Category == "Personal: Home help"));
            if (help) return;
            var j = JsonNode.Parse(File.ReadAllText(path))!;
            var list = j["Transactions"]!.AsArray();
            list.Single(t => t!["Category"]!.GetValue<string>() == "Personal: Home help")!["Amount"] = -12;
            File.WriteAllText(path, j.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
    }
}
