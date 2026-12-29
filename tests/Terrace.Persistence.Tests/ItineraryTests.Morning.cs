using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class ItineraryTests
{
    private static void JourneySlot(WorldState world,string name)
    {
        if(Environment.GetEnvironmentVariable("TERRACE_QA_RETURN_OUT") is not {Length:>0} folder) return;
        var path=Path.Combine(folder,name+".json");
        Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
        new JsonCampaignStore().Save(world,path,compress:false);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MorningReturn_a_real_shift_change_can_be_reconciled_without_reissuing_either_ticket(bool surrender)
    {
        var (world,sim,group,first,last)=SetUp(second:0,gap:5);
        var owner=world.Career!.CharacterId;
        sim.BookItinerary(first.Id,last.Id);
        var initial=world.Career.Trips.ToArray();
        Assert.Null(sim.PreviewMorningReturn(last.Id));
        sim.AdvanceTo(first.Date);
        sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
        Assert.Equal(-1,sim.PersonalHoursBalance(last.Date));
        var end=last.Date.AddDays(1);
        var old=sim.PersonalHoursBalance(end);
        var offer=sim.PreviewMorningReturn(last.Id)!;
        Assert.Null(offer.Block);
        Assert.Equal(0,offer.AtGame);
        Assert.Equal(old-1,offer.AtHome);
        var pair=world.Transactions.Where(t=>initial.Any(trip=>trip.TransactionId==t.Id)).ToList();
        var before=(world.IdentifierSequence,world.History.Count,world.Transactions.Count);
        Assert.Throws<InvalidOperationException>(()=>sim.MoveReturnToMorning(offer with {Night=0}));
        Assert.Equal(before,(world.IdentifierSequence,world.History.Count,world.Transactions.Count));
        if(!surrender) JourneySlot(world,"morning");
        var cash=world.PersonalBalance(owner);
        var treasury=world.Organizations[group.Id].Cash;
        var order=sim.MoveReturnToMorning(offer);
        Assert.Equal(1,order.Moved);
        Assert.Equal(cash-offer.Night,world.PersonalBalance(owner));
        Assert.Equal(treasury,world.Organizations[group.Id].Cash);
        Assert.Equal(0,sim.PersonalHoursBalance(last.Date));
        Assert.Equal(old-1,sim.PersonalHoursBalance(end));
        Assert.Null(sim.PreviewMorningReturn(last.Id));
        Assert.Throws<InvalidOperationException>(()=>sim.MoveReturnToMorning(offer));
        Assert.Single(world.Transactions.Where(t=>t.Id==order.Payment));
        Assert.Contains(sim.PersonalHistory(owner),e=>e.Id==order.Entry);
        Assert.Empty(sim.PersonalHistory(world.Characters.Keys.First(id=>id!=owner)));
        Assert.All(pair,t=>Assert.Contains(t,world.Transactions));
        var loaded=RoundTrip(world);
        var play=CampaignSimulator.ForLivePilot(loaded);
        if(surrender)
        {
            var refund=play.PreviewTicketReturn(last.Id)!;
            play.ReturnPersonalTicket(last.Id,refund);
            Assert.Equal(1,play.JourneyHomeHours(last.Date));
            Assert.Equal(cash-offer.Night+refund.Refund,loaded.PersonalBalance(owner));
            loaded=RoundTrip(loaded);
            play=CampaignSimulator.ForLivePilot(loaded);
        }
        Assert.Equal(1,play.JourneyHomeHours(end));
        play.AdvanceTo(end);
        var final=RoundTrip(loaded);
        var tickets=final.Career!.Trips;
        Assert.Equal(order,tickets[1].Morning);
        Assert.Equal(surrender?PersonalTripResult.Cancelled:PersonalTripResult.Attended,tickets[1].Result);
        Assert.Equal(surrender?1:2,final.PassportStamps.Count(s=>s.CharacterId==owner));
        var ledger=CampaignSimulator.ForLivePilot(final).PersonalJourneys()!;
        Assert.Equal(1,ledger.AwayJourneys);
        Assert.Equal(surrender?1:2,ledger.AwayMatches);
        Assert.Equal(surrender?1:3,ledger.DistinctReceipts.Count());
        if (!surrender)
        {
            Assert.Equal(order.Payment,ledger.Stamps[last.Id].Receipts.Single(r=>r.Kind==StampCharge.ExtraNight).Id);
            JourneySlot(final,"night");
        }
        Assert.Equal(initial[0].TransactionId,tickets[0].TransactionId);
        Assert.Equal(initial[1].TransactionId,tickets[1].TransactionId);
        Assert.Equal(1,CampaignSimulator.ForLivePilot(final).JourneyHomeHours(end));
        Console.WriteLine($"OVERNIGHT {surrender} {first.Date} / {last.Date} room={offer.Night} return={order.Moved} to={order.TravelOn}");
        JsonNode Ticket(JsonNode root)=>root["PersonalCareer"]!["Trips"]![1]!;
        foreach(var change in new Action<JsonNode>[] {
            j=>j["FormatVersion"]=245,
            j=>Ticket(j)["Hours"]=initial[1].Hours,
            j=>Ticket(j)["Morning"]!["Moved"]=2,
            j=>Ticket(j)["Morning"]!["Payment"]=initial[0].TransactionId,
            j=>Ticket(j)["Morning"]!["TravelOn"]=last.Date.ToString("yyyy-MM-dd"),
            j=>Ticket(j)["Morning"]=null
        }) Assert.Throws<InvalidDataException>(()=>RoundTrip(world,change));
    }

    [Fact]
    public void MorningReturn_a_five_hour_trip_does_not_fit_a_four_hour_Sunday()
    {
        var (world,sim,_,first,last)=SetUp();
        sim.BookItinerary(first.Id,last.Id);
        sim.AdvanceTo(first.Date);
        var offer=sim.PreviewMorningReturn(last.Id)!;
        Assert.Equal(ReturnChangeBlock.ReturnHours,offer.Block);
        Assert.Equal(-1,offer.AtHome);
        var before=world.Transactions.Count;
        Assert.Throws<InvalidOperationException>(()=>sim.MoveReturnToMorning(offer));
        Assert.Equal(before,world.Transactions.Count);
        JourneySlot(world,"sunday");
    }
}
