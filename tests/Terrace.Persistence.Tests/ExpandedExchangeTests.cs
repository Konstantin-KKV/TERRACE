using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;
using System.Text.Json.Nodes;

namespace Terrace.Persistence.Tests;

public sealed class ExpandedExchangeTests
{
    [Theory]
    [InlineData(false, 60, 2, 5)]
    [InlineData(true, 95, 4, 10)]
    public void The_visit_price_deadline_and_attended_trust_survive_reload(bool breakwater, int fee, int notice, int trust)
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var game = CampaignSimulator.ForLivePilot(world);
        var partners = game.InternationalExchangePartners(group);
        Assert.Equal(2, partners.Count);
        var route = breakwater ? InternationalExchangeCatalogue.BreakwaterUnion : PilotWorldGeography.NorthportAssembly;
        var other = breakwater ? PilotWorldGeography.NorthportAssembly : InternationalExchangeCatalogue.BreakwaterUnion;
        var preview = game.PreviewInternationalProgram(group, InternationalProgramKind.VisitAbroad, route);
        Assert.Equal((decimal)fee, preview.Cost);
        Assert.Equal(notice, preview.TravelDays);
        Assert.Equal(trust, preview.ExpectedTrustGain);
        Assert.Null(preview.UnavailableReason);
        Assert.False(world.Organizations.ContainsKey(route));
        var program = game.ArrangeInternationalProgram(group, InternationalProgramKind.VisitAbroad, route);
        Assert.Equal(route, program.PartnerId);
        Assert.Equal(-fee, Assert.Single(world.Transactions, tx => tx.Id == program.TransactionId).Amount);
        Assert.NotNull(game.PreviewInternationalProgram(group, InternationalProgramKind.VisitAbroad, other).UnavailableReason);
        Assert.Null(game.PreviewInternationalProgram(group, InternationalProgramKind.HostExchange, other).UnavailableReason);
        var fixture = world.Fixtures.Single(item => item.Id == program.FixtureId);
        Assert.Equal(breakwater ? "Veyland" : "Norhaven", world.CountryOf(fixture)!.Name);
        var rail = game.PreviewMatchdayOptions(group, fixture.Id).Single(item => item.Option.Id == MatchdayPlanCatalog.InternationalRail);
        Assert.Equal(notice, rail.BookingDays);
        Assert.Equal(200m, rail.Option.Cost);
        game.AdvanceTo(fixture.Date.AddDays(-notice));
        game.Execute(new ConfirmMatchdayPlanCommand(group, fixture.Id, rail.Option.Id));
        Assert.DoesNotContain(world.OrganizationRelationships, entry => entry.From == group && entry.To == route);

