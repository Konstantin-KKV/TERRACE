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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Club_register_uses_played_opponents_completed_table_and_current_people(bool capital)
    {
        var entry = CircuitStarts.FindStarts(CircuitStarts.CountryOptions(CircuitStarts.NorthernIreland), "Belfast").First();
        var world = capital ? CircuitStarts.CreateCountry(CircuitStarts.NorthernIreland,99,entry.Group)
            : CampaignFactory.CreateNewCampaign(99);
        var game = CampaignSimulator.ForLivePilot(world);
        var team = world.Organizations[world.SelectedOrganizationId!.Value].ClubId;
        var opening = game.ClubRegisterFor(team)!;
        Assert.NotNull(opening);
        Assert.Equal(0,opening.Played);
        Assert.Null(opening.Previous);
        Assert.All(opening.Pairings,p=>Assert.False(p.CloseDerby));
        Assert.DoesNotContain(opening.Pairings,p=>p.Last!=null || p.Result!=null);
        Assert.Null(game.ClubRegisterFor(NationsCup.Domestic));
        Assert.Null(game.ClubRegisterFor(default));
        if(!capital) Assert.Single(game.CityProgramme(opening.Home.CityId));
        game.AdvanceTo(new DateOnly(2027,10,1));
        var loaded = CivicSave(world);
        var play = CampaignSimulator.ForLivePilot(loaded);
        var cursor = loaded.IdentifierSequence;
        var file = play.ClubRegisterFor(team)!;
        Assert.Equal(cursor,loaded.IdentifierSequence);
        var games = loaded.Fixtures.Where(f=>f.Kind==FootballFixtureKind.Club && f.Result.HasValue &&
            (f.HomeClubId==team || f.AwayClubId==team)).ToArray();
        Assert.Equal(games.Length,file.Played);
        Assert.Equal(file.Played,file.Drawn+file.Lost+file.Won);
        Assert.Equal(file.Played,file.Pairings.Sum(p=>p.Played));
        Assert.Equal(games.Count(f=>f.Result!.Value.HomeGoals==f.Result.Value.AwayGoals),file.Drawn);
        Assert.Equal(file.ActivePeople,loaded.Organizations.Values.Where(g=>g.ClubId==team && !loaded.IsDissolved(g.Id))
            .SelectMany(g=>g.Members).Where(m=>CampaignOpening.ActiveMember(m.Value)).Select(m=>m.Key).Distinct().Count());
        Assert.NotNull(file.Previous);
        Assert.Equal(team,file.Previous.Row.ClubId);
        Assert.Contains(loaded.History,h=>h.Id==file.Previous.Season.CompletionHistoryId);
        Assert.NotEmpty(file.Pairings);
        Assert.Equal(capital,file.Pairings.Any(p=>p.SameCity));
        if(capital) Assert.Contains(file.Pairings,p=>p.CloseDerby);
        foreach (var pair in file.Pairings.Where(p=>p.Played>0))
        {
            var against=games.Where(f=>f.HomeClubId==pair.Opponent.Id || f.AwayClubId==pair.Opponent.Id)
                .OrderByDescending(f=>f.Date).ToArray();
            Assert.Equal(against.Length,pair.Played);
            Assert.Equal(against[0].Id,pair.Last!.Id);
            Assert.Equal(against.Take(5).Count(f=>Math.Abs(f.Result!.Value.HomeGoals-f.Result.Value.AwayGoals)<=1),pair.CloseLastFive);
            Assert.Contains(loaded.History,h=>h.Id==pair.Result && h.RestrictedTo==null && h.RelatedEntityIds.Contains(pair.Last.Id.Value));
            if(pair.Next!=null) Assert.True(pair.Next.Date>pair.Last.Date && pair.Next.Result==null);
        }
        var stable = CampaignSimulator.ForLivePilot(CivicSave(loaded)).ClubRegisterFor(team)!;
        Assert.Equal(file.Pairings,stable.Pairings);
        Assert.Equal(file.Previous.Row,stable.Previous!.Row);
        SavePriorities(loaded,capital ? "rivals" : "one-club");
        var first=file.Pairings.First(p=>p.Result!=null);
        var i=loaded.History.FindIndex(h=>h.Id==first.Result);
        loaded.History[i]=loaded.History[i] with {RestrictedTo=[]};
        Assert.Null(play.ClubRegisterFor(team)!.Pairings.Single(p=>p.Opponent==first.Opponent).Result);
    }
}
