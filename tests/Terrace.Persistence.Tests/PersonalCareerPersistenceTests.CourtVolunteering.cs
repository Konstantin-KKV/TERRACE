using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static CourtOffer ShiftOn(CampaignSimulator sim, int july, CharacterId? lead = null)
    {
        var day = new DateOnly(2026, 7, july);
        return sim.CourtCalendar(true,day,lead).Single(o => o.Slot.Day == day);
    }

    [Fact]
    public void Volunteer_host_can_qualify_from_workshop_experience_and_choose_only_opted_in_adults()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var career = world.Career!;
        Assert.Equal(CourtBlock.HostExperience,ShiftOn(sim,7).Block);
        Assert.Equal(CourtBlock.CoachExperience,ShiftOn(sim,9).Block);
        Assert.Throws<InvalidOperationException>(() => sim.RegisterForCourt(ShiftOn(sim,7) with { Block = null }));
        sim.DoPersonalActivity(PersonalActionKind.Volunteer);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        var host = ShiftOn(sim,7);
        Assert.Null(host.Block);
        Assert.Equal(2,host.Shift!.Volunteers.People().Count());
        var willing = sim.CourtCandidates(host.Slot.Day);
        Assert.DoesNotContain(Nikita,willing);
        var alternate = ShiftOn(sim,7,willing[^1]);
        Assert.NotEqual(host.Shift,alternate.Shift);
        Assert.Equal(willing[^1],alternate.Shift!.Volunteers.First);
        Assert.Equal(CourtBlock.Volunteers,ShiftOn(sim,7,Nikita).Block);
        Assert.Equal(CourtBlock.CoachExperience,ShiftOn(sim,9).Block);
        Assert.Throws<InvalidOperationException>(() => sim.RegisterForCourt(host with
            { Shift = new CourtShift(1,new CourtRoster(Nikita, willing[^1])) }));
        var funds = world.PersonalBalance(Nikita);
        int hours = sim.PersonalFreeHours(alternate.Slot.Day);
        var registered = sim.RegisterForCourt(alternate);
        Assert.Equal(funds,world.PersonalBalance(Nikita));
        Assert.Equal(hours-3,sim.PersonalFreeHours(registered.Day));
        Assert.Throws<InvalidOperationException>(() => sim.RegisterForCourt(host));
        Assert.Equal(0,career.CourtShifts(CourtClass.Organize,registered.Day));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var active = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(active);
            resumed.SetPersonalMode(false);
            resumed.AdvanceTo(registered.Day);
            var done = Assert.Single(active.Career!.Sport!);
            Assert.Equal(registered.Shift,done.Shift);
            Assert.Equal(CourtResult.Completed,done.Result);
            Assert.Equal(-6m,active.Transactions.Single(t => t.Id == done.Charge).Amount);
            Assert.Equal(1,active.Career.CourtShifts(CourtClass.Organize,registered.Day));
            Assert.Equal(0,active.Career.Conditioning(active.Characters[Nikita],registered.Day).FootballSkill);
            Assert.DoesNotContain(active.Organizations.Values,g => g.Members.ContainsKey(Nikita));
            Assert.Empty(resumed.PersonalHistory(willing[^1]));
            store.Save(active,path);
            Assert.Equal(done,Assert.Single(store.Load(path).Career!.Sport!));
            var json = File.ReadAllText(path);
            void Reject(Action<JsonNode> edit)
            {
                var root = JsonNode.Parse(json)!;
                edit(root["PersonalCareer"]!["Sport"]![0]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject(row => row["Shift"] = null);
            Reject(row => row["Shift"]!["Volunteers"] = null);
            Reject(row => row["Shift"]!["Volunteers"]!["First"]!["Value"] = Nikita.Value);
            Reject(row => row["Shift"]!["Grade"] = 2);
            Reject(row => row["Shift"]!["Volunteers"]!["Second"] = null);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Volunteer_host_cancellation_and_changed_consent_release_time_without_credit(bool withdraw)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.RegisterForCourt(sim.CourtCalendar()[0]);
        var entry = sim.RegisterForCourt(ShiftOn(sim,7));
        if (withdraw)
        {
            sim.WithdrawFromCourt(entry.Reservation);
            Assert.Throws<InvalidOperationException>(() => sim.WithdrawFromCourt(entry.Reservation));
            Assert.Throws<InvalidOperationException>(() => sim.RegisterForCourt(ShiftOn(sim,7)));
        }
        else
        {
            var guest = entry.Shift!.Volunteers.First;
            world.Characters[guest] = world.Characters[guest] with { Locality = "Kalinovka" };
        }
        sim.AdvanceTo(entry.Day);
        var done = world.Career!.Sport![^1];
        Assert.Equal(withdraw ? CourtResult.Withdrawn : CourtResult.ParticipantUnavailable,done.Result);
        Assert.Equal(0,done.ReservedHours());
        Assert.Null(done.Charge);
        Assert.Equal(0,world.Career.CourtShifts(CourtClass.Organize,entry.Day));
        Assert.Empty(world.Career.CourtAlumni(entry.Day.AddDays(1)));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            Assert.Equal(done,store.Load(path).Career!.Sport![^1]);
        });
    }

    [Fact]
    public void Assistant_coach_progress_needs_real_football_classes_and_does_not_transfer_to_authority()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var career = world.Career!;
        var start = world.CurrentDate;
        sim.RegisterForCourt(sim.CourtCalendar()[0]);
        Assert.Equal(CourtBlock.CoachExperience,ShiftOn(sim,9).Block);
        sim.RegisterForCourt(sim.CourtCalendar().Single(o => o.Slot.Day == start.AddDays(7)));
        sim.AdvanceTo(start.AddDays(7));
        Assert.Equal(CourtBlock.Fatigue,ShiftOn(sim,9).Block);
        var skill = career.Conditioning(world.Characters[Nikita],world.CurrentDate).FootballSkill;
        var reputation = career.Reputation;
        foreach (var day in new[] {16,23,30})
        {
            var shift = ShiftOn(sim,day);
            Assert.Null(shift.Block);
            var grade = day == 30 ? 2 : 1;
            Assert.Equal(grade,shift.Shift!.Grade);
            Assert.Equal(grade,shift.Shift.Volunteers.People().Count());
            sim.RegisterForCourt(shift);
            sim.AdvanceTo(shift.Slot.Day);
            Assert.Equal(CourtResult.Completed,career.Sport![^1].Result);
            Assert.Equal(-3m,world.Transactions.Single(t => t.Id == career.Sport[^1].Charge).Amount);
            sim.AdvanceTo(world.CurrentDate.AddDays(1));
        }
        Assert.Equal(3,career.CourtShifts(CourtClass.Coach,world.CurrentDate));
        Assert.Equal(0,career.CourtShifts(CourtClass.Organize,world.CurrentDate));
        Assert.Equal(1,career.CourtGrade(CourtClass.Organize,world.CurrentDate));
        Assert.Equal(skill,career.Conditioning(world.Characters[Nikita],world.CurrentDate).FootballSkill);
        Assert.Equal(reputation,career.Reputation);
        Assert.DoesNotContain(world.Organizations.Values,g => g.Members.ContainsKey(Nikita));
        var cup = sim.CourtCalendar().Single(o => o.Slot.Class == CourtClass.CupSemi);
        var confirmed = career.CourtAlumni(cup.Slot.Day).First(id => CupPartners.Available(world.Characters[id],cup.Slot.Day));
        Assert.Equal(confirmed,cup.Partners!.First);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var loaded = store.Load(path);
            Assert.Equal(career.Sport,loaded.Career!.Sport);
            Assert.Equal(2,loaded.Career.CourtGrade(CourtClass.Coach,loaded.CurrentDate));
        });
    }
}