        var directory = Directory.CreateTempSubdirectory("terrace-exchange");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            world = store.Load(path);
            game = CampaignSimulator.ForLivePilot(world);
            game.AdvanceTo(fixture.Date);
            var recorded = Assert.Single(game.InternationalProgramsOf(group));
            Assert.Equal(2, recorded.Outcome!.Participants.Count);
            Assert.Equal(trust, Assert.Single(world.OrganizationRelationships, entry => entry.From == group && entry.To == route).Trust);
            Assert.NotNull(game.PreviewInternationalProgram(group, InternationalProgramKind.VisitAbroad, other).UnavailableReason);
            game.AdvanceTo(new DateOnly(2027, 1, 1));
            Assert.Null(game.PreviewInternationalProgram(group, InternationalProgramKind.VisitAbroad, other).UnavailableReason);
            var nextVisit = game.ArrangeInternationalProgram(group, InternationalProgramKind.VisitAbroad, other);
            store.Save(world, path);
            var snapshot = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(JsonCampaignStore.CurrentFormatVersion, snapshot["FormatVersion"]!.GetValue<int>());
            game = CampaignSimulator.ForLivePilot(store.Load(path));
            Assert.Equal(new[] { recorded.Id, nextVisit.Id }, game.InternationalProgramsOf(group).Select(item => item.Id));
            snapshot["FormatVersion"] = JsonCampaignStore.StandardFormatVersion;
            File.WriteAllText(path, snapshot.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void The_longer_route_can_miss_its_booking_deadline_and_an_empty_stand_earns_no_trust()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var game = CampaignSimulator.ForLivePilot(world);
        var route = InternationalExchangeCatalogue.BreakwaterUnion;
        var initial = (world.IdentifierSequence, world.Fixtures.Count, world.Organizations.Count);
        Assert.Throws<InvalidOperationException>(() =>
            game.ArrangeInternationalProgram(group, InternationalProgramKind.VisitAbroad, new OrganizationId(Guid.Empty)));
        Assert.Equal(initial, (world.IdentifierSequence, world.Fixtures.Count, world.Organizations.Count));

        var program = game.ArrangeInternationalProgram(group, InternationalProgramKind.VisitAbroad, route);
        var fixture = world.Fixtures.Single(item => item.Id == program.FixtureId);
        game.AdvanceTo(fixture.Date.AddDays(-3));
        Assert.All(game.PreviewMatchdayOptions(group, fixture.Id), option =>
        {
            Assert.Equal(4, option.BookingDays);
            Assert.Contains("at least 4 days", option.UnavailableReason);
        });
        game.AdvanceTo(fixture.Date);
        Assert.Empty(Assert.Single(game.InternationalProgramsOf(group)).Outcome!.Participants);
        Assert.DoesNotContain(world.OrganizationRelationships, entry => entry.From == group && entry.To == route);
    }

    [Fact]
    public void Hosted_exchanges_cost_less_and_build_more_trust_with_the_visiting_group()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var game = CampaignSimulator.ForLivePilot(world);
        var partner = InternationalExchangeCatalogue.BreakwaterUnion;
        var offer = game.PreviewInternationalProgram(group, InternationalProgramKind.HostExchange, partner);
        Assert.Equal((55m, 7, 9), (offer.Cost, offer.ExpectedTrustGain, offer.ExpectedPartnerTrustGain));

        var program = game.ArrangeInternationalProgram(group, InternationalProgramKind.HostExchange, partner);
        var fixture = world.Fixtures.Single(item => item.Id == program.FixtureId);
        Assert.Equal(world.Organizations[group].ClubId, fixture.HomeClubId);
        Assert.Equal(PilotWorldGeography.DomesticCountry, world.CountryOf(fixture)!.Id);
        game.Execute(new ConfirmMatchdayPlanCommand(group, fixture.Id, MatchdayPlanCatalog.HomeBanner));
        game.AdvanceTo(fixture.Date);
        Assert.Equal(7, Assert.Single(world.OrganizationRelationships, item => item.From == group && item.To == partner).Trust);
        Assert.Equal(9, Assert.Single(world.OrganizationRelationships, item => item.From == partner && item.To == group).Trust);
    }

    [Fact]
    public void Earlier_expanded_saves_gain_the_reference_route_without_changing_their_campaign_history()
    {
        var world = CampaignFactory.CreateTwoDivisionCampaign();
        world.Clubs.Remove(InternationalExchangeCatalogue.BreakwaterClub);
        world.Venues.Remove(InternationalExchangeCatalogue.BreakwaterVenue);
        world.Cities.Remove(InternationalExchangeCatalogue.BreakwaterCity);
        world.Countries.Remove(InternationalExchangeCatalogue.VeylandCountry);
        var group = world.SelectedOrganizationId!.Value;
        Assert.Single(CampaignSimulator.ForLivePilot(world).InternationalExchangePartners(group));
        var before = (world.IdentifierSequence, world.History.Count, world.Fixtures.Count, world.Organizations.Count);

        Assert.Null(CampaignFactory.RestoreExchangeReferenceData(world));
        Assert.Equal(before, (world.IdentifierSequence, world.History.Count, world.Fixtures.Count, world.Organizations.Count));
        Assert.Equal(2, CampaignSimulator.ForLivePilot(world).InternationalExchangePartners(group).Count);
        Assert.Null(CampaignFactory.RestoreExchangeReferenceData(world));
    }
}
