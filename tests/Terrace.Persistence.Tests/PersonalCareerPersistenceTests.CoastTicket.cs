using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, Fixture Game) PassageStart(CoastStart kind,
        CareerOpening opening=CareerOpening.Regular,int late=0)
    {
        var world=CivicPilot.Create(15,coast:kind);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var visit=sim.ArrangeInternationalProgram(owner,InternationalProgramKind.VisitAbroad);
        var game=world.Fixtures.Single(f=>f.Id==visit.FixtureId);
        if(late>0) sim.AdvanceTo(game.Date.AddDays(-late));
        sim.BeginPersonalCareer(world.Characters.Values.Single(c=>c.Name=="Aida Karimova").Id,opening);
        return (CivicSave(world),game);
    }

    [Theory]
    [InlineData(CoastStart.Application,62,93,2,5)]
    [InlineData(CoastStart.Partnership,56,87,1,1)]
    public void CoastTicket_only_purchase_consumes_the_quoted_fare_and_today_hours(CoastStart kind,
        int rail,int express,int work,int lead)
    {
        var (w,game)=PassageStart(kind);
        var sim=CampaignSimulator.ForLivePilot(w);
        var home=w.Fixtures.Single(f=>f.Date==new DateOnly(2026,7,10) && f.HomeClubId==game.AwayClubId);
        var away=w.Fixtures.Single(f=>f.Date==new DateOnly(2026,7,24) && f.AwayClubId==game.AwayClubId);
        var who=w.Career!.CharacterId;
        var owner=w.SelectedOrganizationId!.Value;
        var cash=w.Organizations[owner].Cash;
        var today=sim.PersonalFreeHours(w.CurrentDate);
        var matchday=sim.PersonalFreeHours(game.Date);
        var before=(w.IdentifierSequence,w.History.Count,w.Transactions.Count);
        var nearby=Assert.Single(sim.PersonalTripOffers(home.Id));
        Assert.Null(nearby.Passage);
        Assert.Equal(22,nearby.Cost);
        Assert.Equal(3,nearby.Hours);
        var normal=sim.PersonalTripOffers(away.Id).Single(o=>o.Travel==PersonalTravel.AwayExpress);
        Assert.Equal(75,normal.Cost);
        Assert.Null(normal.Passage);
        var fares=sim.PersonalTripOffers(game.Id);
        Assert.Equal(rail,fares.Single(o=>o.Travel==PersonalTravel.AwayRail).Cost);
        var ticket=fares.Single(o=>o.Travel==PersonalTravel.AwayExpress);
        Assert.Null(ticket.UnavailableReason);
        Assert.Equal(express,ticket.Cost);
        Assert.Equal(work,ticket.Passage!.BookingHours);
        Assert.Equal(game.Date.AddDays(-lead),ticket.Passage.Deadline);
        Assert.Equal((w.IdentifierSequence,w.History.Count,w.Transactions.Count),before);
        Assert.Empty(w.Career.Trips);
        SavePriorities(w,kind.ToString());
        sim.BookPersonalTrip(game.Id,ticket.Travel);
        Assert.Throws<InvalidOperationException>(()=>sim.BookPersonalTrip(game.Id,ticket.Travel));
        var paid=CivicSave(w);
        Assert.Equal(100-express,paid.PersonalBalance(who));
        Assert.Equal(cash,paid.Organizations[owner].Cash);
        Assert.Equal(before.Item3+1,paid.Transactions.Count);
        var trip=Assert.Single(paid.Career!.Trips);
        Assert.Equal(ticket.Passage,trip.Passage);
        var run=CampaignSimulator.ForLivePilot(paid);
        Assert.Equal(today-work,run.PersonalFreeHours(paid.CurrentDate));
        Assert.Equal(matchday-ticket.Hours,run.PersonalFreeHours(game.Date));
        var proof=Assert.Single(paid.History,e=>e.Type==CoastTicket.Receipt);
        Assert.Empty(proof.RestrictedTo!);
        Assert.DoesNotContain(run.VisibleHistory(owner),e=>e.Id==proof.Id);
        run.AdvanceTo(game.Date);
        var end=CivicSave(paid);
        var settled=Assert.Single(end.Career!.Trips);
        Assert.Equal(PersonalTripResult.Attended,settled.Result);
        Assert.Equal(express,settled.Cost);
        Assert.Empty(end.InternationalPrograms.Single().Outcome!.Participants);
        Assert.Single(end.History,h=>h.Type==CoastTicket.Receipt);
        Console.WriteLine($"PASSAGE {kind} {game.Date:yyyy-MM-dd} paid={ticket.Cost} today={today}-{work} match={matchday}-{ticket.Hours} result={settled.Result}");
    }

    [Fact]
    public void CoastTicket_a_small_budget_can_still_attend_at_home_but_cannot_buy_a_crossing()
    {
        var (w,game)=PassageStart(CoastStart.Application,CareerOpening.Trainee);
        var sim=CampaignSimulator.ForLivePilot(w);
        var home=w.Fixtures.Single(f=>f.Date==new DateOnly(2026,7,10) && f.HomeClubId==game.AwayClubId);
        var before=(w.History.Count,w.IdentifierSequence,Charges:w.Transactions.Count);
        var offers=sim.PersonalTripOffers(game.Id);
        Assert.Equal(2,offers.Count);
        Assert.All(offers,t=>Assert.NotNull(t.UnavailableReason));
        Assert.Contains("funds",offers.Single(t=>t.Travel==PersonalTravel.AwayExpress).UnavailableReason);
        SavePriorities(w,"trainee");
        Assert.Throws<InvalidOperationException>(()=>sim.BookPersonalTrip(game.Id,PersonalTravel.AwayExpress));
        Assert.Equal(before,(w.History.Count,w.IdentifierSequence,w.Transactions.Count));
        Assert.Empty(w.Career!.Trips);
        sim.BookPersonalTrip(home.Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(game.Date);
        var end=CivicSave(w);
        Assert.Equal(PersonalTripResult.AttendedWithGroup,Assert.Single(end.Career!.Trips).Result);
        Assert.Contains(end.MatchdayPlans,p=>p.FixtureId==home.Id && p.Outcome!.Attendees.Contains(w.Career.CharacterId));
        Assert.DoesNotContain(end.History,h=>h.Type==CoastTicket.Receipt);
    }

    [Fact]
    public void CoastTicket_study_and_volunteering_compete_for_filing_time()
    {
        foreach(var rules in new[]{CoastStart.Application,CoastStart.Partnership})
        {
            var (w,game)=PassageStart(rules);
            var sim=CampaignSimulator.ForLivePilot(w);
            sim.DoPersonalActivity(PersonalActionKind.Study);
            sim.DoPersonalActivity(PersonalActionKind.Volunteer);
            Assert.Equal(1,sim.PersonalFreeHours(w.CurrentDate));
            var rail=sim.PersonalTripOffers(game.Id).Single(o=>o.Travel==PersonalTravel.AwayRail);
            if(rules==CoastStart.Application)
            {
                Assert.Equal(CoastTicket.Busy,rail.UnavailableReason);
                Assert.Throws<InvalidOperationException>(()=>sim.BookPersonalTrip(game.Id,rail.Travel));
                Assert.Equal(88,w.PersonalBalance(w.Career!.CharacterId));
                SavePriorities(w,"busy");
                sim.AdvanceTo(w.CurrentDate.AddDays(1));
            }
            else Assert.Null(rail.UnavailableReason);
            int today=sim.PersonalFreeHours(w.CurrentDate);
            sim.BookPersonalTrip(game.Id,rail.Travel);
            Assert.Equal(today-rail.Passage!.BookingHours,sim.PersonalFreeHours(w.CurrentDate));
            Assert.Equal(88-rail.Cost,w.PersonalBalance(w.Career!.CharacterId));
            var paid=CivicSave(w);
            CampaignSimulator.ForLivePilot(paid).AdvanceTo(game.Date);
            Assert.Equal(PersonalTripResult.Attended,CivicSave(paid).Career!.Trips.Single().Result);
        }
    }

    [Fact]
    public void CoastTicket_a_return_releases_matchday_hours_but_cannot_undo_the_filing()
    {
        var (w,game)=PassageStart(CoastStart.Application);
        var sim=CampaignSimulator.ForLivePilot(w);
        var who=w.Career!.CharacterId;
        int available=sim.PersonalFreeHours(game.Date);
        sim.BookPersonalTrip(game.Id,PersonalTravel.AwayExpress);
        var refund=Assert.IsType<TicketReturn>(sim.PreviewTicketReturn(game.Id));
        Assert.Equal(74.4m,refund.Refund);
        sim.ReturnPersonalTicket(game.Id,refund);
        var loaded=CivicSave(w);
        sim=CampaignSimulator.ForLivePilot(loaded);
        Assert.Equal(5,sim.PersonalFreeHours(loaded.CurrentDate));
        Assert.Equal(available,sim.PersonalFreeHours(game.Date));
        Assert.Equal(81.4m,loaded.PersonalBalance(who));
        Assert.Throws<InvalidOperationException>(()=>sim.ReturnPersonalTicket(game.Id,refund));
        Assert.Throws<InvalidOperationException>(()=>sim.BookPersonalTrip(game.Id,PersonalTravel.AwayRail));
        sim.AdvanceTo(game.Date);
        Assert.Equal(PersonalTripResult.Cancelled,CivicSave(loaded).Career!.Trips.Single().Result);
    }

    [Fact]
    public void CoastTicket_receipt_and_source_survive_five_reviews_and_reject_edits()
    {
        var (w,game)=PassageStart(CoastStart.Application);
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.BookPersonalTrip(game.Id,PersonalTravel.AwayExpress);
        var paper=w.Career!.Trips.Single().Passage;
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var raw=File.ReadAllText(path);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var data=JsonNode.Parse(raw)!;
                var trip=data["PersonalCareer"]!["Trips"]![0]!;
                change(data,trip);
                File.WriteAllText(path,data.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            Reject((d,_)=>d["FormatVersion"]=275);
            Reject((_,t)=>t["Passage"]=null);
            Reject((_,t)=>t["Passage"]!["BookingHours"]=1);
            Reject((_,t)=>t["Passage"]!["Permit"]=false);
            Reject((_,t)=>t["Passage"]!["Supplement"]=0);
            Reject((_,t)=>t["Passage"]!["Deadline"]="2026-07-14");
            Reject((_,t)=>t["Passage"]!["Bulletin"]!["Value"]=Guid.Empty);
            Reject((_,t)=>t["Hours"]=3);
        });
        sim.AdvanceTo(w.CurrentDate.AddYears(5));
        var after=CivicSave(w);
        Assert.Equal(paper,after.Career!.Trips.Single().Passage);
        Assert.Single(after.History,h=>h.Type==CoastTicket.Receipt);
    }

    [Fact]
    public void CoastTicket_late_regular_service_and_clearance_block_only_the_correct_departures()
    {
        var (pair,game)=PassageStart(CoastStart.Partnership,late:1);
        var sim=CampaignSimulator.ForLivePilot(pair);
        var offer=sim.PersonalTripOffers(game.Id);
        Assert.Equal(CoastTicket.Late,offer.Single(o=>o.Travel==PersonalTravel.AwayRail).UnavailableReason);
        Assert.Null(offer.Single(o=>o.Travel==PersonalTravel.AwayExpress).UnavailableReason);
        SavePriorities(pair,"last");
        sim.BookPersonalTrip(game.Id,PersonalTravel.AwayExpress);
        sim.AdvanceTo(game.Date);
        Assert.Equal(PersonalTripResult.Attended,CivicSave(pair).Career!.Trips.Single().Result);
        foreach(int days in new[]{4,5})
        {
            var (w,match)=PassageStart(CoastStart.Application,late:days);
            var run=CampaignSimulator.ForLivePilot(w);
            var fares=run.PersonalTripOffers(match.Id);
            if(days==4)
            {
                Assert.All(fares,o=>Assert.Equal(CoastAgreement.TooLate,o.UnavailableReason));
                SavePriorities(w,"late");
                Assert.Throws<InvalidOperationException>(()=>run.BookPersonalTrip(match.Id,PersonalTravel.AwayExpress));
                Assert.Empty(CivicSave(w).Career!.Trips);
            }
            else
            {
                run.BookPersonalTrip(match.Id,PersonalTravel.AwayExpress);
                Assert.NotNull(CivicSave(w).Career!.Trips.Single().Passage);
            }
        }
    }
}
