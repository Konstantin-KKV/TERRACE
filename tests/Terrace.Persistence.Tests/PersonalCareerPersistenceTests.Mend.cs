using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(11,90,100)]
    [InlineData(160,85,97)]
    public void Scarf_mending_reserves_a_real_hour_and_preserves_a_worn_receipt(int seed,int returned,int fixedUp)
    {
        var (world,play,home,sale)=ScarfStart(seed);
        var first=world.Career!.Trips[0];
        play.PackScarf(Assert.Single(play.ScarfOffers(home.Id)));
        play.AdvanceTo(home.Date);
        Assert.Null(play.PreviewScarfMend(first.Id));
        play.AdvanceTo(home.Date.AddDays(1));
        var w=CoastsLoad(world);
        var sim=CampaignSimulator.ForLivePilot(w);
        var day=w.CurrentDate;
        var count=sim.PersonalFreeHours(day);
        var old=w.Career!.Trips[0].Scarf!;
        var money=w.Transactions.ToArray();
        var job=Assert.Single(w.GoodsRuns);
        var repairs=sim.PreviewScarfMend(first.Id)!;
        Assert.Equal(new ScarfMend(day,returned,fixedUp),repairs);
        Assert.Throws<InvalidOperationException>(()=>sim.MendScarf(first.Id,repairs with { After=102 }));
        sim.SetPersonalMode(false);
        Assert.Null(sim.PreviewScarfMend(first.Id));
        sim.SetPersonalMode(true);
        sim.MendScarf(first.Id,repairs);
        Assert.Throws<InvalidOperationException>(()=>sim.MendScarf(first.Id,repairs));
        Assert.Equal(money,w.Transactions);
        Assert.Same(job,Assert.Single(w.GoodsRuns));
        var next=CoastsLoad(w);
        var loaded=CampaignSimulator.ForLivePilot(next);
        Assert.Equal(count-1,loaded.PersonalFreeHours(day));
        Assert.Equal(old,next.Career!.Trips[0].Scarf! with {Repair=null});
        Assert.Equal(fixedUp,ScarfTrip.Condition(next.Career,sale.Item));
        Assert.Null(loaded.PreviewScarfMend(first.Id));
        var paper=Assert.Single(next.History,h=>h.Type==ScarfMend.Receipt);
        Assert.Empty(paper.RestrictedTo!);
        var later=loaded.UpcomingPersonalFixtures().First(g=>g.HomeClubId==home.HomeClubId && g.Date>day);
        loaded.BookPersonalTrip(later.Id,PersonalTravel.HomeTicket);
        var again=Assert.Single(loaded.ScarfOffers(later.Id));
        Assert.Equal(fixedUp,again.Condition);
        loaded.PackScarf(again);
        loaded.AdvanceTo(later.Date.AddDays(1));
        Assert.Equal(fixedUp-(MatchWeather.For(next,later).Rain ? 15 : 10),
            ScarfTrip.Condition(CoastsLoad(next).Career!,sale.Item));
    }

    [Fact]
    public void Scarf_mending_can_follow_an_unused_booking_but_cannot_change_a_packed_item()
    {
        var (w,sim,home,sale)=ScarfStart();
        sim.PackScarf(Assert.Single(sim.ScarfOffers(home.Id)));
        sim.AdvanceTo(home.Date.AddDays(1));
        var id=w.Career!.Trips[0].Id;
        var stale=sim.PreviewScarfMend(id)!;
        Assert.NotNull(stale);
        var later=sim.UpcomingPersonalFixtures().First(g=>g.AwayClubId==home.HomeClubId && g.Date>w.CurrentDate);
        sim.BookPersonalTrip(later.Id,PersonalTravel.AwayRail);
        sim.PackScarf(Assert.Single(sim.ScarfOffers(later.Id)));
        Assert.Null(sim.PreviewScarfMend(id));
        Assert.Throws<InvalidOperationException>(()=>sim.MendScarf(id,stale));
        sim.ReturnPersonalTicket(later.Id,sim.PreviewTicketReturn(later.Id)!);
        sim.AdvanceTo(w.CurrentDate.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>sim.MendScarf(id,stale));
        var current=sim.PreviewScarfMend(id)!;
        sim.MendScarf(id,current);
        var saved=CoastsLoad(w);
        Assert.Equal(current.After,ScarfTrip.Condition(saved.Career!,sale.Item));
        Assert.Equal(current.Before,saved.Career!.Trips[1].Scarf!.End!.After);
        WithSave(path=>
        {
            var file=new JsonCampaignStore();
            file.Save(saved,path,compress:false);
            var baseline=File.ReadAllText(path);
            JsonNode Stub(JsonNode j)=>j["PersonalCareer"]!["Trips"]![0]!["Scarf"]!["Repair"]!;
            JsonNode Note(JsonNode j)=>j["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==ScarfMend.Receipt)!;
            foreach(Action<JsonNode> edit in new Action<JsonNode>[] {
                j=>j["FormatVersion"]=165,
                j=>Stub(j)["After"]=101,
                j=>Stub(j)["Before"]=20,
                j=>Note(j)["RestrictedTo"]=null,
                j=>{var a=j["History"]!.AsArray();var row=Note(j);a.Remove(row);a.Insert(0,row);}})
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(166,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>file.Load(path));
            }
        });
    }
}
