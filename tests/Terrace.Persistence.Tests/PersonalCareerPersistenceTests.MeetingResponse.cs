using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData("kept",2)]
    [InlineData("short",-2)]
    [InlineData("repair",1)]
    [InlineData("silent",0)]
    public void MeetingResponse_only_public_results_reach_the_returning_audience(string path,int effect)
    {
        var (w,owner,trip)=PauseAtDesk(99);
        var guest=w.PauseCase()!.Other;
        var sim=CampaignSimulator.ForLivePilot(w);
        var start=w.CurrentDate;
        sim.ReplyToProgramme(sim.ProgrammeReplies(owner,guest).Single(r=>r.Reply==StandReply.Decline));
        if(path!="silent")
            sim.ScheduleCommunityEvent(owner,CommunityEventKind.Culture,
                path=="kept"?CommunityEventScale.Local:CommunityEventScale.Open,start.AddDays(4),null);
        sim.AdvanceTo(start.AddDays(5));
        if(path=="repair")
            sim.ScheduleCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,start.AddDays(11),null);
        sim.AdvanceTo(start.AddDays(13));
        Assert.Throws<InvalidOperationException>(()=>sim.HoldOpenMeeting(owner,guest));
        sim.AdvanceTo(start.AddDays(14));
        var world=ReopenMotion(w);
        MotionSlot(world,path);
        var before=world.Organizations[owner].Cash;
        var old=world.OrganizationRelationships.Single(r=>r.From==guest && r.To==owner);
        var own=world.OrganizationRelationships.Single(r=>r.From==owner && r.To==guest);
        var live=CampaignSimulator.ForLivePilot(world);
        var meeting=live.HoldOpenMeeting(owner,guest);
        var response=meeting.Response;
        Assert.Equal(effect,response?.ReliabilityChange()??0);
        Assert.Equal(before-50,world.Organizations[owner].Cash);
        Assert.Equal(old.Reliability+effect,world.OrganizationRelationships.Single(r=>r.From==guest && r.To==owner).Reliability);
        Assert.Equal(own.Reliability,world.OrganizationRelationships.Single(r=>r.From==owner && r.To==guest).Reliability);
        Assert.True(world.SitsOut(owner,trip,Mikhail));
        if(effect!=0)
        {
            Assert.Equal(world.CommunityEvents[0].Outcome!.HistoryId,response!.First);
            Assert.Equal(world.PauseCase()!.Meeting,response.Earlier);
            Assert.Equal(path=="repair",response.Repair.HasValue);
            Assert.Equal(response,live.ViewIceberg(owner,guest).AboveSurface.Single(e=>e.Record==meeting.Id).Response);
            Assert.DoesNotContain("Mikhail",meeting.Description);
            Assert.Throws<InvalidDataException>(()=>ReopenMotion(world,j=>j["FormatVersion"]=287,288));
            var index=world.History.FindIndex(h=>h.Id==meeting.Id);
            Assert.Throws<InvalidDataException>(()=>ReopenMotion(world,j=>j["History"]![index]!["Response"]=null,288));
            Assert.Throws<InvalidDataException>(()=>ReopenMotion(world,j=>
                j["History"]![index]!["Response"]!["First"]!["Value"]=world.PauseCase()!.Latest().Record.Value,288));
        }
        live.AdvanceTo(start.AddDays(28));
        Assert.Null(live.HoldOpenMeeting(owner,guest).Response);
        Assert.Equal(old.Reliability+effect,world.OrganizationRelationships.Single(r=>r.From==guest && r.To==owner).Reliability);
        live.AdvanceTo(start.AddYears(5));
        Assert.Equal(response,ReopenMotion(world).History.Single(h=>h.Id==meeting.Id).Response);
    }

    [Fact]
    public void MeetingResponse_one_public_result_does_not_move_every_audience()
    {
        var world=CampaignStories.Create(99,OpeningKind.FirstSeason);
        var host=world.Opening!.Group;
        var guests=world.Organizations.Keys.Where(g=>g!=host && !world.IsDissolved(g)).Take(2).ToArray();
        Assert.Equal(2,guests.Length);
        var sim=CampaignSimulator.ForLivePilot(world);
        var day=world.CurrentDate;
        var original=sim.HoldOpenMeeting(host,guests[0]);
        var reading=sim.ScheduleCommunityEvent(host,CommunityEventKind.Culture,CommunityEventScale.Local,
            FreeCupDate(world,host,4),null);
        sim.AdvanceTo(day.AddDays(14));
        var after=ReopenMotion(world);
        var live=CampaignSimulator.ForLivePilot(after);
        var fresh=live.HoldOpenMeeting(host,guests[1]);
        var known=live.HoldOpenMeeting(host,guests[0]);
        Assert.Null(fresh.Response);
        Assert.Equal(original.Id,known.Response!.Earlier);
        var result=after.CommunityEvents.Single(e=>e.Id==reading.Id).Outcome!;
        Assert.Equal(result.HistoryId,known.Response.First);
        foreach(var guest in guests) Assert.NotNull(live.HistoryTextFor(result.HistoryId,guest));
        Assert.Equal(known.Response,ReopenMotion(after).History.Single(h=>h.Id==known.Id).Response);
    }

    [Fact]
    public void MeetingResponse_an_unrelated_reading_cannot_repair_a_food_drive()
    {
        var (w,owner,_)=PauseAtDesk(99);
        var guest=w.PauseCase()!.Other;
        var sim=CampaignSimulator.ForLivePilot(w);
        var day=w.CurrentDate;
        sim.ScheduleCommunityEvent(owner,CommunityEventKind.Charity,CommunityEventScale.Local,day.AddDays(4),null);
        sim.AdvanceTo(day.AddDays(5));
        sim.ScheduleCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,day.AddDays(11),null);
        sim.AdvanceTo(day.AddDays(14));
        Assert.Equal(CommunityEventResult.Completed,w.CommunityEvents[1].Outcome!.Result);
        var held=sim.HoldOpenMeeting(owner,guest);
        Assert.Equal(-2,held.Response!.ReliabilityChange());
        Assert.Null(held.Response.Repair);
        Assert.Equal(held.Response,ReopenMotion(w).History.Single(h=>h.Id==held.Id).Response);
    }

    [Theory]
    [InlineData(90,2)]
    [InlineData(91,0)]
    public void MeetingResponse_expiry_is_inclusive_for_a_completed_cup(int days,int delta)
    {
        var (w,owner,_)=PauseAtDesk(18);
        var guest=w.PauseCase()!.Other;
        var live=CampaignSimulator.ForLivePilot(w);
        var start=w.CurrentDate;
        live.ReplyToProgramme(live.ProgrammeReplies(owner,guest).Single(r=>r.Reply==StandReply.Sport));
        live.AdvanceTo(start.AddDays(days));
        Assert.Equal(StandReply.Played,w.PauseCase()!.Latest().Reply);
        var meeting=live.HoldOpenMeeting(owner,guest);
        Assert.Equal(delta,meeting.Response?.ReliabilityChange()??0);
        Assert.Equal(meeting.Response,ReopenMotion(w).History.Single(h=>h.Id==meeting.Id).Response);
    }
}
