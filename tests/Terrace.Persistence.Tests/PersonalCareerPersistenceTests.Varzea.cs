using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;
using Terrace.Application;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Varzea_offer_an_open_workshop_date_without_booking_or_changing_the_fund()
    {
        var g=EditorialRegister.Group(1501);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Brazil,99,g);
        var sim=CampaignSimulator.ForLivePilot(w);
        var kind=CommunityEventKind.Culture;
        var scale=CommunityEventScale.Local;
        var today=new DateOnly(2026,7,15);
        sim.AdvanceTo(today);
        var balance=w.Organizations[g].Cash;
        var entries=w.Transactions.Count;
        var game=today.AddDays(4);
        var next=game.AddDays(1);
        Assert.Equal("The club has a fixture that day.",sim.PreviewCommunityEvent(g,kind,scale,game).Funding[0].UnavailableReason);
        Assert.Throws<InvalidOperationException>(()=>sim.ScheduleCommunityEvent(g,kind,scale,game,null));
        Assert.Equal(next,sim.AlternativeCommunityDate(g,kind,scale,game));
        Assert.Equal(today.AddDays(2),sim.AlternativeCommunityDate(g,kind,scale,today));
        Assert.Equal(next,sim.AlternativeCommunityDate(g,kind,CommunityEventScale.Open,today));
        Assert.Null(sim.AlternativeCommunityDate(g,kind,scale,next));
        Assert.Null(sim.AlternativeCommunityDate(EditorialRegister.Group(1502),kind,scale,game));
        Assert.Equal(entries,w.Transactions.Count);
        Assert.Equal(balance,w.Organizations[g].Cash);
        var planned=sim.ScheduleCommunityEvent(g,kind,scale,next,null);
        Assert.Null(sim.AlternativeCommunityDate(g,kind,scale,game));
        Assert.Equal(next.AddDays(1),sim.AlternativeCommunityDate(g,CommunityEventKind.Charity,scale,next));
        Assert.Equal(balance-35,w.Organizations[g].Cash);
        var copy=CoastsLoad(w);
        Assert.Equal(next,copy.CommunityEvents.Single(e=>e.Id==planned.Id).EventDate);
        Assert.Null(CampaignSimulator.ForLivePilot(copy).AlternativeCommunityDate(g,kind,scale,game));
    }

    [Fact]
    public void Varzea_all_starts_keep_their_own_group_and_personal_origin()
    {
        var all=CircuitStarts.CountryOptions(CircuitStarts.Brazil);
        Assert.Equal(40,all.Count);
        Assert.Equal(35,all.Select(s=>s.City.Id).Distinct().Count());
        Assert.Equal(2,CircuitStarts.FindStarts(all,"Sao Paulo").Count);
        Assert.Equal(2,CircuitStarts.FindStarts(all,"Порту-Алегри").Count);
        Assert.Equal(3,all.Min(s=>s.Members));
        Assert.Equal(7,all.Max(s=>s.Members));
        var names=new HashSet<string>();
        foreach(var start in all)
        {
            var w=CircuitStarts.CreateCountry(CircuitStarts.Brazil,99,start.Group);
            Assert.Equal(19,start.Matches);
            foreach(var member in w.Organizations[start.Group].Members.Keys)
                Assert.True(names.Add(w.Characters[member].Name));
            var sim=CampaignSimulator.ForLivePilot(w);
            var away=sim.UpcomingMatchdays(start.Group).First(f=>f.AwayClubId==start.Club.Id);
            Assert.Equal(start.City.Name,sim.RegionalJourneyFor(start.Group,away.Id)!.Origin);
            Assert.True(CityJourneyRegistry.RegularBus(w,start.Club.Id,away));
            var actor=w.Organizations[start.Group].Members.Keys.Last();
            sim.BeginPersonalCareer(actor);
            w=CoastsLoad(w);
            Assert.Equal(start.Group,w.SelectedOrganizationId);
            Assert.Equal(actor,w.Career!.CharacterId);
            Assert.Equal(start.Club.Id,w.Characters[actor].ClubAffinity);
        }
        Assert.Equal(167,names.Count);
    }

    [Fact]
    public void Varzea_a_paid_Porto_Alegre_trip_survives_reload_without_changing_transport_or_moving_cash()
    {
        var g=EditorialRegister.Group(1502);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Brazil,99,g);
        var home=w.Organizations[g];
        var rival=w.Organizations[EditorialRegister.Group(1503)];
        var match=w.Fixtures.Single(f=>f.HomeClubId==home.ClubId && f.AwayClubId==rival.ClubId ||
            f.HomeClubId==rival.ClubId && f.AwayClubId==home.ClubId);
        var away=match.AwayClubId==home.ClubId ? home : rival;
        w.SelectOrganization(away.Id);
        var sim=CampaignSimulator.ForLivePilot(w);
        var route=sim.RegionalJourneyFor(away.Id,match.Id)!;
        Assert.Equal(("Porto Alegre","Porto Alegre",10),(route.Origin,route.Destination,route.Kilometres));
        var offers=sim.PreviewMatchdayOptions(away.Id,match.Id);
        var ticket=Assert.Single(offers,p=>p.Option.Id==LeagueCalendar.LocalBus);
        Assert.DoesNotContain(offers,p=>p.Option.Id is MatchdayPlanCatalog.AwayRail or CombinedTravel.Domestic);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmMatchdayPlan(away.Id,match.Id,MatchdayPlanCatalog.AwayRail));
        var before=away.Cash;
        sim.ConfirmMatchdayPlan(away.Id,match.Id,LeagueCalendar.LocalBus);
        var actor=away.Members.Keys.OrderBy(id=>id.Value).ElementAt(2);
        sim.BeginPersonalCareer(actor);
        var fare=Assert.Single(sim.PersonalTripOffers(match.Id),p=>p.Travel==PersonalTravel.AwayBus);
        Assert.Null(fare.UnavailableReason);
        Assert.Throws<InvalidOperationException>(()=>sim.BookPersonalTrip(match.Id,PersonalTravel.AwayRail));
        if(Environment.GetEnvironmentVariable("TERRACE_QA_VARZEA_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,"derby.json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            var copy=CoastsLoad(w);
            var active=CampaignSimulator.ForLivePilot(copy);
            active.AdvanceTo(match.Date.AddDays(-5));
            var pass=Assert.Single(active.PersonalTripOffers(match.Id),p=>p.Travel==PersonalTravel.AwayBus);
            Assert.Null(pass.UnavailableReason);
            new JsonCampaignStore().Save(copy,path);
            Console.WriteLine($"VARZEA_DERBY {copy.CurrentDate:yyyy-MM-dd} paid={ticket.Option.Cost} individual={pass.Cost}");
        }
        var balance=w.PersonalBalance(actor);
        sim.BookPersonalTrip(match.Id,PersonalTravel.AwayBus);
        w=CoastsLoad(w);
        Assert.Equal(LeagueCalendar.LocalBus,Assert.Single(w.MatchdayPlans).OptionId);
        Assert.Equal(PersonalTravel.AwayBus,Assert.Single(w.Career!.Trips).Travel);
        Assert.Equal(balance-fare.Cost,w.PersonalBalance(actor));
        Assert.Equal(before-ticket.Option.Cost,w.Organizations[away.Id].Cash);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var baseline=File.ReadAllText(path);
            void Reject(Action<JsonNode> edit)
            {
                var j=JsonNode.Parse(baseline)!;
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject(j=>j["MatchdayPlans"]![0]!["OptionId"]=MatchdayPlanCatalog.AwayRail);
            Reject(j=>j["MatchdayPlans"]![0]!["Capacity"]=7);
            Reject(j=>j["PersonalCareer"]!["Trips"]![0]!["Travel"]=(int)PersonalTravel.AwayRail);
        });
    }

    [Fact]
    public void Varzea_rank_rewards_wins_before_goal_difference_and_a_level_tie_favours_the_seed()
    {
        var w=CircuitStarts.CreateCountry(CircuitStarts.Brazil,99,EditorialRegister.Group(1501));
        var season=w.Seasons.First(s=>s.CompetitionId==w.Calendars.Single().Second);
        var ids=season.Participants;
        Fixture Game(int index,int a,int b,int x,int y)=>new(season.FixtureIds[index],ids[a],ids[b],w.CurrentDate){Result=(x,y)};
        var results=new[]{Game(0,0,2,1,0),Game(1,0,3,0,6),Game(2,0,4,0,5),
            Game(3,1,2,0,0),Game(4,1,3,1,1),Game(5,1,4,0,0)};
        var rows=LeagueTable.Project(season,results);
        var a=rows.Single(r=>r.ClubId==ids[0]);
        var b=rows.Single(r=>r.ClubId==ids[1]);
        Assert.True(a.Points==b.Points && a.GoalDifference<b.GoalDifference && a.Position<b.Position);
        Assert.Equal(StandingsCriterion.Wins,a.SeparatedFromNextBy);
        Assert.Equal(ids[1],LeagueCalendar.HigherSeedTie(Game(0,0,1,2,0),Game(1,1,0,3,1)));
        Assert.Equal(ids[0],LeagueCalendar.HigherSeedTie(Game(0,0,1,2,0),Game(1,1,0,1,0)));
        Assert.Equal(ids[1],LeagueCalendar.HigherSeedTie(Game(0,0,1,0,0),Game(1,1,0,2,2)));
    }

    [Theory]
    [InlineData(7)]
    [InlineData(99)]
    [InlineData(23)]
    public void Varzea_top_waits_for_B_playoffs_and_starts_in_January(int seed)
    {
        var w=CircuitStarts.CreateCountry(CircuitStarts.Brazil,seed,EditorialRegister.Group(1501));
        var rules=w.Calendars.Single();
        LeagueSeason Top()=>w.Seasons.Last(s=>s.CompetitionId==rules.Upper);
        LeagueSeason Lower()=>w.Seasons.Last(s=>s.CompetitionId==rules.Second);
        void Play(DateOnly target)
        {
            CampaignSimulator.ForLivePilot(w).AdvanceTo(target);
            w=CoastsLoad(w);
        }
        for(int year=2026;year<=2028;year++)
        {
            var first=Top();
            var lower=Lower();
            var count=year==2026?19:38;
            var dates=new List<DateOnly>();
            foreach(var season in new[]{first,lower})
            {
                var set=season.FixtureIds.ToHashSet();
                var games=w.Fixtures.Where(f=>set.Contains(f.Id)).ToList();
                var days=games.Select(f=>f.Date).Distinct().Order().ToArray();
                Assert.Equal(count*10,games.Count);
                Assert.Equal(count,days.Length);
                Assert.Equal(year==2026?7:season==first?1:3,days[0].Month);
                Assert.Equal(season==first?12:11,days[^1].Month);
                Assert.All(days,d=>Assert.Equal(year,d.Year));
                Assert.Equal(count*10,games.DistinctBy(f=>(f.HomeClubId,f.AwayClubId)).Count());
                foreach(var team in season.Participants)
                {
                    Assert.InRange(games.Count(f=>f.HomeClubId==team),count/2,(count+1)/2);
                    Assert.Equal(count,games.Where(f=>f.HomeClubId==team || f.AwayClubId==team).Select(f=>f.Date).Distinct().Count());
                }
                dates.Add(days[^1]);
            }
            var end=dates[1];
            Assert.True(dates[0]>end.AddDays(14));
            Play(end.AddDays(-1));
            Assert.Null(rules.VarzeaDraw(w,Lower()));
            Play(end);
            var bracket=rules.VarzeaDraw(w,Lower())!;
            Assert.True(bracket.Seeded);
            Assert.False(bracket.Complete);
            Assert.Equal(4*(year-2025),w.Fixtures.Count(LeagueCalendar.IsVarzeaGame));
            Assert.All(bracket.Round.Games,g=>Assert.DoesNotContain(g.Id,lower.FixtureIds));
            Play(end.AddDays(7));
            var half=rules.VarzeaDraw(w,Lower())!;
            Assert.All(half.Ties,t=>{
                Assert.NotNull(t.First.Result);
                Assert.Null(t.Return.Result);
                Assert.Null(t.Winner);
                Assert.Equal(t.Incumbent,t.Return.HomeClubId);
            });
            var standings=LeagueTable.Project(Lower(),w.Fixtures);
            var ranks=standings.ToDictionary(row=>row.ClubId,row=>row.Position);
            Assert.True(ranks[half.Fourth.Incumbent]<=4 && ranks[half.Fourth.Challenger]<=5);
            Assert.True(ranks[half.Third.Incumbent]<=3 && ranks[half.Third.Challenger]<=6);
            if(year==2026)
            {
                var away=w.Organizations.Values.First(o=>o.ClubId==half.Fourth.Return.AwayClubId);
                w.SelectOrganization(away.Id);
                Assert.NotEmpty(CampaignSimulator.ForLivePilot(w).PreviewMatchdayOptions(away.Id,half.Fourth.Return.Id));
                if(Environment.GetEnvironmentVariable("TERRACE_QA_VARZEA_OUT") is {Length:>0} folder)
                {
                    var path=Path.Combine(folder,$"b-{seed}.json");
                    Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
                    new JsonCampaignStore().Save(w,path);
                }
                WithSave(path=>
                {
                    var store=new JsonCampaignStore();
                    store.Save(w,path);
                    var original=File.ReadAllText(path);
                    void Reject(Action<JsonNode> edit)
                    {
                        var j=JsonNode.Parse(original)!;
                        Assert.Equal(149,j["FormatVersion"]!.GetValue<int>());
                        edit(j);
                        File.WriteAllText(path,j.ToJsonString());
                        Assert.Throws<InvalidDataException>(()=>store.Load(path));
                    }
                    JsonNode Match(JsonNode j)=>j["Fixtures"]!.AsArray().Single(f=>
                        f!["Id"]!.GetValue<Guid>()==half.Fourth.Return.Id.Value)!;
                    Reject(j=>j["FormatVersion"]=148);
                    Reject(j=>Match(j)["Date"]=end.AddDays(13).ToString("yyyy-MM-dd"));
                    Reject(j=>Match(j)["AwayClubId"]=half.Third.Challenger.Value);
                });
            }
            Play(end.AddDays(14));
            var done=rules.VarzeaDraw(w,Lower())!;
            Assert.True(done.Complete);
            Assert.Equal(first.Id,Top().Id);
            Assert.Equal(year-2026,w.History.Count(e=>e.Type==LeagueCalendar.MoveRecord));
            Play(dates[0]);
            var move=Assert.Single(w.History,h=>h.Type==LeagueCalendar.MoveRecord && h.Date==dates[0]);
            Assert.Equal(10,move.RelatedEntityIds.Count);
            Assert.Equal(4,Top().Participants.Except(first.Participants).Count());
            Assert.Equal(4,Lower().Participants.Except(lower.Participants).Count());
            foreach(var tie in done.Ties)
            {
                Assert.False(tie.OnKicks);
                Assert.Contains(tie.Winner!.Value,Top().Participants);
                Assert.Contains(tie.Changed ? tie.Incumbent : tie.Challenger,Lower().Participants);
                if(tie.Aggregate!.Value.Scored==tie.Aggregate.Value.Against) Assert.Equal(tie.Incumbent,tie.Winner);
            }
            Assert.All(standings.Where(row=>row.Position<=2 && !row.SharedPosition),r=>Assert.Contains(r.ClubId,Top().Participants));
            Console.WriteLine($"VARZEA {seed} {year} {done.Fourth.Aggregate} {done.Third.Aggregate} fourth={done.Fourth.Changed} third={done.Third.Changed}");
        }
    }
}
