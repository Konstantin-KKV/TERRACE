using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GroundHeritageTests
{
    private static (WorldState World,CampaignSimulator Sim,OrganizationId Owner,CommunityEvent Meeting) CrewStart(
        CommunityEventKind kind=CommunityEventKind.Culture,int seed=99)
    {
        var world=CampaignFactory.CreateNewCampaign(seed);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var meeting=sim.ScheduleCommunityEvent(owner,kind,CommunityEventScale.Local,new DateOnly(2026,7,5),null);
        return (world,sim,owner,meeting);
    }

    [Theory]
    [InlineData(CommunityEventKind.Culture)]
    [InlineData(CommunityEventKind.Charity)]
    [InlineData(CommunityEventKind.Tournament)]
    public void EventTeam_pays_once_and_only_attendees_at_a_staffed_event_deliver(CommunityEventKind kind)
    {
        var (world,sim,owner,e)=CrewStart(kind);
        var control=CrewStart(kind);
        if(kind==CommunityEventKind.Culture) EndSlot(world,"crew");
        var cash=world.Organizations[owner].Cash;
        var roles=CrewJob.Roles(kind);
        var offers=sim.CrewOffers(e.Id);
        Assert.Equal(4,offers.Length);
        var a=sim.AssignCrew(offers.First(o=>o.Job.Task==roles[0] && o.Block==null));
        var stale=offers.First(o=>o.Job.Task==roles[1] && o.Job.Worker!=a.Worker);
        Assert.Throws<InvalidOperationException>(()=>sim.AssignCrew(stale));
        var next=sim.CrewOffers(e.Id);
        Assert.Equal(CrewBlock.AlreadyWorking,next.Single(o=>o.Job.Worker==a.Worker).Block);
        var b=sim.AssignCrew(next.Single(o=>o.Block==null));
        Assert.Empty(sim.CrewOffers(e.Id));
        Assert.Equal(cash-CrewJob.Terms(a.Task).Materials-CrewJob.Terms(b.Task).Materials,world.Organizations[owner].Cash);
        Assert.Equal(2,world.Transactions.Count(t=>t.Category==CrewJob.Bought));
        Assert.DoesNotContain(world.History,h=>h.Type==CrewJob.Closed);
        Saved(world,(p,store)=>
        {
            var loaded=store.Load(p);
            CampaignSimulator.ForLivePilot(loaded).AdvanceTo(e.EventDate);
            control.Sim.AdvanceTo(e.EventDate);
            var outcome=loaded.CommunityEvents.Single(m=>m.Id==e.Id).Outcome!;
            var without=control.World.CommunityEvents.Single(m=>m.Id==e.Id).Outcome!;
            Assert.Equal(without.Participants,outcome.Participants);
            Assert.Equal(kind==CommunityEventKind.Culture ? CommunityEventResult.Completed : CommunityEventResult.Understaffed,outcome.Result);
            Assert.Equal(without.Impact+(kind==CommunityEventKind.Culture ? a.Output()+b.Output() : 0),outcome.Impact);
            Assert.Equal(2,loaded.History.Count(h=>h.Type==CrewJob.Closed && h.RestrictedTo!.Single()==owner));
            store.Save(loaded,p);
            Assert.Equal(outcome.Impact,store.Load(p).CommunityEvents.Single(m=>m.Id==e.Id).Outcome!.Impact);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EventTeam_exhausts_real_capacity_also_when_later_dates_were_assigned_first(bool reverse)
    {
        var (world,sim,owner,start)=CrewStart();
        var later=sim.ScheduleCommunityEvent(owner,CommunityEventKind.Charity,CommunityEventScale.Local,start.EventDate.AddDays(3),null);
        var first=reverse?later:start;
        var last=reverse?start:later;
        var lead=world.Organizations[owner].LeaderId!.Value;
        var shift=sim.AssignCrew(sim.CrewOffers(first.Id).First(o=>o.Job.Worker==lead && CrewJob.Terms(o.Job.Task).Hours==2));
        var work=sim.CrewOffers(last.Id).Where(o=>o.Job.Worker==lead).ToArray();
        var full=work.Single(o=>o.Block==CrewBlock.FullWeek);
        Assert.Throws<InvalidOperationException>(()=>sim.AssignCrew(full with {Block=null}));
        var same=sim.AssignCrew(work.Single(o=>o.Block==null));
        Assert.Equal(4,CrewJob.Terms(shift.Task).Hours+CrewJob.Terms(same.Task).Hours);
        sim.AdvanceTo(later.EventDate);
        Saved(world,(p,s)=>Assert.Equal(2,s.Load(p).CommunityEvents.Count(m=>m.Team!=null)));
    }

    [Fact]
    public void EventTeam_learns_only_after_completed_work_and_releases_capacity_at_seven_days()
    {
        var (world,sim,owner,e)=CrewStart();
        var newcomer=sim.CrewOffers(e.Id).First(o=>!o.Job.Skilled && o.Block==null);
        for(int i=0;i<3;i++)
        {
            var offer=sim.CrewOffers(e.Id).Single(o=>o.Job.Worker==newcomer.Job.Worker && o.Job.Task==newcomer.Job.Task);
            Assert.Equal(0,offer.Assigned);
            Assert.Equal(i,offer.Job.Experience);
            var job=sim.AssignCrew(offer);
            Assert.Equal(newcomer.Job.Output()+(i>=2 ? 1 : 0),job.Output());
            sim.AdvanceTo(e.EventDate);
            Assert.Empty(sim.CrewOffers(e.Id));
            if(i<2) e=sim.ScheduleCommunityEvent(owner,e.Kind,e.Scale,e.EventDate.AddDays(7),null);
        }
        Saved(world,(path,store)=>Assert.Equal(3,store.Load(path).History.Count(h=>h.Type==CrewJob.Closed)));
    }

    [Fact]
    public void EventTeam_absence_keeps_materials_but_no_credit_and_a_new_role_can_be_declined()
    {
        var (world,sim,owner,e)=CrewStart();
        var original=world.Organizations[owner].Cash;
        var job=sim.AssignCrew(sim.CrewOffers(e.Id).Single(o=>o.Job.Task==CrewTask.Camera && o.Job.Worker!=o.Lead));
        sim.ChangeMembershipStatus(owner,job.Worker,MembershipStatus.InactiveMember);
        sim.AdvanceTo(e.EventDate);
        var report=world.CommunityEvents.Single(m=>m.Id==e.Id).Outcome!;
        Assert.Equal(TaskResult.Absent,job.Status(report.Participants,report.Result==CommunityEventResult.Completed));
        Assert.Equal(0,report.Impact);
        Assert.Equal(original-4,world.Organizations[owner].Cash);
        sim.ChangeMembershipStatus(owner,job.Worker,MembershipStatus.RegularMember);
        var follow=sim.ScheduleCommunityEvent(owner,CommunityEventKind.Charity,e.Scale,e.EventDate.AddDays(7),null);
        var ask=sim.CrewOffers(follow.Id).Where(o=>o.Job.Worker==job.Worker).ToArray();
        Assert.All(ask,o=>{ Assert.Equal(1,o.Job.Missed); Assert.Equal(0,o.Completed); Assert.Equal(0,o.Assigned); });
        Assert.Equal(CrewBlock.Declined,ask.Single(o=>o.Job.Task==CrewTask.Dispatch).Block);
        Assert.Null(ask.Single(o=>o.Job.Task==CrewTask.Table).Block);
        Saved(world,(p,s)=>Assert.Equal(ask,CampaignSimulator.ForLivePilot(s.Load(p)).CrewOffers(follow.Id)
            .Where(o=>o.Job.Worker==job.Worker).ToArray()));
        EndSlot(world,"crew-refusal");
    }

    [Theory]
    [InlineData(99)]
    [InlineData(2026)]
    [InlineData(18)]
    public void EventTeam_three_bookings_in_one_week_cannot_multiply_the_same_two_people(int seed)
    {
        var (world,sim,owner,e)=CrewStart(seed:seed);
        var control=CrewStart(seed:seed);
        var end=e.EventDate.AddDays(2);
        foreach(var run in new[]{sim,control.Sim})
        {
            run.ScheduleCommunityEvent(owner,CommunityEventKind.Charity,e.Scale,end.AddDays(-1),null);
            run.ScheduleCommunityEvent(owner,CommunityEventKind.Tournament,e.Scale,end,null);
        }
        var events=sim.CommunityEventsOf(owner);
        var jobs=new List<CrewJob>();
        foreach(var item in events)
        {
            for(int i=0;i<5;i++)
                if(sim.CrewOffers(item.Id).FirstOrDefault(o=>o.Block==null) is {} offer)
                    jobs.Add(sim.AssignCrew(offer));
            Assert.DoesNotContain(sim.CrewOffers(item.Id),o=>o.Block==null);
        }
        var total=jobs.Sum(j=>CrewJob.Terms(j.Task).Materials);
        Assert.InRange(jobs.Count,2,3);
        Assert.All(jobs.GroupBy(j=>j.Worker),g=>Assert.InRange(g.Sum(j=>CrewJob.Terms(j.Task).Hours),2,4));
        Assert.Equal(control.World.Organizations[owner].Cash-total,world.Organizations[owner].Cash);
        sim.AdvanceTo(end);
        control.Sim.AdvanceTo(end);
        Assert.Equal(control.Sim.CommunityStanding(owner)+jobs.Take(2).Sum(j=>j.Output()),sim.CommunityStanding(owner));
        Assert.Equal(total,-world.Transactions.Where(t=>t.Category==CrewJob.Bought).Sum(t=>t.Amount));
        Assert.Equal(jobs.Count,world.History.Count(h=>h.Type==CrewJob.Closed));
        Console.WriteLine($"CREW {seed} booked={jobs.Count} hours={jobs.Sum(j=>CrewJob.Terms(j.Task).Hours)} supplies={total} standing={control.Sim.CommunityStanding(owner)}->{sim.CommunityStanding(owner)}");
        Saved(world,(p,s)=>Assert.Equal(jobs.Count,s.Load(p).History.Count(h=>h.Type==CrewJob.Assigned)));
        if(seed==99) EndSlot(control.World,"control");
    }

    [Fact]
    public void EventTeam_refuses_orphan_papers_charges_experience_or_result_changes()
    {
        var (world,sim,_,e)=CrewStart();
        sim.AssignCrew(sim.CrewOffers(e.Id).First(o=>o.Block==null));
        sim.AdvanceTo(e.EventDate);
        Saved(world,(p,store)=>
        {
            var original=File.ReadAllText(p);
            void Reject(Action<JsonNode,JsonNode> breakIt)
            {
                var root=JsonNode.Parse(original)!;
                var meeting=root["CommunityEvents"]![0]!;
                breakIt(root,meeting);
                File.WriteAllText(p,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(p));
            }
            Reject((r,_)=>r["FormatVersion"]=239);
            Reject((_,m)=>m["Team"]=null);
            Reject((_,m)=>m["Team"]!["Jobs"]![0]!["Experience"]=2);
            Reject((_,m)=>m["Team"]!["Jobs"]![0]!["Accepted"]="2026-07-05");
            Reject((_,m)=>m["Team"]!["Jobs"]![0]!["Materials"]=Guid.NewGuid());
            Reject((_,m)=>m["Outcome"]!["Impact"]=99);
            Reject((r,_)=>r["History"]!.AsArray().Single(h=>h!["Type"]!.ToString()==CrewJob.Closed)!["Description"]="Unrelated");
        });
    }
}
