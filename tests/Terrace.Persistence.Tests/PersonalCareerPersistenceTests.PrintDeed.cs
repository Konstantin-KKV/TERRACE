using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true,false)]
    [InlineData(false,true)]
    [InlineData(true,true)]
    public void PrintDeed_stock_moves_with_the_paid_contract_and_counterparty(bool merch,bool reduce)
    {
        var (world,sim,game)=IndependentPressStart();
        var owner=world.Career!.CharacterId;
        TradePlan? line=merch ? new(PrintTrade.Sticker,TradePremises.Home) : null;
        var order=sim.OrderPublication(game.Id,20,3,trade:line);
        Assert.Null(sim.StallSuccessor());
        sim.AdvanceTo(order.Due!.Value);
        var journal=world.Career.Press!.Publication!;
        var first=journal.Last();
        Assert.True(first.Sold>0 && first.Stock>0);
        if (reduce) sim.ManagePublication(PrintAction.Markdown);
        var reader=Assert.IsType<ReaderLetter>(sim.StallSuccessor());
        Assert.Throws<InvalidOperationException>(()=>sim.TransferStall(owner));
        sim.MuteReader(reader.Reader,true);
        Assert.Null(sim.StallSuccessor());
        Assert.Throws<InvalidOperationException>(()=>sim.TransferStall(reader.Reader));
        sim.MuteReader(reader.Reader,false);
        var hours=sim.PersonalFreeHours(world.CurrentDate);
        var cash=world.PersonalBalance(owner);
        var move=sim.TransferStall(reader.Reader);
        Assert.Equal(hours-1,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(cash+first.Till,world.PersonalBalance(owner));
        Assert.Equal(first.Stock,move.Deed!.Inventory);
        Assert.Equal(first.Till,move.Deed.Settled);
        Assert.Equal(first.Due,move.Due);
        Assert.Equal(reduce ? 2 : 3,move.Price);
        Assert.Equal(0m,move.Till);
        Assert.Throws<InvalidOperationException>(()=>sim.TransferStall(reader.Reader));
        Assert.Throws<InvalidOperationException>(()=>sim.ManagePublication(PrintAction.Close));
        Assert.Throws<InvalidOperationException>(()=>sim.ManagePublication(PrintAction.Draw));
        Assert.Throws<InvalidOperationException>(()=>sim.ManagePublication(PrintAction.Markdown));
        sim.MuteReader(reader.Reader,true);
        var copy=CivicSave(world);
        var run=new CampaignSimulator(copy);
        var before=copy.PersonalBalance(reader.Reader);
        run.AdvanceTo(first.Due!.Value);
        var entries=copy.Career!.Press!.Publication!;
        var sale=entries.Last();
        Assert.True(sale.Closed);
        Assert.Equal(move.Deed,sale.Deed);
        Assert.Equal(order.Trade,sale.Trade);
        Assert.Equal(first.Stock,sale.Sold+sale.Discarded);
        Assert.Equal(0,sale.Till);
        Assert.Equal(0,sale.Transfer);
        Assert.Equal(sale.Revenue,Assert.Single(copy.Transactions.Where(t=>t.Category==PrintDeed.Proceeds)).Amount);
        Assert.Equal(before+sale.Revenue,copy.PersonalBalance(reader.Reader));
        Assert.Equal(first.Till-order.Expense,entries.Sum(x=>x.Transfer));
        Assert.Equal(entries,CivicSave(copy).Career!.Press!.Publication);
    }

    [Fact]
    public void PrintDeed_unsold_stock_closes_without_any_artificial_transfer()
    {
        var (world,sim,game)=IndependentPressStart();
        var order=sim.OrderPublication(game.Id,20,3);
        sim.AdvanceTo(order.Due!.Value);
        var move=sim.TransferStall(sim.StallSuccessor()!.Reader);
        sim.AdvanceTo(move.Due!.Value);
        var copy=CivicSave(world);
        var sale=copy.Career!.Press!.Publication!.Last();
        Assert.True(sale.Closed);
        Assert.Equal(0m,sale.Revenue);
        Assert.Equal(move.Stock,sale.Discarded);
        Assert.DoesNotContain(copy.Transactions,t=>t.Category==PrintDeed.Proceeds);
    }

    [Fact]
    public void PrintDeed_joint_cover_still_pays_its_artist_after_transfer()
    {
        var (world,sim,terms)=JointCoverTests.FirstIssue();
        var order=sim.OrderPublication(terms.Fixture,20,2,joint:true);
        sim.AdvanceTo(order.Due!.Value);
        var move=sim.TransferStall(Assert.IsType<ReaderLetter>(sim.StallSuccessor()).Reader);
        sim.AdvanceTo(move.Due!.Value);
        var copy=CivicSave(world);
        var sale=copy.Career!.Press!.Publication!.Last();
        Assert.True(sale.Closed && sale.Revenue>0);
        Assert.Equal(order.Cover,sale.Cover);
        var fee=sale.Cover!.Share(copy.Career,sale)!;
        Assert.Contains(fee,copy.Transactions);
        Assert.Equal(sale.Revenue*JointCover.Fraction,fee.Amount);
        Assert.Equal(sale.Revenue-fee.Amount,Assert.Single(copy.Transactions.Where(t=>t.Category==PrintDeed.Proceeds)).Amount);
    }

    [Fact]
    public void PrintDeed_refuses_changed_owner_stock_sources_and_duplicate_or_diverted_proceeds()
    {
        var (world,sim,game)=IndependentPressStart();
        var order=sim.OrderPublication(game.Id,20,3,trade:new(PrintTrade.Sticker,TradePremises.Home));
        sim.AdvanceTo(order.Due!.Value);
        var move=sim.TransferStall(sim.StallSuccessor()!.Reader);
        sim.AdvanceTo(move.Due!.Value);
        WithSave(path =>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode,JsonNode> mutate)
            {
                var root=JsonNode.Parse(original)!;
                Assert.Equal(197,root["FormatVersion"]!.GetValue<int>());
                var rows=root["PersonalCareer"]!["Press"]!["Publication"]!.AsArray();
                var payment=root["Transactions"]!.AsArray().Single(t=>t!["Category"]!.GetValue<string>()==PrintDeed.Proceeds)!;
                mutate(root,rows[2]!["Deed"]!,payment);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((root,_,_)=>root["FormatVersion"]=196);
            Reject((_,deed,_)=>deed["Successor"]=deed["Founder"]!.DeepClone());
            Reject((_,deed,_)=>deed["Inventory"]=0);
            Reject((_,deed,_)=>deed["Settled"]=0);
            Reject((_,deed,_)=>deed["Letter"]=deed["Signature"]!.DeepClone());
            Reject((_,_,payment)=>payment["Destination"]=world.Career!.CharacterId.Value.ToString());
            Reject((root,_,payment)=>root["Transactions"]!.AsArray().Add(payment.DeepClone()));
        });
    }
}
