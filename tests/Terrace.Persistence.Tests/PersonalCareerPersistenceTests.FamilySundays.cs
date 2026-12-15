using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Family_Sundays_reserve_time_and_settle_once_after_an_interrupted_month()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita, CareerOpening.Carer);
        const PersonalActionKind plan = PersonalActionKind.FamilySundays;
        Assert.Throws<InvalidOperationException>(() => sim.DoPersonalActivity(plan));
        sim.AdvanceTo(new DateOnly(2026, 10, 1));
        var sunday = new DateOnly(2026, 10, 4);
        var wallet = world.PersonalBalance(Nikita);
        var balances = world.Organizations.Values.Select(o => o.Cash).ToArray();
        var free = sim.PersonalFreeHours(world.CurrentDate);
        Assert.Equal(48m, sim.PreviewHousehold()!.Cost);
        Assert.Equal(4, sim.PersonalFreeHours(sunday));
        sim.DoPersonalActivity(plan);
        Assert.Equal(free - 1, sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(0, world.Career!.FamilySupport);
        Assert.Equal(wallet - 20, world.PersonalBalance(Nikita));
        Assert.Equal(balances, world.Organizations.Values.Select(o => o.Cash));
        for (var i = 0; i < 4; i++) Assert.Equal(1, sim.PersonalFreeHours(sunday.AddDays(7 * i)));
        Assert.Equal(4, sim.PersonalFreeHours(sunday.AddDays(28)));
        var forecast = sim.PreviewHousehold()!;
        Assert.Equal(27m, forecast.Cost);
        sim.AdvanceTo(sunday);
        Assert.Equal(15, world.Career.FamilySupport);
        Assert.Equal(1, sim.PersonalFreeHours(sunday));
        Assert.Throws<InvalidOperationException>(() => sim.DoPersonalActivity(PersonalActionKind.Family));
        Assert.Throws<InvalidOperationException>(() => sim.DoPersonalActivity(plan));
        sim.AdvanceTo(forecast.Due);
        Assert.Equal(forecast.Remaining, world.PersonalBalance(Nikita));
        sim.SetPersonalMode(false);
        sim.AdvanceTo(sunday.AddDays(8));
        Assert.Equal(30, world.Career.FamilySupport);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var copy = store.Load(path);
            var replay = CampaignSimulator.ForLivePilot(copy);
            var end = sunday.AddDays(22);
            sim.AdvanceTo(end);
            replay.AdvanceTo(end);
            Assert.Equal(60, copy.Career!.FamilySupport);
            var visits = copy.Career.Activities.Where(a => a.Kind == PersonalActionKind.Family).ToArray();
            Assert.Equal(4, visits.Length);
            Assert.All(visits, item =>
            {
                Assert.Null(item.TransactionId);
                Assert.Equal(DayOfWeek.Sunday, item.On.DayOfWeek);
                Assert.Contains(replay.PersonalHistory(Nikita), h => h.Id == item.RecordId && h.RestrictedTo is { Count: 0 });
                Assert.DoesNotContain(replay.PersonalHistory(Mikhail), h => h.Id == item.RecordId);
            });
            Assert.Equal(-20m, Assert.Single(copy.Transactions, t => t.Category == "Personal: Four family Sundays").Amount);
            Assert.Equal(6, replay.PersonalFreeHours(sunday.AddDays(28)));
            store.Save(copy, path);
            var replayed = File.ReadAllBytes(path);
            store.Save(world, path);
            Assert.Equal(replayed, File.ReadAllBytes(path));
            replay.SetPersonalMode(true);
            Assert.Null(replay.PersonalActivityUnavailableReason(plan));
            replay.AdvanceTo(sunday.AddDays(29));
            Assert.Equal(52, copy.Career.FamilySupport);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Family_Sundays_and_a_previously_paid_match_cannot_take_the_same_hours(bool ticketFirst)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.AdvanceTo(new DateOnly(2026, 8, 24));
        var fixture = sim.UpcomingPersonalFixtures().First(f => f.HomeClubId == world.Characters[Nikita].ClubAffinity);
        // Controlled move to the fourth Sunday. The first three still have room.
        world.Fixtures[world.Fixtures.IndexOf(fixture)] = fixture with { Date = new DateOnly(2026, 9, 20) };
        void Ticket() => sim.BookPersonalTrip(fixture.Id, PersonalTravel.HomeTicket);
        void Plan() => sim.DoPersonalActivity(PersonalActionKind.FamilySundays);
        if (ticketFirst) Ticket(); else Plan();
        var wallet = world.PersonalBalance(Nikita);
        var records = world.History.Count;
        if (ticketFirst) Assert.Contains("2026-09-20", Assert.Throws<InvalidOperationException>(Plan).Message);
        else Assert.Throws<InvalidOperationException>(Ticket);
        Assert.Equal(wallet, world.PersonalBalance(Nikita));
        Assert.Equal(records, world.History.Count);
    }

    [Fact]
    public void Family_Sundays_refuse_a_broke_household_and_reject_missing_or_public_receipts()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.ChangePersonalEmployment(PersonalEmployment.Unemployed);
        sim.AdvanceTo(new DateOnly(2026, 9, 1));
        Assert.Throws<InvalidOperationException>(() => sim.DoPersonalActivity(PersonalActionKind.FamilySundays));
        sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
        sim.AdvanceTo(new DateOnly(2026, 10, 4));
        sim.DoPersonalActivity(PersonalActionKind.FamilySundays);
        Assert.DoesNotContain(world.Career!.Activities, a => a.Kind == PersonalActionKind.Family);
        sim.AdvanceTo(new DateOnly(2026, 10, 11));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            Assert.Equal(15, store.Load(path).Career!.FamilySupport);
            var saved = File.ReadAllText(path);
            void Reject(Action<JsonNode> edit)
            {
                var data = JsonNode.Parse(saved)!;
                edit(data);
                File.WriteAllText(path, data.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject(data => data["PersonalCareer"]!["Activities"]!.AsArray().RemoveAt(1));
            Reject(data => data["PersonalCareer"]!["Activities"]![1]!["Hours"] = 1);
            Reject(data => data["Transactions"]!.AsArray().Single(t =>
                t!["Category"]!.ToString() == "Personal: Four family Sundays")!["Amount"] = -1);
            Reject(data => data["History"]!.AsArray().Last(h =>
                h!["Type"]!.ToString() == "PersonalActivity")!["RestrictedTo"] = null);
        });
    }
}
