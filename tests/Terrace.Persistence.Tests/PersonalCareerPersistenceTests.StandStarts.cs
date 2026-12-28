using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState StandStartWorld(int slot)
    {
        if(slot!=0) return CircuitStarts.CreateCountry(CircuitStarts.Belarus,99,Charter(slot).Group);
        var w=BerlinCopies();
        var sim=CampaignSimulator.ForLivePilot(w);
        Assert.DoesNotContain(sim.SupporterStarts(),o=>o.Route==StartingRoute.OverseasArchivist);
        Assert.Contains(sim.SupporterStarts(),o=>o.Person==ArchiveLetter.Curator && o.Route==StartingRoute.Casual);
        Assert.True(sim.FoundBranch(ArchiveLetter.Home.Group,ArchiveLetter.Site,ArchiveLetter.Curator,BranchAutonomy.SelfGoverning));
        return CoastsLoad(w);
    }

    [Theory]
    [InlineData(302,StartingRoute.DormantMember,"Kiril Savich")]
    [InlineData(311,StartingRoute.YoungCreator,"Katsiaryna Luzh")]
    [InlineData(0,StartingRoute.OverseasArchivist,"Nina Rudak")]
    [InlineData(301,StartingRoute.RevivalOrganizer,"Volha Melnik")]
    public void StandStart_opens_real_paired_work_during_abstention(int slot,StartingRoute role,string name)
    {
        var world=StandStartWorld(slot);
        var sim=CampaignSimulator.ForLivePilot(world);
        var start=sim.SupporterStarts().Single(o=>o.Route==role && world.Characters[o.Person].Name==name);
        var group=start.Group!.Value;
        Assert.True(world.CollectivePaused(group));
        Assert.Equal(start.Status,world.Organizations[group].Members[start.Person]);
        SavePriorities(world,role.ToString());
        var ties=world.Relationships.ToArray();
        var treasury=world.Organizations[group].Cash;
        sim.BeginFromRoute(start,SupporterStart.Contract(role),new(Aim:SupporterStart.Aim(role)));
        Assert.Equal(ties,world.Relationships);
        var first=Assert.IsType<OpeningShiftOffer>(sim.FirstStandShift(group));
        Assert.Null(first.Partner);
        Assert.Null(first.Conversation!.UnavailableReason);
        Assert.True(start.CanPair(first.Peer));
        var free=sim.PersonalFreeHours(world.CurrentDate);
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,first.Peer);
        Assert.Equal(free-2,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Null(sim.FirstStandShift(group)?.Partner);
        Assert.Contains(world.Relationships,r=>r.From==first.Peer && r.To==start.Person && r.IsKnown);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        Assert.Equal(start,world.Career!.StartAs);
        var next=Assert.IsType<OpeningShiftOffer>(sim.FirstStandShift(group));
        Assert.NotNull(next.Partner);
        Assert.Equal(first.Peer,next.Peer);
        var solo=CoastsLoad(world);
        var other=CampaignSimulator.ForLivePilot(solo);
        other.DoCareerChoice(CareerCommitmentKind.HelpGroup,group);
        Assert.Null(other.FirstStandShift(group));
        int before=world.Career.Health;
        free=sim.PersonalFreeHours(world.CurrentDate);
        Assert.Throws<InvalidOperationException>(()=>sim.WorkFirstShift(next with {Partner=next.Partner! with {Cost=0}}));
        var work=sim.WorkFirstShift(next);
        Assert.Equal(free-3,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(before-next.SoloCost,solo.Career!.Health);
        Assert.Equal(before-next.SoloCost/2,world.Career.Health);
        Assert.Equal(treasury,world.Organizations[group].Cash);
        Assert.Equal(solo.Career.Reputation,world.Career.Reputation);
        Assert.Throws<InvalidOperationException>(()=>sim.WorkFirstShift(next));
        Assert.Throws<InvalidOperationException>(()=>sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,next.Peer));
        var copy=CoastsLoad(world);
        Assert.True(copy.CollectivePaused(group));
        Assert.Empty(Assert.Single(copy.History,h=>h.Type==OpeningPartner.Evidence).RestrictedTo!);
        Assert.Equal(next.Partner,copy.Career!.Commitments.Single(a=>a.RecordId==work.RecordId).OpeningPair);
        var play = CampaignSimulator.ForLivePilot(copy);
        var proof = play.ReadContactBook(start.Person,next.Peer)!;
        Assert.Single(proof.Sources,row=>row.Source==work.RecordId && row.Reason==ContactSource.FirstShift && row.Worked);
        Assert.Equal(1,proof.Cooperation);
        Assert.Equal(0,other.ReadContactBook(start.Person,next.Peer)!.Cooperation);
        Assert.Null(play.ReadContactBook(next.Peer,start.Person));
        Assert.False(play.CanReviewShift(work));
        if(slot==311) MotionSlot(copy,"firstshift");
        Assert.DoesNotContain(copy.PassportStamps,s=>s.CharacterId==start.Person);
        if(slot==301)
        {
            WithSave(path=>
            {
                var store=new JsonCampaignStore();
                store.Save(copy,path,compress:false);
                var clean=File.ReadAllText(path);
                void Reject(Action<JsonNode> edit)
                {
                    var json=JsonNode.Parse(clean)!;
                    Assert.Equal(224,json["FormatVersion"]!.GetValue<int>());
                    edit(json);
                    File.WriteAllText(path,json.ToJsonString());
                    Assert.Throws<InvalidDataException>(()=>store.Load(path));
                }
                Reject(j=>j["FormatVersion"]=223);
                Reject(j=>j["PersonalCareer"]!["Commitments"]![1]!["OpeningPair"]!["Cost"]=1);
                Reject(j=>j["PersonalCareer"]!["Commitments"]![1]!.AsObject().Remove("OpeningPair"));
                Reject(j=>j["History"]!.AsArray().Single(h=>h!["Type"]!.GetValue<string>()==OpeningPartner.Evidence)!["RestrictedTo"]=null);
            });
        }
    }

    [Theory]
    [InlineData(StartingRoute.Casual)]
    [InlineData(StartingRoute.Volunteer)]
    public void StandStart_also_supports_ordinary_and_experienced_volunteers_without_taking_office(StartingRoute route)
    {
        var world=BerlinCopies();
        var sim=CampaignSimulator.ForLivePilot(world);
        var group=ArchiveLetter.Home.Group;
        var offer=sim.SupporterStarts(ArchiveLetter.Club).First(o=>o.Route==route &&
            (route==StartingRoute.Casual ? o.Person==ArchiveLetter.Curator : o.Group==group));
        var authority=world.Organizations[group].LeaderId;
        if(route==StartingRoute.Volunteer)
            Assert.Contains(world.CommunityEvents,e=>e.Outcome?.Participants.Contains(offer.Person)==true);
        else Assert.Null(offer.Group);
        var cash=world.Organizations[group].Cash;
        sim.BeginFromRoute(offer,SupporterStart.Contract(route),new(Aim:CareerAim.Community));
        var free=sim.PersonalFreeHours(world.CurrentDate);
        sim.DoPersonalActivity(PersonalActionKind.Volunteer);
        Assert.True(sim.PersonalFreeHours(world.CurrentDate)<free);
        Assert.Null(sim.FirstStandShift(group));
        var copy=CoastsLoad(world);
        Assert.Equal(offer,copy.Career!.StartAs);
        Assert.Equal(authority,copy.Organizations[group].LeaderId);
        Assert.Equal(cash,copy.Organizations[group].Cash);
        Assert.Null(copy.OverseasRoom());
        Assert.True(copy.CollectivePaused(group));
    }

    [Fact]
    public void StandStart_does_not_invent_an_office_or_reserve_a_colleague_after_the_window()
    {
        var world=StandStartWorld(302);
        var sim=CampaignSimulator.ForLivePilot(world);
        var start=sim.SupporterStarts().Single(o=>o.Route==StartingRoute.DormantMember && world.Characters[o.Person].Name=="Kiril Savich");
        var group=start.Group!.Value;
        Assert.Throws<InvalidOperationException>(()=>sim.BeginFromRoute(start with {Route=StartingRoute.RevivalOrganizer},CareerOpening.Regular,new()));
        sim.BeginFromRoute(start,CareerOpening.Regular,new());
        var first=sim.FirstStandShift(group)!;
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,first.Peer);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        var active=sim.FirstStandShift(group)!;
        Assert.NotNull(active.Partner);
        var busy=CampaignSimulator.ForLivePilot(CoastsLoad(world));
        busy.DoCareerChoice(CareerCommitmentKind.MeetSupporter,group,first.Peer);
        Assert.Null(busy.FirstStandShift(group)?.Partner);
        Assert.Throws<InvalidOperationException>(()=>busy.WorkFirstShift(active));
        var leaving=CampaignSimulator.ForLivePilot(CoastsLoad(world));
        leaving.DoCareerChoice(CareerCommitmentKind.Resign,group);
        Assert.Null(leaving.FirstStandShift(group));
        Assert.Throws<InvalidOperationException>(()=>leaving.WorkFirstShift(active));
        sim.AdvanceTo(world.Career!.StartedOn.AddDays(OpeningPartner.Days));
        Assert.Null(sim.FirstStandShift(group));
        Assert.Throws<InvalidOperationException>(()=>sim.WorkFirstShift(active));
        Assert.Null(CampaignSimulator.ForLivePilot(CoastsLoad(world)).FirstStandShift(group));
    }
}
