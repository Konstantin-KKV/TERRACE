using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(ArtMotif.Band,ArtMotif.Block,true)]
    [InlineData(ArtMotif.Block,ArtMotif.Band,false)]
    [InlineData(ArtMotif.Checks,ArtMotif.Checks,true)]
    public void Festival_print_credits_only_the_actual_non_officer_and_their_own_winning_plate(
        ArtMotif first,ArtMotif second,bool winner)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var play=new CampaignSimulator(world);
        var group=world.SelectedOrganizationId!.Value;
        var artist=world.Characters.Values.Single(c=>c.Name=="Aida Karimova").Id;
        Assert.NotEqual(artist,world.Organizations[group].LeaderId);
        play.BeginPersonalCareer(artist);
        play.SetPersonalMode(false);
        var trip=play.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad);
        var day=world.Fixtures.Single(f=>f.Id==trip.FixtureId).Date;
        play.ConfirmMatchdayPlan(group,trip.FixtureId,MatchdayPlanCatalog.InternationalRail);
        var budget=world.Organizations[group].Cash;
        var before=(world.IdentifierSequence,world.History.Count);
        Assert.Throws<InvalidOperationException>(()=>play.InviteFestival(trip.FixtureId,FestivalKind.PrintDuel));
        Assert.Throws<InvalidOperationException>(()=>play.InviteFestival(trip.FixtureId,FestivalKind.PrintDuel,(ArtMotif)99));
        Assert.Throws<InvalidOperationException>(()=>play.InviteFestival(trip.FixtureId,FestivalKind.StoryTable,first));
        Assert.Equal(before,(world.IdentifierSequence,world.History.Count));
        var booking=play.InviteFestival(trip.FixtureId,FestivalKind.PrintDuel,first);
        Assert.Equal(18m,booking.Fee);
        Assert.Equal(budget-18m,world.Organizations[group].Cash);
        world=CivicSave(world);
        play=new CampaignSimulator(world);
        world.SelectOrganization(trip.PartnerId!.Value);
        play.ConfirmMatchdayPlan(trip.PartnerId.Value,trip.FixtureId,MatchdayPlanCatalog.HomeBanner);
        Assert.Throws<InvalidOperationException>(()=>play.AnswerFestival(trip.FixtureId,true));
        Assert.Throws<InvalidOperationException>(()=>play.AnswerFestival(trip.FixtureId,false,second));
        play.AnswerFestival(trip.FixtureId,true,second);
        world.SelectOrganization(group);
        play.SetPersonalMode(true);
        play.AdvanceTo(day);
        var contest=world.InternationalPrograms.Single().Festival!;
        var verdict=contest.Result!;
        Assert.Equal(FestivalState.Held,verdict.State);
        Assert.Equal(artist,Assert.Single(verdict.Hosts));
        Assert.Single(verdict.Guests);
        Assert.Empty(verdict.Sources);
        Assert.Equal(FestivalPress.Score(trip,first,0,first!=second),verdict.Home);
        Assert.Equal(FestivalPress.Score(trip,second,0,first!=second),verdict.Away);
        Assert.Equal(winner,verdict.Home>=verdict.Away);
        var credit=Assert.Single(SupporterYearbook.ForCareer(world,artist).Contributions(day.Year)
            .Where(item=>item.Role==AnnualRole.Printer));
        Assert.Equal(group,credit.Entrant);
        Assert.Equal(verdict.Record,credit.Source);
        Assert.Null(credit.Award);
        play.AdvanceTo(new DateOnly(day.Year+1,1,1));
        var loaded=CivicSave(world);
        var edition=SupporterYearbook.ForCareer(loaded,artist);
        var entries=edition.Edition(day.Year,HonoursScope.International).Where(n=>n.Category==Distinction.PrintDuel).ToArray();
        Assert.Equal(2,entries.Length);
        Assert.All(entries,entry=>Assert.Null(entry.Contributor));
        var mine=Assert.Single(edition.Contributions(day.Year).Where(item=>item.Role==AnnualRole.Printer));
        Assert.Equal(winner ? HonoursScope.International : HonoursScope.National,mine.Award);
        Assert.Equal(winner,entries.Single(n=>n.Group==group).Awarded);
        Assert.Throws<InvalidOperationException>(()=>SupporterYearbook.ForCareer(loaded,Mikhail));
    }

    [Fact]
    public void Festival_print_grid_ink_and_practice_change_the_choice_for_a_return_fixture()
    {
        var (world,_,trip,_)=FestivalStart(FestivalKind.StoryTable);
        var home=trip with { Kind=InternationalProgramKind.HostExchange };
        var shapes=Enum.GetValues<ArtMotif>();
        Assert.Equal(4,shapes.Select(s=>string.Join("/",FestivalPress.Plate(s,true))).Distinct().Count());
        foreach (var cut in shapes)
        {
            var a=FestivalPress.Plate(cut,true);
            var b=FestivalPress.Plate(cut,false);
            Assert.Equal(a.Select(row=>row.Replace('R','B')),b);
            Assert.Equal(FestivalPress.Coverage(cut),b.Sum(row=>row.Count(c=>c=='B')));
            Assert.Equal(20,FestivalPress.Score(trip,cut,2,true)-FestivalPress.Score(trip,cut,2,false));
        }
        Assert.Equal(ArtMotif.Band,shapes.MaxBy(s=>FestivalPress.Score(trip,s,0,true)));
        Assert.Equal(ArtMotif.Checks,shapes.MaxBy(s=>FestivalPress.Score(trip,s,2,true)));
        Assert.Equal(ArtMotif.Block,shapes.MaxBy(s=>FestivalPress.Score(home,s,0,true)));
        Assert.Equal(ArtMotif.Wedge,shapes.MaxBy(s=>FestivalPress.Score(home,s,2,true)));
    }

    [Theory]
    [InlineData(true,false)]
    [InlineData(false,true)]
    [InlineData(false,false)]
    public void Festival_print_rehearsal_only_counts_a_completed_earlier_display(bool attend,bool cancel)
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var play=new CampaignSimulator(world);
        var group=world.SelectedOrganizationId!.Value;
        var home=play.UpcomingMatchdays(group).First();
        play.ConfirmMatchdayPlan(group,home.Id,MatchdayPlanCatalog.HomeBanner);
        play.ConfirmChoreography(group,home.Id,ChoreographyCatalog.CoordinatedFlags);
        var trip=play.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad);
        var day=world.Fixtures.Single(f=>f.Id==trip.FixtureId).Date;
        Assert.True(day>home.Date);
        play.ConfirmMatchdayPlan(group,trip.FixtureId,MatchdayPlanCatalog.InternationalRail);
        play.InviteFestival(trip.FixtureId,FestivalKind.PrintDuel,ArtMotif.Checks);
        if (cancel) play.CancelAwayTravel(group,trip.FixtureId);
        world.SelectOrganization(trip.PartnerId!.Value);
        play.ConfirmMatchdayPlan(trip.PartnerId.Value,trip.FixtureId,MatchdayPlanCatalog.HomeBanner);
        if (!cancel) play.AnswerFestival(trip.FixtureId,attend,attend ? ArtMotif.Block : null);
        play.AdvanceTo(day);
        var loaded=CivicSave(world);
        var entry=loaded.InternationalPrograms.Single().Festival!.Result!;
        var earlier=loaded.Choreographies.Single().Outcome!;
        Assert.Equal(ChoreographyResult.Complete,earlier.Result);
        Assert.Equal(attend ? FestivalState.Held : cancel ? FestivalState.Withdrawn : FestivalState.Declined,entry.State);
        if (attend)
        {
            Assert.Equal(earlier.HistoryId,Assert.Single(entry.Sources));
            Assert.Contains(Assert.Single(entry.Hosts),earlier.OrganizerParticipants);
            Assert.Equal(FestivalPress.Score(trip,ArtMotif.Checks,1,true),entry.Home);
            Assert.Empty(FestivalPress.Select(loaded,group,home.Date,entry.Hosts).Practice);
            Assert.Empty(FestivalPress.Select(loaded,group,home.Date.AddDays(366),entry.Hosts).Practice);
        }
        else
        {
            Assert.Empty(entry.Sources);
            Assert.Empty(entry.Hosts);
            Assert.Empty(entry.Guests);
            Assert.Equal((0,0),(entry.Home,entry.Away));
        }
    }

    [Fact]
    public void Festival_print_defaults_to_a_house_cut_and_refuses_substituted_motifs_or_scores()
    {
        var (world,play,file)=NorthportStart();
        play.InviteFestival(file.Fixture,FestivalKind.PrintDuel,ArtMotif.Wedge);
        world.SelectOrganization(file.Host);
        play.ConfirmMatchdayPlan(file.Host,file.Fixture,MatchdayPlanCatalog.HomeBanner);
        play.AdvanceTo(file.Match);
        var programme=world.InternationalPrograms.Single();
        Assert.Equal(ArtMotif.Band,programme.Festival!.GuestCut(programme));
        Assert.Null(programme.Festival.Reply);
        Assert.Equal(FestivalState.Held,programme.Festival.Result!.State);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(world,path);
            store.Load(path);
            var baseline=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var root=JsonNode.Parse(baseline)!;
                Assert.Equal(199,root["FormatVersion"]!.GetValue<int>());
                change(root,root["InternationalPrograms"]![0]!["Festival"]!);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((root,_)=>root["FormatVersion"]=198);
            Reject((_,f)=>f["Cut"]=null);
            Reject((_,f)=>f["Cut"]=0);
            Reject((_,f)=>f["Cut"]=100);
            Reject((_,f)=>f["Result"]!["Home"]=1000);
            Reject((_,f)=>f["Result"]!["Guests"]=f["Result"]!["Hosts"]!.DeepClone());
        });
    }
}
