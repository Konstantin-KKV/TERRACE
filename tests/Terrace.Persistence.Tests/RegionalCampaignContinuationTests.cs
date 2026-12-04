using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class RegionalCampaignContinuationTests
{
    [Fact]
    public void A_full_regional_season_creates_an_independent_exchange_and_the_next_intake_survives_reload()
    {
        var world = RegionalCircuitCampaign.Create(1403);
        var selected = world.SelectedOrganizationId!.Value;
        var leagues = RegionalLeagueCatalog.Enrolled(world);
        Assert.NotEmpty(leagues);
        var availableGroups = world.Organizations.Values.Where(group => leagues.Any(league => league.Clubs.Contains(group.ClubId))).ToList();
        Assert.Contains(availableGroups, group => group.Id == selected);
        Assert.All(leagues, league => Assert.NotNull(world.Countries[league.Country].SimulatedEconomy));

        var founding = world.Seasons.Where(season => leagues.Any(league => league.FoundingSeason == season.Id)).ToList();
        var lastFixture = world.Fixtures.Where(fixture => founding.Any(season => season.FixtureIds.Contains(fixture.Id))).Max(fixture => fixture.Date);
        var simulator = CampaignSimulator.ForLivePilot(world);
        simulator.AdvanceTo(lastFixture);
        Assert.All(founding, original => Assert.NotNull(world.Seasons.Single(item => item.Id == original.Id).CompletedOn));
        var accepted = world.History.Where(item => item.Type == "RegionalExchangeInvitationAccepted").ToList();
        Assert.NotEmpty(accepted);
        var exchange = world.InternationalPrograms.First(item => accepted.Any(record => record.RelatedEntityIds.Contains(item.Id.Value)));
        Assert.NotEqual(selected, exchange.OrganizerId);
        Assert.NotEqual(selected, exchange.PartnerId);
        Assert.True(exchange.Cost > 0);
        Assert.Contains(world.Transactions, payment => payment.Id == exchange.TransactionId && payment.Amount == -exchange.Cost);
        Assert.Contains(world.MatchdayPlans, item => item.FixtureId == exchange.FixtureId && item.OrganizationId == exchange.OrganizerId);
        Assert.Contains(world.MatchdayPlans, item => item.FixtureId == exchange.FixtureId && item.OrganizationId == exchange.PartnerId);

        var directory = Directory.CreateTempSubdirectory("terrace-regional-season-");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var reloaded = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(reloaded);
            var nextSeasons = world.Seasons.Where(season => leagues.Any(league => season.Id != league.FoundingSeason
                && league.Competition == season.CompetitionId)).ToList();
            Assert.Equal(leagues.Count, nextSeasons.Count);
            var nextLast = world.Fixtures.Where(fixture => nextSeasons.Any(season => season.FixtureIds.Contains(fixture.Id)))
                .Max(fixture => fixture.Date);
            simulator.AdvanceTo(nextLast);
            resumed.AdvanceTo(nextLast);
            Assert.Equal(world.History.Select(record => record.Id), reloaded.History.Select(record => record.Id));
            Assert.Equal(world.Transactions, reloaded.Transactions);
            Assert.NotNull(reloaded.InternationalPrograms.Single(item => item.Id == exchange.Id).Outcome);
            Assert.Null(resumed.SupporterIntakeProblem);
            foreach (var season in nextSeasons)
            {
                Assert.NotNull(reloaded.Seasons.Single(item => item.Id == season.Id).CompletedOn);
                Assert.Equal(season.Participants.Count, reloaded.History.Count(item => item.Type == SupporterIntake.HistoryType
                    && item.RelatedEntityIds.Contains(season.Id.Value)));
            }
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
