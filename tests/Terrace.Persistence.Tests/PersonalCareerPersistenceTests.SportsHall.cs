using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Sports_hall_is_opt_in_and_requires_current_personal_consent()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var start = world.CurrentDate;
        var funds = world.PersonalBalance(Nikita);
        var career = world.Career!;
        Assert.DoesNotContain(sim.CourtCalendar(), o => o.Slot.IsHall);
        Assert.DoesNotContain(sim.CourtCalendar(true), o => o.Slot.IsHall);
        var hall = sim.CourtCalendar(hall: true);
        Assert.Equal(4, hall.Count);
        Assert.All(hall, o => Assert.Null(CourtSlot.At(o.Slot.Venue, o.Slot.Day)));
        var locked = Assert.Single(hall.Where(o => o.Slot.ReturningOnly));
        Assert.NotNull(locked.Block);
        Assert.Throws<InvalidOperationException>(() => sim.RegisterForCourt(locked with { Block = null }, true));
        var open = hall.First(o => o.Block == null);
        Assert.Throws<InvalidOperationException>(() => sim.RegisterForCourt(open));
        Assert.Throws<InvalidOperationException>(() => sim.RegisterForCourt(open with { Hall = null }, true));
        Assert.Throws<InvalidOperationException>(() => sim.RegisterForCourt(open with { Rate = 0.01m }, true));
        Assert.Throws<InvalidOperationException>(() => sim.RegisterForCourt(open with { Hall = open.Hall! with { Grade = 4 } }, true));
        Assert.Null(career.Sport);
        var day = open.Slot.Day;
        int hours = sim.PersonalFreeHours(day);
        var booking = sim.RegisterForCourt(open, true);
        Assert.Equal(funds, world.PersonalBalance(Nikita));
        Assert.Equal(hours - open.Slot.Hours, sim.PersonalFreeHours(day));
        Assert.Equal(0, career.HallRecord(open.Slot.Class, day).Visits);
        Assert.All(sim.CourtCalendar(), o => Assert.NotNull(o.Block));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var baseline = File.ReadAllText(path);
            var loaded = store.Load(path);
            var continued = CampaignSimulator.ForLivePilot(loaded);
            Assert.Equal(booking, loaded.Career!.Sport!.Single());
            continued.WithdrawFromCourt(booking.Reservation);
            Assert.Equal(hours, continued.PersonalFreeHours(day));
            Assert.Equal(funds, loaded.PersonalBalance(Nikita));
            Assert.Equal(0, loaded.Career.HallRecord(open.Slot.Class, day).Visits);
            Assert.Throws<InvalidOperationException>(() => continued.RegisterForCourt(open,true));
            store.Save(loaded,path);
            Assert.Equal(CourtResult.Withdrawn,store.Load(path).Career!.Sport!.Single().Result);

            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root = JsonNode.Parse(baseline)!;
                Assert.Equal(254,root["FormatVersion"]!.GetValue<int>());
                change(root, root["PersonalCareer"]!["Sport"]![0]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((r,_) => r["FormatVersion"] = 253);
            Reject((_,s) => s["Hall"] = null);
            Reject((_,s) => s["Hall"]!["Badge"] = "B-10");
            Reject((_,s) => s["Hall"]!["ReturningOnly"] = true);
            Reject((_,s) => s["Hall"]!["Credit"] = 90);
            Reject((_,s) => s["Hall"]!["PriorVisits"] = 12);
            Assert.Equal(start, world.CurrentDate);
            career.Health = 15;
            sim.AdvanceTo(day);
            Assert.Equal(CourtResult.RestNeeded, career.Sport!.Single().Result);
            Assert.Equal(0, career.CourtHours(day));
            Assert.Equal(0, career.HallRecord(open.Slot.Class, day).Visits);
            Assert.DoesNotContain(world.Transactions,t => t.Category == "Personal: " + CourtSession.Payment);
        });
    }

    [Theory]
    [InlineData(18)]
    [InlineData(99)]
    [InlineData(2026)]
    public void Sports_hall_specialists_only_advance_their_own_discipline(int seed)
    {
        var world = CampaignFactory.CreateNewCampaign(seed);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var person = world.Characters[Nikita];
        var career = world.Career!;
        var skills = person.Skills.ToArray();
        var reputation = career.Reputation;
        var start = world.CurrentDate;
        var sports = new[] { CourtClass.Boxing, CourtClass.Wrestling, CourtClass.Judo };
        int advanced = 0, repeated = 0, full = 0, missing = 0;
        for (int i = 0; i < 26; i++)
        {
            var week = start.AddDays(i * 7);
            var offers = sim.CourtCalendar(hall:true).Where(o => o.Slot.Day < week.AddDays(7)).ToArray();
            full += offers.Count(o => o.Block == CourtBlock.Full);
            missing += offers.Count(o => o.Block == CourtBlock.Staff);
            var next = offers.Where(o => o.Block == null).OrderByDescending(o => o.Slot.ReturningOnly)
                .ThenByDescending(o => o.Hall!.RepeatCoach).FirstOrDefault();
            if (next != null)
            {
                var slot = next.Slot;
                var before = sports.ToDictionary(s => s, s => career.HallRecord(s, week));
                var held = sim.RegisterForCourt(next,true);
                sim.AdvanceTo(slot.Day);
                var result = career.Sport!.Single(s => s.Reservation == held.Reservation);
                Assert.Equal(CourtResult.Completed, result.Result);
                Assert.Equal(-next.Fee, world.Transactions.Single(t => t.Id == result.Charge).Amount);
                Assert.Equal(slot.Hours,career.CourtHours(slot.Day));
                var prior = before[slot.Class];
                var now = career.HallRecord(slot.Class,slot.Day);
                if (slot.ReturningOnly)
                {
                    Assert.True(prior.Visits >= 2);
                    advanced++;
                }
                if (result.Hall!.RepeatCoach)
                {
                    Assert.Equal(prior.LastCoach,slot.Instructor.Badge);
                    repeated++;
                }
                Assert.Equal(prior.Skill + slot.Instructor.Grade + (slot.ReturningOnly ? 2 : 0) +
                    (result.Hall.RepeatCoach ? 1 : 0), now.Skill);
                foreach (var other in sports.Where(s => s != slot.Class))
                    Assert.Equal(before[other],career.HallRecord(other,slot.Day));
            }
            sim.AdvanceTo(week.AddDays(5));
            sim.DoPersonalActivity(PersonalActionKind.Rest);
            sim.AdvanceTo(week.AddDays(7));
        }
        Assert.True(advanced > 0 && repeated > 0 && full > 0 && missing > 0,
            $"Advanced {advanced}, repeat {repeated}, full {full}, absent {missing}");
        Assert.All(sports, s => Assert.True(career.HallRecord(s,world.CurrentDate).Visits >= 2));
        Assert.Equal(0,career.Conditioning(person,world.CurrentDate).FootballSkill);
        Assert.Equal(0,career.CourtGrade(CourtClass.Coach,world.CurrentDate));
        Assert.Equal(skills,person.Skills.ToArray());
        Assert.Equal(reputation,career.Reputation);
        Assert.DoesNotContain(world.Organizations.Values,g => g.Members.ContainsKey(Nikita));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var resumed = store.Load(path);
            Assert.Equal(career.Sport,resumed.Career!.Sport);
            Assert.Equal(sim.CourtCalendar(hall:true),CampaignSimulator.ForLivePilot(resumed).CourtCalendar(hall:true));
            Assert.Equal(career.Sport!.Count, resumed.Transactions.Count(t => t.Category == "Personal: " + CourtSession.Payment));
        });
    }
}
