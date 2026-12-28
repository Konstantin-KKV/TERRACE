using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GuestAdmissionTests
{
    [Theory]
    [InlineData(true,false,2)]
    [InlineData(true,true,2)]
    [InlineData(false,false,3)]
    [InlineData(false,true,2)]
    public void RailPair_keeps_two_or_waits_for_the_third_beside_an_individual_buyer(bool pair,bool independent,int turnout)
    {
        var (world, sim, a, b, match, _) = Start();
        Pay(world,sim,a,match);
        Assert.DoesNotContain(sim.PreviewMatchdayOptions(b,match.Id),q=>q.Option.Id==RailPair.Id);
        sim.SetPersonalMode(false);
        world.SelectOrganization(b);
        var quotes=sim.PreviewMatchdayOptions(b,match.Id);
        var block=quotes.Single(q=>q.Option.Id==MatchdayPlanCatalog.AwayRail);
        var small=quotes.Single(q=>q.Option.Id==RailPair.Id);
        Assert.Equal(2,small.ProjectedAttendance);
        Assert.Equal(2,block.ProjectedAttendance);
        Assert.Equal(block.BookingDays,small.BookingDays);
        Assert.InRange(small.Option.Cost,block.Option.Cost*2/3,block.Option.Cost-0.01m);
        var person=world.Career!.CharacterId;
        var wallet=world.PersonalBalance(person);
        var cash=world.Organizations[b].Cash;
        if(pair && !independent && Environment.GetEnvironmentVariable("TERRACE_QA_PAIR_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,"pair.json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(world,path,compress:false);
        }
        var offer=pair ? small : block;
        var paid=sim.ConfirmMatchdayPlan(b,match.Id,offer.Option.Id);
        Assert.Equal(offer.Option.Cost,paid.Cost);
        Assert.Equal(cash-paid.Cost,world.Organizations[b].Cash);
        Assert.Equal(wallet,world.PersonalBalance(person));
        var queue=sim.GuestTickets(match.Id,b)!;
        Assert.Equal((2,pair?0:1,1),(queue.Allocated,queue.Waiting,queue.Protected));
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmMatchdayPlan(b,match.Id,RailPair.Id));
        if(independent)
        {
            sim.SetPersonalMode(true);
            sim.BookPersonalTrip(match.Id,PersonalTravel.AwayRail);
            Assert.True(world.PersonalBalance(person)<wallet);
            Assert.Equal(cash-paid.Cost,world.Organizations[b].Cash);
            sim.SetPersonalMode(false);
        }
        var resumed=Reload(world);
        var live=CampaignSimulator.ForLivePilot(resumed);
        live.AdvanceTo(queue.Release);
        Assert.Equal(turnout,live.GuestTickets(match.Id,b)!.Allocated);
        live.AdvanceTo(match.Date);
        var end=Reload(resumed);
        var results=end.PassportStamps.Where(s=>s.FixtureId==match.Id).ToArray();
        Assert.Equal(turnout,results.Count(s=>s.OrganizationId==b));
        Assert.Equal(3,results.Count(s=>s.OrganizationId==a));
        Assert.Equal(independent ? 1 : 0,results.Count(s=>s.CharacterId==person));
        Assert.Equal(results.Length,results.Select(s=>s.CharacterId).Distinct().Count());
        Assert.Equal(turnout,end.MatchdayPlans.Single(p=>p.Id==paid.Id).Outcome!.Attendance);
        Console.WriteLine($"PAIR full={block.Option.Cost} two={small.Option.Cost} bought={paid.Cost} wait={queue.Waiting} independent={independent} stamps={results.Length} group={turnout}");
    }

    [Fact]
    public void RailPair_rechecks_demand_capacity_and_releases_both_places_on_cancellation()
    {
        var (world,sim,a,b,f,_) = Start(first:3,second:2);
        Pay(world,sim,a,f);
        sim.SetPersonalMode(false);
        world.SelectOrganization(b);
        var group=world.Organizations[b];
        var member=group.Members.Keys.Single(k=>k!=group.LeaderId);
        var price=sim.PreviewMatchdayOptions(b,f.Id).Single(p=>p.Option.Id==RailPair.Id).Option.Cost;
        var ledger=world.Transactions.Count;
        group.Members[member]=MembershipStatus.InactiveMember;
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmMatchdayPlan(b,f.Id,RailPair.Id));
        Assert.Equal(ledger,world.Transactions.Count);
        group.Members[member]=MembershipStatus.RegularMember;
        sim.ConfirmMatchdayPlan(b,f.Id,RailPair.Id);
        var resumed=Reload(world);
        var live=CampaignSimulator.ForLivePilot(resumed);
        var refund=live.CancelAwayTravel(b,f.Id).Cancellation!;
        Assert.Equal(MatchdayPlanCancellation.RefundFor(price,world.CurrentDate,f.Date),refund.Refund);
        Assert.Equal(2,live.GuestTickets(f.Id,b)!.ForGroups);
        Assert.Throws<InvalidOperationException>(()=>live.ConfirmMatchdayPlan(b,f.Id,RailPair.Id));
        live.AdvanceTo(f.Date);
        Assert.DoesNotContain(Reload(resumed).PassportStamps,s=>s.FixtureId==f.Id && s.OrganizationId==b);
        JsonNode Ticket(JsonNode j)=>j["MatchdayPlans"]!.AsArray().Single(p=>p!["OptionId"]!.GetValue<string>()==RailPair.Id)!;
        foreach(Action<JsonNode> edit in new Action<JsonNode>[] {
            j=>j["FormatVersion"]=246,
            j=>Ticket(j)["Capacity"]=3,
            j=>Ticket(j)["Cost"]=0.01m,
            j=>Ticket(j)["OptionId"]=MatchdayPlanCatalog.AwayRail,
            j=>j["GuestSectors"]![0]!["Orders"]![1]!["Requested"]=1
        }) Assert.Throws<InvalidDataException>(()=>Reload(world,edit,247));
    }

    [Fact]
    public void RailPair_only_one_free_seat_or_closed_window_cannot_be_charged_as_two()
    {
        var (world,sim,a,b,f,_) = Start(first:4,second:2);
        Pay(world,sim,a,f);
        sim.SetPersonalMode(false);
        world.SelectOrganization(b);
        Assert.Equal(1,sim.GuestTickets(f.Id,b)!.ForGroups);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmMatchdayPlan(b,f.Id,RailPair.Id));
        sim.AdvanceTo(f.Date);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmMatchdayPlan(b,f.Id,RailPair.Id));
        Assert.DoesNotContain(world.MatchdayPlans,p=>p.OrganizationId==b && p.FixtureId==f.Id);
    }
}
