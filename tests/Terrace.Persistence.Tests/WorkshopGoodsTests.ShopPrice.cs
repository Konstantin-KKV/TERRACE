using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class WorkshopGoodsTests
{
    [Fact]
    public void ShopPrice_uses_actual_regional_costs_and_timing_instead_of_todays_rate()
    {
        var (world,sim,owner,proof)=Start();
        var run=sim.CommissionGoods(sim.QuoteGoods(owner,proof,6),true);
        sim.AdvanceTo(run.Ready);
        var crisis=sim.FollowRegionalCrisis(owner);
        var original=sim.QuoteStall(run.Id,StallPrice.Standard,5)!;
        sim.AdvanceTo(crisis.StartsOn);
        var broken=sim.QuoteStall(run.Id,StallPrice.Standard,5)!;
        Assert.True(broken.Fee>original.Fee);
        Assert.True(broken.Audience<original.Audience);
        Assert.Throws<InvalidOperationException>(()=>sim.ConsignGoods(original));
        sim.ConsignGoods(broken);
        sim.AdvanceTo(broken.Due);
        var stock=Reload(world).GoodsRuns.Single();
        Assert.NotNull(stock.Returned!.Match);
        sim.AdvanceTo(crisis.StabilizesOn.AddDays(1));
        var after=Reload(world).GoodsRuns.Single();
        Assert.Equal(stock.Stall,after.Stall);
        Assert.Equal(stock.Returned,after.Returned);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ShopPrice_a_late_cut_keeps_rent_and_original_approval_but_changes_the_final_split(bool recall)
    {
        var (world,sim,owner,proof)=Start();
        var run=sim.CommissionGoods(sim.QuoteGoods(owner,proof with {Kind=GoodsKind.Shirt},6),true);
        sim.AdvanceTo(run.Ready);
        var terms=sim.QuoteStall(run.Id,StallPrice.Premium,5)!;
        sim.ConsignGoods(terms);
        Assert.Null(sim.QuoteShopCut(run.Id));
        sim.AdvanceTo(terms.Signed.AddDays(1));
        var first=sim.QuoteShopCut(run.Id)!;
        Assert.True(first.Price<terms.Price);
        Assert.Null(terms.OfferCut(terms.Due.AddDays(-1)));
        var control=Reload(world);
        CampaignSimulator.ForLivePilot(control).AdvanceTo(terms.Due);
        sim.AdvanceTo(terms.Signed.AddDays(2));
        Assert.Throws<InvalidOperationException>(()=>sim.LowerShopPrice(first));
        var offer=sim.QuoteShopCut(run.Id)!;
        Assert.True(offer.Extra<first.Extra);
        var before=world.Transactions.Count;
        sim.LowerShopPrice(offer);
        Assert.Equal(before,world.Transactions.Count);
        Assert.Throws<InvalidOperationException>(()=>sim.LowerShopPrice(offer));
        var active=Reload(world);
        var next=CampaignSimulator.ForLivePilot(active);
        if (recall) next.RecallGoods(terms);
        next.AdvanceTo(terms.Due);
        var result=Reload(active);
        var closed=result.GoodsRuns.Single();
        Assert.Equal(terms,closed.Stall);
        Assert.Equal(offer,closed.Markdown);
        var sale=closed.Returned!;
        Assert.Equal(offer.Price*sale.Sold,sale.Gross);
        Assert.Equal(sale.Gross,sale.Net+sale.Commission+sale.Royalty);
        Assert.Equal(recall,sale.Withdrawn);
        if (recall) Assert.Equal(0,sale.Sold);
        else Assert.True(sale.Sold>control.GoodsRuns.Single().Returned!.Sold);
        Assert.Single(result.Transactions,t=>t.Category==GoodsConsignment.Rent);
        Assert.Null(next.QuoteShopCut(run.Id));
        foreach (Action<JsonObject> breakAgreement in new Action<JsonObject>[]
        {
            n=>n["FormatVersion"]=194,
            n=>n["GoodsRuns"]![0]!["Markdown"]!["Price"]=1,
            n=>n["GoodsRuns"]![0]!["Markdown"]!["Extra"]=40,
            n=>n["GoodsRuns"]![0]!["Markdown"]!["On"]=terms.Signed.ToString("yyyy-MM-dd"),
            n=>n["GoodsRuns"]![0]!["Markdown"]=null
        })
            Assert.Throws<InvalidDataException>(()=>Reload(result,breakAgreement));
    }
}
