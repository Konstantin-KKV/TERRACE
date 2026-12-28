using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, StandSchool Goal) HostingClass()
    {
        var (world, owner, learner) = TournamentSide();
        var game = new CampaignSimulator(world);
        var day = world.CurrentDate.AddDays(5);
        var cup = game.ScheduleCommunityEvent(owner, CommunityEventKind.Tournament, CommunityEventScale.Local, day, null);
        game.AssignCrew(game.CrewOffers(cup.Id).Single(o => o.Job.Worker == Mikhail && o.Job.Task == CrewTask.Host));
        Assert.Empty(game.SchoolOffers(owner));
        game.AdvanceTo(day);
        var goal = game.SchoolOffers(owner).Single(x => x.Learner == learner);
        Assert.Equal(Mikhail, goal.Tutor);
        return (CivicSave(world), goal);
    }

    [Theory]
    [InlineData(30, true, true)]
    [InlineData(29, true, true)]
    [InlineData(30, false, true)]
    [InlineData(30, true, false)]
    public void Stand_school_two_shared_cups_open_an_actual_paid_booking(int gap, bool choose, bool same)
    {
        var (world, goal) = HostingClass();
        var owner = goal.Owner;
        var game = new CampaignSimulator(world);
        var day = world.CurrentDate.AddDays(gap);
        var cup = game.ScheduleCommunityEvent(owner, goal.Kind, CommunityEventScale.Local, day, null);
        if (same) game.AssignCrew(game.CrewOffers(cup.Id).Single(o => o.Job.Worker == goal.Tutor && o.Job.Task == goal.Task));
        if (gap == 30 && same && choose) SavePriorities(CivicSave(world), "begin");
        if (choose)
        {
            var signed = game.StartSchool(goal);
            Assert.Throws<InvalidOperationException>(() => game.StartSchool(goal));
            Assert.Null(signed.FollowUp(world, world.CurrentDate));
            if (same && gap == 30)
            {
                var visitor = CivicSave(world);
                CampaignSimulator.ForLivePilot(visitor).BeginPersonalCareer(Nikita);
                SavePriorities(CivicSave(visitor), "visitor");
            }
        }
        game.AdvanceTo(day.AddDays(-1));
        var loaded = CivicSave(world);
        if (same && choose) SavePriorities(loaded, gap == 30 ? "ready" : "early");
        var live = CampaignSimulator.ForLivePilot(loaded);
        live.AdvanceTo(day);
        Assert.Equal(CommunityEventResult.Completed, loaded.CommunityEvents.Single(e => e.Id == cup.Id).Outcome!.Result);
        var qualified = choose && same && gap >= StandSchool.Gap;
        Assert.Equal(qualified, loaded.SchoolAt(owner, day)?.FollowUp(loaded, day) != null);
        var date = day.AddDays(6);
        var choices = live.ProgrammeOffers(owner, goal.Kind, CommunityEventScale.Local, date)
            .Where(o => o.Order.Worker == goal.Learner).ToArray();
        Assert.Equal(qualified ? 1 : 0, choices.Length);
        Assert.DoesNotContain(CharacterSkill.Strategy, loaded.Characters[goal.Learner].Skills);
        if (!qualified) return;
        var before = loaded.Organizations[owner].Cash;
        var order = live.DelegateProgramme(Assert.Single(choices), false);
        var tomorrow = CivicSave(loaded);
        var next = new CampaignSimulator(tomorrow);
        next.AdvanceTo(day.AddDays(1));
        var receipt = tomorrow.LatestProgrammeOrder(owner)!.Answer!;
        Assert.Equal(BookingReply.Placed, receipt.Reply);
        Assert.Equal(before - 65, tomorrow.Organizations[owner].Cash);
        Assert.Equal(goal.Learner, order.Worker);
        Assert.Equal(date, tomorrow.CommunityEvents.Single(e => e.Id == receipt.Booking).EventDate);
        next.AdvanceTo(goal.Until());
        Assert.DoesNotContain(next.ProgrammeOffers(owner, goal.Kind, CommunityEventScale.Local, goal.Until().AddDays(6)),
            o => o.Order.Worker == goal.Learner);
        next.AdvanceTo(goal.Until().AddYears(5));
        var longSave = CivicSave(tomorrow);
        Assert.Null(longSave.SchoolAt(owner, longSave.CurrentDate));
        Assert.Equal(cup.Id, Assert.Single(longSave.StandSchools).FollowUp(longSave, longSave.CurrentDate)!.Meeting.Id);
    }

    [Fact]
    public void Stand_school_rejects_stale_request_backdated_and_false_receipts()
    {
        var (world, offer) = HostingClass();
        var game = new CampaignSimulator(world);
        Assert.Throws<InvalidOperationException>(() => game.StartSchool(offer with { Learner = offer.Tutor }));
        game.AdvanceTo(offer.Signed.AddDays(21));
        Assert.Throws<InvalidOperationException>(() => game.StartSchool(offer));
        var latest = game.SchoolOffers(offer.Owner).Single(s => s.Learner == offer.Learner);
        var filed = game.StartSchool(latest);
        Assert.False(game.IsHistoryVisibleTo(world.History.Single(e => e.Id == filed.Minute),
            world.Organizations.Keys.First(id => id != offer.Owner)));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:false);
            var original = File.ReadAllText(path);
            foreach (var change in new[] {"First","Tutor","Signed","Format","Remove","Duplicate"})
            {
                var json = JsonNode.Parse(original)!;
                var row = json["StandSchools"]![0]!;
                switch (change)
                {
                    case "First": row["First"] = row["Minute"]!.DeepClone(); break;
                    case "Tutor": row["Tutor"] = row["Learner"]!.DeepClone(); break;
                    case "Signed": row["Signed"] = "2026-07-28"; break;
                    case "Format": json["FormatVersion"] = 269; break;
                    case "Remove": json["StandSchools"] = null; break;
                    default: json["StandSchools"]!.AsArray().Add(row.DeepClone()); break;
                }
                File.WriteAllText(path, json.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
        });
    }
}
