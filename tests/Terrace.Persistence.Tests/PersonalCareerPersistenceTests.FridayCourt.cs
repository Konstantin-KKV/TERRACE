using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(CircuitStarts.Serbia)]
    [InlineData(CircuitStarts.Germany)]
    [InlineData(CircuitStarts.Brazil)]
    [InlineData(CircuitStarts.Belarus)]
    public void FridayCourt_a_saturday_home_game_moves_training_to_the_evening_before(string country)
    {
        var world = CircuitStarts.CreateCountry(country,99,null);
        var match = world.Fixtures.Where(f => f.Date.DayOfWeek == DayOfWeek.Saturday &&
            f.Date > world.CurrentDate && world.GroundIdOf(f) == world.Clubs[f.HomeClubId].HomeVenueId &&
            world.Organizations.Values.Any(o => o.ClubId == f.HomeClubId))
            .OrderBy(f => f.Date).ThenBy(f => f.Id.Value).First();
        var group = world.Organizations.Values.First(o => o.ClubId == match.HomeClubId);
        world = CircuitStarts.CreateCountry(country,99,group.Id);
        var actor = group.Members.Keys.First(id => id != group.LeaderId);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(actor);
        var friday = match.Date.AddDays(-1);
        sim.AdvanceTo(friday);
        Console.WriteLine($"HOME-COURT {country} {group.Name} {friday:yyyy-MM-dd} {match.Id.Value}");
        Assert.Equal(CityBlock.Fixture,sim.PreviewCitySession(group.Id,CityActivity.Training,match.Date).Block);
        var session = sim.PreviewCitySession(group.Id,CityActivity.Training,friday);
        if (country is CircuitStarts.Belarus or CircuitStarts.Serbia)
        {
            Assert.Equal(country == CircuitStarts.Belarus ? CityBlock.Reserved : CityBlock.NoHost, session.Block);
            var prior = world.Transactions.Count;
            Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(session));
            Assert.Equal(prior, world.Transactions.Count);
            SavePriorities(world,"blocked-"+country);
            return;
        }
        Assert.Null(session.Block);
        Assert.Equal(match.Id, session.SaturdayFixture);
        Assert.Throws<InvalidOperationException>(() => sim.AttendCitySession(session with { SaturdayFixture = null }));
        Assert.Null(world.Career!.CityVisits);
        Assert.Contains(sim.CityCalendar(group.Id),s => s.Activity == CityActivity.Training && s.Day == friday && s.Block == null);
        SavePriorities(world,"court-"+country);
        var bill = world.PersonalBalance(actor);
        var hours = sim.PersonalFreeHours(friday);
        var visit = sim.AttendCitySession(session);
        Assert.Equal(bill-session.Cost,world.PersonalBalance(actor));
        Assert.Equal(hours-CityVisit.Hours,sim.PersonalFreeHours(friday));
        Assert.Equal(match.Id,visit.SaturdayFixture);
        Assert.Throws<InvalidDataException>(() => ReopenMotion(world, j =>
        {
            var another = world.Fixtures.First(f => f.Id != match.Id).Id.Value;
            j["PersonalCareer"]!["CityVisits"]![0]!["SaturdayFixture"]!["Value"] = another;
            var links = j["History"]!.AsArray().Single(h => h!["Id"]!.GetValue<Guid>() == visit.Receipt.Value)!["RelatedEntityIds"]!.AsArray();
            links[links.Count-1] = another;
        }, 307));
        Assert.Equal(match.Id.Value,world.History.Single(e => e.Id == visit.Receipt).RelatedEntityIds.Last());
        Assert.Throws<InvalidDataException>(() => ReopenMotion(world, j => j["FormatVersion"] = 306, 307));
        Assert.Throws<InvalidDataException>(() => ReopenMotion(world, j =>
            j["PersonalCareer"]!["CityVisits"]![0]!["SaturdayFixture"]!["Value"] = Guid.Empty, 307));
        Assert.Throws<InvalidDataException>(() => ReopenMotion(world, j =>
            j["PersonalCareer"]!["CityVisits"]![0]!["SaturdayFixture"] = null, 307));
        // The diary and bank can agree with each other and still disagree
        // with the tariff or court registered on that Friday.
        foreach (var fake in new[] { visit with { Rate = visit.Rate + .25m }, visit with { Place = "Other ground" } })
        {
            Assert.Throws<InvalidDataException>(() => ReopenMotion(world, j =>
            {
                var item = j["PersonalCareer"]!["CityVisits"]![0]!;
                item["Rate"] = fake.Rate;
                item["Place"] = fake.Place;
                j["Transactions"]!.AsArray().Single(t => t!["Id"]!.GetValue<Guid>() == visit.Payment)!["Amount"] =
                    -CityVisit.Quote(fake.Activity,fake.Rate);
                j["History"]!.AsArray().Single(h => h!["Id"]!.GetValue<Guid>() == visit.Receipt.Value)!["Description"] =
                    CityVisit.Summary(fake.Activity,fake.City,fake.Place,fake.Capacity,fake.Rate);
            }, 307));
        }
        var loaded = ReopenMotion(world);
        Assert.Equal(visit.Receipt,Assert.Single(loaded.Career!.CityVisits!).Receipt);
        var resumed=CampaignSimulator.ForLivePilot(loaded);
        resumed.AdvanceTo(match.Date);
        Assert.Equal(CityBlock.Fixture,resumed.PreviewCitySession(group.Id,CityActivity.Training,match.Date).Block);
        Assert.Single(ReopenMotion(loaded).Career!.CityVisits!);
    }
}
