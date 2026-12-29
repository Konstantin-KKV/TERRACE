using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(7)]
    [InlineData(99)]
    [InlineData(2026)]
    [InlineData(11)]
    [InlineData(5)]
    public void Turna_final_both_groups_travel_but_their_choruses_and_replays_oppose_each_other(int seed)
    {
        var world=CircuitStarts.CreateCountry(CircuitStarts.Turkiye,seed,EditorialRegister.Group(1119));
        CampaignSimulator.ForLivePilot(world).AdvanceTo(new DateOnly(2027,5,19));
        var match=world.Fixtures.Single(LeagueCalendar.IsTurnaFinal);
        var sides=new[]{match.HomeClubId,match.AwayClubId}.Select(team=>
            world.Organizations.Values.Single(o=>o.ClubId==team)).ToArray();
        Assert.Null(world.ScoreForSupporters(match.HomeClubId,match));
        Assert.All(sides,side=>Assert.False(world.DomesticHome(side.ClubId,match)));
        Assert.True(world.DomesticHome(match.HomeClubId,world.Fixtures.First(f=>f.HomeClubId==match.HomeClubId &&
            f.Kind==FootballFixtureKind.Club && !LeagueCalendar.IsTurnaFinal(f))));
        Assert.Null(world.ScoreForSupporters(new ClubId(Guid.NewGuid()),match with {Result=(2,0)}));
        var tied=match with {Result=(1,1)};
        var tieWinner=LeagueCalendar.Decider(seed,tied,null,out bool kicks);
        Assert.True(kicks);
        foreach (var group in sides)
        {
            bool won=tieWinner==group.ClubId;
            Assert.Equal(new SupporterScore(1,1,won),world.ScoreForSupporters(group.ClubId,tied));
            Assert.Equal(won?1:-1,world.ScoreForSupporters(group.ClubId,tied)!.Value.Margin);
            Assert.Equal(group.ClubId==match.HomeClubId?new SupporterScore(3,0,null):new SupporterScore(0,3,null),
                world.ScoreForSupporters(group.ClubId,match with {Result=(3,0)}));
            // Fund only this isolated control so both sides can book and perform.
            world.SelectOrganization(group.Id);
            world.Organizations[group.Id]=world.Organizations[group.Id] with {Cash=2000m};
            var game=CampaignSimulator.ForLivePilot(world);
            var quotes=game.PreviewMatchdayOptions(group.Id,match.Id);
            var fare=quotes.Where(q=>q.Option.Id!=LeagueCalendar.PlayoffSeat && q.UnavailableReason==null)
                .OrderBy(q=>q.Option.Cost).FirstOrDefault();
            Assert.True(fare!=null,string.Join(", ",quotes.Select(q=>$"{q.Option.Id} {q.Option.Cost} {q.UnavailableReason}")));
            Assert.Equal(MatchdayVenue.Away,fare.Option.Venue);
            game.ConfirmMatchdayPlan(group.Id,match.Id,fare.Option.Id);
            game.PrepareChant(group.Id,match.Id,ChantCatalog.NorthBankPulse);
        }
        world.SelectOrganization(sides[0].Id);
        var paid=CoastsLoad(world);
        CampaignSimulator.ForLivePilot(paid).AdvanceTo(match.Date);
        var closed=CoastsLoad(paid);
        var final=closed.Fixtures.Single(f=>f.Id==match.Id);
        var winner=LeagueCalendar.Decider(seed,final,null,out bool penalties);
        var (home,away)=final.Result!.Value;
        Assert.Equal(seed is 5 or 11,penalties);
        foreach (var group in sides)
        {
            closed.SelectOrganization(group.Id);
            var sim=CampaignSimulator.ForLivePilot(closed);
            var sequence=sim.StandSequence(group.Id,final.Id);
            Assert.True(sequence.Away);
            var roll = Assert.IsType<StandRegister>(sequence.Register);
            Assert.True(roll.Neutral);
            Assert.Null(roll.EndSeats);
            Assert.Equal(0, roll.Home);
            Assert.Equal(closed.PassportStamps.Count(p => p.FixtureId == final.Id), roll.Recorded);
            Assert.True(roll.Recorded > sequence.Gate!.Value.KnownEntries);
            Assert.Equal(sequence.PublicStudy, roll.Background(sequence.PublicStudy, roll.Recorded));
            Assert.Equal(FixturePressure.Promotion,sequence.Pressure);
            bool first=group.ClubId==match.HomeClubId, won=winner==group.ClubId;
            Assert.Equal(first?(home,away):(away,home),(sequence.OurGoals,sequence.TheirGoals));
            Assert.Equal(penalties?(bool?)won:null,sequence.WonShootout);
            Assert.Equal(won?8:6,sequence.Beats.Single(b=>b.Moment==StandMoment.Response).Mood);
            var chant=sim.ChantsOf(group.Id).Single(c=>c.FixtureId==final.Id);
            var song=chant.Outcome!;
            Assert.NotEmpty(song.Voices);
            int expected=20+5*Math.Min(12,song.Voices.Count)+(song.Performance==ChantPerformance.Coordinated?20:0)
                +(won?8:-8)+(chant.EstablishedTradition?10:0);
            Assert.Equal(Math.Min(100,expected),song.CrowdIntensity);
            Assert.Equal(sim.MatchdayPlanFor(group.Id,final.Id)!.Outcome!.Attendees,song.Voices);
        }
        Console.WriteLine($"NEUTRAL seed={seed} score={home}-{away} first={winner==match.HomeClubId} penalties={penalties}");
        if (Environment.GetEnvironmentVariable("TERRACE_QA_ENDS_OUT") is {Length:>0} folder)
        {
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder));
            var path=Path.Combine(folder,$"ends-{seed}.json.gz");
            Assert.False(File.Exists(path));
            new JsonCampaignStore().Save(world,path,compress:true);
        }
    }
}
