using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    // Match the final score, location, programme, sky-independent kickoff
    // and both crews. No one can get a different result by viewing the game.
    [Theory]
    [InlineData(11, StandSky.Clear)]
    [InlineData(72, StandSky.Cloud)]
    [InlineData(160, StandSky.Rain)]
    public void MatchConditionsSurviveTravelInTimeAndDifferentHomeGroups(int seed, StandSky sky)
    {
        var world = CampaignFactory.CreateNewCampaign(seed);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var game = sim.UpcomingMatchdays(owner).First();
        var neighbor = world.Organizations.Values.First(o => o.ClubId == game.HomeClubId && o.Id != owner).Id;
        sim.ConfirmChoreography(owner, game.Id, ChoreographyCatalog.CoordinatedFlags);
        var preview = sim.StandSequence(owner, game.Id);
        var weather = preview.Conditions;
        Assert.Equal(19, weather.KickoffHour);
        Assert.Equal(sky, weather.Sky);
        Assert.Equal(game.Id, weather.Fixture);
        Assert.Equal(world.GroundIdOf(game), weather.Ground);
        Assert.Equal(weather, sim.StandSequence(neighbor, game.Id).Conditions);
        Assert.Null(preview.ResultRecord);
        Assert.Equal(StandLight.Day, weather.At(StandMoment.Entrance));
        Assert.Equal(StandLight.Dusk, weather.At(StandMoment.Interval));
        Assert.Equal(StandLight.Lamps, weather.At(StandMoment.Response));
        sim.AdvanceTo(game.Date);
        var review = sim.StandSequence(owner, game.Id);
        var other = sim.StandSequence(neighbor, game.Id);
        Assert.Equal((3,1), (review.OurGoals,review.TheirGoals));
        Assert.Equal((3,1), (other.OurGoals,other.TheirGoals));
        Assert.Equal(weather, review.Conditions);
        Assert.Equal(weather, other.Conditions);
        var source = Assert.Single(world.History, h => h.Id == review.ResultRecord);
        Assert.Equal("FixtureResult", source.Type);
        Assert.Equal(game.Id.Value, source.RelatedEntityIds.First());
        Assert.Equal(source.Id, other.ResultRecord);
        Assert.Equal(1, world.Transactions.Count(t => t.Id == world.Choreographies.Single().TransactionId));
        if (Environment.GetEnvironmentVariable("TERRACE_QA_SKY_OUT") is { Length: >0 } folder)
        {
            var path = Path.Combine(folder, sky + ".json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(world, path, compress:false);
        }
        sim.AdvanceTo(game.Date.AddMonths(7));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:true);
            var replay = CampaignSimulator.ForLivePilot(store.Load(path)).StandSequence(owner,game.Id);
            Assert.Equal(weather, replay.Conditions);
            Assert.Equal(source.Id, replay.ResultRecord);
            Assert.Equal(review.PublicStudy, replay.PublicStudy);
            Assert.Equal(review.Beats, replay.Beats);
        });
    }

    [Theory]
    [InlineData(127)]
    [InlineData(90)]
    public void OpposingEndsReadTheSameLeagueResultAndGround(int seed)
    {
        var world = CircuitStarts.CreateCountry(CircuitStarts.Germany, seed, null);
        var sim = CampaignSimulator.ForLivePilot(world);
        var game = world.Fixtures.OrderBy(f=>f.Date).First(f => world.Organizations.Values.Any(o=>o.ClubId==f.HomeClubId)
            && world.Organizations.Values.Any(o=>o.ClubId==f.AwayClubId));
        OrganizationId Support(ClubId club) => world.Organizations.Values.First(o=>o.ClubId==club).Id;
        var forecast = sim.StandSequence(Support(game.AwayClubId), game.Id);
        Assert.Null(forecast.ResultRecord);
        sim.AdvanceTo(game.Date);
        var host = sim.StandSequence(Support(game.HomeClubId), game.Id);
        var visitor = sim.StandSequence(Support(game.AwayClubId), game.Id);
        Assert.True(visitor.Away);
        Assert.False(host.Away);
        Assert.Equal(forecast.Conditions, host.Conditions);
        Assert.Equal(host.Conditions, visitor.Conditions);
        Assert.NotNull(host.ResultRecord);
        Assert.Equal(host.ResultRecord, visitor.ResultRecord);
        Assert.Equal((host.OurGoals,host.TheirGoals), (visitor.TheirGoals,visitor.OurGoals));
    }

    [Fact]
    public void RainAffectsWalkupAndTheOpeningResponseWithoutRewritingTheDesign()
    {
        MatchdaySequence Start(int seed)
        {
            var w = CampaignFactory.CreateNewCampaign(seed);
            var id = w.SelectedOrganizationId!.Value;
            var sim = CampaignSimulator.ForLivePilot(w);
            var game = sim.UpcomingMatchdays(id).First();
            sim.ConfirmChoreography(id, game.Id, ChoreographyCatalog.CoordinatedFlags);
            return sim.StandSequence(id, game.Id);
        }
        var wet = Start(160);
        var clear = Start(11);
        Assert.True(wet.PublicStudy < clear.PublicStudy);
        Assert.True(wet.Beats[0].Strength < clear.Beats[0].Strength);
        Assert.Equal(clear.Beats.Single(b=>b.Moment==StandMoment.Display), wet.Beats.Single(b=>b.Moment==StandMoment.Display));
    }

    [Fact]
    public void TheGroundAndLocalSeasonSetConditionsEvenOnANeutralDate()
    {
        var world = CampaignFactory.CreateNewCampaign(11);
        var first = world.Fixtures.First();
        var south = CityJourneyRegistry.Positions.Values.First(p => p.Latitude < -23);
        var remote = new WorldVenue(new VenueId(Guid.NewGuid()), south.City, "South", DataProvenance.Fictional);
        world.Venues.Add(remote.Id, remote);
        var visit = first with { VenueId = remote.Id, Date = new DateOnly(2028,7,9) };
        var winter = StandConditions.For(world,visit);
        Assert.Equal(remote.Id, winter.Ground);
        Assert.Equal(1, winter.WardrobeMonth);
        Assert.True(winter.DuskMinutes < 18 * 60);
        var summer = StandConditions.For(world,visit with {Date=new DateOnly(2029,1,7)});
        Assert.Equal(7, summer.WardrobeMonth);
        Assert.True(summer.DuskMinutes > 18 * 60);
        Assert.Equal(winter, StandConditions.For(world,visit with { Result = (4,0) }));
    }

    [Fact]
    public void ARestrictedScoreEntryCannotLeakItsIdentifierInTheReconstruction()
    {
        var w = CampaignFactory.CreateNewCampaign(11);
        var id = w.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(w);
        var game = sim.UpcomingMatchdays(id).First();
        sim.AdvanceTo(game.Date);
        var record = sim.StandSequence(id, game.Id).ResultRecord!.Value;
        var position = w.History.FindIndex(h => h.Id == record);
        w.History[position] = w.History[position] with { RestrictedTo = Array.Empty<OrganizationId>() };
        var review = sim.StandSequence(id,game.Id);
        Assert.Null(review.ResultRecord);
        Assert.Equal((3,1), (review.OurGoals,review.TheirGoals));
    }
}
