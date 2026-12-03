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

    [Fact]
    public void A_veyland_visit_steps_around_the_receiving_groups_event()
    {
        var world = VeylandCampaign.Create();
        var organizer = InternationalExchangeCatalogue.BreakwaterUnion;
        var game = CampaignSimulator.ForLivePilot(world);
        var partner = game.InternationalExchangePartners(organizer)[0].Id;
        var earlier = game.PreviewInternationalProgram(organizer, InternationalProgramKind.VisitAbroad, partner);
        Assert.Null(earlier.UnavailableReason);
        world.SelectOrganization(partner);
        game.ScheduleCommunityEvent(partner, CommunityEventKind.Culture, CommunityEventScale.Local, earlier.Date, null);
        world.SelectOrganization(organizer);
        var later = game.PreviewInternationalProgram(organizer, InternationalProgramKind.VisitAbroad, partner);
        Assert.Null(later.UnavailableReason);
        Assert.True(later.Date > earlier.Date);
        var booked = game.ArrangeInternationalProgram(organizer, InternationalProgramKind.VisitAbroad, partner);
        Assert.Equal(later.Date, world.Fixtures.Single(item => item.Id == booked.FixtureId).Date);
    }

    [Theory]
    [InlineData("Breakwater Supporters' Union")]
    [InlineData("The Signal Box")]
    [InlineData("Brow End")]
    [InlineData("The Drove")]
    public void A_veyland_group_can_visit_and_host_with_a_domestic_partner(string name)
    {
        var world = VeylandCampaign.Create();
        var group = Assert.Single(world.Organizations.Values, item => item.Name == name);
        world.SelectOrganization(group.Id);
        var game = CampaignSimulator.ForLivePilot(world);
        var partners = game.InternationalExchangePartners(group.Id);
        Assert.Equal(2, partners.Count);
        Assert.Equal(2, partners.Select(item => item.City).Distinct().Count());
        Assert.DoesNotContain(partners, item => item.Id == PilotWorldGeography.NorthportAssembly);
        Assert.NotNull(game.PreviewInternationalProgram(group.Id, InternationalProgramKind.NationalMatch).UnavailableReason);

        var quote = game.PreviewInternationalProgram(group.Id, InternationalProgramKind.VisitAbroad);
        Assert.Null(quote.UnavailableReason);
        Assert.Equal(4, quote.TravelDays);
        var visit = game.ArrangeInternationalProgram(group.Id, InternationalProgramKind.VisitAbroad);
        Assert.Equal(partners[0].Id, visit.PartnerId);
        Assert.Equal(quote.Cost, visit.Cost);
        var away = Assert.Single(world.Fixtures, item => item.Id == visit.FixtureId);
        Assert.Equal(quote.Date, away.Date);
        Assert.Equal(world.Organizations[partners[0].Id].ClubId, away.HomeClubId);
        Assert.Equal(group.ClubId, away.AwayClubId);
        Assert.All(game.PreviewMatchdayOptions(group.Id, away.Id), option => Assert.Equal(4, option.BookingDays));
        Assert.NotNull(game.PreviewInternationalProgram(group.Id, InternationalProgramKind.VisitAbroad, partners[1].Id).UnavailableReason);
        game.Execute(new ConfirmMatchdayPlanCommand(group.Id, away.Id, MatchdayPlanCatalog.InternationalRail));

        var hostQuote = game.PreviewInternationalProgram(group.Id, InternationalProgramKind.HostExchange, partners[1].Id);
        Assert.Null(hostQuote.UnavailableReason);
        var host = game.ArrangeInternationalProgram(group.Id, InternationalProgramKind.HostExchange, partners[1].Id);
        var home = Assert.Single(world.Fixtures, item => item.Id == host.FixtureId);
        Assert.Equal(hostQuote.Date, home.Date);
        Assert.Equal(group.ClubId, home.HomeClubId);
        Assert.Equal(world.Organizations[partners[1].Id].ClubId, home.AwayClubId);
        Assert.Contains("Veyland", hostQuote.Destination, StringComparison.Ordinal);
        Assert.Equal(group.Cash - visit.Cost - 200m - host.Cost, world.Organizations[group.Id].Cash);

        game.AdvanceTo(away.Date > home.Date ? away.Date : home.Date);
        var attended = Assert.Single(world.InternationalPrograms, item => item.Id == visit.Id);
        Assert.NotEmpty(attended.Outcome!.Participants);
        Assert.All(attended.Outcome.Participants, member => Assert.Contains(member, group.Members.Keys));
        Assert.Empty(Assert.Single(world.InternationalPrograms, item => item.Id == host.Id).Outcome!.Participants);
        Assert.Equal(quote.ExpectedTrustGain,
            Assert.Single(world.OrganizationRelationships, item => item.From == group.Id && item.To == visit.PartnerId).Trust);
        Assert.DoesNotContain(world.OrganizationRelationships, item => item.From == group.Id && item.To == host.PartnerId);

        var directory = Directory.CreateTempSubdirectory("terrace-veyland-exchanges-");
        try
        {
            var path = Path.Combine(directory.FullName, "exchange.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            Assert.Equal(group.Id, loaded.SelectedOrganizationId);
            var record = Assert.Single(loaded.InternationalPrograms, item => item.Id == visit.Id);
            Assert.Equal(visit.TransactionId, record.TransactionId);
            Assert.Equal(attended.Outcome.Participants, record.Outcome!.Participants);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
