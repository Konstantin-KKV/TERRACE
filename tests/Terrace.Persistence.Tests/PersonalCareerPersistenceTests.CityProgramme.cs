using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(CircuitStarts.NorthernIreland, "Belfast", 3)]
    [InlineData(CircuitStarts.Scotland, "Glasgow", 2)]
    public void City_programme_uses_real_grounds_communities_and_upcoming_dates(string country, string city, int minimum)
    {
        var entry = CircuitStarts.FindStarts(CircuitStarts.CountryOptions(country), city).First();
        var world = CircuitStarts.CreateCountry(country,99,entry.Group);
        var game = CampaignSimulator.ForLivePilot(world);
        var before = world.IdentifierSequence;
        var rows = game.CityProgramme(entry.City.Id);
        Assert.True(rows.Count >= minimum, $"{city} has {rows.Count} clubs");
        Assert.Equal(rows.Count, rows.Select(r => r.Ground.Id).Distinct().Count());
        Assert.Equal(before, world.IdentifierSequence);
        foreach (var row in rows)
        {
            Assert.NotEmpty(row.Groups);
            Assert.All(row.Groups, id => Assert.Equal(row.Club.Id, world.Organizations[id].ClubId));
            Assert.Equal(2, row.Dates.Length);
            Assert.True(row.Dates[0].Date < row.Dates[1].Date);
            Assert.All(row.Dates, f => Assert.Equal(row.Club.Id, f.HomeClubId));
        }
        SavePriorities(CivicSave(world), city);
        var local = rows.Single(r => r.Club.Id == entry.Club.Id);
        var project = game.ScheduleCommunityEvent(entry.Group, CommunityEventKind.Culture, CommunityEventScale.Local,
            world.CurrentDate.AddDays(4), null);
        Assert.Equal(0, game.CityProgramme(entry.City.Id).Single(r => r.Club.Id == local.Club.Id).Projects);
        game.AdvanceTo(local.Dates[0].Date.AddDays(1));
        var loaded = CivicSave(world);
        var updated = CampaignSimulator.ForLivePilot(loaded).CityProgramme(entry.City.Id);
        var active = updated.Single(r => r.Club.Id == local.Club.Id);
        Assert.Equal(local.Dates[1].Id, active.Dates[0].Id);
        Assert.Equal(CommunityEventResult.Completed, loaded.CommunityEvents.Single(e => e.Id == project.Id).Outcome!.Result);
        Assert.True(active.Projects > 0);
        Assert.All(updated.SelectMany(r => r.Dates), f => Assert.True(f.Date > local.Dates[0].Date));
    }

    [Fact]
    public void City_programme_accounts_for_relocation_without_rewriting_the_clubs_home()
    {
        var (world, game, home) = QuaySociety(personal:false);
        var club = world.Clubs[world.Organizations[home].ClubId];
        var city = world.Venues[club.HomeVenueId!.Value].CityId;
        var dates = game.CityProgramme(city);
        var local = dates.Single(t => t.Club.Id == club.Id);
        Assert.Contains(dates, t => t.Club.Name == "Crveni Tramvaj");
        SavePriorities(CivicSave(world), "Beograd");
        var first = local.Dates.First();
        var away = world.Venues.Values.First(v => v.CityId != city);
        var i = world.Fixtures.IndexOf(first);
        world.Fixtures[i] = first with { VenueId = away.Id };
        var after = game.CityProgramme(city).Single(t => t.Club.Id == club.Id);
        Assert.Equal(local.Ground, after.Ground);
        Assert.DoesNotContain(after.Dates, f => f.Id == first.Id);
        Assert.Equal(local.Dates[1].Id, after.Dates.First().Id);
        Assert.Empty(game.CityProgramme(default));
    }
}
