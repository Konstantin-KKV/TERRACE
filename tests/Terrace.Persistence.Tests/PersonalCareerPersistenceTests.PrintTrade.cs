using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(PrintTrade.Handbill, TradePremises.Home, 2, 0)]
    [InlineData(PrintTrade.Souvenir, TradePremises.Station, 2, 1)]
    [InlineData(PrintTrade.Sticker, TradePremises.Home, 3, 1)]
    [InlineData(PrintTrade.Sticker, TradePremises.Station, 3, 1)]
    public void PrintTrade_owner_prepays_one_line_and_keeps_real_stock_after_reload(
        PrintTrade line, TradePremises site, int labour, int delay)
    {
        var (world, sim, game) = IndependentPressStart();
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        var cash = group.Cash;
        var stamps = world.PassportStamps.Count;
        var owner = world.Career!.CharacterId;
        var before = world.PersonalBalance(owner);
        var hours = sim.PersonalFreeHours(world.CurrentDate);
        var plan = new TradePlan(line,site);
        var zine = sim.QuotePublication(game.Id,8,3);
        var quote = sim.QuotePublication(game.Id,8,3,trade:plan);
        Assert.Null(quote.Block);
        var batch = Assert.IsType<TradeBatch>(quote.Trade);
        Assert.True(batch.Equipment > 0 && batch.Materials > 0);
        Assert.Equal(site==TradePremises.Station, batch.Rent>0);
        Assert.Equal(zine.Delivery!.Value.AddDays(delay),quote.Delivery);
        Assert.Equal(zine.Required + batch.Rent + batch.Equipment + batch.Materials,quote.Required);
        Assert.Equal(before,world.PersonalBalance(owner));
        var order = sim.OrderPublication(game.Id,8,3,trade:plan);
        Assert.Equal(owner,order.Trade!.Owner);
        Assert.Equal(labour,order.Hours);
        Assert.Equal(hours-labour,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(before-quote.Required,world.PersonalBalance(owner));
        Assert.Equal(cash,group.Cash);
        Assert.Throws<InvalidOperationException>(()=>sim.OrderPublication(game.Id,8,3,trade:plan));
        var replay = CivicSave(world);
        var run = new CampaignSimulator(replay);
        run.AdvanceTo(order.Due!.Value.AddDays(IndependentPublication.StallDays));
        var journal = replay.Career!.Press!.Publication!;
        Assert.All(journal,row=>Assert.Equal(batch,row.Trade));
        Assert.Equal(8,journal.Sum(r=>r.Sold+r.Discarded));
        Assert.Equal(journal.Sum(r=>r.Sold)*3m,journal.Last().Till);
        Assert.Equal(stamps,replay.PassportStamps.Count);
        var balance = replay.PersonalBalance(owner);
        var takings = journal.Last().Till;
        Assert.Equal(takings,run.ManagePublication(PrintAction.Close).Transfer);
        Assert.Throws<InvalidOperationException>(()=>run.ManagePublication(PrintAction.Close));
        var saved = CivicSave(replay);
        Assert.Equal(balance+takings,saved.PersonalBalance(owner));
        Assert.Equal(0m,saved.Career!.Press!.Publication!.Last().Till);
    }

    [Theory]
    [InlineData(PressLens.Panorama, false)]
    [InlineData(PressLens.Panorama, true)]
    [InlineData(PressLens.Detail, true)]
    public void PrintTrade_studio_needs_a_shared_photo_and_keeps_its_original_source(PressLens lens,bool publish)
    {
        var (world,sim,game)=PhotographStart();
        var photo=sim.DevelopDisplay(sim.FrameDisplay(game.Id,lens)!);
        sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"An uneven pattern.");
        sim.PublishDispatch(game.Id);
        sim.ShareDispatch(game.Id,publish ? photo.Id : null);
        sim.AdvanceTo(game.Date.AddDays(1));
        var plan = new TradePlan(PrintTrade.Photograph,TradePremises.Home);
        if (!publish)
        {
            Assert.Throws<InvalidOperationException>(()=>sim.OrderPublication(game.Id,8,3,trade:plan));
            Assert.Null(world.Career!.Press!.Publication);
            return;
        }
        Assert.Equal(PrintBlock.TradeCapacity,sim.QuotePublication(game.Id,20,3,trade:plan).Block);
        var order = sim.OrderPublication(game.Id,8,3,trade:plan);
        Assert.Equal(3,order.Hours);
        Assert.Equal(photo.Print.Moment.Source,order.Trade!.Source);
        Assert.Equal(lens==PressLens.Detail?3:2,order.Trade.Opening);
        Assert.Equal(order,CivicSave(world).Career!.Press!.Publication!.Single());
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(true,false)]
    [InlineData(false,true)]
    public void PrintTrade_second_release_reuses_only_an_open_workbench(bool closed,bool relocation)
    {
        var (world,sim,game)=IndependentPressStart();
        var plan=new TradePlan(PrintTrade.Handbill,TradePremises.Home);
        var order=sim.OrderPublication(game.Id,8,3,trade:plan);
        if (closed) sim.ManagePublication(PrintAction.Close);
        var next=sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(next.Id,sim.PersonalTripOffers(next.Id).First(o=>o.UnavailableReason==null).Travel);
        sim.AdvanceTo(next.Date.AddDays(1));
        sim.DraftDispatch(next.Id,PressDesk.InTheEnd,"An away report from the second match.");
        sim.PublishDispatch(next.Id);
        sim.ShareDispatch(next.Id);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        var proposed=relocation ? plan with { Site=TradePremises.Station } : plan;
        var second=sim.OrderPublication(next.Id,8,3,trade:proposed);
        Assert.Equal(closed || relocation,second.Trade!.Equipment>0);
        Assert.Equal(relocation,second.Trade.Rent>0);
        Assert.Equal(proposed,second.Trade.Plan);
        var journal=CivicSave(world).Career!.Press!.Publication!;
        Assert.Equal(order,journal[0]);
        Assert.Equal(second,journal[^1]);
    }

    [Fact]
    public void PrintTrade_station_rent_and_reach_cannot_be_obtained_by_editing_the_receipt()
    {
        var (world,sim,game)=IndependentPressStart();
        var home = new TradePlan(PrintTrade.Handbill,TradePremises.Home);
        var kiosk = home with { Site=TradePremises.Station };
        Assert.Equal(PrintBlock.TradeCapacity,sim.QuotePublication(game.Id,40,2,trade:home).Block);
        Assert.Throws<InvalidOperationException>(()=>sim.OrderPublication(game.Id,40,2,trade:home));
        Assert.Null(sim.QuotePublication(game.Id,40,2,trade:kiosk).Block);
        Assert.Throws<InvalidOperationException>(()=>sim.OrderPublication(game.Id,8,3,trade:kiosk with { Site=(TradePremises)111 }));
        Assert.Throws<InvalidOperationException>(()=>sim.OrderPublication(game.Id,8,3,trade:kiosk with { Line=(PrintTrade)111 }));
        Assert.Null(world.Career!.Press!.Publication);
        var desktop = sim.QuotePublication(game.Id,8,3,trade:home);
        var order = sim.OrderPublication(game.Id,8,3,trade:kiosk);
        Assert.Equal(desktop.Trade!.Opening+2,order.Trade!.Opening);
        sim.AdvanceTo(order.Due!.Value);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var original = File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonArray> mutate)
            {
                var root = JsonNode.Parse(original)!;
                Assert.Equal(196,root["FormatVersion"]!.GetValue<int>());
                var rows = root["PersonalCareer"]!["Press"]!["Publication"]!.AsArray();
                mutate(root,rows);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((root,_)=>root["FormatVersion"]=195);
            Reject((_,rows)=>rows[0]!["Trade"]!["Plan"]!["Site"]=0);
            Reject((_,rows)=>rows[0]!["Trade"]!["Rent"]=0);
            Reject((_,rows)=>rows[0]!["Trade"]!["Labour"]=1);
            Reject((_,rows)=>rows[1]!["Trade"]=null);
            Reject((_,rows)=>rows[1]!["Trade"]!["Opening"]=99);
        });
    }
}
