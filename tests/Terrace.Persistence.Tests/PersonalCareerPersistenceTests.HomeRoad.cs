using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, CampaignSimulator Sim, OrganizationId Group, Fixture Match) HomeRoad()
    {
        var (world, sim, id, match) = ShiftStart(45, 5, opening: CareerOpening.Regular);
        sim.AdvanceTo(match.Date.AddDays(-12));
        for (var i = 0; i < 4; i++)
        {
            sim.DoPersonalActivity(PersonalActionKind.Family);
            sim.AdvanceTo(world.CurrentDate.AddDays(1));
        }
        var sunday = match.Date.AddDays(1);
        Assert.Equal(DayOfWeek.Sunday, sunday.DayOfWeek);
        Assert.Null(sim.PersonalActivityUnavailableReason(PersonalActionKind.FamilySundays));
        var leg = sim.PersonalAwayOffers(match.Id).Single(o => o.Group == id);
        Assert.Null(leg.Block);
        Assert.True(leg.Journey!.Return > 0);
        Assert.True(sim.PersonalFreeHours(sunday) - leg.Journey.Return >= PersonalCareer.VisitHours);
        return (world, sim, id, match);
    }

    [Fact]
    public void HomeRoad_sunday_visit_and_return_leg_conflict_in_both_booking_orders()
    {
        var (world, sim, id, game) = HomeRoad();
        var reverse = ReopenMotion(world);
        sim.CommitPersonalAwayDay(game.Id, AwayDayChoice.WithGroup, id);
        Assert.True(sim.PersonalFreeHours(game.Date.AddDays(1)) >= PersonalCareer.VisitHours);
        var cash = world.PersonalBalance(world.Career!.CharacterId);
        var count = world.Transactions.Count;
        var blocked = sim.PersonalActivityUnavailableReason(PersonalActionKind.FamilySundays);
        Assert.Contains("2026-08-16", blocked ?? "");
        Assert.Throws<InvalidOperationException>(() => sim.DoPersonalActivity(PersonalActionKind.FamilySundays));
        Assert.Equal(count, world.Transactions.Count);
        Assert.Equal(cash, world.PersonalBalance(world.Career.CharacterId));
        SavePriorities(world, "home-road");
        var other = CampaignSimulator.ForLivePilot(reverse);
        other.DoPersonalActivity(PersonalActionKind.FamilySundays);
        Assert.Equal(AwayDayBlock.LocalBooking, other.PersonalAwayOffers(game.Id).Single(o => o.Group == id).Block);
        Assert.Throws<InvalidOperationException>(() => other.CommitPersonalAwayDay(game.Id, AwayDayChoice.WithGroup, id));
        Assert.Equal(cash - 20, reverse.PersonalBalance(reverse.Career!.CharacterId));
        SavePriorities(reverse, "home-first");
        var loaded = ReopenMotion(reverse);
        var again = CampaignSimulator.ForLivePilot(loaded);
        again.AdvanceTo(game.Date.AddDays(1));
        Assert.Single(loaded.Career!.Activities, a => a.Kind == PersonalActionKind.Family &&
            a.On == game.Date.AddDays(1) && a.TransactionId == null);
        ReopenMotion(loaded);
    }

    [Fact]
    public void HomeRoad_spare_coach_hours_allow_rest_not_a_workshop_or_housework()
    {
        var (world, sim, id, game) = HomeRoad();
        sim.CommitPersonalAwayDay(game.Id, AwayDayChoice.WithGroup, id);
        sim.AdvanceTo(game.Date.AddDays(-1));
        var loaded = ReopenMotion(world);
        var play = CampaignSimulator.ForLivePilot(loaded);
        Assert.True(play.PersonalFreeHours(loaded.CurrentDate) >= 3);
        foreach (var kind in new[] { PersonalActionKind.Family, PersonalActionKind.Volunteer, PersonalActionKind.Housework })
        {
            Assert.NotNull(play.PersonalActivityUnavailableReason(kind));
            Assert.Throws<InvalidOperationException>(() => play.DoPersonalActivity(kind));
        }
        Assert.Null(play.PersonalActivityUnavailableReason(PersonalActionKind.Rest));
        SavePriorities(loaded, "road");
        play.DoPersonalActivity(PersonalActionKind.Rest);
        play.AdvanceTo(game.Date.AddDays(1));
        Assert.Equal(AwayDayResult.Travelled, Assert.Single(loaded.Career!.AwayDays!).Result);
        Assert.NotNull(play.PersonalActivityUnavailableReason(PersonalActionKind.Family));
        play.AdvanceTo(game.Date.AddDays(2));
        Assert.Null(play.PersonalActivityUnavailableReason(PersonalActionKind.Family));
        play.DoPersonalActivity(PersonalActionKind.Family);
        ReopenMotion(loaded);
    }
}
