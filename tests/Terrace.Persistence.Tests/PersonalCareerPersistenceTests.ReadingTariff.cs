using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState ReadingTariff(int delay=2,bool travel=true)
    {
        var world=ReadingExchangeReady();
        var sim=CampaignSimulator.ForLivePilot(world);
        var room=world.OverseasRoom()!.BranchOrganizationId;
        var host=ArchiveVisit.Host;
        var invite=sim.BookReadingVisit(sim.InviteReaders()!);
        sim.AllocateBranchBudget(host,room,(travel?60:0)+35,null);
        world.SelectOrganization(room);
        sim.AnswerReadingVisit(invite,travel);
        sim.AdvanceTo(invite.Day.AddDays(delay));
        var slot=Assert.IsType<EveningDraft>(sim.NextStoryEvening(room));
        var local=sim.ScheduleCommunityEvent(room,CommunityEventKind.Culture,CommunityEventScale.Local,
            slot.Preview.Date,null);
        sim.AdvanceTo(local.EventDate);
        var held=world.CommunityEvents.Single(e=>e.Id==local.Id);
        Assert.Equal(CommunityEventResult.Completed,held.Outcome!.Result);
        Assert.All(ArchiveVisit.Visitors,id=>Assert.Contains(id,held.Outcome.Participants));
        Assert.Null(world.ReadingSeason(room,local.EventDate));
        world.SelectOrganization(host);
        sim.AdvanceTo(new DateOnly(invite.Day.Year+1,1,1));
        Console.WriteLine($"READING-TARIFF first={invite.Day:yyyy-MM-dd} paid return={local.EventDate:yyyy-MM-dd} room={world.Organizations[room].Cash}");
        return CoastsLoad(world);
    }

    [Theory]
    [InlineData("season",30)]
    [InlineData("full",60)]
    [InlineData("early",60)]
    [InlineData("limit",30)]
    [InlineData("late",60)]
    [InlineData("decline",0)]
    public void ReadingTariff_real_paid_return_supports_only_a_timely_regular_date(string option,int expected)
    {
        var w=ReadingTariff();
        var sim=CampaignSimulator.ForLivePilot(w);
        var room=w.OverseasRoom()!.BranchOrganizationId;
        var old=w.ArchiveVisits.Single();
        var rate=Assert.IsType<ReadingConcessionProof>(w.ReadingSeason(room,w.CurrentDate));
        Assert.Equal(w.History.Single(e=>e.Type==ArchiveVisit.Report).Id,rate.Exchange);
        var local=w.CommunityEvents.Last(e=>e.OrganizationId==room);
        Assert.Equal(local.Outcome!.HistoryId,rate.Local);
        Assert.Equal(rate,w.ReadingSeason(room,new DateOnly(2027,6,30)));
        Assert.Null(w.ReadingSeason(room,new DateOnly(2027,7,1)));
        if(option=="season") MotionSlot(w,"spring");
        var quote=option=="early" ? sim.InviteReturningReaders() : sim.InviteReaders();
        var trip=sim.BookReadingVisit(Assert.IsType<ReadingInvitation>(quote));
        w.SelectOrganization(room);
        if(option is "limit" or "late")
            sim.AdvanceTo(trip.Day.AddDays(option=="limit"?-6:-5));
        var cash=w.Organizations[room].Cash;
        var count=w.Transactions.Count;
        if(option is "late" or "early")
        {
            Assert.Null(w.ReadingConcession(trip,w.CurrentDate));
            Assert.Throws<InvalidOperationException>(()=>sim.AnswerReadingVisit(trip,true,true));
        }
        else Assert.Equal(rate,w.ReadingConcession(trip,w.CurrentDate));
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerReadingVisit(trip,false,true));
        Assert.Equal(count,w.Transactions.Count);
        var paid=sim.AnswerReadingVisit(trip,option!="decline",expected==30);
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerReadingVisit(trip,true,true));
        Assert.Equal(expected,paid.PaidFare());
        Assert.Equal(cash-expected,w.Organizations[room].Cash);
        Assert.Equal(expected==30?rate:null,paid.Answer!.Concession);
        Assert.Equal(count+(expected==0?0:1),w.Transactions.Count);
        if(expected>0) Assert.Contains(paid.Fare(),w.Transactions);
        var copy=CoastsLoad(w);
        var play=CampaignSimulator.ForLivePilot(copy);
        play.AdvanceTo(trip.Day);
        var saved=CoastsLoad(copy);
        Assert.Equal(old,saved.ArchiveVisits[0]);
        Assert.Equal(expected==0?VisitOutcome.HostOnly:VisitOutcome.Shared,saved.ArchiveVisits.Last().Result);
        if(option!="season") return;
        CheckReadingTariff(saved);
        CampaignSimulator.ForLivePilot(saved).AdvanceTo(new DateOnly(2031,12,30));
        var past=CoastsLoad(saved);
        Assert.Equal(rate,past.ArchiveVisits[1].Answer!.Concession);
        Assert.Contains(paid.Fare(),past.Transactions);
        Assert.Null(past.ReadingSeason(room,past.CurrentDate));
        MotionSlot(past,"old-rate");
    }

    [Theory]
    [InlineData(true,89)]
    [InlineData(false,2)]
    public void ReadingTariff_requires_both_hosts_and_a_timely_follow_up(bool travel,int delay)
    {
        var w=ReadingTariff(delay,travel);
        var room=w.OverseasRoom()!.BranchOrganizationId;
        Assert.Null(w.ReadingSeason(room,w.CurrentDate));
        var sim=CampaignSimulator.ForLivePilot(w);
        var visit=sim.BookReadingVisit(sim.InviteReaders()!);
        w.SelectOrganization(room);
        Assert.Equal(VisitBlock.Closed,sim.VisitAnswerBlock(visit,true,true));
        Assert.Equal(VisitBlock.None,sim.VisitAnswerBlock(visit,true));
    }

    [Fact]
    public void ReadingTariff_paid_food_drive_leaves_enough_only_for_the_returning_readers()
    {
        var world=ReadingTariff(88);
        var room=world.OverseasRoom()!.BranchOrganizationId;
        var sim=CampaignSimulator.ForLivePilot(world);
        var quote=Assert.IsType<ReadingInvitation>(sim.InviteReaders());
        var trip=sim.BookReadingVisit(quote);
        world.SelectOrganization(room);
        var drive=sim.ScheduleCommunityEvent(room,CommunityEventKind.Charity,CommunityEventScale.Local,
            world.CurrentDate.AddDays(3),null);
        Assert.Equal(60m,drive.Cost);
        Assert.Equal(48m,world.Organizations[room].Cash);
        Assert.Equal(VisitBlock.Cash,sim.VisitAnswerBlock(trip,true));
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerReadingVisit(trip,true));
        Assert.Equal(VisitBlock.None,sim.VisitAnswerBlock(trip,true,true));
        MotionSlot(world,"drive-first");
        var fare=sim.AnswerReadingVisit(trip,true,true);
        Assert.Equal(18m,world.Organizations[room].Cash);
        sim.AdvanceTo(trip.Day);
        var saved=CoastsLoad(world);
        Assert.Contains(fare.Fare(),saved.Transactions);
        Assert.Equal(VisitOutcome.Shared,saved.ArchiveVisits.Last().Result);
        Assert.Equal(CommunityEventResult.Completed,saved.CommunityEvents.Single(e=>e.Id==drive.Id).Outcome!.Result);
    }

    private static void CheckReadingTariff(WorldState saved)
    {
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(saved,path,compress:false);
            var original=File.ReadAllText(path);
            foreach(var change in new[]{"Version","Remove","Exchange","Local","Charge","Late"})
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(300,j["FormatVersion"]!.GetValue<int>());
                var visit=j["ArchiveVisits"]![1]!;
                var answer=visit["Answer"]!;
                if(change=="Version") j["FormatVersion"]=299;
                else if(change=="Remove") answer.AsObject().Remove("Concession");
                else if(change=="Charge") j["Transactions"]!.AsArray().Last(t=>
                    t!["Category"]!.GetValue<string>()==ArchiveVisit.Account)!["Amount"]=-60m;
                else if(change=="Late") answer["On"]=saved.ArchiveVisits[1].Day.AddDays(-4).ToString("yyyy-MM-dd");
                else answer["Concession"]![change]=visit["Reply"]!.DeepClone();
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
