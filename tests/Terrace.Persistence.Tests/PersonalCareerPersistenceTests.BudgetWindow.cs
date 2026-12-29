using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BudgetWindow_home_aim_protects_only_the_preventable_monthly_charge(bool act)
    {
        var w = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(w);
        sim.BeginPersonalCareer(Nikita);
        var due = new DateOnly(2026,11,2);
        sim.AdvanceTo(due.AddDays(-4));
        Assert.DoesNotContain(sim.DecisionJournal(),x=>x.Topic==DecisionTopic.HomeBudget && x.Priority==DecisionPriority.Deadline);
        sim.SetPersonalAim(CareerAim.Home);
        var bill=sim.PreviewHousehold()!;
        Assert.Equal(0,bill.Shortfall);
        Assert.Equal(40m,bill.Cost);
        var cash=w.PersonalBalance(Nikita);
        var stop=Assert.Single(sim.DecisionJournal(),x=>x.Topic==DecisionTopic.HomeBudget);
        Assert.Equal(DecisionPriority.Deadline,stop.Priority);
        Assert.Equal(due.AddDays(-1),stop.On);
        Assert.Equal(due,stop.Due);
        Assert.Equal(0,stop.Amount);
        Assert.Equal(new HouseholdSlot(stop.On,due,20m,0m,true),stop.Home);
        Assert.Equal(cash,w.PersonalBalance(Nikita));
        if (act) SavePriorities(w,"monthly");
        Assert.Equal(3,sim.AdvanceToDecision().DaysAdvanced);
        var before=sim.PersonalFreeHours(w.CurrentDate);
        Assert.Equal(PersonalActionKind.Housework,sim.PersonalDayAlternative()?.Activity);
        Assert.Equal(0,sim.AdvanceToDecision().DaysAdvanced);
        if (act)
        {
            sim.DoPersonalActivity(PersonalActionKind.Housework);
            Assert.Equal(before-3,sim.PersonalFreeHours(w.CurrentDate));
            Assert.Null(sim.DecisionStop());
            Assert.Equal(20m,sim.PreviewHousehold()!.Cost);
        }
        var forecast=sim.PreviewHousehold()!;
        var loaded=ReopenMotion(w);
        var resume=CampaignSimulator.ForLivePilot(loaded);
        Assert.Equal(!act,resume.DecisionStop()!=null);
        resume.AdvanceTo(due);
        Assert.Equal(forecast.Remaining,loaded.PersonalBalance(Nikita));
        Assert.Equal(act ? 0 : 1,loaded.Transactions.Count(t=>t.Date==due && t.Category=="Personal: Home help"));
        Assert.DoesNotContain(resume.DecisionJournal(),x=>x.Topic==DecisionTopic.HomeBudget && x.Priority==DecisionPriority.Deadline);
        Assert.Equal(loaded.PersonalBalance(Nikita),ReopenMotion(loaded).PersonalBalance(Nikita));
    }

    [Theory]
    [InlineData(10,9.43,2.43)]
    [InlineData(13,3.91,0.0)]
    public void BudgetWindow_weekend_on_the_road_leaves_Friday_to_cook_before_the_bill(int quit,decimal shortfall,decimal remainingGap)
    {
        int slot=1501;
        var g=EditorialRegister.Group(slot);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Brazil,99,g);
        var group=w.Organizations[g];
        var who=group.Members.Keys.First(id=>id!=group.LeaderId);
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.BeginPersonalCareer(who);
        sim.AdvanceTo(new DateOnly(2026,7,quit));
        sim.ChangePersonalEmployment(PersonalEmployment.Unemployed);
        sim.AdvanceTo(new DateOnly(2026,8,18));
        var match=sim.UpcomingPersonalFixtures().Single(f=>f.AwayClubId==group.ClubId && f.Date==new DateOnly(2026,8,23));
        var quote=sim.PreviewAwayStay(match.Id,PersonalTravel.AwayBus)!;
        Console.WriteLine($"HOME WINDOW cash={w.PersonalBalance(who)} cost={quote.Stay.Total()} block={quote.Block}");
        sim.BookAwayStay(quote);
        var bill=sim.PreviewHousehold()!;
        Assert.Equal(shortfall,bill.Shortfall);
        var last=Assert.Single(sim.DecisionJournal(),x=>x.Topic==DecisionTopic.HomeBudget);
        Assert.Equal(quote.Stay.Departure().AddDays(-1),last.On);
        Assert.Equal(bill.Shortfall,last.Amount);
        Assert.Equal(new HouseholdSlot(last.On,bill.Due,7m,remainingGap,false),last.Home);
        SavePriorities(w,"friday-"+quit);
        sim.AdvanceToDecision();
        Assert.Equal(last.On,w.CurrentDate);
        Assert.Equal(last,sim.DecisionStop());
        sim.DoPersonalActivity(PersonalActionKind.Housework);
        Assert.Null(sim.DecisionStop());
        var forecast=sim.PreviewHousehold()!;
        Assert.Equal(remainingGap,forecast.Shortfall);
        sim.AdvanceTo(bill.Due);
        Assert.True(sim.HasAttended(who,match.Id));
        Assert.Equal(remainingGap,sim.PreviewHousehold()!.LastShortfall);
        Assert.Equal(forecast.Remaining,ReopenMotion(w).PersonalBalance(who));
    }
}
