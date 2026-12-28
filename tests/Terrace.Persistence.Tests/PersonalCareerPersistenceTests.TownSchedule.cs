using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Town_schedule_respects_a_hall_reservation_withdrawal_and_completed_training_both_ways()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.AdvanceTo(new DateOnly(2026,7,5));
        var saturday = new DateOnly(2026,7,11);
        CitySession Training(CampaignSimulator run) => run.PreviewCitySession(group,CityActivity.Training,saturday);
        CourtOffer Wrestling(CampaignSimulator run) => run.CourtCalendar(hall:true).Single(o => o.Slot.Day == saturday);
        Assert.Null(Training(sim).Block);
        Assert.Null(Wrestling(sim).Block);
        var other = CoastsLoad(world);
        var booking = sim.RegisterForCourt(Wrestling(sim),true);
        var loaded = CoastsLoad(world);
        var resumed = CampaignSimulator.ForLivePilot(loaded);
        Assert.Equal(CityBlock.SportsBooking,Training(resumed).Block);
        var next = resumed.CityAlternatives(Training(resumed));
        Assert.NotEmpty(next);
        Assert.All(next,o => Assert.True(o.Day == saturday.AddDays(7) && o.Block == null));
        Assert.Null(loaded.Career!.CityVisits);
        var charge = world.Transactions.Count;
        sim.WithdrawFromCourt(booking.Reservation);
        Assert.Null(Training(sim).Block);
        Assert.Equal(charge,world.Transactions.Count);
        sim.AdvanceTo(saturday);
        sim.AttendCitySession(Training(sim));
        Assert.Single(CoastsLoad(world).Career!.CityVisits!);

        resumed.AdvanceTo(saturday);
        Assert.Equal(CourtResult.Completed,Assert.Single(loaded.Career.Sport!).Result);
        Assert.Equal(CityBlock.SportsBooking,Training(resumed).Block);
        Assert.Throws<InvalidOperationException>(() => resumed.AttendCitySession(Training(resumed)));
        var local = CampaignSimulator.ForLivePilot(other);
        local.AdvanceTo(saturday);
        var stale = Wrestling(local);
        Assert.Null(stale.Block);
        local.AttendCitySession(Training(local));
        Assert.Equal(CourtBlock.CityVisit,Wrestling(local).Block);
        Assert.Throws<InvalidOperationException>(() => local.RegisterForCourt(stale,true));
        Assert.Null(CoastsLoad(other).Career!.Sport);
    }

    [Fact]
    public void Town_schedule_checks_the_actual_group_journey_even_when_there_are_hours_left()
    {
        var (world,sim,id,game) = ShiftStart(11,5,opening:CareerOpening.Regular);
        var saturday = game.Date.AddDays(-1);
        var offer = sim.PersonalAwayOffers(game.Id).Single(o => o.Group == id);
        Assert.Null(offer.Block);
        Assert.True(offer.Journey!.Outward > 0);
        var local = sim.CourtCalendar(hall:true).Single(o => o.Slot.Day == saturday);
        Assert.Null(local.Block);
        var alternate=CoastsLoad(world);
        sim.CommitPersonalAwayDay(game.Id,AwayDayChoice.WithGroup,id);
        Assert.True(sim.PersonalFreeHours(saturday) >= local.Slot.Hours);
        var loaded=CampaignSimulator.ForLivePilot(CoastsLoad(world));
        Assert.Equal(CityBlock.Travelling,loaded.PreviewCitySession(id,CityActivity.Training,saturday).Block);
        Assert.Equal(CourtBlock.Travelling,loaded.CourtCalendar(hall:true).Single(o => o.Slot.Day == saturday).Block);
        Assert.Throws<InvalidOperationException>(() => loaded.RegisterForCourt(local,true));
        var reverse=CampaignSimulator.ForLivePilot(alternate);
        var booking=reverse.RegisterForCourt(local,true);
        Assert.Equal(AwayDayBlock.LocalBooking,reverse.PersonalAwayOffers(game.Id).Single(o=>o.Group==id).Block);
        Assert.Throws<InvalidOperationException>(() => reverse.CommitPersonalAwayDay(game.Id,AwayDayChoice.WithGroup,id));
        reverse.WithdrawFromCourt(booking.Reservation);
        Assert.Null(reverse.PersonalAwayOffers(game.Id).Single(o=>o.Group==id).Block);
    }

    [Fact]
    public void Town_schedule_releases_the_return_date_if_the_group_never_departed()
    {
        var (world,sim,id,game) = ShiftStart(11,5,live:false,opening:CareerOpening.Regular);
        var monday=game.Date.AddDays(1);
        sim.CommitPersonalAwayDay(game.Id,AwayDayChoice.WithGroup,id);
        Assert.True(Assert.Single(world.Career!.AwayDays!).ReservedOn(monday)>0);
        Assert.Equal(CourtBlock.Travelling,sim.CourtCalendar().Single(o=>o.Slot.Day==monday).Block);
        sim.AdvanceTo(game.Date);
        Assert.Equal(AwayDayResult.NoTransport,Assert.Single(world.Career.AwayDays!).Result);
        Assert.Equal(0,Assert.Single(world.Career.AwayDays!).ReservedOn(monday));
        Assert.NotEqual(CourtBlock.Travelling,sim.CourtCalendar().Single(o=>o.Slot.Day==monday).Block);
    }

    [Fact]
    public void Town_schedule_allows_separate_print_table_and_football_when_hours_cover_both()
    {
        var world=CampaignFactory.CreateNewCampaign();
        var sim=CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var day=world.CurrentDate;
        var owner=world.SelectedOrganizationId!.Value;
        var opening=sim.PersonalFreeHours(day);
        var session=sim.CourtCalendar().Single(o=>o.Slot.Day==day);
        var visit=sim.PreviewCitySession(owner,CityActivity.PrintTable,day);
        sim.AttendCitySession(visit);
        Assert.Equal(CourtResult.Completed,sim.RegisterForCourt(session).Result);
        var saved=CoastsLoad(world);
        Assert.Single(saved.Career!.CityVisits!);
        Assert.Single(saved.Career.Sport!);
        Assert.Equal(opening-CityVisit.Hours-session.Slot.Hours,sim.PersonalFreeHours(day));
    }
}
