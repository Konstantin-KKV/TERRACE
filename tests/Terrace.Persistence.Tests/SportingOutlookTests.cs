using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class SportingOutlookTests
{
    [Fact]
    public void TheScoreOfTheDayAndLaterGamesCannotRewriteAnEarlierForecast()
    {
        var world = CircuitStarts.CreateCountry(CircuitStarts.Serbia,137,null);
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        var sim = CampaignSimulator.ForLivePilot(world);
        var game = world.Fixtures.Where(f => f.HomeClubId == group.ClubId || f.AwayClubId == group.ClubId)
            .OrderBy(f => f.Date).ElementAt(9);
        sim.AdvanceTo(game.Date.AddDays(-1));
        var before = sim.OutlookFor(group.Id,game.Id)!;
        Assert.Equal(5,before.RecentMatches);
        Assert.InRange(before.RecentPoints,0,15);
        var sequence = sim.StandSequence(group.Id,game.Id);
        sim.AdvanceTo(new DateOnly(2027,6,30));
        var file = Path.Combine(Directory.CreateTempSubdirectory("terrace-form-").FullName,"save.json");
        var store = new JsonCampaignStore();
        store.Save(world,file,compress:true);
        var replay = CampaignSimulator.ForLivePilot(store.Load(file));
        Assert.Equal(before,replay.OutlookFor(group.Id,game.Id));
        Assert.Equal(sequence.PublicStudy,replay.StandSequence(group.Id,game.Id).PublicStudy);
        Assert.Equal(sequence.Pressure,replay.StandSequence(group.Id,game.Id).Pressure);
    }

    [Fact]
    public void FormCanChangeAMarginalNpcTripButNeverCreateCashOrRemoveAConfirmedBooking()
    {
        (float Crowd,decimal Fare,bool Paid) Trial(bool win,decimal cushion)
        {
            var world = CircuitStarts.CreateCountry(CircuitStarts.Germany,99,null);
            var team = CircuitStarts.CountryOptions(CircuitStarts.Germany).First(s=>s.City.Name=="Dresden");
            var group = world.Organizations[team.Group];
            var dates = world.Fixtures.Where(f=>f.HomeClubId==group.ClubId || f.AwayClubId==group.ClubId)
                .OrderBy(f=>f.Date).ToList();
            var game = dates.Skip(7).First(f=>f.AwayClubId==team.Club.Id && f.Date.Day>7);
            var sim = new CampaignSimulator(world,autonomousMatchdayPlanning:true);
            var deadline = game.Date.AddDays(-sim.RegionalJourneyFor(group.Id,game.Id)!.BookingDays);
            world.AdvanceDate(deadline.AddDays(-1));
            // Paired synthetic form controls with identical prices, people and fixtures.
            foreach (var f in dates.Where(f=>f.Date < deadline).TakeLast(5))
                world.Fixtures[world.Fixtures.IndexOf(f)] = f with { Result = (f.HomeClubId==team.Club.Id)==win ? (3,0) : (0,3) };
            var forecast = sim.OutlookFor(group.Id,game.Id)!;
            Assert.Equal(win ? 15 : 0,forecast.RecentPoints);
            Assert.Equal(!win,forecast.KeepTravelBuffer);
            var crowd = sim.StandSequence(group.Id,game.Id).PublicStudy;
            var quote = sim.PreviewMatchdayOptions(group.Id,game.Id).Min(p=>p.Option.Cost);
            var cash = quote+world.MonthlyDues(group,world.CurrentDate)+cushion;
            world.Organizations[group.Id] = group with { Cash=cash };
            sim.AdvanceTo(deadline);
            var plan = sim.MatchdayPlanFor(group.Id,game.Id);
            Assert.Equal(cash-(plan?.Cost ?? 0),world.Organizations[group.Id].Cash);
            if (plan != null)
            {
                sim.AdvanceTo(game.Date);
                Assert.Equal(plan.TransactionId,sim.MatchdayPlanFor(group.Id,game.Id)!.TransactionId);
            }
            return (crowd,quote,plan!=null);
        }
        var good = Trial(true,0);
        var lean = Trial(false,0);
        Assert.Equal(good.Fare,lean.Fare);
        Assert.True(good.Paid);
        Assert.False(lean.Paid);
        Assert.True(good.Crowd > lean.Crowd);
        Assert.True(Trial(false,20).Paid);
    }

    [Fact]
    public void OpeningPoolDrawCannotTurnTheLastRegularRoundIntoAnEarlyTitleFinal()
    {
        var world = CircuitStarts.CreateCountry(CircuitStarts.Serbia,2026,null);
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        var sim = CampaignSimulator.ForLivePilot(world);
        var cut = world.Calendars.Single().TopDates[25];
        var game = world.Fixtures.Single(f=>f.Date==cut && (f.HomeClubId==group.ClubId || f.AwayClubId==group.ClubId));
        sim.AdvanceTo(cut.AddDays(-1));
        var preview = sim.StandSequence(group.Id,game.Id).Pressure;
        Assert.False(preview is FixturePressure.Title or FixturePressure.Survival);
        sim.AdvanceTo(cut);
        Assert.Single(world.History,e=>e.Type==LeagueCalendar.CutRecord);
        Assert.Equal(preview,sim.StandSequence(group.Id,game.Id).Pressure);
    }

    [Fact]
    public void ContestedLowerPlacesArePromotionAndUpperRelegationIsSeparate()
    {
        var world = CircuitStarts.CreateCountry(CircuitStarts.Germany,2026,null);
        var sim = new CampaignSimulator(world);
        var calendar = world.Calendars.Single();
        foreach (var division in world.Seasons.Where(s=>calendar.Includes(s.CompetitionId)))
        {
            var games = world.Fixtures.Where(f=>division.FixtureIds.Contains(f.Id)).OrderBy(f=>f.Date).ToArray();
            var team = division.Participants.Last();
            foreach (var game in games.Where(f=>f.Date<games[^1].Date))
                world.Fixtures[world.Fixtures.IndexOf(game)] = game with
                {
                    // An uncatchable first club. Everybody else has drawn every
                    // remaining pairing, within one point at the boundary.
                    Result = game.HomeClubId == team ? (1,0) : game.AwayClubId == team ? (0,1) : (0,0)
                };
            var last = games.Where(f=>f.Date==games[^1].Date).ToList();
            var table = LeagueTable.Project(division,world.Fixtures);
            var promoting = division.CompetitionId == calendar.Second;
            var boundary = promoting ? calendar.Up : table.Count-calendar.Down;
            Assert.InRange(table[boundary-1].Points-table[boundary].Points,0,1);
            Assert.True(table[0].Points - table[1].Points > LeagueTable.PointsForWin);
            var club = table[boundary].ClubId;
            var match = last.Single(f=>f.HomeClubId==club || f.AwayClubId==club);
            var id = world.Organizations.Values.First(o=>o.ClubId==club).Id;
            Assert.Equal(promoting ? FixturePressure.Promotion : FixturePressure.Survival,sim.StandSequence(id,match.Id).Pressure);
        }
    }

    [Fact]
    public void ALocalMeetingOnlyGainsHistoryAfterActualCloseGames()
    {
        var world = CircuitStarts.CreateCountry(CircuitStarts.Serbia,2026,null);
        var sim = new CampaignSimulator(world);
        var local = world.Fixtures.First(f=>world.RegisterFor(f.HomeClubId)!=null &&
            world.Clubs[f.HomeClubId].City == world.Clubs[f.AwayClubId].City);
        var id = world.Organizations.Values.First(o=>o.ClubId==local.HomeClubId).Id;
        var first = sim.OutlookFor(id,local.Id)!;
        Assert.True(first.SharedCity);
        Assert.False(first.HasDerbyHistory);
        var pair = world.Fixtures.Where(f=>new[]{f.HomeClubId,f.AwayClubId}.ToHashSet().SetEquals([local.HomeClubId,local.AwayClubId])).ToList();
        Assert.Equal(2,pair.Count);
        foreach (var game in pair) world.Fixtures[world.Fixtures.IndexOf(game)] = game with {Result=(1,1)};
        var next = new Fixture(new FixtureId(Guid.NewGuid()),local.HomeClubId,local.AwayClubId,new DateOnly(2027,9,1));
        world.Fixtures.Add(next);
        var story = sim.OutlookFor(id,next.Id)!;
        Assert.Equal(2,story.TightMeetings);
        Assert.True(story.HasDerbyHistory);
        Assert.Equal(first,sim.OutlookFor(id,local.Id));
        Assert.Equal(0,story.JointDisplays);
    }
}
