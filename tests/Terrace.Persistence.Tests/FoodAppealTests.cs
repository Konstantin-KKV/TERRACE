using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GroundHeritageTests
{
    [Fact]
    public void FoodAppeal_never_augments_the_print_budget_or_a_private_wallet()
    {
        var world=CampaignStories.Create(99,OpeningKind.Drummers);
        var sim=CampaignSimulator.ForLivePilot(world);
        var owner=world.Opening!.Group;
        var artist=world.Opening.Recorder;
        var stripe=new DesignElement(DesignElementKind.Cards,0,0,1,6,DesignColour.Red,DesignMaterial.Card)
            { SecondaryColour=DesignColour.White,LayerId=world.NextDeterministicGuid() };
        var design=sim.SaveStandDesign(owner,null,"Tannery",StandSurface.LowerId,[stripe],artist);
        var proof=new GoodsProof(design.Id,1,GoodsKind.Shirt,false,DesignColour.Red,DesignColour.White,"Tannery",artist);
        var ordinary=world.Organizations[owner].Cash;
        var fund=sim.HoldFundraiser(owner,DepotPantry.Appeal);
        var offer=sim.QuoteGoods(owner,proof,6);
        Assert.Equal(GoodsLimit.Funds,offer.Limit);
        Assert.True(offer.CashAfter<0 && offer.CashAfter+fund.Balance>=0);
        var movements=world.Transactions.ToArray();
        Assert.Throws<InvalidOperationException>(()=>sim.CommissionGoods(offer,true));
        Assert.Throws<InvalidOperationException>(()=>sim.PayBudgetExpense(owner,BranchPolicy.KalinovkaBanner,fund.Id));
        Assert.Equal(movements,world.Transactions);
        Assert.Equal(ordinary,sim.ViewFinances(owner).OrdinaryCash);
        Assert.Equal(fund.Balance,sim.ViewFinances(owner).RestrictedTotal);
        sim.BeginPersonalCareer(artist);
        var pocket=world.PersonalBalance(artist);
        Assert.Throws<InvalidOperationException>(()=>sim.HoldFundraiser(owner,DepotPantry.Appeal));
        Assert.Equal(pocket,world.PersonalBalance(artist));
        Assert.Equal(ordinary,world.Organizations[owner].Cash);
        Saved(world,(p,store)=>Assert.Equal(fund.Balance,Assert.Single(store.Load(p).RestrictedFunds).Balance));
    }

    [Theory]
    [InlineData(18)]
    [InlineData(99)]
    [InlineData(2026)]
    public void FoodAppeal_only_food_drives_can_draw_on_the_designated_donations(int seed)
    {
        var world=CampaignStories.Create(seed,OpeningKind.Tidegate);
        var sim=CampaignSimulator.ForLivePilot(world);
        var owner=world.Opening!.Group;
        var cash=world.Organizations[owner].Cash;
        var fund=sim.HoldFundraiser(owner,DepotPantry.Appeal);
        Assert.Equal(300,fund.Balance);
        var day=world.CurrentDate.AddDays(5);
        var payments=world.Transactions.ToArray();
        foreach(var kind in new[]{CommunityEventKind.Culture,CommunityEventKind.Tournament})
        {
            var offer=sim.PreviewCommunityEvent(owner,kind,CommunityEventScale.Local,day);
            Assert.DoesNotContain(offer.Funding,f=>f.FundId==fund.Id);
            Assert.Throws<InvalidOperationException>(()=>sim.ScheduleCommunityEvent(owner,kind,CommunityEventScale.Local,day,fund.Id));
        }
        Assert.Equal(payments,world.Transactions);
        var drive=sim.ScheduleCommunityEvent(owner,CommunityEventKind.Charity,CommunityEventScale.Local,day,fund.Id);
        Assert.Equal(60,drive.Cost);
        sim.AdvanceTo(day);
        Assert.Equal(CommunityEventResult.Completed,world.CommunityEvents.Single(e=>e.Id==drive.Id).Outcome!.Result);
        Assert.Equal(cash,world.Organizations[owner].Cash);
        Assert.Equal(240,sim.ViewFinances(owner).RestrictedTotal);
        Saved(world,(p,store)=>
        {
            var loaded=store.Load(p);
            Assert.Equal(240,Assert.Single(loaded.RestrictedFunds).Balance);
            var original=File.ReadAllText(p);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(original)!;
                change(root,root["RestrictedFunds"]![0]!);
                File.WriteAllText(p,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(p));
            }
            Reject((d,f)=>d["FormatVersion"]=242);
            Reject((d,f)=>f["PurposeId"]=CommunityEventCatalog.FundingPurpose);
            Reject((d,f)=>f["Movements"]![0]!["FundingPurposeId"]=BranchPolicy.LocalBanner);
            Reject((d,f)=>f["Movements"]![1]!["FundingPurposeId"]=null);
            Reject((d,f)=>d["CommunityEvents"]![0]!["FundId"]=null);
            Reject((d,f)=>d["CommunityEvents"]![0]!["Kind"]=(int)CommunityEventKind.Culture);
            Reject((d,f)=>f["Movements"]![1]!["HistoryId"]=f["Movements"]![0]!["HistoryId"]!.DeepClone());
            Reject((d,f)=>d["Transactions"]!.AsArray().First(t=>t!["Source"]!.ToString()==DepotPantry.AppealSource)!["Source"]="Members");
        });
        sim.AdvanceTo(world.CurrentDate.AddDays(30));
        Assert.Equal(CampaignSimulator.FundCovered,sim.FundraiserUnavailableReason(owner,DepotPantry.Appeal));
        var ordinary=sim.HoldFundraiser(owner,CommunityEventCatalog.FundingPurpose);
        var next=sim.PreviewCommunityEvent(owner,CommunityEventKind.Culture,CommunityEventScale.Local,world.CurrentDate.AddDays(4));
        Assert.Contains(next.Funding,f=>f.FundId==ordinary.Id);
        Assert.DoesNotContain(next.Funding,f=>f.FundId==fund.Id);
        Saved(world,(p,store)=>Assert.Equal(2,store.Load(p).RestrictedFunds.Count));
    }

    [Fact]
    public void FoodAppeal_exact_payment_closes_a_fund_and_prevents_reuse()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var sim=CampaignSimulator.ForLivePilot(world);
        var group=world.SelectedOrganizationId!.Value;
        foreach(int n in new[]{5,6}) sim.RecruitMember(group,new CharacterId(Guid.Parse($"30000000-0000-0000-0000-{n:D12}")));
        var fund=sim.HoldFundraiser(group,DepotPantry.Appeal);
        Assert.Equal(60,fund.Balance);
        sim.ScheduleCommunityEvent(group,CommunityEventKind.Charity,CommunityEventScale.Local,world.CurrentDate.AddDays(5),fund.Id);
        Assert.Equal(world.CurrentDate,Assert.Single(world.RestrictedFunds).ClosedOn);
        Saved(world,(p,store)=>
        {
            var live=CampaignSimulator.ForLivePilot(store.Load(p));
            Assert.Throws<InvalidOperationException>(()=>live.ScheduleCommunityEvent(group,CommunityEventKind.Charity,
                CommunityEventScale.Local,world.CurrentDate.AddDays(12),fund.Id));
        });
    }
}
