using System.Text;
using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class RegionalPurchasingPowerTests
{
    [Fact]
    public void Regional_prices_and_pay_are_saved_and_existing_rent_stays_locked()
    {
        var world = NorthernCircuitCampaign.Create();
        var owner = world.SelectedOrganizationId!.Value;
        var group = world.Organizations[owner];
        var country = world.CountryOf(group.ClubId)!;
        var baseline = new EconomyRates(1.20m, 0.80m, 1.10m, 0.90m);
        var originalDues = world.MonthlyDues(group, world.CurrentDate);
        world.Countries[country.Id] = country with { SimulatedEconomy = baseline };
        Assert.Equal(originalDues * 0.9m, world.MonthlyDues(group, world.CurrentDate));
        Assert.Equal(baseline, world.EconomyAt(group.ClubId, world.CurrentDate));

        var simulator = new CampaignSimulator(world);
        var offer = simulator.PreviewHeadquarters(owner);
        Assert.Equal(HeadquartersCatalog.Deposit * 0.8m, offer.Deposit);
        Assert.Equal(HeadquartersCatalog.WeeklyRent * 0.8m, offer.WeeklyRent);
        var lease = simulator.RentHeadquartersRoom(owner);
        Assert.Equal(group.Cash - offer.CostToRent, world.Organizations[owner].Cash);
        Assert.Equal(offer.CostToRent, lease.Charges.Sum(item => item.Amount));

        var directory = Directory.CreateTempSubdirectory("terrace-economy-rates-");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var snapshot = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(25, snapshot["FormatVersion"]!.GetValue<int>());
            var loaded = store.Load(path);
            Assert.Equal(baseline, loaded.CountryOf(group.ClubId)!.SimulatedEconomy);
            var loadedSim = new CampaignSimulator(loaded);
            loaded.Countries[country.Id] = country with { SimulatedEconomy = EconomyRates.Normal };
            var after = loadedSim.PreviewHeadquarters(owner);
            Assert.Equal(offer.WeeklyRent, after.WeeklyRent);
            Assert.Equal(offer.Deposit, after.Deposit);
            Assert.Equal(HeadquartersCatalog.FitOutCost, loadedSim.PreviewHeadquartersFitOut(owner).Cost);

            snapshot["FormatVersion"] = 24;
            File.WriteAllText(path, snapshot.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(120, true)]
    public void Imported_regional_rates_are_validated_before_the_pack_is_applied(int transportPercent, bool valid)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var pack = $$"""
            {"version":1,"id":"rate-trial","source":"Fictional test assumptions.","countries":[
            {"id":"78110000-0000-0000-0000-000000000001","name":"Rate Trial","provenance":"fictional",
             "simulatedEconomy":{"transport":{{(transportPercent / 100m).ToString(System.Globalization.CultureInfo.InvariantCulture)}},"materials":1,"householdIncome":1.1,"duesRate":0.95} }
            ]}
            """;
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(pack));
        if (valid)
        {
            FootballContentImporter.Import(world, input);
            Assert.Equal(1.2m, world.Countries.Values.Single(country => country.Name == "Rate Trial").SimulatedEconomy!.Value.Transport);
        }
        else
        {
            Assert.Throws<InvalidDataException>(() => FootballContentImporter.Import(world, input));
            Assert.DoesNotContain(world.Countries.Values, country => country.Name == "Rate Trial");
        }
    }
}
