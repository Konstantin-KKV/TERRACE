using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play) LastWednesday()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var game=CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(Nikita);
        game.DoPersonalActivity(PersonalActionKind.Study);
        game.DoPersonalActivity(PersonalActionKind.Family);
        Assert.Null(game.PreviewPersonalRoutine());
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        return (world,game);
    }

    [Fact]
    public void Personal_routine_replays_standard_actions_in_order_without_a_special_save_format()
    {
        var (world,game)=LastWednesday();
        MotionSlot(world,"wednesday");
        var expected=CoastsLoad(world);
        var manual=CampaignSimulator.ForLivePilot(expected);
        var before=(world.IdentifierSequence,world.History.Count,world.Transactions.Count);
        var preview=game.PreviewPersonalRoutine()!;
        Assert.Null(preview.Blocked);
        Assert.Equal(17,preview.Cost);
        Assert.Equal(6,preview.Hours);
        Assert.Equal(before,(world.IdentifierSequence,world.History.Count,world.Transactions.Count));
        Assert.Throws<InvalidOperationException>(()=>game.RepeatPersonalRoutine(preview with {Cost=0}));
        Assert.Throws<InvalidOperationException>(()=>game.RepeatPersonalRoutine(preview with {Sources=preview.Sources.Reverse().ToArray()}));
        Assert.Equal(before,(world.IdentifierSequence,world.History.Count,world.Transactions.Count));
        game.RepeatPersonalRoutine(preview);
        Assert.Throws<InvalidOperationException>(()=>game.RepeatPersonalRoutine(preview));
        Assert.NotNull(game.PreviewPersonalRoutine()!.Blocked);
        manual.DoPersonalActivity(PersonalActionKind.Study);
        manual.DoPersonalActivity(PersonalActionKind.Family);
        var after=CoastsLoad(world);
        Assert.Equal(expected.IdentifierSequence,after.IdentifierSequence);
        Assert.Equal(expected.Transactions.ToArray(),after.Transactions.ToArray());
        Assert.Equal(expected.Career!.Activities.ToArray(),after.Career!.Activities.ToArray());
        Assert.Equal(expected.History.Select(h=>h.Id),after.History.Select(h=>h.Id));
        Assert.Equal(preview.CashBefore-preview.Cost,after.PersonalBalance(Nikita));
        Assert.Equal(preview.FreeBefore-preview.Hours,game.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(preview.SupportAfter,after.Career.FamilySupport);
        Assert.Equal(2,after.Career.EducationSessions);
    }

    [Fact]
    public void Personal_routine_does_not_partly_execute_when_today_has_changed()
    {
        var (world,game)=LastWednesday();
        var original=game.PreviewPersonalRoutine()!;
        game.DoPersonalActivity(PersonalActionKind.Rest);
        var busy=game.PreviewPersonalRoutine()!;
        Assert.True(busy.FreeBefore<busy.Hours);
        Assert.NotNull(busy.Blocked);
        MotionSlot(world,"busy");
        var before=(world.IdentifierSequence,world.History.Count,world.Transactions.Count);
        Assert.Throws<InvalidOperationException>(()=>game.RepeatPersonalRoutine(original));
        Assert.Throws<InvalidOperationException>(()=>game.RepeatPersonalRoutine(busy));
        Assert.Throws<InvalidOperationException>(()=>game.RepeatPersonalRoutine(busy with {Blocked=null}));
        Assert.Equal(before,(world.IdentifierSequence,world.History.Count,world.Transactions.Count));
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Null(game.PreviewPersonalRoutine());
        Assert.Throws<InvalidOperationException>(()=>game.RepeatPersonalRoutine(original));
        Assert.Equal(3,CoastsLoad(world).Career!.Activities.Count);
    }

    [Fact]
    public void Personal_routine_rechecks_the_whole_price_even_when_each_item_is_affordable()
    {
        var (world,game)=LastWednesday();
        var cash=world.PersonalBalance(Nikita);
        world.Transactions.Add(new(Guid.NewGuid(),world.CurrentDate,13-cash,Nikita.Value.ToString(),"test","Personal: QA"));
        var shortfall=game.PreviewPersonalRoutine()!;
        Assert.All(shortfall.Sources,s=>Assert.Null(game.PersonalActivityUnavailableReason(s.Kind)));
        Assert.NotNull(shortfall.Blocked);
        Assert.Throws<InvalidOperationException>(()=>game.RepeatPersonalRoutine(shortfall));
        Assert.Equal(13,world.PersonalBalance(Nikita));
        Assert.Equal(2,world.Career!.Activities.Count);
    }

    [Fact]
    public void Personal_routine_never_renews_a_subscription_or_charges_a_prepaid_visit()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var game=CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(Nikita,CareerOpening.Carer);
        game.AdvanceTo(new DateOnly(2026,10,1));
        game.DoPersonalActivity(PersonalActionKind.FamilySundays);
        game.AdvanceTo(new DateOnly(2026,10,8));
        Assert.Null(game.PreviewPersonalRoutine());
        game.AdvanceTo(new DateOnly(2026,10,11));
        Assert.Null(game.PreviewPersonalRoutine());
        var loaded=CoastsLoad(world);
        Assert.Equal(2,loaded.Career!.Activities.Count(a=>a.Kind==PersonalActionKind.Family));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Personal_routine_uses_real_recovery_limits_and_workshop_fatigue(bool restFirst)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var game=CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(Nikita);
        game.DoPersonalActivity(restFirst ? PersonalActionKind.Rest : PersonalActionKind.Volunteer);
        game.DoPersonalActivity(restFirst ? PersonalActionKind.Volunteer : PersonalActionKind.Rest);
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        var preview=game.PreviewPersonalRoutine()!;
        game.RepeatPersonalRoutine(preview);
        var loaded=CoastsLoad(world);
        Assert.Equal(preview.HealthAfter,loaded.Career!.Health);
        Assert.Equal(preview.CashBefore,loaded.PersonalBalance(Nikita));
        Assert.Equal(4,loaded.Career!.Activities.Count);
    }
}
