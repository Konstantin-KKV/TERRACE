using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;
using Xunit;

namespace Terrace.Persistence.Tests;

public sealed class VeylandLeagueTests
{
    [Theory]
    [InlineData(2026)]
    [InlineData(99)]
    public void The_foreign_league_plays_and_reloads_independently(int seed)
    {
        var world = VeylandCampaign.Create(seed);
        Assert.False(VeylandLeague.IsEnrolled(CampaignFactory.CreateTwoDivisionCampaign(seed)));
        var group = InternationalExchangeCatalogue.BreakwaterUnion;
        Assert.Equal(group, world.SelectedOrganizationId);
        var founding = Assert.Single(world.Seasons, item => item.CompetitionId == VeylandLeague.Competition);
        Assert.Equal(4, founding.Participants.Count);
        Assert.Equal(12, founding.FixtureIds.Count);
        Assert.All(founding.Participants, club => Assert.Equal(InternationalExchangeCatalogue.VeylandCountry, world.CountryOf(club)!.Id));

        var game = CampaignSimulator.ForLivePilot(world);
        var away = game.UpcomingMatchdays(group).First(item => game.MatchdayVenueFor(group, item.Id) == MatchdayVenue.Away);
        var train = Assert.Single(game.PreviewMatchdayOptions(group, away.Id), item => item.Option.Id == MatchdayPlanCatalog.AwayRail);
        Assert.Null(train.UnavailableReason);
        game.Execute(new ConfirmMatchdayPlanCommand(group, away.Id, train.Option.Id));
        game.AdvanceTo(away.Date);
        Assert.NotEmpty(game.MatchdayPlanFor(group, away.Id)!.Outcome!.Attendees);

        var directory = Directory.CreateTempSubdirectory("terrace-veyland-");
        try
        {
            var path = Path.Combine(directory.FullName, "league.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var replay = CampaignSimulator.ForLivePilot(loaded);
            var finalDay = new DateOnly(2028, 1, 1);
            game.AdvanceTo(finalDay);
            replay.AdvanceTo(finalDay);
            var seasons = loaded.Seasons.Where(item => item.CompetitionId == VeylandLeague.Competition).ToList();
            Assert.Equal(3, seasons.Count);
            Assert.Equal(2, seasons.Count(item => item.IsComplete));
            Assert.All(founding.Participants, club => Assert.Contains(loaded.Characters.Values,
                character => character.ClubAffinity == club && character.Provenance == DataProvenance.Simulated));
            Assert.Equal(group, loaded.SelectedOrganizationId);
            Assert.Equal(game.MatchdayPlanFor(group, away.Id)!.Outcome!.Attendees, replay.MatchdayPlanFor(group, away.Id)!.Outcome!.Attendees);
            store.Save(world, path);
            var replayPath = Path.Combine(directory.FullName, "replayed.json");
            store.Save(loaded, replayPath);
            Assert.Equal(File.ReadAllBytes(path), File.ReadAllBytes(replayPath));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void A_confirmed_exchange_uses_both_club_calendars()
    {
        var world = VeylandCampaign.Create();
        var away = InternationalExchangeCatalogue.BreakwaterUnion;
        var home = world.Organizations.Values.Single(item => item.Name == "North Stand Collective");
        var game = CampaignSimulator.ForLivePilot(world);
        world.SelectOrganization(home.Id);
        var program = game.ArrangeInternationalProgram(home.Id, InternationalProgramKind.VisitAbroad, away);
        var match = Assert.Single(world.Fixtures, item => item.Id == program.FixtureId);
        Assert.Single(world.Fixtures, item => item.Date == match.Date
            && (item.HomeClubId == match.HomeClubId || item.AwayClubId == match.HomeClubId));
        Assert.Contains(game.UpcomingMatchdays(home.Id), fixture => fixture.Id == match.Id);
        Assert.Contains(game.UpcomingMatchdays(away), fixture => fixture.Id == match.Id);
    }
}
