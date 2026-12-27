using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play,CityOuting Plan,IntroductionRequest Request) IntroductionStart()
    {
        var (world,sim,plan)=OpenTown();
        var group=world.SelectedOrganizationId!.Value;
        Assert.Empty(sim.IntroductionRequests());
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,plan.Crew[0]);
        Assert.Empty(sim.IntroductionRequests());
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        var request=sim.IntroductionRequests().Single(a=>a.Target==plan.Crew[1]);
        Assert.Equal(plan.Crew[0],request.Source);
        return (world,sim,plan,request);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Introduction_asks_a_real_contact_without_fabricating_a_meeting_and_checks_the_eventual_roll(bool present)
    {
        var (world,sim,plan,request)=IntroductionStart();
        if(!present)
            world.Characters[request.Target]=world.Characters[request.Target] with {Locality="Kalinovka"};
        if(Environment.GetEnvironmentVariable("TERRACE_QA_INTRO_OUT") is {Length:>0} directory)
        {
            Assert.True(Path.IsPathFullyQualified(directory) && Directory.Exists(directory));
            var slot=Path.Combine(directory,(present?"present":"absent")+".json.gz");
            Assert.False(File.Exists(slot));
            new JsonCampaignStore().Save(world,slot,compress:true);
        }
        var original=CoastsLoad(world);
        var control=CampaignSimulator.ForLivePilot(original);
        var day=world.CurrentDate;
        var hours=sim.PersonalFreeHours(day);
        var history=world.History.Count;
        Assert.Null(sim.ReadContactBook(Nikita,request.Target));
        var ties=world.Relationships.ToArray();
        Assert.Throws<InvalidOperationException>(()=>sim.AskForIntroduction(request with {Source=Nikita}));
        Assert.Equal(history,world.History.Count);
        var call=sim.AskForIntroduction(request);
        Assert.Equal(hours-1,sim.PersonalFreeHours(day));
        Assert.Equal(ties,world.Relationships);
        Assert.Null(sim.ReadContactBook(Nikita,request.Target));
        Assert.True(call.Lead!.Expected);
        Assert.Null(call.Lead.Basis);
        Assert.Null(call.Lead.Attended(world,request.Notice.Value));
        Assert.Null(sim.PersonalCommitmentText(call.RecordId,request.Target));
        Assert.Throws<InvalidOperationException>(()=>sim.AskForIntroduction(request));
        Assert.Empty(sim.IntroductionRequests());
        var copy=CoastsLoad(world);
        var play=CampaignSimulator.ForLivePilot(copy);
        var when=plan.Due.AddDays(1);
        control.AdvanceTo(when);
        play.AdvanceTo(when);
        Assert.Equal(control.NeighbourhoodBulletin()!.Present,play.NeighbourhoodBulletin()!.Present);
        Assert.Equal(original.Relationships.ToArray(),copy.Relationships.ToArray());
        var saved=copy.Career!.Commitments.Last();
        Assert.Equal(call,saved);
        Assert.Equal(present,saved.Lead!.Attended(copy,request.Notice.Value));
        Assert.Empty(play.IntroductionRequests());
        var board=play.NeighbourhoodBulletin()!;
        Assert.Equal(present,board.Contact==request.Target);
        Assert.Null(play.ReadContactBook(Nikita,request.Target));
        if(present)
        {
            var free=play.PersonalFreeHours(when);
            play.MeetCityContributor(board);
            Assert.Equal(free-2,play.PersonalFreeHours(when));
            Assert.Equal(1,play.ReadContactBook(Nikita,request.Target)!.Familiarity);
            Assert.Throws<InvalidOperationException>(()=>play.MeetCityContributor(board));
        }
        play.AdvanceTo(when.AddMonths(1));
        Assert.Equal(present,saved.Lead.Attended(CoastsLoad(copy),request.Notice.Value));
    }

    [Fact]
    public void Introduction_rejects_stale_requests_and_edited_source_target_expectation_or_scope()
    {
        var (world,sim,_,request)=IntroductionStart();
        var copy=CoastsLoad(world);
        var resumed=CampaignSimulator.ForLivePilot(copy);
        resumed.AdvanceTo(copy.CurrentDate.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>resumed.AskForIntroduction(request));
        sim.AskForIntroduction(request);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> edit)
            {
                var root=JsonNode.Parse(original)!;
                var entry=root["PersonalCareer"]!["Commitments"]!.AsArray().Last()!;
                edit(root,entry);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((root,_)=>root["FormatVersion"]=209);
            Reject((_,entry)=>entry["Lead"]=null);
            Reject((_,entry)=>entry["Lead"]!["Expected"]=false);
            Reject((_,entry)=>entry["Lead"]!["Prior"]=entry["RecordId"]!.DeepClone());
            Reject((_,entry)=>entry["Lead"]!["Target"]=entry["Counterpart"]!.DeepClone());
            Reject((root,_)=>root["History"]!.AsArray().Last()!["RestrictedTo"]=null);
        });
    }
}
