using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GuestAdmissionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Platform_exchange_contested_private_and_group_orders_do_not_change_capacity_or_price(bool cancel)
    {
        var (w,sim,a,b,f,_)=Start();
        Pay(w,sim,a,f);
        Pay(w,sim,b,f);
        sim.BookPersonalTrip(f.Id,PersonalTravel.AwayRail);
        var before=sim.GuestTickets(f.Id,b)!;
        Assert.Equal(0,before.Remaining);
        var debits=w.Transactions.Count;
        var individual=sim.GuestPlatform(f.Id)!.Offer!;
        Assert.Null(sim.GuestPlatform(f.Id,b));
        sim.SetPersonalMode(false);
        var group=sim.GuestPlatform(f.Id,b)!.Offer!;
        Assert.Null(sim.GuestPlatform(f.Id,a));
        Assert.Throws<InvalidOperationException>(()=>sim.ExchangeGuestPlace(individual));
        sim.ExchangeGuestPlace(group);
        Assert.Throws<InvalidOperationException>(()=>sim.ExchangeGuestPlace(group));
        Assert.Equal(1,sim.GuestPlatform(f.Id,b)!.Held);
        Assert.Equal(before,sim.GuestTickets(f.Id,b));
        sim.SetPersonalMode(true);
        Assert.Null(sim.GuestPlatform(f.Id)!.Offer);
        Assert.Throws<InvalidOperationException>(()=>sim.ExchangeGuestPlace(individual));
        sim.SetPersonalMode(false);
        Assert.Equal(debits,w.Transactions.Count);
        if(cancel) sim.CancelAwayTravel(b,f.Id);
        else
        {
            var back=sim.GuestPlatform(f.Id,b)!.Offer!;
            Assert.True(back.Release);
            sim.ExchangeGuestPlace(back);
            Assert.Equal(before,sim.GuestTickets(f.Id,b));
            Assert.Equal(debits,w.Transactions.Count);
            Assert.Throws<InvalidOperationException>(()=>sim.ExchangeGuestPlace(back));
        }
        Assert.Null(sim.GuestPlatform(f.Id,b)!.Offer);
        var restored=Reload(w);
        var live=CampaignSimulator.ForLivePilot(restored);
        live.SetPersonalMode(true);
        var again=live.GuestPlatform(f.Id)!.Offer!;
        var place=live.ExchangeGuestPlace(again);
        Assert.Equal(1,place.Number);
        Assert.Equal(w.Transactions.Count,restored.Transactions.Count);
        live.AdvanceTo(f.Date);
        var end=Reload(restored);
        var result=CampaignSimulator.ForLivePilot(end).GuestPlatform(f.Id)!;
        Assert.Null(result.Offer);
        Assert.True(result.Entered);
        Assert.Equal(1,result.Held);
        var stamps=end.PassportStamps.Where(s=>s.FixtureId==f.Id).ToArray();
        Assert.Equal(cancel ? 4 : 6,stamps.Length);
        Assert.Equal(stamps.Length,stamps.Select(s=>s.CharacterId).Distinct().Count());
        Assert.Equal(2,end.History.Count(e=>e.Type==StepFreePlace.Assigned));
        Assert.Single(end.History,h=>h.Type==StepFreePlace.Assigned && h.RestrictedTo!.Count==0);
    }

    [Fact]
    public void Platform_refund_releases_personal_position_and_another_group_can_use_it_on_the_same_day()
    {
        var (w,sim,a,_,f,_)=Start();
        Pay(w,sim,a,f);
        sim.BookPersonalTrip(f.Id,PersonalTravel.AwayRail);
        var offer=sim.GuestPlatform(f.Id)!.Offer!;
        sim.AdvanceTo(w.CurrentDate.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>sim.ExchangeGuestPlace(offer));
        sim.ExchangeGuestPlace(sim.GuestPlatform(f.Id)!.Offer!);
        sim.ReturnPersonalTicket(f.Id,sim.PreviewTicketReturn(f.Id)!);
        Assert.True(sim.GuestPlatform(f.Id)!.Returned);
        Assert.Null(sim.GuestPlatform(f.Id)!.Offer);
        sim.SetPersonalMode(false);
        sim.ExchangeGuestPlace(sim.GuestPlatform(f.Id,a)!.Offer!);
        var saved=Reload(w);
        var live=CampaignSimulator.ForLivePilot(saved);
        live.AdvanceTo(f.Date);
        Assert.True(live.GuestPlatform(f.Id,a)!.Entered);
        Assert.Null(live.GuestPlatform(f.Id,a)!.Offer);
        live.AdvanceTo(f.Date.AddYears(5));
        var end=Reload(saved);
        Assert.Single(end.Transactions,t=>t.Category==PersonalRefund.Category);
        Assert.DoesNotContain(end.PassportStamps,s=>s.CharacterId==end.Career!.CharacterId && s.FixtureId==f.Id);
        Assert.Equal(1,end.GuestSectors[f.Id].Orders.Count(o=>o.Platform!=null && o.ReturnedOn==null));
    }

    [Fact]
    public void Platform_one_rail_cannot_be_forged_or_used_before_payment()
    {
        var (w,sim,a,b,f,_)=Start();
        Pay(w,sim,a,f);
        Pay(w,sim,b,f);
        sim.SetPersonalMode(false);
        sim.ExchangeGuestPlace(sim.GuestPlatform(f.Id,b)!.Offer!);
        sim.ExchangeGuestPlace(sim.GuestPlatform(f.Id,b)!.Offer!);
        w.SelectOrganization(a);
        sim.ExchangeGuestPlace(sim.GuestPlatform(f.Id,a)!.Offer!);
        Reload(w);
        JsonNode Seat(JsonNode j)=>j["GuestSectors"]![0]!["Orders"]![1]!["Platform"]!;
        JsonNode Note(JsonNode j)=>j["History"]!.AsArray().First(h=>h!["Type"]!.GetValue<string>()==StepFreePlace.Assigned)!;
        foreach(Action<JsonNode> edit in new Action<JsonNode>[]{
            j=>j["FormatVersion"]=157,
            j=>Seat(j)["Number"]=2,
            j=>Seat(j)["Released"]=null,
            j=>Seat(j)["On"]="2026-07-01",
            j=>Note(j)["RestrictedTo"]=null,
            j=>Note(j)["RelatedEntityIds"]![2]=Guid.Empty,
            j=>{var first=Note(j);var history=j["History"]!.AsArray();history.Remove(first);history.Insert(0,first);},
            j=>{var history=j["History"]!.AsArray();var give=history.Single(h=>h!["Type"]!.GetValue<string>()==StepFreePlace.Surrendered)!;
                history.Remove(give);history.Add(give);}})
            Assert.Throws<InvalidDataException>(()=>Reload(w,edit,158));
    }

    [Fact]
    public void Platform_brazil_two_buyers_and_one_step_free_entrance()
    {
        var g=EditorialRegister.Group(1505);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Brazil,99,g);
        var team=w.Organizations[g];
        var f=w.Fixtures.Where(t=>t.AwayClubId==team.ClubId).OrderBy(t=>t.Date).First();
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(f.Date.AddDays(-6));
        sim.ConfirmMatchdayPlan(g,f.Id,MatchdayPlanCatalog.AwayCharter);
        sim.BeginPersonalCareer(team.Members.Keys.OrderBy(id=>id.Value).ElementAt(2));
        // The Sunday express needs eight hours. A seat conversion cannot
        // bypass family commitments or issue another travel ticket.
        Assert.Equal(6,sim.PersonalFreeHours(f.Date));
        Assert.All(sim.PersonalTripOffers(f.Id),o=>Assert.NotNull(o.UnavailableReason));
        Assert.Null(sim.GuestPlatform(f.Id)!.Offer);
        sim.SetPersonalMode(false);
        sim.ExchangeGuestPlace(sim.GuestPlatform(f.Id,g)!.Offer!);
        sim.AdvanceTo(f.Date);
        Assert.True(sim.GuestPlatform(f.Id,g)!.Entered);
        var all=Reload(w).PassportStamps.Where(s=>s.FixtureId==f.Id).ToArray();
        Assert.Equal(6,all.Count(s=>s.Venue==MatchdayVenue.Away));
        Assert.Equal(4,all.Count(s=>s.Venue==MatchdayVenue.Home));
    }

    [Fact]
    public void Platform_derby_personal_and_group_share_one_platform_in_Porto_Alegre()
    {
        var g=EditorialRegister.Group(1502);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Brazil,99,g);
        var left=w.Organizations[g];
        var right=w.Organizations[EditorialRegister.Group(1503)];
        var f=w.Fixtures.Single(t=>t.HomeClubId==left.ClubId && t.AwayClubId==right.ClubId ||
            t.HomeClubId==right.ClubId && t.AwayClubId==left.ClubId);
        var team=f.AwayClubId==left.ClubId ? left : right;
        w.SelectOrganization(team.Id);
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(f.Date.AddDays(-6));
        sim.ConfirmMatchdayPlan(team.Id,f.Id,LeagueCalendar.LocalBus);
        sim.BeginPersonalCareer(team.Members.Keys.OrderBy(id=>id.Value).ElementAt(2));
        sim.BookPersonalTrip(f.Id,PersonalTravel.AwayBus);
        Assert.Equal(1,sim.GuestPlatform(f.Id)!.Capacity);
        if(Environment.GetEnvironmentVariable("TERRACE_QA_PLATFORM_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,"paid.json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(w,path,compress:false);
        }
        sim.ExchangeGuestPlace(sim.GuestPlatform(f.Id)!.Offer!);
        var saved=Reload(w);
        var live=CampaignSimulator.ForLivePilot(saved);
        live.AdvanceTo(f.Date);
        Assert.True(live.GuestPlatform(f.Id)!.Entered);
        var stamps=Reload(saved).PassportStamps.Where(s=>s.FixtureId==f.Id).ToArray();
        Assert.Single(stamps,s=>s.PersonalTripId!=null);
        Assert.Equal(4,stamps.Count(s=>s.Venue==MatchdayVenue.Away));
        Assert.Equal(3,stamps.Count(s=>s.OrganizationId==team.Id));
        Assert.Equal(5,stamps.Count(s=>s.Venue==MatchdayVenue.Home));
        Assert.Equal(stamps.Length,stamps.Select(s=>s.CharacterId).Distinct().Count());
        Console.WriteLine($"PLATFORM DERBY {f.Date} paid={w.GuestSectors[f.Id].Orders.Count} entrants={stamps.Length}");
    }
}
