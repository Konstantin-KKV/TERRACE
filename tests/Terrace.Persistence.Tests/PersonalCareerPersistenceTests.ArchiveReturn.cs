using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    // Use the ordinary veteran lesson, succession and two paid returns at the same ground.
    // These are synthetic test fixtures. The 50-year trial uses the unmodified pilot calendar.
    private static (WorldState World,CampaignSimulator Sim,ArchiveReturn Letter) PupilReturns()
    {
        var (world,learner) = VeteranVisit(true);
        var sim = new CampaignSimulator(world);
        sim.DoCareerChoice(CareerCommitmentKind.ShareHistory,StoryGroup,learner);
        var old = world.Fixtures.Single(f => f.Id == world.MatchdayPlans[0].FixtureId);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        sim.SetPersonalMode(false);
        sim.SetLeader(StoryGroup,learner);
        sim.SetRelationship(new(learner,StoryVeteran,32,28,true));
        for (int i = 0; i < 2; ++i)
        {
            var next = old with { Id = new FixtureId(world.NextDeterministicGuid()), Date = world.CurrentDate.AddDays(15), Result = null };
            world.Fixtures.Add(next);
            sim.ConfirmMatchdayPlan(StoryGroup,next.Id,MatchdayPlanCatalog.HomeBanner);
            sim.AdvanceTo(next.Date);
            sim.SetPersonalMode(true);
            sim.AdvanceTo(next.Date.AddDays(1));
            if (i == 0)
            {
                Assert.Null(sim.PendingArchiveReturn());
                sim.SetPersonalMode(false);
            }
        }
        var offer = sim.PendingArchiveReturn();
        Assert.NotNull(offer);
        return (world,sim,offer);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Archive_return_credits_a_real_pair_only_after_consent_and_keeps_the_private_note_out(bool sign)
    {
        var (world,sim,offer) = PupilReturns();
        var hours = sim.PersonalFreeHours(world.CurrentDate);
        var cash = world.Transactions.ToArray();
        var ties = world.Relationships.ToArray();
        var visits = world.PassportStamps.ToArray();
        var privateNote = "My private return";
        Assert.Null(sim.HistoryTextFor(offer.Entry(ArchiveReturn.Asked,offer.On).Id,StoryGroup));
        Assert.Throws<InvalidOperationException>(() => sim.AnswerArchiveReturn(offer,true," "));
        sim.AnswerArchiveReturn(offer,sign,privateNote);
        Assert.Throws<InvalidOperationException>(() => sim.AnswerArchiveReturn(offer,sign,privateNote));
        Assert.Null(sim.PendingArchiveReturn());
        Assert.Equal(hours - (sign ? 1 : 0),sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(sign ? 1 : 0,world.Career!.Keepsakes?.Count ?? 0);
        Assert.Equal(cash,world.Transactions);
        Assert.Equal(ties,world.Relationships);
        Assert.Equal(visits,world.PassportStamps);
        var receipt = Assert.Single(world.History,h => h.Type == (sign ? ArchiveReturn.Signed : ArchiveReturn.Passed));
        Assert.Equal(sign,sim.HistoryTextFor(receipt.Id,StoryGroup) != null);
        Assert.Null(sim.HistoryTextFor(receipt.Id,world.Organizations.Keys.First(id => id != StoryGroup)));
        Assert.DoesNotContain(world.History,h => h.Description.Contains(privateNote));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            Assert.Null(new CampaignSimulator(active).PendingArchiveReturn());
            var json = File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var node = JsonNode.Parse(json)!;
                var records = node["History"]!.AsArray();
                var asked = records.Single(h => h!["Type"]!.GetValue<string>() == ArchiveReturn.Asked)!;
                var reply = records.Single(h => h!["Type"]!.GetValue<string>() == receipt.Type)!;
                change(asked,reply);
                File.WriteAllText(path,node.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((ask,_) => ask["RestrictedTo"] = null);
            Reject((_,reply) => reply["RestrictedTo"] = null);
            Reject((_,reply) => reply["RelatedEntityIds"]![6] = offer.First.HistoryId.Value);
            Reject((ask,_) => ask["RelatedEntityIds"]![4] = offer.Lesson.Value);
        });
    }

    [Fact]
    public void Archive_return_rechecks_the_pupil_trust_presence_and_expiry()
    {
        var (world,sim,offer) = PupilReturns();
        sim.SetPersonalMode(false);
        Assert.Null(sim.PendingArchiveReturn());
        sim.SetPersonalMode(true);
        sim.SetRelationship(new(offer.Pupil,StoryVeteran,-1,30,true));
        Assert.Throws<InvalidOperationException>(() => sim.AnswerArchiveReturn(offer,true,"Not now"));
        sim.SetRelationship(new(offer.Pupil,StoryVeteran,20,30,true));
        Assert.Equal(offer,sim.PendingArchiveReturn());
        sim.AdvanceTo(offer.Until.AddDays(1));
        Assert.Null(sim.PendingArchiveReturn());
        Assert.Throws<InvalidOperationException>(() => sim.AnswerArchiveReturn(offer,false));
        Assert.DoesNotContain(world.History,h => h.Type is ArchiveReturn.Passed or ArchiveReturn.Signed);
    }

    [Fact]
    public void Archive_return_cannot_reuse_the_old_request_after_a_leadership_interruption()
    {
        var (_,sim,offer) = PupilReturns();
        sim.SetPersonalMode(false);
        sim.SetLeader(StoryGroup,StoryTraveller);
        sim.SetLeader(StoryGroup,offer.Pupil);
        sim.SetPersonalMode(true);
        Assert.Null(sim.PendingArchiveReturn());
        Assert.Throws<InvalidOperationException>(() => sim.AnswerArchiveReturn(offer,true,"Stale"));
    }

    [Fact]
    public void Archive_return_requires_an_actual_hour_but_declining_is_free()
    {
        var (world,sim,offer) = PupilReturns();
        foreach (var stamp in world.PassportStamps.Where(s => s.CharacterId == offer.Teacher && s.FixtureId != offer.Second.FixtureId))
            foreach (var kind in Enum.GetValues<PassportKeepsakeKind>())
                if (sim.PersonalFreeHours(world.CurrentDate) > 0) sim.FilePassportKeepsake(stamp.FixtureId,kind,"Busy");
        Assert.Equal(0,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Throws<InvalidOperationException>(() => sim.AnswerArchiveReturn(offer,true,"Busy"));
        sim.AnswerArchiveReturn(offer,false);
        Assert.DoesNotContain(world.History,h => h.Type == ArchiveReturn.Signed);
    }
}
