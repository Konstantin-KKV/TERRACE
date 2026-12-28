using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GroundHeritageTests
{
    [Fact]
    public void FoodCall_pays_only_the_shortfall_and_records_understaffing_without_an_extra_charge()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var fund=sim.HoldFundraiser(owner,DepotPantry.Appeal);
        Assert.Equal(30m,fund.Balance);
        var start=world.CurrentDate;
        sim.AdvanceTo(start.AddDays(28));
        var day=world.CurrentDate.AddDays(4);
        var quote=sim.PreviewFoodCall(owner,CommunityEventScale.Local,day,false)!;
        Assert.NotNull(quote);
        Assert.Equal(30m,quote.Prior);
        Assert.Equal(30m,quote.Pledged);
        var call=sim.AskForFood(quote);
        sim.AdvanceTo(day);
        var paid=Assert.Single(world.FoodCalls);
        Assert.Equal(30m,paid.Received);
        var drive=Assert.Single(world.CommunityEvents,e=>e.OrganizationId==owner);
        Assert.Equal(CommunityEventResult.Understaffed,drive.Outcome!.Result);
        Assert.Equal(0,drive.Outcome.Impact);
        Assert.Equal(fund.Id,drive.FundId);
        Assert.Equal(0m,world.RestrictedFunds.Single(f=>f.Id==fund.Id).Balance);
        Saved(world,(p,store)=>Assert.Equal(paid.Received,Assert.Single(store.Load(p).FoodCalls).Received));
    }

    [Theory]
    [InlineData(true,true,false,DriveDecision.Open)]
    [InlineData(false,true,false,DriveDecision.Reduced)]
    [InlineData(false,false,false,DriveDecision.Short)]
    [InlineData(true,false,true,DriveDecision.Cancelled)]
    public void FoodCall_real_rosters_control_size_booking_and_reconciled_receipts(bool large,bool reduce,bool cancel,DriveDecision result)
    {
        var world=large ? CampaignStories.Create(99,OpeningKind.Tidegate) : CampaignFactory.CreateTwoDivisionCampaign(99);
        var owner=CampaignFactory.TidegateRopeCrewId;
        if(!large) world.SelectOrganization(owner);
        var sim=CampaignSimulator.ForLivePilot(world);
        var cash=world.Organizations[owner].Cash;
        var day=world.CurrentDate.AddDays(6);
        var quote=sim.PreviewFoodCall(owner,CommunityEventScale.Open,day,reduce)!;
        Assert.NotNull(quote);
        Assert.Equal(large ? 90 : 60,quote.Pledged);
        var count=world.Transactions.Count;
        if (!large && reduce && Environment.GetEnvironmentVariable("TERRACE_QA_FOOD_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,"four.json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(world,path,compress:false);
        }
        var call=sim.AskForFood(quote);
        Assert.Equal(count,world.Transactions.Count);
        Assert.Throws<InvalidOperationException>(()=>sim.HoldFundraiser(owner,DepotPantry.Appeal));
        Assert.Throws<InvalidOperationException>(()=>sim.AskForFood(quote));
        Assert.Throws<InvalidOperationException>(()=>sim.ScheduleCommunityEvent(owner,CommunityEventKind.Charity,
            CommunityEventScale.Open,day,null));
        if(cancel) sim.CancelFoodCall(owner,call.Record);
        Saved(world,(p,store)=>
        {
            var active=store.Load(p);
            var run=CampaignSimulator.ForLivePilot(active);
            run.AdvanceTo(call.Due);
            var held=Assert.Single(active.FoodCalls);
            Assert.Equal(result,held.Answer!.Decision);
            Assert.Throws<InvalidOperationException>(()=>run.CancelFoodCall(owner,call.Record));
            Assert.Equal(cash,active.Organizations[owner].Cash);
            if(result is DriveDecision.Short or DriveDecision.Cancelled)
            {
                Assert.Empty(active.RestrictedFunds);
                Assert.Equal(0m,held.Received);
                Assert.Empty(held.Donors());
                Assert.Empty(active.CommunityEvents);
                Assert.Null(run.PreviewFoodCall(owner,call.Scale,day.AddDays(10),false));
            }
            else
            {
                var drive=Assert.Single(active.CommunityEvents);
                var gifts=Assert.Single(active.RestrictedFunds);
                Assert.Equal(large ? 90m : 60m,held.Received);
                Assert.Equal(held.Received,drive.Cost);
                Assert.Equal(held.Donors().Length*15,held.Received);
                Assert.Equal(held.Answer.Booking,drive.Id);
                Assert.Equal(held.Answer.Scale,drive.Scale);
                Assert.False(gifts.IsOpen);
                Assert.Equal(0m,gifts.Balance);
                Assert.Equal(held.Received,Assert.Single(active.Transactions,t=>t.Id==held.Answer.Donation).Amount);
                Assert.Equal(-drive.Cost,Assert.Single(active.Transactions,t=>t.Id==drive.TransactionId).Amount);
                Assert.NotNull(run.FundraiserUnavailableReason(owner,DepotPantry.Appeal));
                run.AdvanceTo(day);
                var done=Assert.Single(active.CommunityEvents).Outcome!;
                Assert.Equal(CommunityEventResult.Completed,done.Result);
                Assert.True(done.Impact>0);
                Console.WriteLine($"DRIVE {result} pledge={held.Pledged} paid={held.Received} delivered={done.Impact}");
            }
            store.Save(active,p);
            var text=File.ReadAllText(p);
            Assert.Equal(259,JsonNode.Parse(text)!["FormatVersion"]!.GetValue<int>());
            var restored=store.Load(p);
            Assert.Equal(held.Donors(),Assert.Single(restored.FoodCalls).Donors());
            Assert.Equal(active.Transactions,restored.Transactions);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(text)!;
                change(root,root["FoodCalls"]![0]!);
                File.WriteAllText(p,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(p));
            }
            Reject((node,_)=>node["FormatVersion"]=258);
            Reject((node,_)=>node["FoodCalls"]=null);
            Reject((_,entry)=>entry["Signers"]![0]!["Value"]=Guid.Empty);
            Reject((_,entry)=>entry["Answer"]!["Decision"]=999);
            Reject((_,entry)=>entry["Answer"]!["Donation"]=Guid.Empty);
            Reject((_,entry)=>entry["Prior"]=15);
            if(!cancel) Reject((_,entry)=>entry["Answer"]=null);
        });
    }

    [Fact]
    public void FoodCall_volunteer_loss_after_signing_cannot_take_a_gift_from_a_departed_member()
    {
        var world=CampaignFactory.CreateTwoDivisionCampaign(99);
        var owner=CampaignFactory.TidegateRopeCrewId;
        world.SelectOrganization(owner);
        var sim=CampaignSimulator.ForLivePilot(world);
        var call=sim.AskForFood(sim.PreviewFoodCall(owner,CommunityEventScale.Local,world.CurrentDate.AddDays(5),false)!);
        sim.ChangeMembershipStatus(owner,call.Signers[^1],MembershipStatus.InactiveMember);
        sim.AdvanceTo(call.Due);
        var result=Assert.Single(world.FoodCalls).Answer!;
        Assert.Equal(DriveDecision.Short,result.Decision);
        Assert.Equal(3,result.Confirmed.Length);
        Assert.Empty(world.RestrictedFunds);
        Saved(world,(p,store)=>Assert.Equal(0m,Assert.Single(store.Load(p).FoodCalls).Received));
    }
}
