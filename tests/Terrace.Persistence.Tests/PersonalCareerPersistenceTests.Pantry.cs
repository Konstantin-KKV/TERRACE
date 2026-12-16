using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static readonly DateOnly PantryMonday=new(2026,8,24);
    private static WorldState PantryWeek(CharacterId claimant, bool order=true, int delay=0, bool employed=false)
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        var group=world.SelectedOrganizationId!.Value;
        Assert.Null(sim.PreviewPantry(group));
        sim.FollowRegionalCrisis(group);
        Assert.Null(sim.PreviewPantry(group));
        sim.BeginPersonalCareer(claimant);
        if (!employed) sim.ChangePersonalEmployment(PersonalEmployment.Unemployed);
        sim.AdvanceTo(PantryMonday.AddDays(delay-5));
        Assert.Null(sim.PreviewPantry(group));
        sim.SetPersonalMode(false);
        var account=world.Organizations[group].Cash;
        var standing=sim.CommunityStanding(group);
        var proposal=sim.PreviewPantry(group)!;
        Assert.True(proposal.CanCollect);
        Assert.False(proposal.CanOrder);
        Assert.Throws<InvalidOperationException>(()=>sim.OrderPantry(proposal.Order));
        var gifts=sim.HoldFundraiser(group,CommunityEventCatalog.FundingPurpose);
        Assert.Equal(30,gifts.Balance);
        var ready=sim.PreviewPantry(group)!;
        Assert.True(ready.CanOrder);
        Assert.Equal(PantryMonday.AddDays(delay),ready.Order.Monday);
        Assert.Throws<InvalidOperationException>(()=>sim.OrderPantry(proposal.Order));
        if (order)
        {
            var paid=sim.OrderPantry(ready.Order);
            Assert.Null(paid.Delivery);
            Assert.Null(sim.PreviewPantry(group));
            Assert.Throws<InvalidOperationException>(()=>sim.OrderPantry(ready.Order));
            var receipt=world.RestrictedFunds.Single(f=>f.Id==paid.Fund);
            Assert.False(receipt.IsOpen);
            Assert.Equal(0m,receipt.Balance);
            var row=Assert.Single(world.Transactions,t=>t.Id==paid.Payment);
            Assert.Equal(-30m,row.Amount);
            Assert.Equal(row.Id,receipt.Movements.Last().TransactionId);
        }
        Assert.Equal(account,world.Organizations[group].Cash);
        Assert.Equal(standing,sim.CommunityStanding(group));
        sim.SetPersonalMode(true);
        return world;
    }

    [Theory]
    [InlineData(true,true,8,0)]
    [InlineData(true,false,0,8)]
    [InlineData(false,true,0,8)]
    public void Pantry_supplies_meet_a_local_shortfall_without_funding_the_player_or_giving_prestige(
        bool resident,bool order,int covered,int missed)
    {
        var id=resident ? CampaignFactory.PilotVeraId : Nikita;
        var world=PantryWeek(id,order);
        var host=world.SelectedOrganizationId!.Value;
        // The group can book travel and community activities autonomously in personal mode.
        var control=PantryWeek(id,order:false);
        var comparison=CampaignSimulator.ForLivePilot(control);
        comparison.AdvanceTo(PantryMonday);
        Assert.Equal(19m,world.PersonalBalance(id));
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var live=store.Load(path);
            var sim=CampaignSimulator.ForLivePilot(live);
            var expected=sim.PreviewHousehold()!;
            Assert.Equal(covered,expected.PantryEstimate);
            Assert.Equal(missed,expected.Shortfall);
            sim.AdvanceTo(PantryMonday);
            Assert.Equal(0m,live.PersonalBalance(id));
            Assert.Equal(control.Organizations[host].Cash,live.Organizations[host].Cash);
            Assert.Equal(covered>0 ? 100 : 95,live.Career!.Health);
            Assert.Equal(comparison.CommunityStanding(host),sim.CommunityStanding(host));
            Assert.Equal(comparison.CrisisHearingEndorsements(host),sim.CrisisHearingEndorsements(host));
            Assert.Equal(control.Collectibles.Count(t=>t.OwnerId==host),live.Collectibles.Count(t=>t.OwnerId==host));
            if (order)
            {
                var h=Assert.Single(live.History,r=>r.Type==DepotPantry.Delivered);
                Assert.Equal(h.Id,live.Pantry!.Delivery);
                Assert.Equal(host,Assert.Single(h.RestrictedTo!));
                Assert.DoesNotContain(id.Value,h.RelatedEntityIds);
                Assert.DoesNotContain(live.Characters[id].Name,h.Description);
            }
            store.Save(live,path,compress:true);
            live=store.Load(path);
            sim=CampaignSimulator.ForLivePilot(live);
            var next=sim.PreviewHousehold()!;
            Assert.Equal(missed,next.LastShortfall);
            Assert.Equal(covered,next.PantryLastWeek);
            Assert.Equal(0,next.PantryEstimate);
            sim.AdvanceTo(PantryMonday.AddDays(7));
            Assert.Equal(27m,sim.PreviewHousehold()!.LastShortfall);
            Assert.Equal(order ? 1 : 0,live.History.Count(h=>h.Type==DepotPantry.Delivered));
        });
    }

    [Fact]
    public void The_pantry_does_not_cover_a_whole_unpaid_bill_or_yield_cash_to_a_solvent_household()
    {
        var recipient=CampaignFactory.PilotVeraId;
        var large=PantryWeek(recipient,delay:7);
        var sim=CampaignSimulator.ForLivePilot(large);
        Assert.Equal(10,sim.PreviewHousehold()!.PantryEstimate);
        sim.AdvanceTo(PantryMonday.AddDays(7));
        Assert.Equal(17,sim.PreviewHousehold()!.LastShortfall);
        Assert.Equal(0,large.PersonalBalance(recipient));
        var solvent=PantryWeek(recipient,employed:true);
        var control=PantryWeek(recipient,order:false,employed:true);
        foreach (var state in new[]{solvent,control})
        {
            var running=CampaignSimulator.ForLivePilot(state);
            Assert.Equal(0,running.PreviewHousehold()!.PantryEstimate);
            running.AdvanceTo(PantryMonday);
        }
        Assert.Equal(control.PersonalBalance(recipient),solvent.PersonalBalance(recipient));
        Assert.Equal(control.Career!.Health,solvent.Career!.Health);
    }

    [Fact]
    public void A_pantry_receipt_cannot_be_duplicated_or_detached_from_gifts_or_the_delivery_day()
    {
        var world=PantryWeek(CampaignFactory.PilotVeraId);
        var order=world.Pantry!;
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            void Reject()
            {
                store.Save(world,path);
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            foreach (var fake in new[]{order with { Fund=default },order with { Monday=order.Monday.AddDays(7) },
                order with { Payment=Guid.Empty },order with { Delivery=order.Order },null})
            {
                world.Pantry=fake;
                Reject();
            }
            world.Pantry=order;
            var fund=world.RestrictedFunds.Single(f=>f.Id==order.Fund);
            var i=world.RestrictedFunds.IndexOf(fund);
            world.RestrictedFunds[i]=fund with {PurposeId="travel"};
            Reject();
            world.RestrictedFunds[i]=fund with {Movements=fund.Movements.Prepend(fund.Movements[0]).ToList(),ClosedOn=null};
            Reject();
            world.RestrictedFunds[i]=fund;
            CampaignSimulator.ForLivePilot(world).AdvanceTo(PantryMonday);
            world.History.RemoveAll(h=>h.Type==DepotPantry.Delivered);
            Reject();
        });
    }
    [Fact]
    public void The_food_drive_and_the_direct_delivery_compete_for_the_same_community_fund()
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        var host=world.SelectedOrganizationId!.Value;
        var crisis=sim.FollowRegionalCrisis(host);
        var gifts=sim.HoldFundraiser(host,CommunityEventCatalog.FundingPurpose);
        sim.AdvanceTo(crisis.AnnouncedOn.AddDays(28));
        var second=sim.HoldFundraiser(host,CommunityEventCatalog.FundingPurpose);
        Assert.Equal(gifts.Id,second.Id);
        Assert.Equal(60,second.Balance);
        var order=sim.PreviewPantry(host)!.Order;
        var day=world.CurrentDate.AddDays(4);
        CommunityFundingOption Option() => sim.PreviewCommunityEvent(host,CommunityEventKind.Charity,
            CommunityEventScale.Local,day).Funding.Single(f=>f.FundId==gifts.Id);
        Assert.Null(Option().UnavailableReason);
        sim.OrderPantry(order);
        Assert.NotNull(Option().UnavailableReason);
        Assert.Throws<InvalidOperationException>(()=>sim.ScheduleCommunityEvent(host,CommunityEventKind.Charity,
            CommunityEventScale.Local,day,gifts.Id));
        Assert.Equal(30,world.RestrictedFunds.Single(f=>f.Id==gifts.Id).Balance);
        sim.AdvanceTo(crisis.EndsOn);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var restored=store.Load(path);
            Assert.Equal(30,restored.RestrictedFunds.Single(f=>f.Id==gifts.Id).Balance);
            Assert.NotNull(restored.Pantry!.Delivery);
            Assert.Null(CampaignSimulator.ForLivePilot(restored).PreviewPantry(host));
        });
    }

    [Fact]
    public void An_unused_weekly_quote_expires_without_spending_gifts_or_extending_the_disruption()
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        var host=world.SelectedOrganizationId!.Value;
        var crisis=sim.FollowRegionalCrisis(host);
        sim.AdvanceTo(crisis.StartsOn);
        var gifts=sim.HoldFundraiser(host,CommunityEventCatalog.FundingPurpose);
        var quote=sim.PreviewPantry(host)!.Order;
        sim.AdvanceTo(quote.Monday);
        Assert.Throws<InvalidOperationException>(()=>sim.OrderPantry(quote));
        Assert.NotNull(sim.PreviewPantry(host));
        sim.AdvanceTo(crisis.EndsOn.AddDays(-1));
        Assert.Null(sim.PreviewPantry(host));
        Assert.Null(world.Pantry);
        Assert.Equal(gifts.Balance,world.RestrictedFunds.Single(f=>f.Id==gifts.Id).Balance);
    }
}
