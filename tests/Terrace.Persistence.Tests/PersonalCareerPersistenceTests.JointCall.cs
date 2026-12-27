using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CharacterId Newcomer) ASecondGeneration()
    {
        var group=Charter(311).Group;
        var world=CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,group);
        var game=CampaignSimulator.ForLivePilot(world);
        game.AdvanceTo(new DateOnly(2027,7,1));
        var visitor=game.RecentPublicArrival(world.Organizations[group].ClubId);
        Assert.NotNull(visitor);
        var member=visitor.Value.Person.Id;
        Assert.False(world.Organizations[group].Members.ContainsKey(member));
        game.RecruitMember(group,member);
        return (CivicSave(world),member);
    }

    private static void JointSlot(WorldState world,string name)
    {
        if(Environment.GetEnvironmentVariable("TERRACE_QA_JOINT_OUT") is not {Length:>0} folder) return;
        var path=Path.Combine(folder,name+".json");
        Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
        new JsonCampaignStore().Save(world,path,compress:false);
    }

    [Fact]
    public void Mixed_call_needs_real_newcomer_and_two_separate_sessions()
    {
        var (world,person)=ASecondGeneration();
        var c=Charter(311);
        var opening=world.Compact(c.Group)!;
        world=CompactVote(world,StandMotion.Archive);
        var earlier=world.Compact(c.Group)!;
        var game=CampaignSimulator.ForLivePilot(world);
        Assert.Null(game.PreviewStandReview(c.Group,StandMotion.JointCall));
        var date=game.NextStandEvening(c.Group)!.Date;
        game.ScheduleCommunityEvent(c.Group,CommunityEventKind.Culture,CommunityEventScale.Local,date,null);
        game.AdvanceTo(date.AddDays(13));
        Assert.Null(game.PreviewStandReview(c.Group,StandMotion.JointCall));
        game.AdvanceTo(date.AddDays(14));
        var regular=game.PreviewStandReview(c.Group,StandMotion.Volunteers)!;
        Assert.Equal((1,1,StandPosition.Dormant),(regular.For,regular.Against,regular.Result));
        var proposal=game.PreviewStandReview(c.Group,StandMotion.JointCall)!;
        Assert.Equal((2,1,StandPosition.Recovering),(proposal.For,proposal.Against,proposal.Result));
        Assert.Equal(person,proposal.Pair!.Volunteer);
        Assert.Equal(c.Founder(3),proposal.Pair.Founder);
        Assert.Equal(earlier.Evidence().Id,proposal.Pair.Earlier);
        JointSlot(world,"pair");
        var withdrawn=CivicSave(world);
        var sim=CampaignSimulator.ForLivePilot(withdrawn);
        sim.ChangeMembershipStatus(c.Group,person,MembershipStatus.InactiveMember);
        Assert.Null(sim.PreviewStandReview(c.Group,StandMotion.JointCall));
        Assert.Null(sim.PreviewStandReview(c.Group,StandMotion.Volunteers));
        Assert.NotNull(sim.PreviewStandReview(c.Group,StandMotion.Archive));
        var refuses=CivicSave(world);
        refuses.Relationships.RemoveAll(r=>r.From==person && r.To==c.Founder(3));
        refuses.Relationships.Add(new(person,c.Founder(3),-10,0,true));
        Assert.Null(CampaignSimulator.ForLivePilot(refuses).PreviewStandReview(c.Group,StandMotion.JointCall));
        var other=CivicSave(world);
        CampaignSimulator.ForLivePilot(other).ReviewStand(c.Group,StandMotion.Volunteers);
        Assert.Equal(StandPosition.Dormant,CivicSave(other).Compact(c.Group)!.Result);
        var ledger=world.Transactions.Count;
        var signed=game.ReviewStand(c.Group,StandMotion.JointCall);
        Assert.Equal(proposal,signed);
        Assert.True(world.CollectivePaused(c.Group));
        Assert.Equal(ledger,world.Transactions.Count);
        Assert.Throws<InvalidOperationException>(()=>game.ReviewStand(c.Group,StandMotion.JointCall));
        var ready=CivicSave(world);
        Assert.Equal(signed,ready.Compact(c.Group));
        var active=CompactVote(ready,StandMotion.Volunteers);
        Assert.Equal(StandPosition.Active,active.Compact(c.Group)!.Result);
        Assert.True(active.TakesGroupPlace(c.Group,person));
        Assert.False(active.TakesGroupPlace(c.Group,c.Founder(1)));
        Assert.True(WorldState.IsCurrentMember(active.Organizations[c.Group].Members[c.Founder(1)]));
        Assert.Equal(opening,active.StandMinutes.First(m=>m.Group==c.Group));
        Assert.Contains(active.History,h=>h.Id==opening.Evidence().Id);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(active,path);
            var original=File.ReadAllText(path);
            foreach(var edit in new Action<JsonNode,JsonNode>[]
            {
                (j,_)=>j["FormatVersion"]=120,
                (_,p)=>p["Pair"]!["Founder"]=p["Pair"]!["Volunteer"]!.DeepClone(),
                (_,p)=>p["Pair"]!["Earlier"]=p["Pair"]!["Arrival"]!.DeepClone(),
                (_,p)=>p["Pair"]=null,
                (_,p)=>p["Motion"]=2,
                (_,p)=>p["For"]=3
            })
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(219,j["FormatVersion"]!.GetValue<int>());
                edit(j,j["StandMinutes"]!.AsArray().First(m=>m!["Motion"]!.GetValue<int>()==3)!);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
