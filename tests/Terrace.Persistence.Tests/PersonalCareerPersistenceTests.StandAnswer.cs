using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState StandEveningWithPlayer(int index)
    {
        var c = Charter(301);
        var world = CircuitStarts.CreateCountry(CircuitStarts.Belarus, 99, c.Group);
        var game = CampaignSimulator.ForLivePilot(world);
        var day = game.NextStandEvening(c.Group)!.Date;
        game.ScheduleCommunityEvent(c.Group, CommunityEventKind.Culture, CommunityEventScale.Local, day, null);
        game.BeginPersonalCareer(c.Founder(index));
        game.AdvanceTo(day.AddDays(1));
        return CoastsLoad(world);
    }

    [Theory]
    [InlineData(0, StandOpinion.Reopen, 3, 0, StandPosition.Recovering)]
    [InlineData(1, StandOpinion.Wait, 2, 2, StandPosition.Boycotting)]
    [InlineData(2, StandOpinion.Abstain, 1, 1, StandPosition.Boycotting)]
    [InlineData(2, StandOpinion.Wait, 1, 2, StandPosition.Boycotting)]
    public void StandAnswer_replaces_only_the_signed_voice_for_this_meeting(int index, StandOpinion answer,
        int willing, int against, StandPosition position)
    {
        var world = StandEveningWithPlayer(index);
        var game = CampaignSimulator.ForLivePilot(world);
        var c = Charter(301);
        var actor = c.Founder(index);
        var question = Assert.Single(game.StandQuestions());
        Assert.Equal(actor, question.Member);
        var deadline = Assert.Single(game.DecisionJournal(), d => d.Topic == DecisionTopic.StandResponse);
        Assert.Equal(DecisionPriority.Opportunity, deadline.Priority);
        Assert.Equal(question.Evening.AddDays(13), deadline.Due);
        Assert.Equal(c.Group, deadline.Group);
        var controls = CoastsLoad(world);
        var original = CampaignSimulator.ForLivePilot(controls);
        original.SetPersonalMode(false);
        original.AdvanceTo(question.Closes.AddDays(1));
        var regular = original.ReviewStand(c.Group, StandMotion.Volunteers);
        Assert.Equal((2, 1, StandPosition.Recovering), (regular.For, regular.Against, regular.Result));
        Assert.Null(regular.Reply);
        var cash = world.Organizations[c.Group].Cash;
        var privateFunds = world.PersonalBalance(actor);
        var history = world.History.Count;
        var mark = world.Career!.PersonalMark(SymbolContext.Notebook, world.CurrentDate);
        if (index == 1) SavePriorities(world, "answer");
        var note = game.FileStandBallot(question, answer);
        var record = note.Evidence();
        Assert.Equal(history + 1, world.History.Count);
        Assert.Equal(c.Group, Assert.Single(record.RestrictedTo!));
        Assert.Equal(record.Id, game.PersonalHistory(actor).First().Id);
        Assert.Empty(game.PersonalHistory(c.Founder(3)));
        Assert.DoesNotContain(game.DecisionJournal(), d => d.Topic == DecisionTopic.StandResponse);
        Assert.Throws<InvalidOperationException>(() => game.FileStandBallot(question, StandOpinion.Wait));
        Assert.Equal(cash, world.Organizations[c.Group].Cash);
        Assert.Equal(privateFunds, world.PersonalBalance(actor));
        Assert.Equal(mark, world.Career.PersonalMark(SymbolContext.Notebook, world.CurrentDate));
        Assert.Equal(StandPosition.Boycotting, world.Compact(c.Group)!.Result);
        world = CoastsLoad(world);
        game = CampaignSimulator.ForLivePilot(world);
        Assert.Equal(note, Assert.Single(game.StandQuestions()).Filed);
        game.SetPersonalMode(false);
        game.AdvanceTo(question.Closes.AddDays(1));
        Assert.Empty(game.StandQuestions());
        if (index == 1) SavePriorities(world, "count");
        var tally = game.ReviewStand(c.Group, StandMotion.Volunteers);
        Assert.Equal((willing, against, position), (tally.For, tally.Against, tally.Result));
        Assert.Equal(record.Id, tally.Reply);
        Assert.Contains(record.Id.Value, tally.Evidence().RelatedEntityIds);
        var after = CoastsLoad(world);
        Assert.Equal(tally, after.Compact(c.Group));
        Assert.True(after.CollectivePaused(c.Group));
        if (index == 1)
        {
            var next = CompactVote(after, StandMotion.Volunteers);
            Assert.Null(next.Compact(c.Group)!.Reply);
            Assert.Equal(StandPosition.Recovering, next.Compact(c.Group)!.Result);
        }
    }

    [Fact]
    public void StandAnswer_rechecks_the_person_meeting_and_window_and_stays_out_of_the_group_controls()
    {
        var world = StandEveningWithPlayer(1);
        var sim = CampaignSimulator.ForLivePilot(world);
        var question = Assert.Single(sim.StandQuestions());
        sim.SetPersonalMode(false);
        Assert.Empty(sim.StandQuestions());
        Assert.Throws<InvalidOperationException>(() => sim.FileStandBallot(question, StandOpinion.Reopen));
        sim.SetPersonalMode(true);
        foreach (var fake in new[] {question with { Member = Charter(301).Founder(0) },
            question with { Meeting = default }, question with { Group = Charter(302).Group }})
            Assert.Throws<InvalidOperationException>(() => sim.FileStandBallot(fake, StandOpinion.Reopen));
        sim.AdvanceTo(question.Closes);
        Assert.Throws<InvalidOperationException>(() => sim.FileStandBallot(question, StandOpinion.Reopen));
        var lastDay = Assert.Single(sim.StandQuestions());
        Assert.Throws<InvalidOperationException>(() => sim.FileStandBallot(lastDay, (StandOpinion)99));
        sim.AdvanceTo(question.Closes.AddDays(1));
        Assert.Throws<InvalidOperationException>(() => sim.FileStandBallot(lastDay, StandOpinion.Wait));
        Assert.Null(world.Career!.StandBallots);
        Assert.Empty(sim.StandQuestions());
    }

    [Fact]
    public void StandAnswer_has_a_consequence_at_the_autonomous_hearing_without_switching_to_group_mode()
    {
        var world = StandEveningWithPlayer(1);
        var original = CoastsLoad(world);
        var sim = CampaignSimulator.ForLivePilot(world);
        var q = Assert.Single(sim.StandQuestions());
        var reply = sim.FileStandBallot(q, StandOpinion.Wait);
        var hearing = q.Evening.AddDays(21);
        while (hearing.DayOfWeek != DayOfWeek.Wednesday) hearing = hearing.AddDays(1);
        world = CoastsLoad(world);
        foreach (var run in new[] { world, original })
        {
            CampaignSimulator.ForLivePilot(run).AdvanceTo(hearing);
            var position = CoastsLoad(run);
            Assert.True(position.Career!.IsPersonalMode);
            var minute = position.Compact(q.Group)!;
            Assert.Equal(hearing, minute.On);
            Assert.Equal(q.Meeting, minute.Source);
            Assert.Equal(StandMotion.Volunteers, minute.Motion);
            Assert.Equal(2, minute.For);
            if (run == world)
            {
                Assert.Equal(reply.Evidence().Id, minute.Reply);
                Assert.Equal(2, minute.Against);
                Assert.Equal(StandPosition.Boycotting, minute.Result);
            }
            else
            {
                Assert.Null(minute.Reply);
                Assert.Equal(1, minute.Against);
                Assert.Equal(StandPosition.Recovering, minute.Result);
            }
        }
        Assert.Equal(original.PersonalBalance(q.Member), world.PersonalBalance(q.Member));
        Assert.Equal(original.Organizations[q.Group].Cash, world.Organizations[q.Group].Cash);
    }

    [Fact]
    public void StandAnswer_requires_both_the_original_note_and_its_dated_tally()
    {
        var world = StandEveningWithPlayer(1);
        var sim = CampaignSimulator.ForLivePilot(world);
        var q = Assert.Single(sim.StandQuestions());
        sim.FileStandBallot(q, StandOpinion.Wait);
        sim.SetPersonalMode(false);
        sim.AdvanceTo(q.Closes.AddDays(1));
        sim.ReviewStand(q.Group, StandMotion.Volunteers);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var contents = File.ReadAllText(path);
            JsonNode Reply(JsonObject j) => j["PersonalCareer"]!["StandBallots"]![0]!;
            foreach (var change in new Action<JsonObject>[]
            {
                j => j["FormatVersion"] = 318,
                j => j["PersonalCareer"]!.AsObject().Remove("StandBallots"),
                j => Reply(j)["Answer"] = 0,
                j => Reply(j).AsObject().Remove("Answer"),
                j => Reply(j)["Signed"] = "2026-07-17",
                j => Reply(j)["Member"] = null,
                j => j["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==StandBallot.Record)!["RestrictedTo"] = null,
                j => j["StandMinutes"]!.AsArray().Last()!["Reply"] = null,
                j => j["StandMinutes"]!.AsArray().Last()!["Against"] = 1,
                j => j["PersonalCareer"]!["StandBallots"]!.AsArray().Add(Reply(j).DeepClone())
            })
            {
                var j = JsonNode.Parse(contents)!.AsObject();
                Assert.Equal(319, j["FormatVersion"]!.GetValue<int>());
                change(j);
                File.WriteAllText(path, j.ToJsonString());
                var failure = Record.Exception(() => store.Load(path));
                Assert.True(failure is InvalidDataException or System.Text.Json.JsonException);
            }
        });
    }
}
