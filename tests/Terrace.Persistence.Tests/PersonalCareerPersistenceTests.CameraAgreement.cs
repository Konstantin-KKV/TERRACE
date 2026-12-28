using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void CameraAgreement_a_second_order_under_one_decision_does_not_multiply_trust()
    {
        var (world,group,person)=NeutralStand();
        var sim=CampaignSimulator.ForLivePilot(world);
        CampaignPosition(world,person,65);
        sim.SetRelationship(new(person,Mikhail,9,10,true));
        var today=world.CurrentDate;
        var first=StoryTeam(world,sim,group);
        Assert.Contains(first.Team!.Jobs,j=>j.Worker==person && j.CameraOnly!=null);
        var second=today.AddDays(12);
        Assert.Null(sim.PreparedFor(group,CommunityEventKind.Culture,CommunityEventScale.Local,second,null));
        var copy=ReopenMotion(world);
        var game=CampaignSimulator.ForLivePilot(copy);
        game.AdvanceTo(first.EventDate);
        var quote=game.PreparedFor(group,CommunityEventKind.Culture,CommunityEventScale.Local,second,null);
        Assert.NotNull(quote);
        var next=game.BookPreparedMeeting(quote);
        Assert.All(next.Team!.Jobs,j=>Assert.Null(j.CameraOnly));
        game.AdvanceTo(second);
        var end=ReopenMotion(copy);
        Assert.Equal(2,end.CommunityEvents.Count(e=>e.Outcome?.Result==CommunityEventResult.Completed));
        Assert.Equal(11,end.Relationships.Single(t=>t.From==person && t.To==Mikhail).Trust);
    }

    [Theory]
    [InlineData(true,65,9,true)]
    [InlineData(false,65,9,false)]
    [InlineData(true,49,9,false)]
    [InlineData(true,65,20,false)]
    [InlineData(true,-65,9,false)]
    public void CameraAgreement_dissent_only_affects_authoring_when_public_serious_and_not_buffered(bool declared,int stance,int trust,bool refuses)
    {
        var (world,group,person)=NeutralStand();
        var sim=CampaignSimulator.ForLivePilot(world);
        CampaignPosition(world,person,stance,declared);
        sim.SetRelationship(new(person,Mikhail,trust,10,true));
        var day=world.CurrentDate.AddDays(4);
        var e=sim.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,day,null);
        var offers=sim.CrewOffers(e.Id).Where(j=>j.Job.Worker==person).ToArray();
        var image=offers.Single(j=>j.Job.Task==CrewTask.Artwork);
        var camera=offers.Single(j=>j.Job.Task==CrewTask.Camera);
        Assert.Equal(refuses?CrewBlock.DeclinedArtwork:(CrewBlock?)null,image.Block);
        Assert.Null(camera.Block);
        Assert.Equal(refuses,camera.Job.CameraOnly!=null);
        if(!declared) MotionSlot(world,"undisclosed");
        if(!refuses) return;
        MotionSlot(world,"different");
        var before=(world.History.Count,world.Transactions.Count,world.IdentifierSequence);
        Assert.Throws<InvalidOperationException>(()=>sim.AssignCrew(image with {Block=null}));
        Assert.Throws<InvalidOperationException>(()=>sim.AssignCrew(camera with {Job=camera.Job with { CameraOnly=null }}));
        Assert.Equal(before,(world.History.Count,world.Transactions.Count,world.IdentifierSequence));
        sim.AssignCrew(camera);
        var solo=ReopenMotion(world);
        var alone=CampaignSimulator.ForLivePilot(solo);
        alone.AdvanceTo(day);
        int Level(WorldState w)=>w.Relationships.Single(t=>t.From==person && t.To==Mikhail).Trust;
        Assert.Equal(trust,Level(solo));
        Assert.Equal(CommunityEventResult.Completed,solo.CommunityEvents.Single(m=>m.Id==e.Id).Outcome!.Result);
        sim.AssignCrew(sim.CrewOffers(e.Id).Single(o=>o.Job.Worker==Mikhail && o.Job.Task==CrewTask.Artwork));
        Assert.Equal(trust,Level(world));
        var paid=ReopenMotion(world);
        var game=CampaignSimulator.ForLivePilot(paid);
        game.AdvanceTo(day);
        var resumed=ReopenMotion(paid);
        Assert.Equal(trust+2,Level(resumed));
        Assert.Equal(stance,resumed.CharacterBeliefs.Single(v=>v.CharacterId==person && v.Dimension==BeliefDimension.PoliticalActivism).Value);
        Assert.True(resumed.CommunityEvents.Single(m=>m.Id==e.Id).Team!.Jobs[0].KeptByBoth(resumed.CommunityEvents.Single(m=>m.Id==e.Id)));
        var play=CampaignSimulator.ForLivePilot(resumed);
        play.AdvanceTo(day.AddDays(7));
        var next=play.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,day.AddDays(11),null);
        Assert.Null(play.CrewOffers(next.Id).Single(o=>o.Job.Worker==person && o.Job.Task==CrewTask.Artwork).Block);
        MotionSlot(resumed,"reunited");
        Console.WriteLine($"CAMERA only={Level(solo)} together={Level(resumed)} rule={resumed.Decision(group)!.SettledPosition}");
        JsonNode Job(JsonNode j)=>j["CommunityEvents"]![0]!["Team"]!["Jobs"]![0]!;
        foreach(Action<JsonNode> edit in new Action<JsonNode>[] {
            j=>j["FormatVersion"]=248,
            j=>Job(j)["CameraOnly"]=null,
            j=>Job(j)["CameraOnly"]!["Value"]=e.SchedulingHistoryId.Value,
            j=>Job(j)["Task"]=0
        }) Assert.Throws<InvalidDataException>(()=>ReopenMotion(world,edit,249));
    }
}
