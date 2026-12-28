using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, OrganizationId Group, CharacterId Sofia) TwoCrews(int seed,bool repeat)
    {
        var world=CampaignFactory.CreateNewCampaign(seed);
        var group=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var second=world.Organizations[group].Members.Keys.Single(k=>k!=Mikhail);
        var sofia=new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000006"));
        foreach(var member in new[]{Nikita,sofia})
        {
            sim.RecruitMember(group,member);
            sim.SetRelationship(new(member,Mikhail,30,10,true));
        }
        var start=world.CurrentDate;
        void Team(int days,CommunityEventKind kind,CharacterId first,CharacterId last)
        {
            var meeting=sim.ScheduleCommunityEvent(group,kind,CommunityEventScale.Local,start.AddDays(days),null);
            foreach(var (worker,task) in new[]{first,last}.Zip(CrewJob.Roles(kind)))
            {
                var job=sim.CrewOffers(meeting.Id).Single(o=>o.Job.Worker==worker && o.Job.Task==task);
                Assert.Null(job.Block);
                sim.AssignCrew(job);
            }
        }
        Team(3,CommunityEventKind.Culture,second,Mikhail);
        Team(4,CommunityEventKind.Charity,Nikita,sofia);
        sim.AdvanceTo(start.AddDays(4));
        Team(11,CommunityEventKind.Culture,second,Mikhail);
        if(repeat) Team(12,CommunityEventKind.Charity,Nikita,sofia);
        sim.AdvanceTo(start.AddDays(12));
        Assert.All(world.CommunityEvents.Where(e=>e.OrganizationId==group),
            e=>Assert.Equal(CommunityEventResult.Completed,e.Outcome!.Result));
        Team(19,CommunityEventKind.Culture,second,Mikhail);
        return (ReopenMotion(world),group,sofia);
    }

    [Theory]
    [InlineData(18)]
    [InlineData(99)]
    [InlineData(2026)]
    public void CrewProposal_a_second_shared_drive_changes_a_real_motion_and_keeps_a_compromise_open(int seed)
    {
        var (world,group,sofia)=TwoCrews(seed,true);
        var sim=CampaignSimulator.ForLivePilot(world);
        var e=world.CommunityEvents.Single(m=>m.OrganizationId==group && m.Outcome==null);
        var single=sim.PreviewRecording(e.Id,false)!;
        var full=sim.PreviewRecording(e.Id,true)!;
        var archive=full.Motion.Archive!;
        var aid=full.Motion.Aid!;
        Assert.NotNull(archive);
        Assert.NotNull(aid);
        Assert.False(archive.Overlaps(aid));
        Assert.True(aid.Includes(sofia));
        Assert.Equal(2,full.Motion.Yes());
        Assert.Equal(4,single.Motion.Yes());
        if(seed==99) MotionSlot(world,"crews");
        var cash=world.Organizations[group].Cash;
        var other=ReopenMotion(world);
        var all=CampaignSimulator.ForLivePilot(other);
        var refused=all.DecideRecording(full);
        Assert.Equal(RecordingResult.Declined,refused.Result());
        Assert.Equal(cash,other.Organizations[group].Cash);
        all.AdvanceTo(e.EventDate);
        var ordinary=ReopenMotion(other).CommunityEvents.Single(m=>m.Id==e.Id).Outcome!.Impact;
        Assert.Throws<InvalidOperationException>(()=>sim.DecideRecording(single with {Motion=single.Motion with {Aid=null}}));
        var deal=sim.DecideRecording(single);
        Assert.Equal(RecordingResult.Carried,deal.Result());
        Assert.Equal(cash-8,world.Organizations[group].Cash);
        sim.AdvanceTo(e.EventDate);
        var loaded=ReopenMotion(world);
        var done=loaded.CommunityEvents.Single(m=>m.Id==e.Id);
        Assert.Equal(ordinary+1,done.Outcome!.Impact);
        Assert.Equal(aid,done.Team!.Recording!.Aid);
        var (control,team,_)=TwoCrews(seed,false);
        var firstOnly=CampaignSimulator.ForLivePilot(control);
        var night=control.CommunityEvents.Single(m=>m.OrganizationId==team && m.Outcome==null);
        var counter=firstOnly.PreviewRecording(night.Id,true)!;
        Assert.Null(counter.Motion.Aid);
        Assert.NotNull(counter.Motion.Archive);
        Assert.Equal(4,counter.Motion.Yes());
        if(seed==99) MotionSlot(control,"one-crew");
        Assert.NotNull(firstOnly.DecideRecording(counter).Payment);
        firstOnly.AdvanceTo(night.EventDate);
        var doubles=ReopenMotion(control).CommunityEvents.Single(m=>m.Id==night.Id).Outcome!.Impact;
        Assert.Equal(ordinary+2,doubles);
        Console.WriteLine($"CIRCLES {seed} full={full.Motion.Yes()} one={single.Motion.Yes()} results={ordinary}/{ordinary+1}/{doubles}");
        if(seed!=99) return;
        JsonNode Vote(JsonNode j)=>j["CommunityEvents"]!.AsArray().Single(m=>m!["Id"]!.GetValue<Guid>()==e.Id.Value)!["Team"]!["Recording"]!;
        foreach(Action<JsonNode> edit in new Action<JsonNode>[] {
            j=>j["FormatVersion"]=249,
            j=>Vote(j)["Aid"]!["Earlier"]!["Value"]=archive.Earlier.Value,
            j=>Vote(j)["Archive"]!["Second"]!["Value"]=aid.Second.Value,
            j=>Vote(j)["Aid"]=null,
            j=>Vote(j)["Archive"]!["Later"]!["Value"]=e.Outcome?.HistoryId.Value ?? e.SchedulingHistoryId.Value
        }) Assert.Throws<InvalidDataException>(()=>ReopenMotion(loaded,edit,250));
    }

    [Fact]
    public void CrewProposal_a_pair_can_lapse_and_cannot_sign_for_an_inactive_colleague()
    {
        var (world,group,sofia)=TwoCrews(99,true);
        var sim=CampaignSimulator.ForLivePilot(world);
        var meeting=world.CommunityEvents.Single(e=>e.OrganizationId==group && e.Outcome==null);
        var active=sim.PreviewRecording(meeting.Id,true)!;
        Assert.NotNull(active.Motion.Aid);
        world.Organizations[group].Members[sofia]=MembershipStatus.InactiveMember;
        Assert.Null(sim.PreviewRecording(meeting.Id,true)!.Motion.Aid);
        Assert.Throws<InvalidOperationException>(()=>sim.DecideRecording(active));
        var people=world.Organizations[group].Members.Keys.ToHashSet();
        var lapsed=CrewProposal.Candidates(world,group,world.CurrentDate.AddDays(CrewProposal.Days+1),people);
        Assert.Null(lapsed.Archive);
        Assert.Null(lapsed.Aid);
    }
}
