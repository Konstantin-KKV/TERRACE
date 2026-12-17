using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Sim,Fixture[] Homes) HomeCalendar(int slot,string circuit)
    {
        var g=EditorialRegister.Group(slot);
        var w=CircuitStarts.CreateCountry(circuit,99,g);
        var sim=CampaignSimulator.ForLivePilot(w);
        var group=w.Organizations[g];
        var actor=group.Members.Keys.OrderBy(id=>id.Value).ElementAt(2);
        sim.BeginPersonalCareer(actor);
        var games=w.Fixtures.Where(f=>f.HomeClubId==group.ClubId).OrderBy(f=>f.Date).ToArray();
        return (w,sim,games);
    }

    [Fact]
    public void Home_books_expire_without_a_visit_on_missed_dates_and_preserve_use_across_five_years()
    {
        var (w,sim,games)=HomeCalendar(1501,CircuitStarts.Brazil);
        var first=games[0];
        var second=games[1];
        sim.AdvanceTo(first.Date.AddDays(-4));
        sim.BuyHomeBook(sim.PreviewHomeBook(first.Id)!);
        var original=sim.BuyHomeBook(sim.PreviewHomeBook(first.Id)!);
        sim.BookPersonalTrip(first.Id,PersonalTravel.HomeTicket);
        sim.BookPersonalTrip(second.Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(first.Date.AddDays(-1));
        w.Career!.Health=1;
        sim.AdvanceTo(first.Date);
        Assert.Equal(PersonalTripResult.HealthConflict,w.Career.Trips[0].Result);
        var guests=Assert.Single(w.MatchdayPlans,m=>m.FixtureId==first.Id && m.OrganizationId==EditorialRegister.Group(1501)).Outcome!;
        Assert.NotEmpty(guests.Attendees);
        Assert.DoesNotContain(w.Career.CharacterId,guests.Attendees);
        Assert.DoesNotContain(w.Career.CharacterId,guests.LeftBehind);
        w.Career.Health=80;
        sim.AdvanceTo(new DateOnly(2027,1,1));
        var after=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(after);
        var next=after.Fixtures.Where(f=>f.HomeClubId==original.Club && f.Date>after.CurrentDate && f.Kind==FootballFixtureKind.Club)
            .OrderBy(f=>f.Date).First();
        var offer=sim.PreviewHomeBook(next.Id)!;
        Assert.False(offer.Upgrade);
        Assert.NotEqual(original.Season,offer.Season);
        Assert.Equal(19,offer.Places.Length);
        Assert.True(sim.PersonalTripOffers(next.Id).Single().Cost>offer.MemberPrice);
        var card=sim.BuyHomeBook(offer);
        Assert.Equal(offer.MemberPrice,sim.PersonalTripOffers(next.Id).Single().Cost);
        sim.AdvanceTo(first.Date.AddYears(5));
        var end=CoastsLoad(after);
        var career=end.Career!;
        Assert.Equal(2,career.HomeBooks!.Count);
        Assert.Equal(card.Evidence(false).Id,career.HomeBooks[1].Evidence(false).Id);
        Assert.Equal(original.Evidence(true).Id,career.HomeBooks[0].Evidence(true).Id);
        Assert.Equal(PersonalTripResult.HealthConflict,career.Trips[0].Result);
        Assert.Equal(PersonalTripResult.AttendedWithGroup,career.Trips[1].Result);
        Assert.DoesNotContain(end.PassportStamps,s=>s.CharacterId==career.CharacterId && s.FixtureId==first.Id);
        Assert.Single(end.PassportStamps,s=>s.CharacterId==career.CharacterId && s.FixtureId==second.Id);
        Assert.Single(end.Transactions,t=>t.Id==original.Pass!.Payment);
    }

    [Fact]
    public void Home_book_stale_and_unaffordable_upgrades_preserve_the_wallet_after_a_real_away_booking()
    {
        var (w,sim,games)=HomeCalendar(1501,CircuitStarts.Brazil);
        var first=games[0];
        sim.AdvanceTo(first.Date.AddDays(-4));
        sim.BuyHomeBook(sim.PreviewHomeBook(first.Id)!);
        var prior=sim.PreviewHomeBook(first.Id)!;
        Assert.True(prior.Affordable);
        var paid=w.Fixtures.Where(f=>f.AwayClubId==first.HomeClubId && f.Date>first.Date)
            .SelectMany(f=>sim.PersonalTripOffers(f.Id)).Where(o=>o.UnavailableReason==null && o.Cost>30)
            .OrderBy(o=>o.Cost).First();
        sim.BookPersonalTrip(paid.FixtureId,paid.Travel);
        var now=sim.PreviewHomeBook(first.Id)!;
        Assert.False(now.Affordable);
        var balance=w.PersonalBalance(w.Career!.CharacterId);
        Assert.Throws<InvalidOperationException>(()=>sim.BuyHomeBook(prior));
        Assert.Throws<InvalidOperationException>(()=>sim.BuyHomeBook(now));
        var after=CoastsLoad(w);
        Assert.Equal(balance,after.PersonalBalance(w.Career.CharacterId));
        Assert.Null(after.Career!.HomeBooks!.Single().Pass);
    }

    [Fact]
    public void Home_book_late_join_is_optional_and_a_short_run_cannot_be_sold_as_a_season()
    {
        var (w,s,games)=HomeCalendar(1501,CircuitStarts.Brazil);
        var first=games[0];
        var offer=s.PreviewHomeBook(first.Id)!;
        s.AdvanceTo(games[^3].Date.AddDays(-1));
        var money=w.PersonalBalance(w.Career!.CharacterId);
        Assert.Throws<InvalidOperationException>(()=>s.BuyHomeBook(offer));
        Assert.Equal(money,w.PersonalBalance(w.Career.CharacterId));
        var late=s.PreviewHomeBook(games[^3].Id)!;
        Assert.Equal(3,late.Places.Length);
        s.BuyHomeBook(late);
        Assert.Null(s.PreviewHomeBook(games[^3].Id));
        Assert.Equal(late.MemberPrice,s.PersonalTripOffers(games[^3].Id).Single().Cost);
        Assert.Null(CoastsLoad(w).Career!.HomeBooks!.Single().Pass);
    }

    [Theory]
    [InlineData(1501,CircuitStarts.Brazil)]
    [InlineData(1505,CircuitStarts.Brazil)]
    [InlineData(1601,CircuitStarts.Morocco)]
    [InlineData(1401,CircuitStarts.Israel)]
    public void Home_books_charge_once_and_reuse_a_place_only_for_the_published_home_dates(int slot,string key)
    {
        var (w,sim,games)=HomeCalendar(slot,key);
        var first=games[0];
        var second=games[1];
        var actor=w.Career!.CharacterId;
        sim.AdvanceTo(first.Date.AddDays(-4));
        var on=w.CurrentDate;
        var away=w.Fixtures.First(f=>f.AwayClubId==first.HomeClubId && f.Date>on);
        var quote=sim.PreviewHomeBook(first.Id)!;
        Assert.NotNull(quote);
        Assert.True(quote.Affordable);
        Assert.Equal(games.Select(f=>f.Id),quote.Places.Select(p=>p.Game));
        Assert.False(quote.Upgrade);
        Assert.Null(sim.PreviewHomeBook(away.Id));
        var baseline=w.PersonalBalance(actor);
        var standard=sim.PersonalTripOffers(first.Id).Single();
        Assert.Null(standard.UnavailableReason);
        var group=w.Organizations[EditorialRegister.Group(slot)].Cash;
        if(slot==1501 && Environment.GetEnvironmentVariable("TERRACE_QA_HOMEBOOK_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,"shop.json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(w,path,compress:false);
        }
        var card=sim.BuyHomeBook(quote);
        Assert.Equal(baseline-quote.Cost,w.PersonalBalance(actor));
        Assert.Null(card.Pass);
        Assert.Throws<InvalidOperationException>(()=>sim.BuyHomeBook(quote));
        var member=sim.PersonalTripOffers(first.Id).Single();
        Assert.True(member.Cost<standard.Cost && member.Cost>0);
        var book=sim.PreviewHomeBook(first.Id)!;
        Console.WriteLine($"HOME {slot} {on:yyyy-MM-dd} n={games.Length} currency={baseline} member={quote.Cost} pass={book.Cost} ordinary={standard.Cost} reduced={member.Cost} even={book.BreakEven} first={first.Date:yyyy-MM-dd}");
        Assert.True(book.Upgrade);
        Assert.Equal(games.Length,book.Places.Length);
        Assert.Throws<InvalidOperationException>(()=>sim.BuyHomeBook(book with {Cost=0}));
        if(!book.Affordable)
        {
            Assert.Throws<InvalidOperationException>(()=>sim.BuyHomeBook(book));
            Assert.True(slot!=1501);
            Assert.Null(CoastsLoad(w).Career!.HomeBooks!.Single().Pass);
            return;
        }
        var complete=sim.BuyHomeBook(book);
        Assert.Equal(group,w.Organizations[EditorialRegister.Group(slot)].Cash);
        Assert.Equal(baseline-quote.Cost-book.Cost,w.PersonalBalance(actor));
        Assert.Throws<InvalidOperationException>(()=>sim.BuyHomeBook(book));
        Assert.Empty(w.Career.Trips);
        var copy=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(copy);
        var count=copy.Transactions.Count;
        var money=copy.PersonalBalance(actor);
        Assert.Null(sim.PreviewHomeBook(first.Id));
        foreach(var f in new[]{first,second})
        {
            var free=sim.PersonalTripOffers(f.Id).Single();
            Assert.Equal(0m,free.Cost);
            Assert.Equal(3,free.Hours);
            Assert.Null(free.UnavailableReason);
            sim.BookPersonalTrip(f.Id,PersonalTravel.HomeTicket);
            Assert.Throws<InvalidOperationException>(()=>sim.BookPersonalTrip(f.Id,PersonalTravel.HomeTicket));
        }
        Assert.Equal(count,copy.Transactions.Count);
        Assert.Equal(money,copy.PersonalBalance(actor));
        Assert.All(copy.Career!.Trips,t=>Assert.Equal(complete.Pass!.Payment,t.TransactionId));
        Assert.Empty(copy.PassportStamps.Where(s=>s.CharacterId==actor && (s.FixtureId==first.Id || s.FixtureId==second.Id)));
        var loaded=CoastsLoad(copy);
        sim=CampaignSimulator.ForLivePilot(loaded);
        sim.AdvanceTo(second.Date);
        var end=CoastsLoad(loaded);
        foreach(var t in end.Career!.Trips)
        {
            Assert.True(t.Result is PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup);
            Assert.Single(end.PassportStamps,s=>s.CharacterId==actor && s.FixtureId==t.FixtureId);
        }
        Assert.Single(end.Transactions,t=>t.Id==complete.Pass!.Payment);
        Assert.Equal(1,end.History.Count(e=>e.Type==HomeBook.Upgraded));
        Assert.All(end.History.Where(h=>h.Type==HomeBook.Joined || h.Type==HomeBook.Upgraded),e=>Assert.Empty(e.RestrictedTo!));
    }

    [Fact]
    public void Home_book_omits_singles_before_joining_and_before_an_upgrade_even_on_the_same_day()
    {
        var (w,s,games)=HomeCalendar(1501,CircuitStarts.Brazil);
        s.AdvanceTo(games[0].Date.AddDays(-4));
        var a=games[0].Id;
        var b=games[1].Id;
        var c=games[2].Id;
        s.BookPersonalTrip(a,PersonalTravel.HomeTicket);
        Assert.Null(s.PreviewHomeBook(a));
        var member=s.BuyHomeBook(s.PreviewHomeBook(b)!);
        Assert.DoesNotContain(member.Membership.Places,p=>p.Game==a);
        var prior=s.PreviewHomeBook(c)!;
        s.BookPersonalTrip(b,PersonalTravel.HomeTicket);
        Assert.Throws<InvalidOperationException>(()=>s.BuyHomeBook(prior));
        var full=s.BuyHomeBook(s.PreviewHomeBook(c)!);
        Assert.Equal(games.Length-2,full.Pass!.Places.Length);
        Assert.DoesNotContain(full.Pass.Places,p=>p.Game==a || p.Game==b);
        s.BookPersonalTrip(c,PersonalTravel.HomeTicket);
        var after=CoastsLoad(w);
        var ticket=after.Career!.Trips;
        Assert.Null(ticket[0].ClubCard);
        Assert.Equal(member.Evidence(false).Id,ticket[1].ClubCard);
        Assert.Equal(full.Evidence(true).Id,ticket[2].ClubCard);
        Assert.True(ticket[0].Cost>ticket[1].Cost && ticket[1].Cost>ticket[2].Cost && ticket[2].Cost==0);
        Assert.Equal(ticket[0].Cost,CampaignSimulator.ForLivePilot(after).PersonalTripOffers(a).Single().Cost);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path,compress:false);
            var baseline=File.ReadAllText(path);
            JsonNode Card(JsonNode j)=>j["PersonalCareer"]!["HomeBooks"]![0]!;
            JsonNode Trip(JsonNode j)=>j["PersonalCareer"]!["Trips"]![2]!;
            foreach(Action<JsonNode> edit in new Action<JsonNode>[] {
                j=>j["FormatVersion"]=149,
                j=>j["PersonalCareer"]!.AsObject().Remove("HomeBooks"),
                j=>Card(j)["Pass"]!["Cost"]=0,
                j=>Card(j)["Pass"]!["Places"]!.AsArray().RemoveAt(0),
                j=>Card(j)["Pass"]!["On"]="2026-07-01",
                j=>Trip(j)["ClubCard"]=null,
                j=>Trip(j)["Hours"]=1,
                j=>Trip(j)["TransactionId"]=member.Membership.Payment,
                j=>Card(j)["Membership"]!["Payment"]=full.Pass.Payment})
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(153,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}