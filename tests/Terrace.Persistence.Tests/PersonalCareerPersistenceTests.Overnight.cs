using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, Fixture Game) StayStart(int slot, int month, int day, int lead=5)
    {
        var g = EditorialRegister.Group(slot);
        var w = CircuitStarts.CreateCountry(slot==201 ? CircuitStarts.Germany : CircuitStarts.Brazil,99,g);
        var group = w.Organizations[g];
        var who = group.Members.Keys.First(id=>id!=group.LeaderId);
        var sim = CampaignSimulator.ForLivePilot(w);
        sim.BeginPersonalCareer(who);
        var match = sim.UpcomingPersonalFixtures().Single(f=>f.AwayClubId==group.ClubId && f.Date==new DateOnly(2026,month,day));
        sim.AdvanceTo(match.Date.AddDays(-lead));
        return (ReopenMotion(w),match);
    }

    [Fact]
    public void Overnight_reserved_return_blocks_a_new_conflicting_shift_but_allows_a_change_after_refund()
    {
        var (w,f) = StayStart(1501,8,23);
        var sim = CampaignSimulator.ForLivePilot(w);
        var quote = sim.PreviewAwayStay(f.Id,PersonalTravel.AwayBus)!;
        sim.BookAwayStay(quote);
        var loaded=ReopenMotion(w);
        var there=CampaignSimulator.ForLivePilot(loaded);
        var proposal = sim.PreviewPersonalEmployment(PersonalEmployment.FullTime);
        Assert.Equal(quote.Stay.ReturnOn(),proposal.ConflictDay);
        Assert.Equal(2,proposal.Shortfall);
        SavePriorities(w,"return-shift");
        Assert.NotNull(sim.PersonalEmploymentUnavailableReason(PersonalEmployment.FullTime));
        Assert.Throws<InvalidOperationException>(()=>sim.ChangePersonalEmployment(PersonalEmployment.FullTime));
        sim.ReturnPersonalTicket(f.Id,sim.PreviewTicketReturn(f.Id)!);
        Assert.Null(sim.PersonalEmploymentUnavailableReason(PersonalEmployment.FullTime));
        sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
        Assert.Equal(PersonalEmployment.FullTime,ReopenMotion(w).Career!.Employment);
        there.AdvanceTo(f.Date);
        Assert.True(there.HasAttended(loaded.Career!.CharacterId,f.Id));
        Assert.NotNull(there.PersonalEmploymentUnavailableReason(PersonalEmployment.FullTime));
        there.AdvanceTo(quote.Stay.ReturnOn().AddDays(1));
        Assert.Null(there.PersonalEmploymentUnavailableReason(PersonalEmployment.FullTime));
    }

    [Fact]
    public void Overnight_solo_clock_reaches_the_last_room_date_from_earlier_in_the_week()
    {
        var (w,f) = StayStart(201,9,19,5);
        var sim = new CampaignSimulator(w);
        var quote = sim.PreviewAwayStay(f.Id,PersonalTravel.AwayRail)!;
        Assert.Null(sim.DecisionStop());
        sim.AdvanceToDecision();
        Assert.Equal(quote.Stay.Deadline,w.CurrentDate);
        Assert.Equal(f.Id,sim.DecisionStop()?.Stay?.Fixture);
        Assert.Empty(ReopenMotion(w).Career!.Trips);
    }

    [Fact]
    public void Overnight_calendar_stops_before_room_cutoff_and_preserves_a_later_express()
    {
        var (w,f) = StayStart(201,9,19,4);
        var sim = CampaignSimulator.ForLivePilot(w);
        var offer = sim.PreviewAwayStay(f.Id,PersonalTravel.AwayRail)!;
        var entry = Assert.Single(sim.DecisionJournal(),x=>x.Fixture==f.Id && x.Stay!=null);
        Assert.Equal(offer,entry.Stay);
        Assert.Equal(offer.Stay.Deadline,entry.On);
        Assert.Equal(f.Date,entry.Due);
        Assert.Equal(DecisionTopic.PersonalTicket,entry.Topic);
        Assert.Equal(DecisionPriority.Deadline,entry.Priority);
        // An earlier group cut-off may already be open today.
        if (sim.DecisionStop() is { } first)
        {
            Assert.Equal(DecisionTopic.TravelResponse,first.Topic);
            Assert.Equal(f.Id,first.Fixture);
            sim.AdvanceTo(entry.On);
        }
        SavePriorities(w,"deadline");
        sim.AdvanceToDecision();
        Assert.Equal(entry.On,w.CurrentDate);
        var active=sim.DecisionStop();
        Assert.NotNull(active);
        Assert.Equal(f.Id,active.Fixture);
        Assert.Equal(sim.PreviewAwayStay(f.Id,offer.Travel),active.Stay);
        var count=w.Transactions.Count;
        sim.AdvanceToDecision();
        Assert.Equal(entry.On,w.CurrentDate);
        Assert.Equal(count,w.Transactions.Count);
        sim.AdvanceTo(entry.On.AddDays(1));
        Assert.DoesNotContain(sim.DecisionJournal(),x=>x.Fixture==f.Id && x.Stay!=null);
        Assert.Throws<InvalidOperationException>(()=>sim.BookAwayStay(active.Stay!));
        var express=Assert.Single(sim.PersonalTripOffers(f.Id),t=>t.Travel==PersonalTravel.AwayExpress);
        Assert.Null(express.UnavailableReason);
        sim.BookPersonalTrip(f.Id,express.Travel);
        Assert.Null(Assert.Single(ReopenMotion(w).Career!.Trips).Stay);
    }

    [Theory]
    [InlineData(0,0.8)]
    [InlineData(1,0.4)]
    [InlineData(2,0.4)]
    public void Overnight_cancel_against_departure_and_release_all_dates(int wait,decimal fraction)
    {
        var (w,f) = StayStart(201,9,19,5);
        var sim = CampaignSimulator.ForLivePilot(w);
        var who = w.Career!.CharacterId;
        var days = sim.PreviewAwayStay(f.Id,PersonalTravel.AwayRail)!;
        sim.BookAwayStay(days);
        var start=sim.PreviewTicketReturn(f.Id)!;
        if (wait>0) sim.AdvanceTo(w.CurrentDate.AddDays(wait));
        var refund = sim.PreviewTicketReturn(f.Id)!;
        Assert.Equal(days.Stay.Departure(),refund.Departure);
        var cash=w.PersonalBalance(who);
        if (wait>0) Assert.Throws<InvalidOperationException>(()=>sim.ReturnPersonalTicket(f.Id,start));
        Assert.Equal(decimal.Round(days.Stay.Total()*fraction,2,MidpointRounding.ToZero),refund.Refund);
        sim.ReturnPersonalTicket(f.Id,refund);
        Assert.Throws<InvalidOperationException>(()=>sim.ReturnPersonalTicket(f.Id,refund));
        Assert.Equal(cash+refund.Refund,w.PersonalBalance(who));
        Assert.All(days.Stay.Schedule.Stages(f.Date),s=>Assert.Equal(0,sim.JourneyHomeHours(s.Day)));
        Assert.Null(sim.PreviewAwayStay(f.Id,PersonalTravel.AwayRail));
        var loaded=ReopenMotion(w);
        var replay=CampaignSimulator.ForLivePilot(loaded);
        replay.AdvanceTo(f.Date);
        Assert.False(replay.HasAttended(who,f.Id));
        Assert.Equal(PersonalTripResult.Cancelled,Assert.Single(ReopenMotion(loaded).Career!.Trips).Result);
    }

    [Fact]
    public void Overnight_home_claims_missed_windows_and_stale_quotes_cannot_be_charged()
    {
        var (w,f) = StayStart(201,9,19,5);
        var sim = CampaignSimulator.ForLivePilot(w);
        var offer = sim.PreviewAwayStay(f.Id,PersonalTravel.AwayRail)!;
        sim.DoPersonalActivity(PersonalActionKind.FamilySundays);
        Assert.Equal(StayBlock.LocalCommitment,sim.PreviewAwayStay(f.Id,offer.Travel)!.Block);
        var count=w.Transactions.Count;
        Assert.Throws<InvalidOperationException>(()=>sim.BookAwayStay(offer));
        Assert.Equal(count,w.Transactions.Count);
        SavePriorities(w,"family");
        sim.AdvanceTo(offer.Stay.Deadline.AddDays(1));
        Assert.Equal(StayBlock.Deadline,sim.PreviewAwayStay(f.Id,offer.Travel)!.Block);
        Assert.Empty(ReopenMotion(w).Career!.Trips);
        var (longRoad,far) = StayStart(1521,7,18);
        var route = CampaignSimulator.ForLivePilot(longRoad);
        Assert.Null(route.PreviewAwayStay(far.Id,PersonalTravel.AwayBus));
        Assert.Null(route.PreviewAwayStay(far.Id,PersonalTravel.AwayExpress));
        Assert.Null(route.PreviewAwayStay(far.Id,PersonalTravel.AwayRail));
    }

    [Fact]
    public void Overnight_lodging_schedule_and_evidence_are_bound_to_actual_fare()
    {
        var (w,f) = StayStart(1501,8,23,5);
        var sim = CampaignSimulator.ForLivePilot(w);
        sim.BookAwayStay(sim.PreviewAwayStay(f.Id,PersonalTravel.AwayBus)!);
        foreach (var key in new[]{"Outward","Matchday","Return"})
            Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,j=>
                j["PersonalCareer"]!["Trips"]![0]!["Stay"]!["Schedule"]![key]=9,309));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,j=>j["FormatVersion"]=308,309));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,j=>j["PersonalCareer"]!["Trips"]![0]!["Stay"]=null,309));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,j=>j["PersonalCareer"]!["Trips"]![0]!["Stay"]!["Rooms"]=0,309));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,j=>
            j["History"]!.AsArray().Single(h=>h!["Type"]!.GetValue<string>()==AwayStay.Evidence)!["RestrictedTo"]=null,309));
    }

    [Theory]
    [InlineData(201,9,19,PersonalTravel.AwayRail,490,11)]
    [InlineData(1501,8,23,PersonalTravel.AwayBus,520,15)]
    [InlineData(1501,8,9,PersonalTravel.AwayExpress,940,11)]
    public void Overnight_one_private_fare_two_nights_three_reserved_dates(int slot,int m,int d,PersonalTravel travel,int km,int expected)
    {
        var (w,f) = StayStart(slot,m,d);
        var sim = CampaignSimulator.ForLivePilot(w);
        var me = w.Career!.CharacterId;
        var quote = sim.PreviewAwayStay(f.Id,travel);
        Assert.NotNull(quote);
        Console.WriteLine($"OVERNIGHT {slot} {travel} {quote.Stay} cash={quote.Funds} block={quote.Block}");
        Assert.Null(quote.Block);
        var leg = quote.Stay;
        Assert.Equal(expected,leg.Schedule.TotalHours());
        Assert.Equal(km,leg.Kilometres);
        var name = $"night-{slot}-{travel}";
        SavePriorities(w,name);
        var count = w.Transactions.Count;
        var history = w.History.Count;
        var groupFunds = w.Organizations[EditorialRegister.Group(slot)].Cash;
        var free = leg.Schedule.Stages(f.Date).ToDictionary(s=>s.Day,s=>sim.PersonalFreeHours(s.Day));
        Assert.Throws<InvalidOperationException>(()=>sim.BookPersonalTrip(f.Id,travel));
        Assert.Throws<InvalidOperationException>(()=>sim.BookAwayStay(quote with { Stay = leg with { Rooms=0m } }));
        Assert.Equal(history,w.History.Count);
        sim.BookAwayStay(quote);
        Assert.Equal(count+1,w.Transactions.Count);
        Assert.Equal(groupFunds,w.Organizations[EditorialRegister.Group(slot)].Cash);
        Assert.Equal(quote.Funds-leg.Total(),w.PersonalBalance(me));
        Assert.Equal(new[]{"PersonalTripBooked",AwayStay.Evidence,GuestOrder.Evidence},w.History.Skip(history).Select(h=>h.Type));
        Assert.Single(w.GuestSectors[f.Id].Orders,o=>o.Payment==w.Transactions.Last().Id);
        Assert.False(sim.HasAttended(me,f.Id));
        Assert.Throws<InvalidOperationException>(()=>sim.BookAwayStay(quote));
        var loaded = ReopenMotion(w);
        var resumed = CampaignSimulator.ForLivePilot(loaded);
        foreach (var (date,hours) in leg.Schedule.Stages(f.Date))
        {
            Assert.Equal(free[date]-hours,resumed.PersonalHoursBalance(date));
            Assert.True(resumed.PreviewPersonalWeek().Dates.Single(x=>x.Day==date).Travelling);
        }
        Assert.NotNull(resumed.PersonalActivityUnavailableReason(PersonalActionKind.FamilySundays));
        resumed.AdvanceTo(leg.Departure());
        Assert.Null(resumed.PreviewTicketReturn(f.Id));
        Assert.NotNull(resumed.PersonalActivityUnavailableReason(PersonalActionKind.Housework));
        Assert.False(resumed.HasAttended(me,f.Id));
        resumed.AdvanceTo(f.Date);
        Assert.True(resumed.HasAttended(me,f.Id));
        var result = Assert.Single(loaded.Career!.Trips);
        Assert.Equal(PersonalTripResult.Attended,result.Result);
        resumed.AdvanceTo(leg.ReturnOn());
        Assert.NotNull(resumed.PersonalActivityUnavailableReason(PersonalActionKind.Housework));
        Assert.Equal(leg.Schedule.Return,resumed.JourneyHomeHours(leg.ReturnOn()));
        resumed.AdvanceTo(leg.ReturnOn().AddDays(1));
        Assert.Equal(0,resumed.JourneyHomeHours(loaded.CurrentDate));
        Assert.Equal(result,Assert.Single(ReopenMotion(loaded).Career!.Trips));
    }
}
