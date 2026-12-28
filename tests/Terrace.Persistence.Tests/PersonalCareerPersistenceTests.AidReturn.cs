using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, OrganizationId Group, CharacterId Sofia, CommunityEvent Drive) AidAfterVote(int seed,bool split)
    {
        var (world,group,sofia)=TwoCrews(seed,true);
        var sim=CampaignSimulator.ForLivePilot(world);
        var evening=world.CommunityEvents.Single(e=>e.OrganizationId==group && e.Outcome==null);
        var motion=sim.DecideRecording(sim.PreviewRecording(evening.Id,split)!);
        Assert.Equal(split ? RecordingResult.Declined : RecordingResult.Carried,motion.Result());
        sim.AdvanceTo(evening.EventDate);
        var date=world.CurrentDate.AddDays(7);
        var drive=sim.ScheduleCommunityEvent(group,CommunityEventKind.Charity,CommunityEventScale.Local,date,null);
        return (ReopenMotion(world),group,sofia,drive);
    }

    [Theory]
    [InlineData(18,true,true)]
    [InlineData(18,false,true)]
    [InlineData(99,true,true)]
    [InlineData(99,false,true)]
    [InlineData(2026,true,false)]
    [InlineData(2026,false,false)]
    public void AidReturn_compromise_changes_willingness_only_shared_delivery_changes_trust(int seed,bool split,bool together)
    {
        var (w,group,sofia,drive)=AidAfterVote(seed,split);
        var sim=CampaignSimulator.ForLivePilot(w);
        static int Trust(WorldState state,CharacterId who)=>state.Relationships.Single(t=>t.From==who && t.To==Mikhail).Trust;
        CrewOffer Offer(CharacterId person,CrewTask role)=>sim.CrewOffers(drive.Id).Single(o=>o.Job.Worker==person && o.Job.Task==role);
        Assert.Equal(30,Trust(w,Nikita));
        Assert.Equal(split ? CrewBlock.DeclinedDispatch : (CrewBlock?)null,Offer(Nikita,CrewTask.Dispatch).Block);
        Assert.Equal(split ? CrewBlock.DeclinedDispatch : (CrewBlock?)null,Offer(sofia,CrewTask.Dispatch).Block);
        Assert.Null(Offer(Mikhail,CrewTask.Dispatch).Block);
        if(split) Assert.Throws<InvalidOperationException>(()=>sim.AssignCrew(Offer(Nikita,CrewTask.Dispatch) with {Block=null}));
        if(seed==99) MotionSlot(w,split ? "split" : "agreed");
        var cash=w.Organizations[group].Cash;
        var worker=sim.AssignCrew(Offer(Nikita,split ? CrewTask.Table : CrewTask.Dispatch));
        var request=Assert.IsType<AidReturn>(worker.FollowUp);
        Assert.Equal(split,request.Split);
        if(together) sim.AssignCrew(Offer(Mikhail,split ? CrewTask.Dispatch : CrewTask.Table));
        Assert.Equal(cash-(together ? 9m : worker.Cost()),w.Organizations[group].Cash);
        var saved=ReopenMotion(w);
        Assert.Equal(30,Trust(saved,Nikita));
        var live=CampaignSimulator.ForLivePilot(saved);
        live.AdvanceTo(drive.EventDate);
        var loaded=ReopenMotion(saved);
        var done=loaded.CommunityEvents.Single(m=>m.Id==drive.Id);
        Assert.Equal(CommunityEventResult.Completed,done.Outcome!.Result);
        Assert.Equal(together,request.WorkedTogether(done,Nikita));
        Assert.Equal(together ? split ? 31 : 32 : 30,Trust(loaded,Nikita));
        Assert.Equal(30,Trust(loaded,sofia));
        var more=CampaignSimulator.ForLivePilot(loaded);
        var next=more.ScheduleCommunityEvent(group,CommunityEventKind.Charity,CommunityEventScale.Local,drive.EventDate.AddDays(8),null);
        var offer=more.CrewOffers(next.Id).Single(o=>o.Job.Worker==Nikita && o.Job.Task==CrewTask.Dispatch);
        Assert.Null(offer.Block);
        Assert.Null(offer.Job.FollowUp);
        Assert.Equal(split ? CrewBlock.DeclinedDispatch : (CrewBlock?)null,
            more.CrewOffers(next.Id).Single(o=>o.Job.Worker==sofia && o.Job.Task==CrewTask.Dispatch).Block);
        more.AssignCrew(offer);
        more.AssignCrew(more.CrewOffers(next.Id).Single(o=>o.Job.Worker==Mikhail && o.Job.Task==CrewTask.Table));
        more.AdvanceTo(next.EventDate);
        Assert.Equal(Trust(saved,Nikita),Trust(loaded,Nikita));
        if(seed==99)
        {
            more.AdvanceTo(next.EventDate.AddYears(5));
            Assert.Equal(request,ReopenMotion(loaded).CommunityEvents.Single(e=>e.Id==drive.Id).Team!.Jobs[0].FollowUp);
        }
    }

    [Fact]
    public void AidReturn_expires_on_the_due_date_and_cannot_rewrite_the_ballot()
    {
        var (w,group,_,drive)=AidAfterVote(99,true);
        var sim=CampaignSimulator.ForLivePilot(w);
        Assert.NotNull(AidReturn.From(w,group,Mikhail,Nikita,w.CurrentDate,w.CurrentDate.AddDays(56)));
        Assert.Null(AidReturn.From(w,group,Mikhail,Nikita,w.CurrentDate,w.CurrentDate.AddDays(57)));
        Assert.Null(AidReturn.From(w,group,Mikhail,Nikita,w.CurrentDate.AddDays(-1),drive.EventDate));
        sim.AssignCrew(sim.CrewOffers(drive.Id).Single(o=>o.Job.Worker==Nikita && o.Job.Task==CrewTask.Table));
        JsonNode Job(JsonNode j)=>j["CommunityEvents"]!.AsArray().Single(m=>m!["Id"]!.GetValue<Guid>()==drive.Id.Value)!["Team"]!["Jobs"]![0]!;
        foreach(Action<JsonNode> edit in new Action<JsonNode>[] {
            j=>j["FormatVersion"]=282,
            j=>Job(j)["FollowUp"]!["Ballot"]!["Value"]=drive.SchedulingHistoryId.Value,
            j=>Job(j)["FollowUp"]!["Split"]=false,
            j=>Job(j)["FollowUp"]=null
        }) Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,edit,283));
    }
}
