using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(CareerOpening.Trainee, 22, 5, 2, 10, 0)]
    [InlineData(CareerOpening.Carer, 52, 4, 0, 7, 3)]
    public void Planning_week_reuses_shift_and_care_hours(CareerOpening opening,int wage,int thu,int classHours,
        int sat,int care)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(Nikita,opening);
        var week = game.PreviewPersonalWeek();
        Assert.Equal(7,week.Dates.Count);
        Assert.Equal(thu,week.Dates[1].HoursLeft);
        Assert.Equal(classHours,week.Dates[1].HomeOrClass);
        Assert.Equal(sat,week.Dates[3].HoursLeft);
        Assert.Equal(care,week.Dates[3].HomeOrClass);
        Assert.Equal(wage,week.Pay.Amount);
        Assert.Null(week.Household);
        Assert.Null(week.Dues);
        game.DoPersonalActivity(PersonalActionKind.Rest);
        var after = game.PreviewPersonalWeek().Dates[0];
        Assert.Equal(2,after.Reserved);
        Assert.Equal(week.Dates[0].HoursLeft-2,after.HoursLeft);
        game.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(()=>game.PreviewPersonalWeek());
    }

    [Fact]
    public void Planning_week_respects_family_Sundays_and_net_household_forecast()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita,CareerOpening.Carer);
        sim.AdvanceTo(new DateOnly(2026,10,1));
        sim.SetPersonalAim(CareerAim.Home);
        var before = sim.PreviewPersonalWeek();
        Assert.NotNull(before.Household);
        sim.DoPersonalActivity(PersonalActionKind.FamilySundays);
        var restored = CoastsLoad(world);
        var again = CampaignSimulator.ForLivePilot(restored);
        var after = again.PreviewPersonalWeek();
        Assert.Equal(CareerAim.Home,after.Aim);
        Assert.Equal(again.PreviewHousehold(),after.Household);
        var sunday = after.Dates.Single(d=>d.FamilyVisit);
        Assert.Equal(new DateOnly(2026,10,4),sunday.Day);
        Assert.Equal(PersonalCareer.VisitHours,sunday.Reserved);
        Assert.Equal(before.Dates[3].HoursLeft-PersonalCareer.VisitHours,sunday.HoursLeft);
        Assert.Equal(again.PersonalFreeHours(sunday.Day),sunday.HoursLeft);
        MotionSlot(restored,"family");
    }

    [Fact]
    public void Planning_week_restores_the_actual_meeting_without_an_advance_charge()
    {
        var w = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(w);
        sim.BeginPersonalCareer(Nikita);
        sim.SetPersonalAim(CareerAim.Press);
        sim.AdvanceTo(new DateOnly(2026,11,2));
        var state = (w.CurrentDate,w.IdentifierSequence,w.History.Count,w.Transactions.Count);
        var offer = sim.PreviewPersonalWeek().Dates[2];
        var visit = Assert.IsType<CitySession>(offer.Local);
        Assert.Equal(CityActivity.PrintTable,visit.Activity);
        Assert.Equal(state,(w.CurrentDate,w.IdentifierSequence,w.History.Count,w.Transactions.Count));
        MotionSlot(w,"print");
        var restored = CoastsLoad(w);
        var live = CampaignSimulator.ForLivePilot(restored);
        Assert.Equal(2,live.AdvanceToDecision(offer.Day).DaysAdvanced);
        var current = live.PreviewPersonalWeek().Dates[0];
        Assert.Equal(visit.Host,current.Local!.Host);
        var balance = restored.PersonalBalance(Nikita);
        live.AttendCitySession(current.Local);
        Assert.Equal(balance-visit.Cost,restored.PersonalBalance(Nikita));
        var booked = live.PreviewPersonalWeek().Dates[0];
        Assert.Equal(offer.HoursLeft-CityVisit.Hours,booked.HoursLeft);
        Assert.Null(booked.Local);
        live.SetPersonalAim(CareerAim.None);
        Assert.Equal(CareerAim.None,CampaignSimulator.ForLivePilot(CoastsLoad(restored)).PreviewPersonalWeek().Aim);
    }
}
