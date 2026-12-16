using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, CampaignSimulator Sim, CourtSession Entry) EnterCup(int seed)
    {
        var world = CampaignFactory.CreateNewCampaign(seed);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var unqualified = sim.CourtCalendar().Single(s => s.Slot.Class == CourtClass.CupSemi);
        Assert.Equal(CourtBlock.Qualify, unqualified.Block);
        Assert.Throws<InvalidOperationException>(() => sim.RegisterForCourt(unqualified));
        var now = world.CurrentDate;
        sim.RegisterForCourt(sim.CourtCalendar()[0]);
        sim.RegisterForCourt(sim.CourtCalendar().Single(o => o.Slot.Day == now.AddDays(7)));
        sim.AdvanceTo(now.AddDays(7));
        var cup = sim.CourtCalendar().Single(s => s.Slot.Class == CourtClass.CupSemi);
        var premature = sim.CourtCalendar().Single(s => s.Slot.Class == CourtClass.CupPlaces);
        Assert.Equal(CourtBlock.NoSemi,premature.Block);
        Assert.Null(cup.Block);
        Assert.NotNull(cup.Partners);
        var held = sim.RegisterForCourt(cup);
        Assert.Throws<InvalidOperationException>(() => sim.RegisterForCourt(cup));
        Assert.Equal(cup.Partners, held.Entered);
        return (world, sim, held);
    }

    [Theory]
    [InlineData(11)]
    [InlineData(99)]
    [InlineData(2026)]
    public void Local_cup_tracks_two_rounds_with_seeded_scores_and_no_duplicate_titles(int seed)
    {
        var (world,sim,entry) = EnterCup(seed);
        sim.AdvanceTo(entry.Day);
        var first = world.Career!.Sport![^1].Round!;
        Assert.NotNull(first);
        Assert.Equal(0,first.Place);
        Assert.Empty(first.Table());
        Assert.Equal(0,world.Career.LocalTitles());
        var reputation = world.Career.Reputation;
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var active = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(active);
            Assert.Equal(first,active.Career!.Sport![^1].Round);
            var second = resumed.CourtCalendar().Single(s => s.Slot.Class == CourtClass.CupPlaces);
            Assert.Null(second.Block);
            var held = resumed.RegisterForCourt(second);
            var compare = sim.RegisterForCourt(second);
            Assert.Equal(compare,held);
            store.Save(active,path);
            active = store.Load(path);
            resumed = CampaignSimulator.ForLivePilot(active);
            resumed.AdvanceTo(held.Day);
            sim.AdvanceTo(held.Day);
            var settled = active.Career!.Sport![^1];
            Assert.Equal(world.Career.Sport![^1],settled);
            var result = settled.Round!;
            Assert.True(result.Place is >= 1 and <= 4);
            Assert.Equal(first.Ours.Won(), result.Place < 3);
            Assert.Equal(first.Ours.Won() ? first.Other.Winner() : first.Other.Loser(), result.Ours.Away);
            Assert.Equal(CupSide.Locals,result.Table()[result.Place - 1]);
            Assert.Equal(4,result.Table().Distinct().Count());
            Assert.Equal(result.Place == 1 ? 1 : 0,active.Career.LocalTitles());
            if (seed == 11) Assert.Equal(1,active.Career.LocalTitles());
            Assert.Equal(reputation,active.Career.Reputation);
            Assert.DoesNotContain(active.Organizations.Values,g => g.Members.ContainsKey(Nikita));
            Assert.Throws<InvalidOperationException>(() => resumed.RegisterForCourt(second));
            Assert.Equal(2,active.Transactions.Count(t => t.Category == "Personal: " + CourtSession.Payment && t.Amount == -6));
            store.Save(active,path);
            active = store.Load(path);
            Assert.Equal(settled,active.Career!.Sport![^1]);

            var json = File.ReadAllText(path);
            void Reject(Action<JsonNode> edit)
            {
                var root = JsonNode.Parse(json)!;
                edit(root["PersonalCareer"]!["Sport"]![3]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject(row => row["Round"]!["Ours"]!["HomeGoals"] = 100);
            Reject(row => row["Round"]!["Other"]!["HomeOnPens"] = !result.Other.HomeOnPens);
            Reject(row => row["Round"]!["Place"] = 5);
            Reject(row => row["Round"] = null);
            Reject(row => row["Entered"]!["First"]!["Value"] = Nikita.Value);
        });
    }

    [Fact]
    public void Local_cup_weather_and_voluntary_withdrawal_leave_no_charge_or_placement_entry()
    {
        foreach (bool withdraw in new[]{ false,true })
        {
            var (world,sim,held) = EnterCup(4);
            if (withdraw) sim.WithdrawFromCourt(held.Reservation);
            sim.AdvanceTo(held.Day);
            var entry = world.Career!.Sport![^1];
            Assert.Equal(withdraw ? CourtResult.Withdrawn : CourtResult.Weather,entry.Result);
            Assert.Null(entry.Round);
            Assert.Null(entry.Charge);
            Assert.Equal(0,entry.ReservedHours());
            Assert.Equal(CourtBlock.NoSemi, sim.CourtCalendar().Single(s => s.Slot.Class == CourtClass.CupPlaces).Block);
            WithSave(path =>
            {
                var store = new JsonCampaignStore();
                store.Save(world,path);
                Assert.Equal(entry,store.Load(path).Career!.Sport![^1]);
            });
        }
    }

    [Fact]
    public void Local_cup_calls_a_replacement_if_a_volunteer_is_no_longer_local()
    {
        var (world,sim,held) = EnterCup(11);
        var unavailable = held.Entered!.First;
        world.Characters[unavailable] = world.Characters[unavailable] with { Locality = "Kalinovka" };
        sim.AdvanceTo(held.Day);
        var actual = world.Career!.Sport![^1];
        Assert.Equal(held.Entered,actual.Entered);
        var crew = actual.Round!.Partners;
        Assert.NotEqual(unavailable,crew.First);
        Assert.NotEqual(unavailable,crew.Second);
        Assert.NotEqual(crew.First,crew.Second);
        Assert.True(crew.First == held.Entered.Second || crew.Second == held.Entered.Second);
    }
}
