using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static SupporterSandbox GateLeague(LocalAllocation? pool)
    {
        var paper=SandboxFactory.Example().Upgrade();
        var c=paper.Countries[0];
        return paper with {Countries=[c with {Ends=c.Ends.Select(t=>t with {Allocation=pool}).ToArray()},paper.Countries[1]]};
    }

    [Theory]
    [InlineData(2,1,1,2,2)]
    [InlineData(5,2,2,8,5)]
    [InlineData(7,0,3,3,8)]
    public void Local_gate_follows_its_own_league_actual_seat_sales_and_match_scans(
        int ordinary,int gallery,int level,int visitors,int days)
    {
        var terms=new LocalAllocation(ordinary,gallery,level,visitors,days);
        var source=GateLeague(terms);
        var world=SandboxFactory.Create(SupporterSandbox.Read(source.Export()),99);
        var sim=CampaignSimulator.ForLivePilot(world);
        var owner=world.SelectedOrganizationId!.Value;
        var club=world.Organizations[owner].ClubId;
        var home=world.Fixtures.Where(f=>f.HomeClubId==club).MinBy(f=>f.Date)!;
        var away=world.Fixtures.Where(f=>f.AwayClubId==club).MinBy(f=>f.Date)!;
        var original=world.Organizations[owner].Cash;
        Assert.Equal(4,world.History.Count(e=>e.Type==LocalAllocation.HistoryType));
        Assert.Equal(terms,world.LocalGate(home));
        Assert.Null(world.LocalGate(home with {Kind=FootballFixtureKind.InternationalClubFriendly}));
        Assert.Null(world.LocalGate(home with {Id=new FixtureId(Guid.Empty)}));
        var elsewhere=world.Fixtures.First(f=>f.HomeClubId.Value==source.Countries[1].Key("club",1));
        Assert.Null(HomeExchange.For(world,elsewhere));
        Assert.Null(sim.GuestTickets(elsewhere.Id));
        var exchange=sim.HomePlaces(home.Id,owner)!;
        Assert.Equal(new[]{ordinary,gallery,level},exchange.Inventory.Select(i=>i.Places));
        Assert.All(exchange.Inventory,i=>Assert.Null(i.Option));
        var stock=sim.GuestTickets(away.Id,owner)!;
        Assert.Equal((visitors,visitors-1,away.Date.AddDays(-days)),(stock.Capacity,stock.ForGroups,stock.Release));
        Assert.Equal(visitors>=8?2:1,sim.GuestPlatform(away.Id,owner)!.Capacity);
        sim.ConfirmMatchdayPlan(owner,home.Id,MatchdayPlanCatalog.HomeBanner);
        var seats=sim.HomePlaces(home.Id,owner)!.Inventory;
        var place=Assert.Single(seats,i=>i.Option!=null);
        Assert.Equal(HomeSection.Level,place.Section);
        sim.ExchangeHome(place.Option!);
        Assert.Throws<InvalidOperationException>(()=>sim.ExchangeHome(place.Option!));
        sim.ConfirmMatchdayPlan(owner,away.Id,MatchdayPlanCatalog.AwayRail);
        var before=sim.GuestTickets(away.Id,owner)!;
        Assert.Equal((Math.Min(2,visitors-1),1,Math.Max(0,3-visitors)),(before.Allocated,before.Protected,before.Waiting));
        var offer=sim.GuestPlatform(away.Id,owner)!.Offer!;
        sim.ExchangeGuestPlace(offer);
        Assert.Throws<InvalidOperationException>(()=>sim.ExchangeGuestPlace(offer));
        Assert.Equal(original-170,world.Organizations[owner].Cash);
        world=CoastsLoad(world);
        Assert.Equal(source.Export(),world.Sandbox!.Export());
        sim=CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(stock.Release.AddDays(-1));
        Assert.True(sim.HomePlaces(home.Id,owner)!.Used);
        Assert.Equal(1,sim.HomePlaces(home.Id,owner)!.Inventory.Sum(i=>i.Scanned));
        Assert.Equal(before.Allocated,sim.GuestTickets(away.Id,owner)!.Allocated);
        if (visitors == 2) SavePriorities(world, "one-visitor");
        sim.AdvanceTo(stock.Release);
        var after=sim.GuestTickets(away.Id,owner)!;
        Assert.Equal((2,0,0),(after.Allocated,after.Protected,after.Waiting));
        sim.AdvanceTo(away.Date);
        world=CoastsLoad(world);
        sim=CampaignSimulator.ForLivePilot(world);
        Assert.True(sim.GuestPlatform(away.Id,owner)!.Entered);
        Assert.Equal(2,sim.MatchdayPlanFor(owner,away.Id)!.Outcome!.Attendance);
        Assert.Null(sim.GuestPlatform(away.Id,owner)!.Offer);
        sim.AdvanceTo(away.Date.AddYears(5));
        world=CoastsLoad(world);
        Assert.Equal(terms,world.LocalGate(world.Fixtures.Last(f=>f.HomeClubId==club)));
        Assert.True(CampaignSimulator.ForLivePilot(world).GuestPlatform(away.Id,owner)!.Entered);
    }

    [Fact]
    public void Local_gate_omission_preserves_legacy_terms_and_guards_against_rewritten_inventory()
    {
        var legacy=SandboxFactory.Create(GateLeague(null),99);
        Assert.False(CoastsLoad(legacy).HasLocalGates);
        var club=legacy.Organizations[legacy.SelectedOrganizationId!.Value].ClubId;
        var home=legacy.Fixtures.First(f=>f.HomeClubId==club);
        Assert.Null(HomeExchange.For(legacy,home));
        Assert.Null(GuestSector.For(legacy,home));
        var terms=LocalAllocation.Small;
        foreach(var bad in new[]{terms with {Level=0},terms with {Gallery=9},terms with {Public=0},
            terms with {Visitors=1},terms with {Visitors=33},terms with {ReleaseDays=11}})
            Assert.Throws<InvalidDataException>(()=>GateLeague(bad).Export());
        var world=SandboxFactory.Create(GateLeague(terms),99);
        var owner=world.SelectedOrganizationId!.Value;
        var away=world.Fixtures.Where(f=>f.AwayClubId==club).MinBy(f=>f.Date)!;
        CampaignSimulator.ForLivePilot(world).ConfirmMatchdayPlan(owner,away.Id,MatchdayPlanCatalog.AwayRail);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path,compress:false);
            var baseline=File.ReadAllText(path);
            foreach(var key in new[]{"profile","pool","deadline","version","paper","field","remove"})
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(291,j["FormatVersion"]!.GetValue<int>());
                var gate=j["Sandbox"]!["Countries"]![0]!["Ends"]![0]!["Allocation"]!;
                switch(key)
                {
                    case "remove":
                        j.AsObject().Remove("GuestSectors");
                        var history=j["History"]!.AsArray();
                        history.Remove(history.First(e=>e!["Type"]!.GetValue<string>()==GuestOrder.Evidence));
                        break;
                    case "profile": gate["Gallery"]=2;break;
                    case "pool": j["GuestSectors"]![0]!["Capacity"]=4;break;
                    case "deadline": j["GuestSectors"]![0]!["Release"]="2026-07-14";break;
                    case "version": j["FormatVersion"]=290;break;
                    case "field": gate.AsObject().Remove("Level");break;
                    case "paper": j["History"]!.AsArray().First(e=>e!["Type"]!.GetValue<string>()==LocalAllocation.HistoryType)!["Description"]="Rewrite";break;
                }
                File.WriteAllText(path,j.ToJsonString());
                if(key=="field") Assert.Throws<System.Text.Json.JsonException>(()=>store.Load(path));
                else Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
