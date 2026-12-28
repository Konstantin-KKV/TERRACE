using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,OrganizationId Group,CommunityEventId Night) ReadingTable(ReadingSubject topic,int seed=99)
    {
        if(topic==ReadingSubject.Food)
        {
            var (crew,owner,_)=TwoCrews(seed,true);
            return (crew,owner,crew.CommunityEvents.Single(e=>e.OrganizationId==owner && e.Outcome==null).Id);
        }
        var world=CampaignFactory.CreateNewCampaign(seed);
        var group=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        if(topic is ReadingSubject.Sport or ReadingSubject.Stewardship)
        {
            sim.RecruitMember(group,Nikita);
            sim.RecruitMember(group,new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000006")));
        }
        var other=world.Organizations[group].Members.Keys.First(k=>k!=Mikhail && k!=Nikita);
        void Hold(CommunityEventKind kind,int gap,bool work)
        {
            var day=world.CurrentDate.AddDays(gap);
            var e=sim.ScheduleCommunityEvent(group,kind,CommunityEventScale.Local,day,null);
            if(work) foreach(var (worker,task) in new[]{other,Mikhail}.Zip(CrewJob.Roles(kind)))
                sim.AssignCrew(sim.CrewOffers(e.Id).Single(o=>o.Job.Worker==worker && o.Job.Task==task));
            sim.AdvanceTo(day);
            Assert.Equal(CommunityEventResult.Completed,world.CommunityEvents.Single(m=>m.Id==e.Id).Outcome!.Result);
        }
        var kind=topic==ReadingSubject.Sport ? CommunityEventKind.Tournament : CommunityEventKind.Culture;
        Hold(kind,5,topic is ReadingSubject.Art or ReadingSubject.Stewardship);
        Assert.Empty(GroupReading.Options(world,group,world.CurrentDate,world.Organizations[group].Members.Keys));
        Hold(topic==ReadingSubject.Stewardship ? CommunityEventKind.Charity : kind,8,
            topic is ReadingSubject.Art or ReadingSubject.Stewardship);
        var night=sim.ScheduleCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,world.CurrentDate.AddDays(7),null);
        foreach(var (worker,task) in new[]{other,Mikhail}.Zip(CrewJob.Roles(CommunityEventKind.Culture)))
            sim.AssignCrew(sim.CrewOffers(night.Id).Single(o=>o.Job.Worker==worker && o.Job.Task==task));
        return (ReopenMotion(world),group,night.Id);
    }

    [Theory]
    [InlineData(ReadingSubject.Food)]
    [InlineData(ReadingSubject.Heritage)]
    [InlineData(ReadingSubject.Art)]
    [InlineData(ReadingSubject.Stewardship)]
    [InlineData(ReadingSubject.Sport)]
    public void GroupReading_distinct_sources_enable_one_paid_reading_with_a_willing_witness(ReadingSubject topic)
    {
        var (w,owner,night)=ReadingTable(topic);
        var sim=CampaignSimulator.ForLivePilot(w);
        var single=sim.PreviewRecording(night,false)!;
        var choices=sim.ReadingChoices(single);
        var piece=choices.First(q=>q.Subject==topic);
        if(topic is ReadingSubject.Heritage or ReadingSubject.Art)
            Assert.Equal(2,w.Organizations[owner].Members.Count);
        if(topic==ReadingSubject.Heritage) Assert.DoesNotContain(choices,c=>c.Subject==ReadingSubject.Art);
        if(topic==ReadingSubject.Sport) Assert.All(choices,c=>Assert.Equal(ReadingSubject.Sport,c.Subject));
        Assert.Null(sim.PreviewRecording(night,true,piece));
        Assert.Null(sim.PreviewRecording(night,false,piece with {Earlier=piece.Later}));
        Assert.Equal(8,single.Motion.Cost());
        Assert.Equal(15,sim.PreviewRecording(night,true)!.Motion.Cost());
        var proposal=sim.PreviewRecording(night,false,piece)!;
        var control=ReopenMotion(w);
        var ordinary=CampaignSimulator.ForLivePilot(control);
        var day=w.CommunityEvents.Single(e=>e.Id==night).EventDate;
        MotionSlot(w,"reading-"+topic);
        var ordinaryVote=ordinary.DecideRecording(single);
        bool changed=topic is ReadingSubject.Sport or ReadingSubject.Stewardship;
        if(changed)
        {
            Assert.Equal(RecordingResult.Declined,ordinaryVote.Result());
            Assert.Equal(2,ordinaryVote.Yes());
            Assert.Equal(4,proposal.Motion.Yes());
        }
        ordinary.AdvanceTo(day);
        var baseline=control.CommunityEvents.Single(e=>e.Id==night).Outcome!.Impact;
        var prior=w.Organizations[owner].Cash;
        var receipt=sim.DecideRecording(proposal);
        Assert.Equal(RecordingResult.Carried,receipt.Result());
        Assert.Equal(11,receipt.Cost());
        Assert.Equal(prior-11,w.Organizations[owner].Cash);
        Assert.Throws<InvalidOperationException>(()=>sim.DecideRecording(proposal));
        var saved=ReopenMotion(w);
        var live=CampaignSimulator.ForLivePilot(saved);
        live.AdvanceTo(day);
        var done=saved.CommunityEvents.Single(e=>e.Id==night);
        Assert.Equal(baseline+(changed ? 2 : 1),done.Outcome!.Impact);
        Assert.True(receipt.ReadAloud(done.Team!,done.Outcome.Participants));
        Assert.Equal(1,receipt.Delivered(done.Team!,done.Outcome.Participants));
        Assert.Equal(piece,ReopenMotion(saved).CommunityEvents.Single(e=>e.Id==night).Team!.Recording!.Reading);
        var next=StoryTeam(saved,live,owner);
        Assert.DoesNotContain(live.ReadingChoices(live.PreviewRecording(next.Id,false)!),c=>c.Later==piece.Later);
        live.AdvanceTo(day.AddYears(5));
        Assert.DoesNotContain(GroupReading.Options(saved,owner,saved.CurrentDate,[piece.Witness]),c=>c.Later==piece.Later);
        Assert.Equal(piece,ReopenMotion(saved).CommunityEvents.Single(e=>e.Id==night).Team!.Recording!.Reading);
    }

    [Theory]
    [InlineData(18)]
    [InlineData(99)]
    [InlineData(2026)]
    public void GroupReading_noncrew_witness_absence_keeps_one_interview_without_a_second_debit(int seed)
    {
        var (w,owner,night)=ReadingTable(ReadingSubject.Food,seed);
        var sim=CampaignSimulator.ForLivePilot(w);
        var offer=sim.PreviewRecording(night,false)!;
        var item=sim.ReadingChoices(offer).Single(q=>q.Subject==ReadingSubject.Food && q.Witness==Nikita);
        var agreed=sim.DecideRecording(sim.PreviewRecording(night,false,item)!);
        w.Organizations[owner].Members[Nikita]=MembershipStatus.InactiveMember;
        if(seed==99) MotionSlot(w,"absent");
        var day=w.CommunityEvents.Single(e=>e.Id==night).EventDate;
        sim.AdvanceTo(day);
        var loaded=ReopenMotion(w);
        var done=loaded.CommunityEvents.Single(e=>e.Id==night);
        Assert.Equal(1,agreed.AddedStories(done.Team!,done.Outcome!.Participants));
        Assert.False(agreed.ReadAloud(done.Team!,done.Outcome.Participants));
        Assert.Equal(-11,Assert.Single(loaded.Transactions,t=>t.Category==RecordingMotion.Order).Amount);
    }

    [Fact]
    public void GroupReading_chair_refusal_survives_two_shared_cups_and_decline_never_charges()
    {
        var (w,owner,night)=ReadingTable(ReadingSubject.Sport);
        var sim=CampaignSimulator.ForLivePilot(w);
        var offer=sim.PreviewRecording(night,false)!;
        var piece=sim.ReadingChoices(offer).First();
        var changed=sim.PreviewRecording(night,false,piece)!;
        foreach(var voter in offer.Motion.Roll.Where(v=>v.Vote==RecordingVoice.KeepFunds))
            sim.SetRelationship(new(voter.Person,Mikhail,-10,0,true));
        var cash=w.Organizations[owner].Cash;
        Assert.Throws<InvalidOperationException>(()=>sim.DecideRecording(changed));
        var refused=sim.DecideRecording(sim.PreviewRecording(night,false,piece)!);
        Assert.Equal(RecordingResult.Declined,refused.Result());
        Assert.Null(refused.Payment);
        Assert.Equal(cash,ReopenMotion(w).Organizations[owner].Cash);
    }

    [Fact]
    public void GroupReading_rejects_replaced_sources_topics_and_unauthorized_witnesses()
    {
        var (w,owner,night)=ReadingTable(ReadingSubject.Sport);
        var sim=CampaignSimulator.ForLivePilot(w);
        var offer=sim.PreviewRecording(night,false)!;
        var piece=sim.ReadingChoices(offer).First();
        Assert.Throws<InvalidOperationException>(()=>sim.DecideRecording(offer with
            {Motion=offer.Motion with {Reading=piece with {Subject=ReadingSubject.Art}}}));
        sim.DecideRecording(sim.PreviewRecording(night,false,piece)!);
        JsonNode Vote(JsonNode j)=>j["CommunityEvents"]!.AsArray().Single(m=>m!["Id"]!.GetValue<Guid>()==night.Value)!["Team"]!["Recording"]!;
        foreach(Action<JsonNode> edit in new Action<JsonNode>[] {
            j=>j["FormatVersion"]=283,
            j=>Vote(j)["Reading"]!["Witness"]!["Value"]=owner.Value,
            j=>Vote(j)["Reading"]!["Subject"]=(int)ReadingSubject.Food,
            j=>Vote(j)["Reading"]!["Earlier"]!["Value"]=piece.Later.Value,
            j=>Vote(j)["Reading"]=null
        }) Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,edit,284));
    }
}
