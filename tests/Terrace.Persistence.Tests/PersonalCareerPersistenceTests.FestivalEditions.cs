using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Festival_annual_hosts_rotate_only_with_paid_teams_and_preserve_the_interruption(bool invite)
    {
        var world=CampaignFactory.CreateTwoDivisionCampaign(99);
        var play=new CampaignSimulator(world);
        var owner=world.SelectedOrganizationId!.Value;
        var partner=PilotWorldGeography.NorthportAssembly;
        InternationalProgram Meeting(int year,bool visit,bool decline=false)
        {
            world.SelectOrganization(owner);
            if (world.CurrentDate.Year<year) play.AdvanceTo(new DateOnly(year,7,1));
            var kind=visit ? InternationalProgramKind.VisitAbroad : InternationalProgramKind.HostExchange;
            var trip=play.ArrangeInternationalProgram(owner,kind,partner);
            var day=world.Fixtures.Single(f=>f.Id==trip.FixtureId).Date;
            play.ConfirmMatchdayPlan(owner,trip.FixtureId,visit ? MatchdayPlanCatalog.InternationalRail : MatchdayPlanCatalog.HomeBanner);
            play.InviteFestival(trip.FixtureId,FestivalKind.StoryTable);
            world.SelectOrganization(partner);
            if (!decline) play.ConfirmMatchdayPlan(partner,trip.FixtureId,
                visit ? MatchdayPlanCatalog.HomeBanner : MatchdayPlanCatalog.InternationalRail);
            play.AnswerFestival(trip.FixtureId,!decline);
            world.SelectOrganization(owner);
            play.AdvanceTo(day);
            var closed=world.InternationalPrograms.Single(p=>p.Id==trip.Id);
            Assert.Equal(decline ? FestivalState.Declined : FestivalState.Held,closed.Festival!.Result!.State);
            return closed;
        }

        var first=Meeting(2026,true);
        var second=Meeting(2027,false);
        Assert.Equal(6m,second.Festival!.Fee);
        Assert.Equal(12m,first.Festival!.Fee);
        var stopped=invite ? Meeting(2028,true,true) : null;
        var revived=Meeting(2031,!invite);
        Assert.Equal(12m,revived.Festival!.Fee);
        var directory=Environment.GetEnvironmentVariable("TERRACE_QA_SERIES_OUT");
        if (directory!=null && invite)
        {
            var path=Path.Combine(directory,"series.json");
            Assert.True(Path.IsPathFullyQualified(path) && !File.Exists(path));
            new JsonCampaignStore().Save(world,path);
        }
        var final=CivicSave(world);
        var history=FestivalEdition.Register(final);
        var firstPage=history[first.Festival.Result!.Record];
        var secondPage=history[second.Festival.Result!.Record];
        var last=history[revived.Festival.Result!.Record];
        Assert.Equal((FestivalRun.First,partner,1),(firstPage.Stage,firstPage.Host,firstPage.Seasons));
        Assert.Equal((FestivalRun.Renewed,owner,2),(secondPage.Stage,secondPage.Host,secondPage.Seasons));
        Assert.True(secondPage.Moved);
        Assert.Equal(firstPage.Source,secondPage.LastPlayed);
        if (stopped!=null)
        {
            var interruption=history[stopped.Festival!.Result!.Record];
            Assert.Equal((FestivalRun.Interrupted,0),(interruption.Stage,interruption.Seasons));
            Assert.Equal(interruption.Source,last.Previous);
        }
        Assert.Equal((FestivalRun.Resumed,1,3),(last.Stage,last.Seasons,last.Held));
        Assert.Equal(secondPage.Source,last.LastPlayed);
        var book=SupporterYearbook.ForGroup(final,owner);
        var award=Assert.Single(book.Edition(2027,HonoursScope.National).Where(n=>n.Category==Distinction.AnnualHost));
        Assert.True(award.Awarded);
        Assert.Equal((owner,2,secondPage.Source),(award.Group,award.Merit,Assert.Single(award.Evidence).Source));
        Assert.DoesNotContain(book.Edition(2027,HonoursScope.International),n=>n.Category==Distinction.AnnualHost && n.Awarded);
        foreach (int year in new[]{2026,2028,2031})
            Assert.DoesNotContain(book.Edition(year,HonoursScope.International),n=>n.Category==Distinction.AnnualHost);
        Assert.Equal(invite ? 4 : 3,history.Count);
    }
}
