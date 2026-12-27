using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState ReadingExchangeReady()
    {
        var world=StandStartWorld(0);
        var room=world.OverseasRoom()!.BranchOrganizationId;
        var sim=CampaignSimulator.ForLivePilot(world);
        Assert.Null(sim.InviteReaders());
        sim.AllocateBranchBudget(ArchiveVisit.Host,room,35,null);
        world.SelectOrganization(room);
        var evening=sim.NextRoomEvening(room)!;
        sim.ScheduleCommunityEvent(room,CommunityEventKind.Culture,CommunityEventScale.Local,evening.Date,null);
        sim.AdvanceTo(evening.Date.AddDays(1));
        sim.PostArchiveLetter(room,sim.NextArchiveLetter(room)!);
        world.SelectOrganization(ArchiveVisit.Host);
        return CoastsLoad(world);
    }

    [Theory]
    [InlineData("travel",VisitOutcome.Shared)]
    [InlineData("decline",VisitOutcome.HostOnly)]
    [InlineData("timeout",VisitOutcome.HostOnly)]
    [InlineData("withdraw",VisitOutcome.MissedJourney)]
    [InlineData("quorum",VisitOutcome.NoQuorum)]
    public void ReadingVisit_resolves_two_real_budgets_contacts_and_a_separate_collective_mandate(string path,VisitOutcome expected)
    {
        var world=ReadingExchangeReady();
        var sim=CampaignSimulator.ForLivePilot(world);
        var host=ArchiveVisit.Host;
        var room=world.OverseasRoom()!.BranchOrganizationId;
        var initial=world.Organizations[host].Cash;
        var initialMandate=world.Compact(host);
        var invited=Assert.IsType<ReadingInvitation>(sim.InviteReaders());
        Assert.Equal(35m,invited.Cost);
        if(path=="travel") SavePriorities(world,"visit");
        Assert.Throws<InvalidOperationException>(()=>sim.BookReadingVisit(invited with {Cost=0}));
        var night=sim.BookReadingVisit(invited);
        Assert.Throws<InvalidOperationException>(()=>sim.BookReadingVisit(invited));
        Assert.Equal(initial-35m,world.Organizations[host].Cash);
        Assert.Equal(VisitBlock.Closed,sim.VisitAnswerBlock(night,true));
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        world.SelectOrganization(room);
        Assert.Equal(VisitBlock.Cash,sim.VisitAnswerBlock(night,true));
        Assert.Throws<InvalidOperationException>(()=>sim.AnswerReadingVisit(night,true));
        var paid=path is "travel" or "withdraw" or "quorum";
        if(paid)
        {
            world.SelectOrganization(host);
            sim.AllocateBranchBudget(host,room,ArchiveVisit.TravelCost,null);
            world.SelectOrganization(room);
            Assert.Equal(VisitBlock.None,sim.VisitAnswerBlock(night,true));
            var receipt=sim.AnswerReadingVisit(night,true);
            Assert.Equal(0m,world.Organizations[room].Cash);
            Assert.Equal(receipt.Fare(),Assert.Single(world.Transactions,t=>t.Category==ArchiveVisit.Account));
            Assert.Throws<InvalidOperationException>(()=>sim.AnswerReadingVisit(night,true));
            Assert.Throws<InvalidOperationException>(()=>sim.ScheduleCommunityEvent(room,CommunityEventKind.Charity,
                CommunityEventScale.Local,night.Day,null));
            Assert.True(world.ReadingJourney(ArchiveLetter.Printer,night.Day.AddDays(-1)));
            Assert.False(world.ReadingJourney(ArchiveLetter.Reader,night.Day));
            if(path=="withdraw") sim.ChangeMembershipStatus(room,ArchiveLetter.Printer,MembershipStatus.FormerMember);
            if(path=="quorum")
            {
                world.SelectOrganization(host);
                for(int i=1;i<=3;i++)
                    sim.ChangeMembershipStatus(host,ArchiveLetter.Home.Founder(i),MembershipStatus.FormerMember);
            }
        }
        else if(path=="decline")
        {
            sim.AnswerReadingVisit(night,false);
            Assert.Throws<InvalidOperationException>(()=>sim.AnswerReadingVisit(night,false));
        }
        else
        {
            sim.AdvanceTo(night.Day.AddDays(-2));
            Assert.Equal(VisitBlock.NoTime,sim.VisitAnswerBlock(night,false));
            Assert.Throws<InvalidOperationException>(()=>sim.AnswerReadingVisit(night,false));
        }
        world=CoastsLoad(world);
        var trust=world.Relationships.Single(t=>t.From==ArchiveLetter.Printer && t.To==ArchiveLetter.Editor).Trust;
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(night.Day);
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(night.Day.AddDays(2));
        var copy=CoastsLoad(world);
        var done=Assert.Single(copy.ArchiveVisits);
        Assert.Equal(expected,done.Result);
        Assert.Equal(paid?1:0,copy.Transactions.Count(t=>t.Category==ArchiveVisit.Account));
        Assert.Equal(initialMandate,copy.Compact(host));
        Assert.True(copy.CollectivePaused(room));
        Assert.DoesNotContain(copy.PassportStamps,s=>ArchiveVisit.Visitors.Contains(s.CharacterId));
        Assert.Equal(trust+(expected==VisitOutcome.Shared?4:0),
            copy.Relationships.Single(t=>t.From==ArchiveLetter.Printer && t.To==ArchiveLetter.Editor).Trust);
        var paper=Assert.Single(copy.History,h=>h.Type==ArchiveVisit.Report);
        Assert.Equal(new[]{host,room},paper.RestrictedTo);
        Assert.Null(sim.HistoryTextFor(paper.Id,Charter(302).Group));
        Assert.Equal(expected==VisitOutcome.NoQuorum?0:1,copy.Collectibles.Count(c=>c.SourceEventId==night.Night && c.OwnerId==host));
        copy.SelectOrganization(host);
        Assert.Null(CampaignSimulator.ForLivePilot(copy).InviteReaders());
        if(path=="travel") CheckVisitSave(copy);
    }

    private static void CheckVisitSave(WorldState world)
    {
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path,compress:false);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode> edit)
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(225,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject(j=>j["FormatVersion"]=224);
            Reject(j=>j.AsObject().Remove("ArchiveVisits"));
            Reject(j=>j["ArchiveVisits"]![0]!["Result"]=(int)VisitOutcome.MissedJourney);
            Reject(j=>j["ArchiveVisits"]![0]!["Answer"]=null);
            Reject(j=>j["Transactions"]!.AsArray().Single(t=>t!["Category"]!.GetValue<string>()==ArchiveVisit.Account)!["Amount"]=-1);
            Reject(j=>j["History"]!.AsArray().Single(h=>h!["Type"]!.GetValue<string>()==ArchiveVisit.Report)!["RestrictedTo"]=null);
        });
    }
}
