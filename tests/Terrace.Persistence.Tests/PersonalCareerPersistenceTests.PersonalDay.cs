using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(99)]
    [InlineData(2026)]
    public void PersonalDayInQuietSeasonKeepsAnActualLocalMeetingOptional(int seed)
    {
        var world=CampaignFactory.CreateNewCampaign(seed);
        var game=CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(Nikita,CareerOpening.Regular);
        game.SetPersonalAim(CareerAim.Press);
        game.AdvanceTo(new DateOnly(2026,11,4));
        Assert.DoesNotContain(game.UpcomingPersonalFixtures(),f=>f.Date<=world.CurrentDate.AddDays(28));
        var cash=world.PersonalBalance(Nikita);
        var free=game.PersonalFreeHours(world.CurrentDate);
        var history=world.History.Count;
        var ledger=world.Transactions.Count;
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            var baseline=File.ReadAllBytes(path);
            var option=Assert.IsType<PersonalDayOption>(game.PersonalDayAlternative());
            var visit=Assert.IsType<CitySession>(option.Visit);
            Assert.Equal(CityActivity.PrintTable,visit.Activity);
            Assert.NotNull(visit.Host);
            Assert.Null(visit.Block);
            Assert.Equal(visit.Cost,option.Cost);
            Assert.Equal(CityVisit.Hours,option.Hours);
            Assert.Equal(world.CurrentDate,visit.Day);
            Assert.Equal(visit.Host,game.PersonalDayAlternative()!.Visit!.Host);
            Assert.Equal(history,world.History.Count);
            Assert.Equal(ledger,world.Transactions.Count);
            store.Save(world,path);
            Assert.Equal(baseline,File.ReadAllBytes(path));
            MotionSlot(world,"between-"+seed);

            var joined=game.AttendCitySession(visit);
            Assert.Equal(free-option.Hours,game.PersonalFreeHours(world.CurrentDate));
            Assert.Equal(cash-option.Cost,world.PersonalBalance(Nikita));
            Assert.Equal(visit.Host,joined.Host);
            Assert.Null(game.PersonalDayAlternative()?.Visit);
            Assert.Throws<InvalidOperationException>(()=>game.AttendCitySession(visit));
            store.Save(world,path);
            var resumed=store.Load(path);
            Assert.Equal(visit.Host,resumed.Career!.CityVisits!.Single().Host);
            Assert.Equal(cash-option.Cost,resumed.PersonalBalance(Nikita));
            Assert.Equal(free-option.Hours,CampaignSimulator.ForLivePilot(resumed).PersonalFreeHours(resumed.CurrentDate));
        });
    }

    [Fact]
    public void PersonalDayRespectsHomePriorityAndDoesNotBookStaleOffers()
    {
        var world=CampaignFactory.CreateNewCampaign();
        var game=CampaignSimulator.ForLivePilot(world);
        Assert.Throws<InvalidOperationException>(()=>game.PersonalDayAlternative());
        game.BeginPersonalCareer(Nikita,CareerOpening.Regular);
        var earlier=Assert.IsType<CitySession>(game.PersonalDayAlternative()?.Visit);
        game.SetPersonalAim(CareerAim.Home);
        var option=game.PersonalDayAlternative();
        Assert.Equal(PersonalActionKind.Family,option?.Activity);
        game.DoPersonalActivity(option!.Activity!.Value);
        Assert.NotEqual(PersonalActionKind.Family,game.PersonalDayAlternative()?.Activity);
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        var cash=world.PersonalBalance(Nikita);
        Assert.Throws<InvalidOperationException>(()=>game.AttendCitySession(earlier));
        Assert.Equal(cash,world.PersonalBalance(Nikita));
        Assert.Empty(world.Career!.CityVisits??[]);
    }
}
