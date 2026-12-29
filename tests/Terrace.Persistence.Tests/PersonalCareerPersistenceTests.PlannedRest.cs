using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static WorldState LongShiftStart()
    {
        var w=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.BeginPersonalCareer(Nikita);
        sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
        sim.AdvanceTo(new DateOnly(2026,9,2));
        sim.DoPersonalActivity(PersonalActionKind.Housework);
        Assert.Equal(1,sim.PersonalFreeHours(w.CurrentDate));
        Assert.NotNull(sim.PersonalActivityUnavailableReason(PersonalActionKind.Rest));
        return ReopenMotion(w);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PlannedRest_tomorrow_is_optional_private_and_consumes_only_its_own_day(bool take)
    {
        var w=LongShiftStart();
        var sim=CampaignSimulator.ForLivePilot(w);
        var now=w.CurrentDate;
        var day=now.AddDays(1);
        var health=w.Career!.Health;
        var cash=w.PersonalBalance(Nikita);
        int free=sim.PersonalFreeHours(day);
        if (take) SavePriorities(w,"busy");
        Assert.Null(sim.PreviewRest(now));
        Assert.Null(sim.PreviewRest(now.AddDays(7)));
        Assert.NotNull(sim.PreviewRest(now.AddDays(6)));
        var quote=sim.PreviewRest(day)!;
        Assert.Throws<InvalidOperationException>(()=>sim.ReserveRest(quote with {HoursAvailable=15}));
        sim.ReserveRest(quote);
        Assert.Equal(health,w.Career.Health);
        Assert.Equal(1,sim.PersonalFreeHours(now));
        Assert.Equal(free-2,sim.PersonalFreeHours(day));
        Assert.Throws<InvalidOperationException>(()=>sim.ReserveRest(quote));
        Assert.Null(sim.PreviewRest(day.AddDays(1)));
        var loaded=ReopenMotion(w);
        var play=CampaignSimulator.ForLivePilot(loaded);
        if (!take)
        {
            play.ReleaseRest(quote.Plan);
            Assert.Equal(free,play.PersonalFreeHours(day));
            Assert.Throws<InvalidOperationException>(()=>play.ReleaseRest(quote.Plan));
            Assert.Throws<InvalidOperationException>(()=>play.ReserveRest(quote));
        }
        play.SetPersonalMode(false);
        play.AdvanceTo(day);
        play.SetPersonalMode(true);
        var career=loaded.Career!;
        Assert.Equal(health+(take?18:0),career.Health);
        Assert.Equal(cash,loaded.PersonalBalance(Nikita));
        Assert.Equal(free-(take?2:0),play.PersonalFreeHours(day));
        Assert.Null(career.PendingRest());
        var result=Assert.Single(career.RestPlans!);
        Assert.Equal(take?RestOutcome.Taken:RestOutcome.Released,result.Result);
        Assert.Equal(take,play.PersonalActivityUnavailableReason(PersonalActionKind.Rest)!=null);
        Assert.Equal(take,play.PersonalHistory(Nikita).Any(h=>h.Id==result.Receipt(career)!.Id));
        Assert.DoesNotContain(play.PersonalHistory(Mikhail),h=>h.Id==result.Receipt(career)!.Id);
        Assert.Equal(career.Health,ReopenMotion(loaded).Career!.Health);
    }

    [Fact]
    public void PlannedRest_last_week_shift_fatigue_tracks_booking_then_actual_rest()
    {
        var w=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.BeginPersonalCareer(Nikita);
        sim.AdvanceTo(new DateOnly(2027,7,1));
        sim.DoPersonalActivity(PersonalActionKind.Volunteer);
        var due=new DateOnly(2027,7,5);
        Assert.Equal(4,w.Career!.ShiftFatigue(due,30));
        var option=sim.PreviewRest(due.AddDays(-1))!;
        sim.ReserveRest(option);
        Assert.Equal(0,w.Career.ShiftFatigue(due,30));
        sim.ReleaseRest(option.Plan);
        Assert.Equal(4,w.Career.ShiftFatigue(due,30));
        sim.ReserveRest(sim.PreviewRest(option.Plan.On)!);
        sim.AdvanceTo(due);
        Assert.Equal(0,w.Career.ShiftFatigue(due,30));
        Assert.Equal(2,ReopenMotion(w).Career!.RestPlans!.Count);
    }

    [Fact]
    public void PlannedRest_three_date_return_and_work_schedule_must_fit_together()
    {
        var (w,f)=StayStart(1501,8,23);
        var game=CampaignSimulator.ForLivePilot(w);
        var trip=game.PreviewAwayStay(f.Id,PersonalTravel.AwayBus)!;
        var hold=game.PreviewRest(trip.Stay.ReturnOn())!;
        game.ReserveRest(hold);
        Assert.Equal(StayBlock.Time,game.PreviewAwayStay(f.Id,trip.Travel)!.Block);
        Assert.Throws<InvalidOperationException>(()=>game.BookAwayStay(trip));
        game.ReleaseRest(hold.Plan);
        game.BookAwayStay(game.PreviewAwayStay(f.Id,trip.Travel)!);
        Assert.Null(game.PreviewRest(hold.Plan.On));
        Assert.Throws<InvalidOperationException>(()=>game.ReserveRest(hold));
        Assert.NotNull(ReopenMotion(w).Career!.Trips.Single().Stay);
    }

    [Fact]
    public void PlannedRest_real_recovery_unlocks_a_ticket_before_the_actual_home_gate()
    {
        var w=LongShiftStart();
        var sim=CampaignSimulator.ForLivePilot(w);
        var match=sim.UpcomingPersonalFixtures().First();
        Assert.Equal(new DateOnly(2026,9,4),match.Date);
        Assert.Equal(8,w.Career!.Health);
        Assert.NotNull(Assert.Single(sim.PersonalTripOffers(match.Id)).UnavailableReason);
        sim.ReserveRest(sim.PreviewRest(match.Date.AddDays(-1))!);
        Assert.NotNull(Assert.Single(sim.PersonalTripOffers(match.Id)).UnavailableReason);
        sim.AdvanceTo(match.Date.AddDays(-1));
        Assert.Equal(26,w.Career.Health);
        var money=w.PersonalBalance(Nikita);
        sim.BookPersonalTrip(match.Id,PersonalTravel.HomeTicket);
        Assert.Equal(money-22,w.PersonalBalance(Nikita));
        Assert.False(sim.HasAttended(Nikita,match.Id));
        sim.AdvanceTo(match.Date);
        var loaded=ReopenMotion(w);
        Assert.Equal(PersonalTripResult.Attended,Assert.Single(loaded.Career!.Trips).Result);
        Assert.Single(loaded.PassportStamps,s=>s.CharacterId==Nikita && s.FixtureId==match.Id);
        Assert.Equal(21,loaded.Career.Health);
    }

    [Fact]
    public void PlannedRest_never_accepts_stripped_or_premature_recovery()
    {
        var w=LongShiftStart();
        var sim=CampaignSimulator.ForLivePilot(w);
        var quote=sim.PreviewRest(w.CurrentDate.AddDays(2))!;
        sim.ReserveRest(quote);
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,j=>j["FormatVersion"]=309,310));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,j=>j["PersonalCareer"]!["RestPlans"]=null,310));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,j=>j["PersonalCareer"]!["RestPlans"]![0]!["After"]=100,310));
        sim.AdvanceTo(quote.Plan.On);
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,j=>j["PersonalCareer"]!["RestPlans"]![0]!["After"]=100,310));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,j=>j["PersonalCareer"]!["Activities"]!.AsArray().RemoveAt(1),310));
        Assert.Throws<InvalidDataException>(()=>ReopenMotion(w,j=>j["PersonalCareer"]!["Activities"]![1]!["Hours"]=1,310));
    }
}
