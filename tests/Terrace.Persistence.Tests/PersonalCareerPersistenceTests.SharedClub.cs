using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Shared_club_selector_tracks_independent_terms_and_actual_match_visits_without_switching()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var game=CampaignSimulator.ForLivePilot(world);
        var north=world.SelectedOrganizationId!.Value;
        var station=world.Organizations.Values.Single(g=>g.Name=="Railway Terrace Group").Id;
        var listing=game.SharedClubDirectory();
        var original=listing[station];
        Assert.Equal(original.Club,listing[north].Club);
        Assert.Equal("Independent organization",original.Principle);
        Assert.Equal("Mutual support",listing[north].Principle);
        Assert.NotEqual(original.Governance,listing[north].Governance);
        Assert.Null(listing[north].Founded);
        Assert.Null(listing[north].FirstVisit);
        var game1=game.UpcomingMatchdays(north).First();
        game.ConfirmMatchdayPlan(north,game1.Id,MatchdayPlanCatalog.HomeBanner);
        Assert.Equal(listing[north],game.SharedClubDirectory()[north]);
        var leader=world.Organizations[north].LeaderId!.Value;
        var author=world.Organizations[north].Members.Keys.Single(k=>k!=leader);
        game.BeginPersonalCareer(author);
        game.ReflectOn(new(CivicTopic.PoliticalActivism,-2,Importance.High,Importance.High,Disclosure.Open));
        game.TablePersonalQuestion(north,TerraceMandate.Id);
        Assert.Null(game.SharedClubDirectory()[north].Rule);
        for(int i=0;i<6;i++)
        {
            game.AdvanceTo(world.CurrentDate.AddDays(1));
            game.DoCareerChoice(CareerCommitmentKind.MeetSupporter,north,leader);
        }
        game.AdvanceTo(world.CurrentDate.AddDays(1));
        Assert.Equal(PolicyPosition.For,game.VoteInPersonalCouncil(north,PolicyPosition.For).Decision);
        game.SetPersonalMode(false);
        game.AdvanceTo(game1.Date);
        var restored=CivicSave(world);
        var sim=CampaignSimulator.ForLivePilot(restored);
        var seen=sim.SharedClubDirectory();
        Assert.Equal(PolicyPosition.For,seen[north].Rule);
        Assert.Equal(game1.Date,seen[north].FirstVisit);
        Assert.Equal(1,seen[north].Home);
        Assert.Equal(0,seen[north].Away);
        Assert.Null(seen[station].Rule);
        Assert.Equal(original.Principle,seen[station].Principle);
        Assert.Equal(north,restored.SelectedOrganizationId);
        if(Environment.GetEnvironmentVariable("TERRACE_QA_ENDS_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,"ends.json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(restored,path,compress:false);
        }
        restored.SelectOrganization(station);
        var other=CivicSave(restored);
        Assert.Equal(station,other.SelectedOrganizationId);
        var again=CampaignSimulator.ForLivePilot(other).SharedClubDirectory();
        Assert.Equal(seen[north],again[north]);
        Assert.Equal(seen[station],again[station]);
    }
}
