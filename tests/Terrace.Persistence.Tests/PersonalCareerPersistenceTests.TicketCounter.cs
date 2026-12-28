using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, Fixture Game, OrganizationId Owner) TicketRefusal(bool drive,bool late=false)
    {
        var (w,sim,game,owner)=PriceStart(14);
        if(drive) sim.ScheduleCommunityEvent(owner,CommunityEventKind.Charity,CommunityEventScale.Local,
            game.Date.AddDays(-10),null);
        sim.AdvanceTo(game.Date.AddDays(-8));
        Assert.Null(sim.TicketCounter(owner,game.Id,CounterRequest.Card));
        var vote=sim.SubmitHomePrice(sim.HomePriceBallot(owner,game.Id,6)!);
        Assert.True(vote.Mandate);
        Assert.Null(sim.TicketCounter(owner,game.Id,CounterRequest.Card));
        sim.AdvanceTo(late ? game.Date.AddDays(-3) : vote.Due);
        Assert.Equal(PricingAnswer.EvidenceRequired,w.PriceOrder(game.Id)!.AdmissionVote!.Reply);
        return (CoastsLoad(w),game,owner);
    }

    [Theory]
    [InlineData(true,false,CounterRequest.Community,CounterReply.Accepted,0,18.60)]
    [InlineData(true,false,CounterRequest.Community,CounterReply.Accepted,1,16.74)]
    [InlineData(false,false,CounterRequest.Community,CounterReply.NoWitness,0,20.46)]
    [InlineData(false,false,CounterRequest.Card,CounterReply.Accepted,0,20.46)]
    [InlineData(false,false,CounterRequest.Card,CounterReply.Accepted,1,14.88)]
    [InlineData(false,false,CounterRequest.Card,CounterReply.Accepted,2,0)]
    [InlineData(true,true,CounterRequest.Card,CounterReply.PrintClosed,1,18.60)]
    public void Ticket_meeting_cannot_rewrite_the_ballot_or_reprice_existing_tickets(
        bool drive,bool late,CounterRequest ask,CounterReply answer,int card,double cost)
    {
        var (w,game,owner)=TicketRefusal(drive,late);
        var sim=CampaignSimulator.ForLivePilot(w);
        var plan=w.PriceOrder(game.Id)!;
        var old=plan.AdmissionVote!;
        var person=w.Career!.CharacterId;
        var offer=sim.TicketCounter(owner,game.Id,ask)!;
        Assert.NotNull(offer);
        Assert.NotEqual(person,offer.Delegate);
        Assert.Contains(old.Ballot,b=>b.Person==offer.Delegate && b.Supports);
        Assert.Throws<InvalidOperationException>(()=>sim.MeetTicketOffice(owner,game.Id,offer with {Order=Guid.Empty}));
        Assert.Throws<InvalidOperationException>(()=>sim.MeetTicketOffice(owner,game.Id,offer with {Delegate=person}));
        if(Environment.GetEnvironmentVariable("TERRACE_QA_TICKET_OFFICE_OUT") is {Length:>0} folder &&
            (card==0 && ask==CounterRequest.Community || late))
        {
            string path=Path.Combine(folder,(late ? "late" : drive ? "served" : "missing")+".json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(w,path,compress:false);
        }
        var copy=CoastsLoad(w);
        var early=CampaignSimulator.ForLivePilot(copy);
        early.SetPersonalMode(true);
        Assert.Null(early.TicketCounter(owner,game.Id,ask));
        early.BookPersonalTrip(game.Id,PersonalTravel.HomeTicket);
        early.SetPersonalMode(false);
        early.MeetTicketOffice(owner,game.Id,offer);
        early.AdvanceTo(offer.Effective());
        Assert.Equal(20.46m,Assert.Single(CoastsLoad(copy).Career!.Trips).Cost);
        int debits=w.Transactions.Count;
        var response=sim.MeetTicketOffice(owner,game.Id,offer);
        Assert.Equal(answer,response.Result);
        Assert.Equal(debits,w.Transactions.Count);
        Assert.Throws<InvalidOperationException>(()=>sim.MeetTicketOffice(owner,game.Id,offer));
        Assert.Null(sim.TicketCounter(owner,game.Id,CounterRequest.Card));
        var next=CoastsLoad(w);
        Assert.Equal(response,next.PriceOrder(game.Id)!.AdmissionVote!.Meeting);
        Assert.Equal(old.Evidence(plan,game,true).Id,Assert.Single(next.History,h=>h.Type==HomeAppeal.LetterKind).Id);
        Assert.Equal(owner,Assert.Single(Assert.Single(next.History,h=>h.Type==TicketMeeting.Kind).RestrictedTo!));
        var run=CampaignSimulator.ForLivePilot(next);
        run.SetPersonalMode(true);
        Assert.Equal(20.46m,run.PersonalTripOffers(game.Id).Single().Cost);
        run.AdvanceTo(response.Effective());
        for(int i=0;i<card;i++) run.BuyHomeBook(run.PreviewHomeBook(game.Id)!);
        var ticket=run.PersonalTripOffers(game.Id).Single();
        Assert.Equal((decimal)cost,ticket.Cost);
        run.BookPersonalTrip(game.Id,PersonalTravel.HomeTicket);
        var bought=CoastsLoad(next);
        CampaignSimulator.ForLivePilot(bought).AdvanceTo(card==1 && drive && !late ? game.Date.AddYears(5) : game.Date);
        var played=CoastsLoad(bought);
        Assert.Single(played.PassportStamps,p=>p.CharacterId==person && p.FixtureId==game.Id);
        Assert.Equal((decimal)cost,Assert.Single(played.Career!.Trips).Cost);
        Console.WriteLine($"COUNTER {response.On} {ask} {answer} drive={drive} card={card} {ticket.Cost}");
    }

    [Fact]
    public void Ticket_meeting_rejects_stale_terms_changed_evidence_and_orphan_minutes()
    {
        var (w,f,g)=TicketRefusal(true);
        var sim=CampaignSimulator.ForLivePilot(w);
        var quote=sim.TicketCounter(g,f.Id,CounterRequest.Community)!;
        sim.AdvanceTo(w.CurrentDate.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>sim.MeetTicketOffice(g,f.Id,quote));
        var visit=sim.MeetTicketOffice(g,f.Id,sim.TicketCounter(g,f.Id,CounterRequest.Community)!);
        Assert.NotNull(visit.Drive);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path,compress:false);
            var baseline=File.ReadAllText(path);
            JsonNode Vote(JsonNode j)=>j["MatchdayPlans"]!.AsArray().Single(t=>t!["AdmissionVote"]!=null)!["AdmissionVote"]!;
            foreach(Action<JsonNode> edit in new Action<JsonNode>[]{
                j=>j["FormatVersion"]=260,
                j=>Vote(j)["Meeting"]!["Drive"]=null,
                j=>Vote(j)["Meeting"]!["Result"]=1,
                j=>Vote(j)["Meeting"]!["Delegate"]!["Value"]=w.Career!.CharacterId.Value,
                j=>Vote(j)["Meeting"]=null,
                j=>j["History"]!.AsArray().RemoveAt(j["History"]!.AsArray().Count-1)})
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(261,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
