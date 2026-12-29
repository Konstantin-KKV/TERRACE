using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play,CourtSession Held) JulyFitness(bool spend)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var game=CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(Nikita);
        var slot=game.CourtCalendar().First(c=>c.Slot.Class==CourtClass.Fitness);
        Assert.Equal(new DateOnly(2026,7,6),slot.Slot.Day);
        var held=game.RegisterForCourt(slot);
        if (spend)
        {
            var games=game.UpcomingPersonalFixtures();
            game.BookPersonalTrip(games[0].Id,PersonalTravel.HomeTicket);
            game.BookPersonalTrip(games[1].Id,PersonalTravel.AwayRail);
            game.DoPersonalActivity(PersonalActionKind.Study);
            game.DoPersonalActivity(PersonalActionKind.Family);
            for (int visit=0;visit<3;visit++)
            {
                game.AdvanceTo(world.CurrentDate.AddDays(1));
                game.DoPersonalActivity(PersonalActionKind.Family);
            }
            Assert.Equal(0,world.PersonalBalance(Nikita));
        }
        var copy=CoastsLoad(world);
        return (copy,CampaignSimulator.ForLivePilot(copy),held);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Court_clock_stops_before_an_unfunded_Monday_even_when_pay_is_due_the_same_morning(bool withdraw)
    {
        var (world,game,held)=JulyFitness(true);
        var initial=world.CurrentDate;
        if (withdraw) MotionSlot(world,"cash");
        var stop=game.AdvanceToDecision(held.Day);
        Assert.Equal(held.Day.AddDays(-1),stop.FinalDate);
        Assert.Equal(held.Day.DayNumber-initial.DayNumber-1,stop.DaysAdvanced);
        var warning=game.DecisionStop()!;
        Assert.Equal(DecisionPriority.Deadline,warning.Priority);
        Assert.Equal(held.Day,warning.Due);
        Assert.Equal(4,warning.Amount);
        Assert.Equal(DecisionTopic.Court,warning.Topic);
        Assert.Equal(held.Reservation,warning.Court!.Reservation);
        Assert.False(warning.BelowCondition);
        Assert.Equal(0,game.AdvanceToDecision().DaysAdvanced);
        if (withdraw)
        {
            game.WithdrawFromCourt(held.Reservation);
            Assert.Null(game.DecisionStop());
            Assert.Equal(held.Day,game.AdvanceToDecision(held.Day).FinalDate);
        }
        else game.AdvanceTo(held.Day);
        var saved=CoastsLoad(world);
        var closed=Assert.Single(saved.Career!.Sport!);
        Assert.Equal(withdraw ? CourtResult.Withdrawn : CourtResult.InsufficientFunds,closed.Result);
        Assert.Null(closed.Charge);
        Assert.True(saved.PersonalBalance(Nikita)>0);
        Assert.Equal(7,game.PersonalFreeHours(held.Day));
    }

    [Fact]
    public void Court_clock_low_condition_can_be_reviewed_then_cleared_with_an_ordinary_rest()
    {
        var (world,game,held)=JulyFitness(false);
        game.AdvanceTo(held.Day.AddDays(-1));
        // Explicit boundary input, followed by an ordinary workshop shift.
        world.Career!.Health=CourtSlot.MinimumCondition;
        Assert.Null(game.CourtDeadline());
        game.DoPersonalActivity(PersonalActionKind.Volunteer);
        var warning=game.CourtDeadline()!;
        Assert.True(warning.BelowCondition);
        Assert.Equal(0,warning.Amount);
        Assert.Equal(held.Reservation,warning.Court!.Reservation);
        Assert.Equal(0,game.AdvanceToDecision().DaysAdvanced);
        var before=game.PersonalFreeHours(world.CurrentDate);
        game.DoPersonalActivity(PersonalActionKind.Rest);
        Assert.Equal(before-2,game.PersonalFreeHours(world.CurrentDate));
        Assert.Null(game.CourtDeadline());
        Assert.Equal(held.Day,game.AdvanceToDecision().FinalDate);
        Assert.Equal(CourtResult.Completed,Assert.Single(world.Career.Sport!).Result);
    }

    [Fact]
    public void Court_clock_connects_the_reserved_hours_fee_and_actual_receipt_without_stopping_for_every_booking()
    {
        var (world,game,held)=JulyFitness(false);
        MotionSlot(world,"funded");
        var state=(world.IdentifierSequence,world.Transactions.Count,world.History.Count);
        var day=game.PreviewPersonalWeek().Dates.Single(d=>d.Day==held.Day);
        Assert.Equal(2,day.Reserved);
        Assert.Equal(5,day.HoursLeft);
        Assert.Contains(day.Decisions,e=>e.On==held.Day && e.Priority==DecisionPriority.Commitment && e.Amount==4);
        Assert.Equal(state,(world.IdentifierSequence,world.Transactions.Count,world.History.Count));
        Assert.Equal(held.Day,game.AdvanceToDecision(held.Day.AddDays(1)).FinalDate);
        var closed=Assert.Single(world.Career!.Sport!);
        Assert.Equal(CourtResult.Completed,closed.Result);
        var result=game.DecisionStop(afterAdvance:true)!;
        Assert.Equal(DecisionPriority.Result,result.Priority);
        Assert.Equal(4,result.Amount);
        Assert.Equal(closed.Record,result.Court!.Record);
        Assert.Null(game.DecisionStop());
        var again=CoastsLoad(world);
        Assert.Single(again.Transactions,t=>t.Id==closed.Charge && t.Amount==-4);
        game.SetPersonalMode(false);
        Assert.DoesNotContain(game.DecisionJournal(),e=>e.Priority==DecisionPriority.Result && e.Amount==4);
    }
}
