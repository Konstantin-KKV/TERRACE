using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true, 2, 0)]
    [InlineData(false, 0, 5)]
    public void NextPayDay_leads_protect_the_week_and_allow_the_deliberate_tradeoff(bool cook, int cash, int shortfall)
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(Nikita, CareerOpening.Regular);
        game.SetPersonalAim(CareerAim.Specialist);
        game.ChangePersonalEmployment(PersonalEmployment.Unemployed);
        game.DoPersonalActivity(PersonalActionKind.Study);
        var day = new DateOnly(2026, 8, 13);
        var monday = day.AddDays(4);
        game.AdvanceTo(day);
        Assert.Equal(34m, world.PersonalBalance(Nikita));
        Assert.Equal(7m, game.PreviewHousehold()!.Remaining);
        var transactions = world.Transactions.Count;
        var count = world.History.Count;
        var offer = Assert.IsType<PersonalDayOption>(game.PersonalDayAlternative());
        Assert.Equal(new DailyReserve(monday, 7m, 12m, PersonalActionKind.Study, null, 7m), offer.Reserve);
        Assert.Equal(PersonalActionKind.Housework, offer.Activity);
        Assert.Equal(3, offer.Hours);
        Assert.Equal(0m, offer.Cost);
        Assert.Equal(offer, CampaignSimulator.ForLivePilot(ReopenMotion(world)).PersonalDayAlternative());
        Assert.Equal(transactions, world.Transactions.Count);
        Assert.Equal(count, world.History.Count);
        if (cook)
        {
            SavePriorities(world, "thin");
            game.DoPersonalActivity(PersonalActionKind.Housework);
            Assert.Equal(14m, game.PreviewHousehold()!.Remaining);
            var revised = game.PersonalDayAlternative();
            Assert.Equal(PersonalActionKind.Study, revised!.Activity);
            Assert.Null(revised.Reserve);
        }
        // Direct booking remains possible with a low margin. No auto-payment.
        game.DoPersonalActivity(PersonalActionKind.Study);
        Assert.Equal(cook ? 4 : 7, game.PersonalFreeHours(day));
        Assert.Equal(22m, world.PersonalBalance(Nikita));
        Assert.Equal(2, world.Career!.EducationSessions);
        Assert.Equal(transactions + 1, world.Transactions.Count);
        Assert.Equal((decimal)shortfall, game.PreviewHousehold()!.Shortfall);
        var after = ReopenMotion(world);
        game = CampaignSimulator.ForLivePilot(after);
        game.AdvanceTo(monday);
        Assert.Equal((decimal)cash, after.PersonalBalance(Nikita));
        Assert.Equal((decimal)shortfall, game.PreviewHousehold()!.LastShortfall);
        Assert.Equal(2, after.Career!.EducationSessions);
    }

    [Fact]
    public void NextPayDay_keeps_the_city_session_on_the_calendar_after_one_expense_displaces_another()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(Nikita, CareerOpening.Regular);
        game.ChangePersonalEmployment(PersonalEmployment.Unemployed);
        game.DoPersonalActivity(PersonalActionKind.Study);
        game.AdvanceTo(new DateOnly(2026, 8, 13));
        game.DoPersonalActivity(PersonalActionKind.Housework);
        game.DoPersonalActivity(PersonalActionKind.Study);
        game.SetPersonalAim(CareerAim.LocalSport);
        game.AdvanceTo(new DateOnly(2026, 8, 15));
        var visit = Assert.IsType<CitySession>(game.PreviewPersonalWeek().Dates[0].Local);
        Assert.Equal(CityActivity.Training, visit.Activity);
        Assert.Equal(5m, visit.Cost);
        Assert.Equal(2m, game.PreviewHousehold()!.Remaining);
        var lead = game.PersonalDayAlternative();
        Assert.Equal(PersonalActionKind.Rest, lead?.Activity);
        Assert.Equal(new DailyReserve(new DateOnly(2026, 8, 17), 2m, 5m, null, CityActivity.Training, 0m), lead!.Reserve);
        SavePriorities(world, "court");
        game.AttendCitySession(visit);
        Assert.Equal(3m, game.PreviewHousehold()!.Shortfall);
        var saved = ReopenMotion(world);
        game = CampaignSimulator.ForLivePilot(saved);
        game.AdvanceTo(new DateOnly(2026, 8, 17));
        Assert.Equal(3m, game.PreviewHousehold()!.LastShortfall);
    }

    [Fact]
    public void NextPayDay_uses_the_active_aim_and_keeps_other_meetings_available()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var game = CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(Nikita, CareerOpening.Regular);
        var general = Assert.IsType<CitySession>(game.PersonalDayAlternative()!.Visit);
        game.SetPersonalAim(CareerAim.Specialist);
        var study = game.PersonalDayAlternative();
        Assert.Equal(PersonalActionKind.Study, study!.Activity);
        Assert.Null(study.Reserve);
        Assert.Equal(general.Host, game.PreviewPersonalWeek().Dates[0].Local?.Host);
        game.DoPersonalActivity(PersonalActionKind.Study);
        Assert.Equal(general.Host, game.PersonalDayAlternative()!.Visit?.Host);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        game.SetPersonalAim(CareerAim.None);
        Assert.NotEqual(PersonalActionKind.Study, game.PersonalDayAlternative()?.Activity);
    }
}
