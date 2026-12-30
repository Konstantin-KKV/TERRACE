using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class PersonalDayBudgetTests
{
    [Theory]
    [InlineData(CareerOpening.Regular)]
    [InlineData(CareerOpening.Trainee)]
    [InlineData(CareerOpening.Carer)]
    public void The_diary_reconciles_real_schedules_without_writing_the_slot(CareerOpening opening)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        Assert.Equal(default(PersonalDayBudget), sim.PreviewPersonalDayBudget(world.CurrentDate));
        sim.BeginPersonalCareer(sim.CareerChoices().First().Id, opening);
        var career = world.Career!;
        var events = world.History.Count;
        var funds = world.PersonalBalance(career.CharacterId);
        for (int i = 0; i < 7; i++)
        {
            var date = world.CurrentDate.AddDays(i);
            var view = sim.PreviewPersonalDayBudget(date);
            int expected = date.DayOfWeek switch
            {
                DayOfWeek.Sunday => career.FamilySupport >= 50 ? 6 : 4,
                DayOfWeek.Saturday => 10,
                _ => career.EmploymentOn(date) switch
                {
                    PersonalEmployment.FullTime => AwayShift.FullTimeFree,
                    PersonalEmployment.PartTime => 7,
                    _ => 10
                }
            };
            var reserved = opening switch
            {
                CareerOpening.Trainee when date.DayOfWeek is DayOfWeek.Tuesday or DayOfWeek.Thursday => 2,
                CareerOpening.Carer when date.DayOfWeek == DayOfWeek.Saturday => 3,
                _ => 0
            };
            Assert.Equal(reserved, view.HomeOrCollege);
            Assert.Equal(expected - reserved, view.Balance);
            Assert.Equal(expected - reserved, sim.PersonalFreeHours(date));
        }
        Assert.Equal(events, world.History.Count);
        Assert.Equal(funds, world.PersonalBalance(career.CharacterId));
    }

    [Fact]
    public void Choosing_study_binds_real_money_and_hours_once()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var id = sim.CareerChoices().First().Id;
        sim.BeginPersonalCareer(id);
        var cash = world.PersonalBalance(id);
        var today = world.CurrentDate;
        var before = sim.PreviewPersonalDayBudget(today);
        sim.DoPersonalActivity(PersonalActionKind.Study);
        var after = sim.PreviewPersonalDayBudget(today);
        Assert.Equal(before with { Activities = before.Activities + 3 }, after);
        Assert.Equal(cash - 12m, world.PersonalBalance(id));
        Assert.Equal(before.Free - 3, after.Free);
        Assert.Equal(0, sim.PreviewPersonalDayBudget(today.AddDays(1)).Activities);
    }

    [Theory]
    [InlineData(PersonalActionKind.Rest)]
    [InlineData(PersonalActionKind.Family)]
    [InlineData(PersonalActionKind.Volunteer)]
    [InlineData(PersonalActionKind.Study)]
    public void Choices_preview_exact_immediate_effects(PersonalActionKind action)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(sim.CareerChoices().First().Id);
        var career = world.Career!;
        var before = (career.Health, career.FamilySupport, career.Activities.Count);
        var quote = sim.PreviewActivityEffects(action);
        Assert.Equal(before, (career.Health, career.FamilySupport, career.Activities.Count));
        sim.DoPersonalActivity(action);
        Assert.Equal(quote, (career.Health, career.FamilySupport));
    }

    [Fact]
    public void Shortfall_and_time_saved_are_signed()
    {
        var plan = new PersonalDayBudget(10, 6, 0, -1, -2, 0, -1, Match: 7);
        Assert.Equal(4, plan.AfterSchedule);
        Assert.Equal(-3, plan.Balance);
        Assert.Equal(3, plan.Shortfall);
        Assert.Equal(0, plan.Free);
    }
}
