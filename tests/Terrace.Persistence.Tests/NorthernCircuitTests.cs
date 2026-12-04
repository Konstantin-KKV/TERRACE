using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;
using Xunit;

namespace Terrace.Persistence.Tests;

public sealed class NorthernCircuitTests
{
    [Theory]
    [InlineData(2026)]
    [InlineData(99)]
    public void Norhaven_has_a_reciprocal_exchange_and_recurring_seasons_after_reload(int seed)
    {
        var world = NorthernCircuitCampaign.Create(seed);
        var selected = PilotWorldGeography.NorthportAssembly;
        Assert.False(NorhavenLeague.IsEnrolled(VeylandCampaign.Create(seed)));
        Assert.True(NorhavenLeague.IsEnrolled(world));
        Assert.Equal(selected, world.SelectedOrganizationId);
        Assert.Equal(4, world.Seasons.Select(season => season.CompetitionId).Distinct().Count());

        var founding = Assert.Single(world.Seasons, season => season.Id == NorhavenLeague.FoundingSeason);
        Assert.Equal(4, founding.Participants.Count);
        Assert.Equal(12, founding.FixtureIds.Count);
        Assert.All(founding.Participants, club => Assert.Equal(PilotWorldGeography.Norhaven, world.CountryOf(club)!.Id));
        Assert.All(founding.Participants, club => Assert.Contains(world.Organizations.Values, group => group.ClubId == club && group.Members.Count >= 2));

        var game = CampaignSimulator.ForLivePilot(world);
        var partner = game.InternationalExchangePartners(selected).First();
        var visit = game.ArrangeInternationalProgram(selected, InternationalProgramKind.VisitAbroad, partner.Id);
        var away = Assert.Single(world.Fixtures, item => item.Id == visit.FixtureId);
        Assert.Equal(PilotWorldGeography.NorthportClub, away.AwayClubId);
        Assert.Equal(PilotWorldGeography.DomesticCountry, world.CountryOf(away)!.Id);
        game.ConfirmMatchdayPlan(selected, away.Id, MatchdayPlanCatalog.InternationalRail);
        game.AdvanceTo(away.Date);

        var directory = Directory.CreateTempSubdirectory("terrace-norhaven-");
        try
        {
            var first = Path.Combine(directory.FullName, "first.json");
            var second = Path.Combine(directory.FullName, "second.json");
            var store = new JsonCampaignStore();
            store.Save(world, first);
            var replayed = store.Load(first);
            Assert.Equal(selected, replayed.SelectedOrganizationId);
            Assert.NotEmpty(Assert.Single(replayed.InternationalPrograms).Outcome!.Participants);
            var target = new DateOnly(2028, 1, 1);
            game.AdvanceTo(target);
            CampaignSimulator.ForLivePilot(replayed).AdvanceTo(target);
            Assert.Equal(2, replayed.Seasons.Count(season => season.CompetitionId == NorhavenLeague.Competition && season.IsComplete));
            foreach (var club in founding.Participants)
                Assert.Contains(replayed.Characters.Values, character => character.ClubAffinity == club && character.Provenance == DataProvenance.Simulated);
            store.Save(world, first);
            store.Save(replayed, second);
            Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(second));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
