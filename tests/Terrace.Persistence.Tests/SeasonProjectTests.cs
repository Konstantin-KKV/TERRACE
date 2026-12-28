using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GroundHeritageTests
{
    private static SeasonProject Step(CampaignSimulator sim,ChapterAction action)
    {
        sim.ChangeStoryProject(sim.StoryProject()!,action);
        return sim.StoryProject()!;
    }

    private static void Evening(WorldState w,CampaignSimulator sim,CharacterId? worker=null)
    {
        var owner=w.Opening!.Group;
        var date=Enumerable.Range(3,19).Select(i=>w.CurrentDate.AddDays(i)).First(day=>
            sim.PreviewCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,day)
               .Funding.Any(f=>f.FundId==null && f.UnavailableReason==null));
        var e=sim.ScheduleCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,date,null);
        if(worker!=null) sim.AssignCrew(sim.CrewOffers(e.Id).First(o=>o.Job.Worker==worker && o.Block==null));
        sim.AdvanceTo(date);
        Assert.Equal(CommunityEventResult.Completed,w.CommunityEvents.Single(m=>m.Id==e.Id).Outcome!.Result);
    }

    [Theory]
    [InlineData(OpeningKind.Lock)]
    [InlineData(OpeningKind.Berlin)]
    public void SeasonProject_readers_return_for_a_real_second_date_and_file_once(OpeningKind start)
    {
        var w=CampaignStories.Create(99,start);
        var s=CampaignSimulator.ForLivePilot(w);
        var first=s.StoryProject()!;
        Step(s,ChapterAction.Begin);
        Assert.Throws<InvalidOperationException>(()=>s.ChangeStoryProject(first,ChapterAction.Begin));
        Evening(w,s);
        var stamp=Assert.Single(s.StoryProject()!.Receipts);
        w.SelectOrganization(w.Organizations.Keys.First(id=>id!=w.Opening!.Group));
        Assert.Null(s.StoryProject());
        w.SelectOrganization(w.Opening!.Group);
        Step(s,ChapterAction.Pause);
        s.AdvanceTo(w.CurrentDate.AddYears(1));
        Step(s,ChapterAction.Resume);
        Evening(w,s);
        var arc=s.StoryProject()!;
        Assert.Equal(SeasonState.Ready,arc.State);
        Assert.Equal(stamp,arc.Receipts[0]);
        Assert.Equal(2,arc.Receipts.Length);
        if(start==OpeningKind.Lock) EndSlot(w,"group");
        var cash=w.Organizations[w.Opening.Group].Cash;
        Step(s,ChapterAction.File);
        Assert.Throws<InvalidOperationException>(()=>Step(s,ChapterAction.File));
        Assert.Equal(cash,w.Organizations[w.Opening.Group].Cash);
        s.AdvanceTo(w.CurrentDate.AddYears(2));
        Saved(w,(p,store)=>
        {
            var restored=CampaignSimulator.ForLivePilot(store.Load(p)).StoryProject()!;
            Assert.Equal(SeasonState.Filed,restored.State);
            Assert.Equal(arc.Receipts,restored.Receipts);
            var original=File.ReadAllText(p);
            void Reject(Action<JsonNode> edit)
            {
                var root=JsonNode.Parse(original)!;
                edit(root);
                File.WriteAllText(p,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(p));
            }
            Reject(d=>d["FormatVersion"]=241);
            Reject(d=>d["SeasonNotes"]=null);
            Reject(d=>d["SeasonNotes"]![0]!["Personal"]=true);
            Reject(d=>d["SeasonNotes"]![0]!["Day"]="2028-07-01");
            Reject(d=>d["SeasonNotes"]![3]!["Receipts"]![1]=d["SeasonNotes"]![3]!["Receipts"]![0]!.DeepClone());
            Reject(d=>d["History"]!.AsArray().First(h=>h!["Type"]!.ToString()==SeasonNote.Evidence)!["RestrictedTo"]=null);
        });
    }

    [Fact]
    public void SeasonProject_pause_excludes_work_even_when_resuming_on_the_same_day()
    {
        var w=CampaignStories.Create(99,OpeningKind.Lock);
        var s=CampaignSimulator.ForLivePilot(w);
        Step(s,ChapterAction.Begin);
        Step(s,ChapterAction.Pause);
        Evening(w,s);
        Assert.Empty(Step(s,ChapterAction.Resume).Receipts);
        s.AdvanceTo(new DateOnly(2027,7,1));
        Assert.Equal(SeasonState.Expired,s.StoryProject()!.State);
        Assert.Throws<InvalidOperationException>(()=>Step(s,ChapterAction.File));
        Assert.Equal(SeasonState.Left,Step(s,ChapterAction.Leave).State);
        Saved(w,(p,store)=>Assert.Equal(SeasonState.Left,CampaignSimulator.ForLivePilot(store.Load(p)).StoryProject()!.State));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SeasonProject_gate_follows_the_real_hearing_and_survives_reload(bool protect)
    {
        var w=CampaignStories.Create(99,OpeningKind.NorthBank);
        var s=CampaignSimulator.ForLivePilot(w);
        var owner=w.Opening!.Group;
        var plan=w.OldEnd!;
        Step(s,ChapterAction.Begin);
        if(protect)
        {
            s.ConfirmMatchdayPlan(owner,plan.Farewell,MatchdayPlanCatalog.HomeBanner);
            s.ConfirmChoreography(owner,plan.Farewell,w.Choreographies.Single(c=>c.Id==plan.First.Print).LayoutId);
        }
        s.AdvanceTo(plan.ClosedOn());
        var arc=s.StoryProject()!;
        Assert.Equal(SeasonPath.Gate,arc.Path);
        Assert.Equal(!protect,arc.LostGate);
        Assert.Single(arc.Receipts);
        Saved(w,(p,store)=>
        {
            var saved=store.Load(p);
            EndSlot(saved,protect?"kept":"lost");
            var live=CampaignSimulator.ForLivePilot(saved);
            live.AdvanceTo(new DateOnly(2027,7,1));
            if(protect)
            {
                var game=live.UpcomingMatchdays(owner).First(f=>f.HomeClubId==w.Opening.Club);
                live.ConfirmMatchdayPlan(owner,game.Id,MatchdayPlanCatalog.HomeBanner);
                live.AdvanceTo(game.Date);
            }
            else Evening(saved,live);
            Assert.Equal(SeasonState.Filed,Step(live,ChapterAction.File).State);
            store.Save(saved,p);
            Assert.Equal(!protect,CampaignSimulator.ForLivePilot(store.Load(p)).StoryProject()!.LostGate);
        });
    }

    [Fact]
    public void SeasonProject_private_choice_ignores_earlier_work_and_never_uses_group_credit()
    {
        var w=CampaignStories.Create(99,OpeningKind.NorthBank);
        var s=CampaignSimulator.ForLivePilot(w);
        Step(s,ChapterAction.Begin);
        s.BeginPersonalCareer(w.Opening!.Recorder);
        Assert.Null(s.StoryProject());
        s.SetPersonalAim(CareerAim.Community);
        s.DoPersonalActivity(PersonalActionKind.Volunteer);
        Assert.Empty(Step(s,ChapterAction.Begin).Receipts);
        s.AdvanceTo(w.CurrentDate.AddDays(1));
        s.DoPersonalActivity(PersonalActionKind.Volunteer);
        Assert.Single(s.StoryProject()!.Receipts);
        s.AdvanceTo(w.CurrentDate.AddYears(1));
        s.SetPersonalAim(CareerAim.Press);
        s.DoPersonalActivity(PersonalActionKind.Volunteer);
        Assert.Equal(CareerAim.Community,s.StoryProject()!.Aim);
        Assert.Equal(SeasonState.Ready,s.StoryProject()!.State);
        EndSlot(w,"personal");
        var final=Step(s,ChapterAction.File);
        Assert.Equal(2,final.Receipts.Length);
        Assert.Equal(2,s.PersonalHistory(w.Opening.Recorder).Count(h=>h.Type==SeasonNote.Evidence));
        Assert.Empty(s.PersonalHistory(w.Characters.Keys.First(id=>id!=w.Opening.Recorder)));
        Assert.All(w.SeasonNotes.Where(n=>n.Personal),n=>Assert.Empty(n.Paper().RestrictedTo!));
        s.SetPersonalMode(false);
        Assert.Equal(SeasonPath.Gate,s.StoryProject()!.Path);
        Saved(w,(p,store)=>
        {
            var restored=CampaignSimulator.ForLivePilot(store.Load(p));
            restored.SetPersonalMode(true);
            Assert.Equal(SeasonState.Filed,restored.StoryProject()!.State);
        });
    }

    [Theory]
    [InlineData(OpeningKind.Drummers)]
    [InlineData(OpeningKind.FirstSeason)]
    public void SeasonProject_actual_returns_require_two_staffed_matchdays(OpeningKind kind)
    {
        var w=CampaignStories.Create(99,kind);
        var s=CampaignSimulator.ForLivePilot(w);
        var owner=w.Opening!.Group;
        Step(s,ChapterAction.Begin);
        foreach(int season in new[]{2026,2027})
        {
            if(season!=2026) s.AdvanceTo(new DateOnly(season,7,1));
            if(kind==OpeningKind.Drummers && season==2026)
            {
                Evening(w,s);
                Assert.Single(s.StoryProject()!.Receipts);
                Assert.Equal(29,w.Organizations[owner].Cash);
                continue;
            }
            if(kind==OpeningKind.Drummers)
            {
                Evening(w,s);
                Assert.Single(s.StoryProject()!.Receipts);
                EndSlot(w,"road");
            }
            bool attended=false;
            foreach(var game in s.UpcomingMatchdays(owner).Where(f=>f.Date<new DateOnly(season+1,7,1)).ToList())
            {
                if(kind==OpeningKind.Drummers && game.AwayClubId!=w.Opening.Club) continue;
                if(game.Date<=w.CurrentDate) continue;
                if(game.Date>w.CurrentDate.AddDays(4)) s.AdvanceTo(game.Date.AddDays(-4));
                var fare=s.PreviewMatchdayOptions(owner,game.Id).Where(p=>p.UnavailableReason==null && p.ProjectedAttendance>=2)
                    .OrderBy(p=>p.Option.Cost).FirstOrDefault();
                if(fare==null) continue;
                s.ConfirmMatchdayPlan(owner,game.Id,fare.Option.Id);
                s.AdvanceTo(game.Date);
                if(s.StoryProject()!.Receipts.Length==season-2025)
                {
                    attended=true;
                    break;
                }
            }
            Assert.True(attended,$"{kind} in {season} · cash {w.Organizations[owner].Cash}");
        }
        Assert.Equal(SeasonState.Filed,Step(s,ChapterAction.File).State);
        Saved(w,(p,store)=>Assert.Equal(SeasonState.Filed,CampaignSimulator.ForLivePilot(store.Load(p)).StoryProject()!.State));
    }

    [Fact]
    public void SeasonProject_rotation_requires_a_different_person_doing_the_work()
    {
        var w=CampaignStories.Create(99,OpeningKind.Tidegate);
        var s=CampaignSimulator.ForLivePilot(w);
        var owner=w.Opening!.Group;
        Step(s,ChapterAction.Begin);
        var crew=w.Organizations[owner].Members.Where(x=>CampaignOpening.ActiveMember(x.Value)).Select(x=>x.Key).ToList();
        Evening(w,s,crew[0]);
        Assert.Single(s.StoryProject()!.Receipts);
        s.AdvanceTo(w.CurrentDate.AddYears(1));
        Evening(w,s,crew[0]);
        Assert.Single(s.StoryProject()!.Receipts);
        s.AdvanceTo(w.CurrentDate.AddDays(14));
        Evening(w,s,crew[1]);
        Assert.Equal(SeasonState.Filed,Step(s,ChapterAction.File).State);
        Saved(w,(p,store)=>Assert.Equal(SeasonState.Filed,CampaignSimulator.ForLivePilot(store.Load(p)).StoryProject()!.State));
    }

    [Fact]
    public void SeasonProject_a_late_starter_cannot_claim_a_vote_that_is_over()
    {
        var w=CampaignStories.Create(99,OpeningKind.NorthBank);
        var s=CampaignSimulator.ForLivePilot(w);
        s.AdvanceTo(w.OldEnd!.ClosedOn());
        var late=Step(s,ChapterAction.Begin);
        Assert.Equal(SeasonPath.Readers,late.Path);
        Assert.Empty(late.Receipts);
        Saved(w,(p,store)=>Assert.Equal(SeasonPath.Readers,CampaignSimulator.ForLivePilot(store.Load(p)).StoryProject()!.Path));
    }
}
