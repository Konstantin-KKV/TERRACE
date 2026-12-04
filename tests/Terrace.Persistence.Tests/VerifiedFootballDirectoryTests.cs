using Terrace.Application;

namespace Terrace.Persistence.Tests;

public sealed class VerifiedFootballDirectoryTests
{
    [Fact]
    public void DirectoryResolvesVenueCountryAndCityPointsWithoutSeedingThePilot()
    {
        var before = CampaignFactory.CreateNewCampaign();
        var directory = VerifiedFootballDirectory.Entries;
        Assert.Contains(directory, item => item.Club == "Boca Juniors" && item.City == "Buenos Aires"
            && item.Country == "Argentina" && item.Ground == "Estadio Alberto J. Armando" && item.Latitude < -34);
        Assert.Contains(directory, item => item.Country == "Croatia" && item.Region == "Europe");
        Assert.All(directory, item => Assert.StartsWith("https://", item.Source));
        Assert.DoesNotContain(before.Clubs.Values, club => directory.Any(entry => entry.Club == club.Name));
    }
}
