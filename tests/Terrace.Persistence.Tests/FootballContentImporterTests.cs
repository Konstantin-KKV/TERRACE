using System.Text;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;

namespace Terrace.Persistence.Tests;

public sealed class FootballContentImporterTests
{
    private const string Country = "89910000-caff-4502-a813-2d025dffb116";
    private const string City = "89920000-caff-4502-a813-2d025dffb116";
    private const string Venue = "89930000-caff-4502-a813-2d025dffb116";
    private const string Club = "89940000-caff-4502-a813-2d025dffb116";

    [Fact]
    public void Imported_geography_can_drive_away_fixture_venues_and_survives_reload()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var originalSequence = world.IdentifierSequence;
        using var pack = Open(Pack());
        var club = Assert.Single(FootballContentImporter.Import(world, pack));
        Assert.Equal(originalSequence, world.IdentifierSequence);
        Assert.Equal(new ClubId(Guid.Parse(Club)), club);
        var home = world.Organizations[world.SelectedOrganizationId!.Value].ClubId;
        var fixture = new Fixture(new FixtureId(Guid.NewGuid()), club, home, new DateOnly(2026, 8, 1));
        world.Fixtures.Add(fixture);

        var directory = Directory.CreateTempSubdirectory("terrace-imported-geography");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var restored = store.Load(path);
            Assert.Equal(("South Pier", "Lantern Harbour"), restored.VenueOf(restored.Fixtures.Single(item => item.Id == fixture.Id)));
            Assert.Equal("Lyrhaven", restored.CountryOf(club)!.Name);
            Assert.Equal(DataProvenance.Fictional, restored.Clubs[club].Provenance);
            Assert.Equal(DataProvenance.Unverified, restored.Venues[new VenueId(Guid.Parse(Venue))].Provenance);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(0, "unknown venue")]
    [InlineData(1, "reuses id")]
    [InlineData(2, "reserved pilot")]
    [InlineData(3, "provenance")]
    [InlineData(4, "schemaNotes")]
    [InlineData(5, "repeats 'version'")]
    [InlineData(6, "reserved generated identifier range")]
    public void Invalid_packs_do_not_publish_any_of_their_content(int variation, string error)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var before = (world.IdentifierSequence, world.Countries.Count, world.Cities.Count, world.Venues.Count, world.Clubs.Count);
        var text = Pack();
        text = variation switch
        {
            0 => text.Replace($"\"venueId\":\"{Venue}\"", $"\"venueId\":\"{Guid.NewGuid()}\"", StringComparison.Ordinal),
            1 => text.Replace(Club, Country, StringComparison.Ordinal),
            2 => text.Replace(Club, "10000000-0000-0000-0000-000000000005", StringComparison.Ordinal),
            3 => text.Replace("\"provenance\":\"unverified\"", "\"provenance\":\"assumed\"", StringComparison.Ordinal),
            4 => text.Replace("\"version\":1", "\"version\":1,\"schemaNotes\":\"unsupported\"", StringComparison.Ordinal),
            5 => text.Replace("\"version\":1", "\"version\":9,\"version\":1", StringComparison.Ordinal),
            6 => text.Replace(Club, "40000000-0000-0001-2027-000000000001", StringComparison.Ordinal),
            _ => throw new ArgumentOutOfRangeException(nameof(variation))
        };
        using var pack = Open(text);
        Assert.Contains(error, Assert.Throws<InvalidDataException>(() => FootballContentImporter.Import(world, pack)).Message);
        Assert.Equal(before, (world.IdentifierSequence, world.Countries.Count, world.Cities.Count, world.Venues.Count, world.Clubs.Count));
    }

    private static MemoryStream Open(string json) => new(Encoding.UTF8.GetBytes(json));

    private static string Pack() => $$"""
        {
          "version":1,
          "id":"lyrhaven-fixture",
          "source":"Fictional imported-away-fixture test",
          "countries":[{"id":"{{Country}}","name":"Lyrhaven","provenance":"fictional"}],
          "cities":[{"id":"{{City}}","countryId":"{{Country}}","name":"Lantern Harbour","provenance":"fictional"}],
          "venues":[{"id":"{{Venue}}","cityId":"{{City}}","name":"South Pier","provenance":"unverified"}],
          "clubs":[{"id":"{{Club}}","venueId":"{{Venue}}","name":"Lantern Harbour Rovers","provenance":"fictional"}]
        }
        """;
}
