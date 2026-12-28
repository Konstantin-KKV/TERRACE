using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState ReopenMotion(WorldState w,Action<JsonNode>? edit=null,int version=248)
    {
        WorldState? restored=null;
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path,compress:false);
            if(edit!=null)
            {
                var j=JsonNode.Parse(File.ReadAllText(path))!;
                Assert.Equal(version,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
            }
            restored=store.Load(path);
        });
        return restored!;
    }

    private static void MotionSlot(WorldState w,string name)
    {
        if(Environment.GetEnvironmentVariable("TERRACE_QA_VOICE_OUT") is not {Length:>0} folder) return;
        var path=Path.Combine(folder,name+".json");
        Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
        new JsonCampaignStore().Save(w,path,compress:false);
    }

    private static CommunityEvent StoryTeam(WorldState w,CampaignSimulator sim,OrganizationId owner)
    {
        var offer=sim.FindPreparedMeeting(owner,CommunityEventKind.Culture,CommunityEventScale.Local,
            w.CurrentDate.AddDays(4),null);
        Assert.NotNull(offer);
        return sim.BookPreparedMeeting(offer);
    }

    [Theory]
    [InlineData(GovernanceKind.SingleLeader,RecordingRule.Circle)]
    [InlineData(GovernanceKind.Democratic,RecordingRule.Members)]
    [InlineData(GovernanceKind.CollectiveCouncil,RecordingRule.Council)]
    public void RecordingVote_two_new_volunteers_can_approve_one_interview_and_return_for_two(GovernanceKind mode,RecordingRule rule)
    {
        var w=CampaignFactory.CreateNewCampaign(99);
        var owner=w.SelectedOrganizationId!.Value;
        w.Organizations[owner]=w.Organizations[owner] with {Governance=mode};
        var sim=CampaignSimulator.ForLivePilot(w);
        var e=StoryTeam(w,sim,owner);
        var single=sim.PreviewRecording(e.Id,false)!;
        var full=sim.PreviewRecording(e.Id,true)!;
        Assert.Equal(rule,single.Motion.Rule);
        Assert.Equal(2,single.Motion.Quorum());
        Assert.Equal(RecordingResult.Carried,single.Motion.Result());
        Assert.Equal(RecordingResult.Declined,full.Motion.Result());
        MotionSlot(w,rule.ToString());
        var money=w.Organizations[owner].Cash;
        var before=(w.IdentifierSequence,w.History.Count,w.Transactions.Count);
        Assert.Throws<InvalidOperationException>(()=>sim.DecideRecording(full with {Motion=full.Motion with {Roll=single.Motion.Roll}}));
        Assert.Equal(before,(w.IdentifierSequence,w.History.Count,w.Transactions.Count));
        var comparison=ReopenMotion(w);
        var other=CampaignSimulator.ForLivePilot(comparison);
        var failed=other.DecideRecording(full);
        Assert.Null(failed.Payment);
        Assert.Equal(money,comparison.Organizations[owner].Cash);
        Assert.Null(other.PreviewRecording(e.Id,false));
        other.AdvanceTo(e.EventDate);
        var normal=ReopenMotion(comparison).CommunityEvents.Single(c=>c.Id==e.Id).Outcome!.Impact;
        var vote=sim.DecideRecording(single);
        Assert.NotNull(vote.Payment);
        Assert.Equal(money-8,w.Organizations[owner].Cash);
        Assert.Throws<InvalidOperationException>(()=>sim.DecideRecording(single));
        var resumed=ReopenMotion(w);
        var play=CampaignSimulator.ForLivePilot(resumed);
        play.AdvanceTo(e.EventDate);
        var done=resumed.CommunityEvents.Single(c=>c.Id==e.Id);
        Assert.Equal(normal+1,done.Outcome!.Impact);
        Assert.Contains(resumed.History,h=>h.Id==vote.Paper(done,true).Id);
        play.AdvanceTo(e.EventDate.AddDays(7));
        var second=StoryTeam(resumed,play,owner);
        var request=play.PreviewRecording(second.Id,true)!;
        Assert.Equal(RecordingResult.Carried,request.Motion.Result());
        if(mode==GovernanceKind.Democratic) MotionSlot(resumed,"repeat");
        play.DecideRecording(request);
        play.AdvanceTo(second.EventDate);
        var last=ReopenMotion(resumed);
        Assert.Equal(2,last.Transactions.Count(t=>t.Category==RecordingMotion.Order));
        Assert.Equal(2,last.History.Count(h=>h.Type==RecordingMotion.Closed));
        Console.WriteLine($"INTERVIEWS {rule} base={normal} first={done.Outcome.Impact} second={last.CommunityEvents.Single(c=>c.Id==second.Id).Outcome!.Impact}");
    }

    [Fact]
    public void RecordingVote_uses_the_seated_trust_delegate_and_cannot_charge_the_personal_subscriber()
    {
        var (w,sim,g)=TransferDesk();
        var trust=sim.SubmitTrust(sim.ConsultTrust(g,false)!);
        sim.RequestSupporterCredentials(g);
        sim.ConfirmMatchdayPlan(g,trust.Fixture,MatchdayPlanCatalog.HomeBanner);
        sim.BeginPersonalCareer(Nikita);
        sim.SubscribeTrust(trust.Minutes);
        sim.SetPersonalMode(false);
        sim.AdvanceTo(trust.Hearing());
        Assert.Equal(TrustDecision.Seated,w.ClubTrust!.Ruling!.Decision);
        var e=StoryTeam(w,sim,g);
        var draft=sim.PreviewRecording(e.Id,false)!;
        Assert.Equal(RecordingRule.Trust,draft.Motion.Rule);
        Assert.Equal(trust.Delegate,draft.Motion.Delegate);
        Assert.Equal(trust.Members().OrderBy(id=>id.Value),draft.Motion.Roll.Select(v=>v.Person));
        var wallet=w.PersonalBalance(Nikita);
        sim.SetPersonalMode(true);
        var before=(w.IdentifierSequence,w.Transactions.Count,w.History.Count);
        Assert.Null(sim.PreviewRecording(e.Id,false));
        Assert.Throws<InvalidOperationException>(()=>sim.DecideRecording(draft));
        Assert.Equal(before,(w.IdentifierSequence,w.Transactions.Count,w.History.Count));
        sim.SetPersonalMode(false);
        MotionSlot(w,"trust");
        var approved=sim.DecideRecording(draft);
        Assert.NotNull(approved.Payment);
        Assert.Equal(wallet,w.PersonalBalance(Nikita));
        sim.AdvanceTo(e.EventDate);
        Assert.Equal(trust.Delegate,ReopenMotion(w).CommunityEvents.Single(t=>t.Id==e.Id).Team!.Recording!.Delegate);
    }

    [Fact]
    public void RecordingVote_cannot_use_an_old_organiser_or_spend_the_last_seven_units()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var e=StoryTeam(world,sim,owner);
        var review=sim.PreviewRecording(e.Id,false)!;
        var group=world.Organizations[owner];
        var before=(world.IdentifierSequence,world.History.Count,world.Transactions.Count);
        world.Organizations[owner]=group with {Cash=7};
        var poor=sim.PreviewRecording(e.Id,false)!;
        Assert.False(poor.Affordable);
        Assert.Throws<InvalidOperationException>(()=>sim.DecideRecording(poor));
        Assert.Throws<InvalidOperationException>(()=>sim.DecideRecording(review));
        world.Organizations[owner]=group with {LeaderId=group.Members.Keys.Single(k=>k!=group.LeaderId)};
        Assert.Null(sim.PreviewRecording(e.Id,false));
        Assert.Throws<InvalidOperationException>(()=>sim.DecideRecording(review));
        Assert.Equal(before,(world.IdentifierSequence,world.History.Count,world.Transactions.Count));
    }

    [Fact]
    public void RecordingVote_absence_before_or_after_approval_never_creates_a_recording()
    {
        var w=CampaignFactory.CreateNewCampaign(99);
        var g=w.SelectedOrganizationId!.Value;
        w.Organizations[g]=w.Organizations[g] with {Governance=GovernanceKind.SingleLeader};
        var s=CampaignSimulator.ForLivePilot(w);
        var e=StoryTeam(w,s,g);
        var worker=e.Team!.Jobs.Single(j=>j.Worker!=e.Team.Lead).Worker;
        var initial=s.PreviewRecording(e.Id,false)!;
        var cash=w.Organizations[g].Cash;
        var other=ReopenMotion(w);
        var run=CampaignSimulator.ForLivePilot(other);
        other.Organizations[g].Members[worker]=MembershipStatus.InactiveMember;
        Assert.Throws<InvalidOperationException>(()=>run.DecideRecording(initial));
        var stopped=run.DecideRecording(run.PreviewRecording(e.Id,false)!);
        Assert.Equal(RecordingResult.NoQuorum,stopped.Result());
        Assert.Equal(cash,ReopenMotion(other).Organizations[g].Cash);
        var order=s.DecideRecording(initial);
        w.Organizations[g].Members[worker]=MembershipStatus.InactiveMember;
        s.AdvanceTo(e.EventDate);
        var result=ReopenMotion(w).CommunityEvents.Single(t=>t.Id==e.Id);
        Assert.Equal(CommunityEventResult.Understaffed,result.Outcome!.Result);
        Assert.Equal(0,result.Outcome.Impact);
        Assert.Single(w.Transactions,t=>t.Id==order.Payment && t.Amount==-8);
        JsonNode Vote(JsonNode j)=>j["CommunityEvents"]![0]!["Team"]!["Recording"]!;
        foreach(Action<JsonNode> edit in new Action<JsonNode>[] {
            j=>j["FormatVersion"]=247,
            j=>Vote(j)["Rule"]=99,
            j=>Vote(j)["Both"]=true,
            j=>Vote(j)["Roll"]!.AsArray().RemoveAt(0),
            j=>Vote(j)["Payment"]=null,
            j=>j["CommunityEvents"]![0]!["Team"]!["Recording"]=null
        }) Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,edit));
    }
}
