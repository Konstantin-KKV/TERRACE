using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Turna_opens_every_district_and_accepts_local_search_spellings()
    {
        var all=CircuitStarts.CountryOptions(CircuitStarts.Turkiye);
        Assert.Equal(38,all.Count);
        Assert.Equal(34,all.Select(s=>s.City.Id).Distinct().Count());
        Assert.Equal(3,CircuitStarts.FindStarts(all,"İstanbul").Count);
        Assert.Equal(2,CircuitStarts.FindStarts(all,"Измир").Count);
        foreach(var word in new[]{"Diyarbakır","Diyarbakir","Амед","Amed"})
            Assert.Equal("Diyarbakır",Assert.Single(CircuitStarts.FindStarts(all,word)).City.Name);
        var names=new HashSet<string>();
        foreach(var start in all)
        {
            var w=CircuitStarts.CreateCountry(CircuitStarts.Turkiye,99,start.Group);
            Assert.Equal(start.Group,w.SelectedOrganizationId);
            var active=w.Organizations[start.Group];
            foreach(var member in active.Members.Keys) Assert.True(names.Add(w.Characters[member].Name));
            var sim=CampaignSimulator.ForLivePilot(w);
            var away=sim.UpcomingMatchdays(start.Group).First(f=>f.AwayClubId==active.ClubId);
            Assert.Equal(start.City.Name,sim.RegionalJourneyFor(start.Group,away.Id)!.Origin);
            Assert.Equal(start.Group,CoastsLoad(w).SelectedOrganizationId);
        }
        Assert.Equal(152,names.Count);
    }

    [Theory]
    [InlineData(1106,1107,true)]
    [InlineData(1106,1117,false)]
    [InlineData(1102,1112,true)]
    [InlineData(1113,1101,true)]
    public void Turna_transport_is_offered_by_city_pair_and_never_switches_a_paid_seat(int start,int host,bool bus)
    {
        var party=EditorialRegister.Group(start);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Turkiye,99,party);
        var sim=CampaignSimulator.ForLivePilot(w);
        var club=w.Organizations[party].ClubId;
        var home=w.Organizations[EditorialRegister.Group(host)].ClubId;
        var f=sim.UpcomingMatchdays(party).Single(g=>g.HomeClubId==home && g.AwayClubId==club);
        var mode=bus ? LeagueCalendar.LocalBus : MatchdayPlanCatalog.AwayRail;
        var privateMode=bus ? PersonalTravel.AwayBus : PersonalTravel.AwayRail;
        var cost=sim.PreviewMatchdayOptions(party,f.Id);
        Assert.DoesNotContain(cost,p=>p.Option.Id==LeagueCalendar.PlayoffSeat);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmMatchdayPlan(party,f.Id,LeagueCalendar.PlayoffSeat));
        var block=Assert.Single(cost,q=>q.Option.Id==mode);
        Assert.Contains(cost,q=>q.Option.Id==MatchdayPlanCatalog.AwayCharter);
        var oldSequence=w.IdentifierSequence;
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmMatchdayPlan(party,f.Id,
            bus ? MatchdayPlanCatalog.AwayRail : LeagueCalendar.LocalBus));
        Assert.Equal(oldSequence,w.IdentifierSequence);
        Assert.Null(block.UnavailableReason);
        var receipt=sim.ConfirmMatchdayPlan(party,f.Id,mode);
        var actor=w.Organizations[party].Members.Keys.OrderBy(i=>i.Value).ElementAt(2);
        sim.BeginPersonalCareer(actor);
        var offers=sim.PersonalTripOffers(f.Id);
        var ordinary=Assert.Single(offers,t=>t.Travel==privateMode);
        Assert.Equal(2,offers.Count);
        Assert.Contains(offers,t=>t.Travel==PersonalTravel.AwayExpress);
        Assert.Throws<InvalidOperationException>(()=>sim.BookPersonalTrip(f.Id,
            bus ? PersonalTravel.AwayRail : PersonalTravel.AwayBus));
        if(ordinary.UnavailableReason==null) sim.BookPersonalTrip(f.Id,ordinary.Travel);
        else
        {
            Assert.True(ordinary.Hours>sim.PersonalFreeHours(f.Date),ordinary.UnavailableReason);
            Assert.Throws<InvalidOperationException>(()=>sim.BookPersonalTrip(f.Id,ordinary.Travel));
            Assert.Empty(w.Career!.Trips);
        }
        var loaded=CoastsLoad(w);
        var after=CampaignSimulator.ForLivePilot(loaded);
        var booking=after.MatchdayPlanFor(party,f.Id)!;
        Assert.Equal((receipt.TransactionId,mode,block.Option.Cost),(booking.TransactionId,booking.OptionId,booking.Cost));
        if(start==1106 && host==1107) Assert.Equal(PersonalTravel.AwayBus,Assert.Single(loaded.Career!.Trips).Travel);
        if(ordinary.UnavailableReason==null) Assert.Equal(ordinary.Cost,Assert.Single(loaded.Career!.Trips).Cost);
        Assert.Equal(after.RegionalJourneyFor(party,f.Id)!.Kilometres,ordinary.Kilometres);
        Console.WriteLine($"TURNA TRIP {start} to {host} mode={mode} cost={booking.Cost} private={ordinary.Cost} h={ordinary.Hours} open={ordinary.UnavailableReason==null}");
    }

    [Fact]
    public void Turna_a_short_window_can_fund_one_bus_seat_without_a_second_debit_or_a_full_coach()
    {
        var g=EditorialRegister.Group(1119);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Turkiye,99,g);
        CampaignSimulator.ForLivePilot(w).AdvanceTo(new DateOnly(2027,5,19));
        var match=w.Fixtures.Single(LeagueCalendar.IsTurnaFinal);
        var club=match.AwayClubId;
        var party=w.Organizations.Values.Single(o=>o.ClubId==club);
        w.SelectOrganization(party.Id);
        var game=CampaignSimulator.ForLivePilot(w);
        var routes=game.PreviewMatchdayOptions(party.Id,match.Id);
        var seat=Assert.Single(routes,r=>r.Option.Id==LeagueCalendar.PlayoffSeat);
        var regular=Assert.Single(routes,r=>r.Option.Id==LeagueCalendar.LocalBus);
        Assert.Equal(1,seat.Option.Capacity);
        Assert.Equal(1,seat.ProjectedAttendance);
        Assert.Equal(regular.BookingDays,seat.BookingDays);
        Assert.InRange(seat.Option.Cost,regular.Option.Cost/4+.01m,regular.Option.Cost-.01m);
        var receipt=game.ConfirmMatchdayPlan(party.Id,match.Id,LeagueCalendar.PlayoffSeat);
        var paid=CoastsLoad(w);
        var sim=CampaignSimulator.ForLivePilot(paid);
        Assert.Equal(seat.BalanceAfter,paid.Organizations[party.Id].Cash);
        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmMatchdayPlan(party.Id,match.Id,LeagueCalendar.LocalBus));
        Assert.Single(paid.Transactions,t=>t.Id==receipt.TransactionId && t.Amount==-seat.Option.Cost);
        WithSave(path=>
        {
            var storage=new JsonCampaignStore();
            storage.Save(paid,path);
            var baseline=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> edit)
            {
                var j=JsonNode.Parse(baseline)!;
                var bill=j["Transactions"]!.AsArray().Single(t=>t!["Id"]!.GetValue<Guid>()==receipt.TransactionId)!;
                var ticket=j["MatchdayPlans"]!.AsArray().Single(t=>t!["TransactionId"]!.GetValue<Guid>()==receipt.TransactionId)!;
                edit(ticket,bill);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>storage.Load(path));
            }
            Reject((ticket,_)=>ticket["Capacity"]=4);
            Reject((ticket,bill)=>{ticket["Cost"]=1;bill["Amount"]=-1;});
            Reject((ticket,_)=>ticket["OptionId"]=LeagueCalendar.LocalBus);
        });
        var cancel=CoastsLoad(w);
        CampaignSimulator.ForLivePilot(cancel).CancelAwayTravel(party.Id,match.Id);
        var cancelled=CoastsLoad(cancel);
        var fork=CampaignSimulator.ForLivePilot(cancelled);
        Assert.NotNull(fork.CancelledMatchdayPlanFor(party.Id,match.Id));
        Assert.Throws<InvalidOperationException>(()=>fork.ConfirmMatchdayPlan(party.Id,match.Id,LeagueCalendar.PlayoffSeat));
        fork.AdvanceTo(match.Date);
        Assert.Null(fork.CancelledMatchdayPlanFor(party.Id,match.Id)!.Outcome);
        sim.AdvanceTo(match.Date);
        var arrived=CoastsLoad(paid);
        var result=CampaignSimulator.ForLivePilot(arrived).MatchdayPlanFor(party.Id,match.Id)!.Outcome!;
        Assert.Single(result.Attendees);
        Assert.Equal(result.EligibleRoster-1,result.LeftBehind.Count);
        Assert.Contains(result.Attendees.Single(),party.Members.Keys);
        Assert.Single(arrived.Transactions,t=>t.Id==receipt.TransactionId);
        Assert.Equal(match.VenueId,arrived.GuestSectors[match.Id].Ground);
        Assert.Single(arrived.GuestSectors[match.Id].Orders,o=>o.Payment==receipt.TransactionId && o.Guaranteed==1);
        Console.WriteLine($"TURNA DELEGATE cost={seat.Option.Cost} cash={party.Cash} block={regular.Option.Cost} seats=1/{result.EligibleRoster}");
    }

    [Theory]
    [InlineData(7)]
    [InlineData(99)]
    public void Turna_two_promote_directly_four_contest_the_third_teams_final(int seed)
    {
        var w=CircuitStarts.CreateCountry(CircuitStarts.Turkiye,seed,EditorialRegister.Group(1119));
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
            var top=Top();
            var lower=Lower();
            Assert.Equal(306,top.FixtureIds.Count);
            Assert.Equal(380,lower.FixtureIds.Count);
            var calendar=lower.FixtureIds.ToHashSet();
            var regular=w.Fixtures.Where(f=>calendar.Contains(f.Id)).Select(f=>f.Date).Distinct().Order().ToList();
            Assert.Equal(38,regular.Count);
            Assert.Equal(new[]{5,10,26,34},regular.Select((d,i)=>d.DayOfWeek==DayOfWeek.Wednesday ? i+1 : 0).Where(i=>i>0));
            var last=regular[^1];
            if(year==2026)Assert.Equal(new DateOnly(2027,5,8),last);
            Play(last.AddDays(-1));
            Assert.Null(rules.Playoff(w,Lower()));
            Play(last);
            var chart=rules.Playoff(w,Lower())!;
            var first=Assert.Single(chart.Rounds);
            var order=chart.LeagueOrder;
            Assert.Equal((order[3],order[6]),(first.Games[0].HomeClubId,first.Games[0].AwayClubId));
            Assert.Equal((order[4],order[5]),(first.Games[1].HomeClubId,first.Games[1].AwayClubId));
            Play(last.AddDays(4));
            var middle=rules.Playoff(w,Lower())!;
            Assert.Equal(2,middle.Rounds.Length);
            var legs=middle.Rounds[1].Games;
            Assert.Equal((legs[0].AwayClubId,legs[0].HomeClubId),(legs[1].HomeClubId,legs[1].AwayClubId));
            Assert.True(Array.IndexOf(order,legs[0].HomeClubId)>Array.IndexOf(order,legs[1].HomeClubId));
            Play(last.AddDays(7));
            Assert.Equal(2,rules.Playoff(w,Lower())!.Rounds.Length);
            Play(last.AddDays(11));
            var bracket=rules.Playoff(w,Lower())!;
            var final=Assert.Single(bracket.Rounds[2].Games);
            Assert.Null(bracket.Winner);
            Assert.Equal(order[2],final.HomeClubId);
            Assert.Equal(last.AddDays(15),final.Date);
            Assert.Equal(w.Clubs[order[0]].HomeVenueId,final.VenueId);
            Assert.DoesNotContain(final.Id,top.FixtureIds);
            Assert.DoesNotContain(final.Id,lower.FixtureIds);
            foreach(var side in new[]{final.HomeClubId,final.AwayClubId})
            {
                var sim=CampaignSimulator.ForLivePilot(w);
                var group=w.Organizations.Values.First(o=>o.ClubId==side);
                w.SelectOrganization(group.Id);
                Assert.Equal(MatchdayVenue.Away,sim.MatchdayVenueFor(group.Id,final.Id));
                var quote=sim.RegionalJourneyFor(group.Id,final.Id)!;
                Assert.Equal(w.Clubs[side].City,quote.Origin);
                Assert.Equal(w.Clubs[order[0]].City,quote.Destination);
                Assert.All(sim.PreviewMatchdayOptions(group.Id,final.Id),q=>Assert.Equal(MatchdayVenue.Away,q.Option.Venue));
            }
            if(year==2026)
            {
                WithSave(path=>
                {
                    var store=new JsonCampaignStore();
                    store.Save(w,path);
                    var original=File.ReadAllText(path);
                    void Reject(Action<JsonNode> edit)
                    {
                        var j=JsonNode.Parse(original)!;
                        Assert.Equal(142,j["FormatVersion"]!.GetValue<int>());
                        edit(j);
                        File.WriteAllText(path,j.ToJsonString());
                        Assert.Throws<InvalidDataException>(()=>store.Load(path));
                    }
                    JsonNode Match(JsonNode j)=>j["Fixtures"]!.AsArray().Single(f=>f!["Id"]!.GetValue<Guid>()==final.Id.Value)!;
                    Reject(j=>j["FormatVersion"]=141);
                    Reject(j=>Match(j)["VenueId"]=null);
                    Reject(j=>Match(j)["Date"]=last.AddDays(14).ToString("yyyy-MM-dd"));
                    Reject(j=>Match(j)["AwayClubId"]=order[8].Value);
                    Reject(j=>j["History"]!.AsArray().First(e=>e!["Type"]!.GetValue<string>()==LeagueCalendar.PlayoffRecord)!["Type"]="Other");
                });
                if(seed==99 && Environment.GetEnvironmentVariable("TERRACE_QA_TURNA_OUT") is {Length:>0} folder)
                {
                    Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder));
                    var path=Path.Combine(folder,"final.json");
                    Assert.False(File.Exists(path));
                    new JsonCampaignStore().Save(w,path,compress:true);
                }
            }
            if(year==2026)
            {
                var branch=CoastsLoad(w);
                var parties=new[]{final.HomeClubId,final.AwayClubId}.Select(id=>branch.Organizations.Values.First(o=>o.ClubId==id).Id).ToArray();
                foreach(var party in parties)
                {
                    branch.SelectOrganization(party);
                    var sim=CampaignSimulator.ForLivePilot(branch);
                    var bargain=sim.PreviewMatchdayOptions(party,final.Id).Where(o=>o.Option.Id!=LeagueCalendar.PlayoffSeat)
                        .OrderBy(o=>o.Option.Cost).First();
                    // Separate funded fixture from the organic campaign. A broke party
                    // must not buy places or leave a receipt behind in either ledger.
                    if(bargain.BalanceAfter < 0)
                    {
                        var count=branch.Transactions.Count;
                        Assert.Throws<InvalidOperationException>(()=>sim.ConfirmMatchdayPlan(party,final.Id,bargain.Option.Id));
                        Assert.Equal(count,branch.Transactions.Count);
                        Assert.Null(sim.MatchdayPlanFor(party,final.Id));
                        branch.Organizations[party]=branch.Organizations[party] with { Cash=bargain.Option.Cost+10m };
                        bargain=sim.PreviewMatchdayOptions(party,final.Id).Single(o=>o.Option.Id==bargain.Option.Id);
                    }
                    Assert.Null(bargain.UnavailableReason);
                    var paid=sim.ConfirmMatchdayPlan(party,final.Id,bargain.Option.Id);
                    branch=CoastsLoad(branch);
                    Assert.Equal(bargain.BalanceAfter,branch.Organizations[party].Cash);
                    Assert.Single(branch.Transactions,t=>t.Id==paid.TransactionId && t.Amount==-paid.Cost);
                }
                CampaignSimulator.ForLivePilot(branch).AdvanceTo(final.Date);
                var checkedGame=CampaignSimulator.ForLivePilot(CoastsLoad(branch));
                foreach(var party in parties)
                    Assert.True(checkedGame.MatchdayPlanFor(party,final.Id)!.Outcome!.Attendance>0);
            }
            var replay=CoastsLoad(w);
            CampaignSimulator.ForLivePilot(replay).AdvanceTo(final.Date);
            Play(final.Date);
            var past=w.Seasons.Single(s=>s.Id==lower.Id);
            var result=rules.Playoff(w,past)!;
            var winner=result.Winner!.Value;
            Assert.Equal(380,past.FixtureIds.Count);
            Assert.Equal(3*(year-2025),w.History.Count(e=>e.Type==LeagueCalendar.PlayoffRecord));
            Assert.Equal(5*(year-2025),w.Fixtures.Count(LeagueCalendar.IsPlayoffGame));
            Assert.Equal(Top().Participants,replay.Seasons.Last(s=>s.CompetitionId==rules.Upper).Participants);
            Assert.True(new[]{order[0],order[1],winner}.ToHashSet().SetEquals(Top().Participants.Except(top.Participants)));
            Assert.Equal(3,Lower().Participants.Except(order).Count());
            Console.WriteLine($"TURNA {seed} {year} contenders=5 promoted={Array.IndexOf(order,winner)+1} shootouts={result.Shootouts.Length}");
        }
    }
}
