using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play,CityVisit Visit) PreviousPrintShift(bool? stayed)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var game=CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(Nikita);
        var group=world.SelectedOrganizationId!.Value;
        if (stayed==null) MotionSlot(world,"visits");
        var visit=game.AttendCitySession(game.PreviewCitySession(group,CityActivity.PrintTable,world.CurrentDate));
        if (stayed.HasValue) game.AnswerCityInvitation(game.CurrentCityInvitation()!,stayed.Value);
        game.AdvanceTo(world.CurrentDate.AddDays(7));
        var active=CoastsLoad(world);
        return (active,CampaignSimulator.ForLivePilot(active),active.Career!.CityVisits!.Single());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public void City_return_a_shift_allows_one_named_return_but_a_hello_or_a_decline_does_not(bool? stayed)
    {
        var (world,game,first)=PreviousPrintShift(stayed);
        var day=world.CurrentDate;
        var money=world.PersonalBalance(Nikita);
        var free=game.PersonalFreeHours(day);
        var entries=world.History.Count;
        var original=world.Relationships.ToArray();
        var normal=game.PreviewCitySession(first.Group,first.Activity,day);
        Assert.Null(normal.Block);
        Assert.NotEqual(first.Host,normal.Host);
        Assert.Empty(game.CityCircle(first.Group,first.Activity,day));
        var chosen=game.PreviewCitySession(first.Group,first.Activity,day,first.Host);
        Assert.Equal(entries,world.History.Count);
        Assert.Equal(original,world.Relationships);
        Assert.Equal(money,world.PersonalBalance(Nikita));
        Assert.Equal(free,game.PersonalFreeHours(day));
        if (stayed!=true)
        {
            Assert.Null(game.AvailableWorkmate(first.Group,first.Activity,day));
            Assert.Equal(CityBlock.NoHost,chosen.Block);
            Assert.Throws<InvalidOperationException>(()=>game.AttendCitySession(chosen));
            Assert.Equal(entries,world.History.Count);
            return;
        }
        Assert.Null(chosen.Block);
        var oldShift=Assert.IsType<CityWorkmate>(game.AvailableWorkmate(first.Group,first.Activity,day));
        Assert.Equal(first.Receipt,oldShift.Visit.Receipt);
        Assert.Equal(first.Host,chosen.Host);
        Assert.Equal(world.Career!.Activities.Single().RecordId,oldShift.Work);
        Assert.Null(game.PublishedNewsItem(first.Group,oldShift.Reply));
        Assert.Null(game.PreviewPersonalRoutine());
        Assert.Equal(CityBlock.NoHost,game.PreviewCitySession(first.Group,first.Activity,day,normal.Host).Block);
        var second=game.AttendCitySession(chosen);
        Assert.Equal(first.Host,second.Host);
        Assert.Equal(money-chosen.Cost,world.PersonalBalance(Nikita));
        Assert.Equal(free-2,game.PersonalFreeHours(day));
        Assert.Equal(2,world.Career!.Commitments.Count);
        var before=original.Single(r=>r.From==Nikita && r.To==first.Host);
        Assert.Equal(Math.Min(100,before.Trust+10),world.Relationships.Single(r=>r.From==Nikita && r.To==first.Host).Trust);
        Assert.Throws<InvalidOperationException>(()=>game.AttendCitySession(chosen));
        var loaded=CoastsLoad(world);
        var after=CampaignSimulator.ForLivePilot(loaded);
        Assert.Equal(oldShift.Work,after.PreviousWorkWithHost(second.Meeting)!.Work);
        Assert.Null(after.PreviousWorkWithHost(first.Meeting));
        Assert.Null(after.AvailableWorkmate(first.Group,first.Activity,day));
        after.SetPersonalMode(false);
        Assert.Null(after.PreviousWorkWithHost(second.Meeting));
        Assert.Equal(second.Meeting,loaded.Career!.CityVisits![1].Meeting);
        Assert.Equal(2,loaded.Transactions.Count(t=>t.Category=="Personal: "+CityVisit.Fee));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void City_return_a_paid_class_has_no_automatic_next_session(bool stay)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var game=CampaignSimulator.ForLivePilot(world);
        game.BeginPersonalCareer(Nikita);
        var owner=world.SelectedOrganizationId!.Value;
        var day=world.CurrentDate.AddDays(3);
        game.AdvanceTo(day);
        MotionSlot(world,stay ? "court" : "court-decline");
        var offer=game.PreviewCitySession(owner,CityActivity.Training,day);
        var first=game.AttendCitySession(offer);
        var classOffer=game.CurrentCityInvitation()!;
        Assert.Equal(12,classOffer.Cost);
        var cash=world.PersonalBalance(Nikita);
        var decision=game.AnswerCityInvitation(classOffer,stay);
        Assert.Equal(cash-(stay ? 12 : 0),world.PersonalBalance(Nikita));
        game.AdvanceTo(day.AddDays(7));
        var after=CoastsLoad(world);
        var live=CampaignSimulator.ForLivePilot(after);
        var colleague=live.AvailableWorkmate(owner,CityActivity.Training,after.CurrentDate);
        Assert.Null(live.PreviewPersonalRoutine());
        Assert.Equal(stay ? 1 : 0,after.Career!.EducationSessions);
        Assert.Single(after.Career.CityVisits!);
        if (!stay)
        {
            Assert.Null(colleague);
            return;
        }
        Assert.NotNull(colleague);
        Assert.Equal(decision.Id,colleague.Reply);
        Assert.Equal(first.Host,colleague.Visit.Host);
        var back=live.PreviewCitySession(owner,CityActivity.Training,after.CurrentDate,first.Host);
        var next=live.AttendCitySession(back);
        Assert.Equal(first.Host,next.Host);
        Assert.Equal(colleague.Work,live.PreviousWorkWithHost(next.Meeting)!.Work);
        live.AnswerCityInvitation(live.CurrentCityInvitation()!,false);
        var end=CoastsLoad(after);
        Assert.Equal(1,end.Career!.EducationSessions);
        Assert.Equal(2,end.Career.CityVisits!.Count);
    }

    [Fact]
    public void City_return_never_allows_a_second_direct_meeting_with_the_same_host_today()
    {
        var (world,game,first)=PreviousPrintShift(true);
        var day=world.CurrentDate;
        var quote=game.PreviewCitySession(first.Group,first.Activity,day,first.Host);
        Assert.Null(quote.Block);
        game.DoCareerChoice(CareerCommitmentKind.MeetSupporter,first.Group,first.Host);
        var balances=world.Transactions.ToArray();
        Assert.Null(game.AvailableWorkmate(first.Group,first.Activity,day));
        Assert.Throws<InvalidOperationException>(()=>game.AttendCitySession(quote));
        Assert.NotNull(game.PreviewCitySession(first.Group,first.Activity,day,first.Host).Block);
        Assert.Equal(balances,world.Transactions);
        Assert.Single(CoastsLoad(world).Career!.CityVisits!);
    }

    [Fact]
    public void City_return_rechecks_the_host_and_never_charges_for_a_missed_meeting()
    {
        var (world,game,first)=PreviousPrintShift(true);
        var day=world.CurrentDate;
        var normal=game.PreviewCitySession(first.Group,first.Activity,day);
        var chosen=game.PreviewCitySession(first.Group,first.Activity,day,first.Host);
        Assert.Null(chosen.Block);
        Assert.NotEqual(first.Host,normal.Host);
        var seats=world.Organizations[first.Group].Members;
        var old=seats[first.Host];
        var ledger=world.Transactions.Count;
        seats[first.Host]=MembershipStatus.FormerMember;
        Assert.Null(game.AvailableWorkmate(first.Group,first.Activity,day));
        Assert.Throws<InvalidOperationException>(()=>game.AttendCitySession(chosen));
        Assert.NotNull(game.PreviewCitySession(first.Group,first.Activity,day,first.Host).Block);
        Assert.Equal(ledger,world.Transactions.Count);
        seats[first.Host]=old;
        game.AdvanceTo(day.AddDays(7));
        Assert.Throws<InvalidOperationException>(()=>game.AttendCitySession(chosen));
        Assert.Equal(CityBlock.NoHost,game.PreviewCitySession(first.Group,first.Activity,world.CurrentDate,first.Host).Block);
        Assert.Null(game.AvailableWorkmate(first.Group,first.Activity,world.CurrentDate));
        Assert.Single(world.Career!.CityVisits!);
        Assert.Single(world.Transactions,t=>t.Category=="Personal: "+CityVisit.Fee);
        var loaded=CoastsLoad(world);
        Assert.Equal(first.Receipt,Assert.Single(loaded.Career!.CityVisits!).Receipt);
    }
}
