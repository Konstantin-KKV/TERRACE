using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World,CampaignSimulator Play,Fixture Match,OrganizationId Owner) PriceStart(int lead=8,bool earlier=false)
    {
        var (w,s,games)=HomeCalendar(1505,CircuitStarts.Brazil);
        var g=EditorialRegister.Group(1505);
        var first=games[0];
        var f=earlier ? games[1] : first;
        s.SetPersonalMode(false);
        if(earlier)
        {
            s.ConfirmMatchdayPlan(g,first.Id,MatchdayPlanCatalog.HomeBanner);
            s.AdvanceTo(first.Date);
        }
        s.AdvanceTo(f.Date.AddDays(-lead));
        Assert.Null(s.HomePriceBallot(g,f.Id,2));
        s.ConfirmMatchdayPlan(g,f.Id,MatchdayPlanCatalog.HomeBanner);
        return (w,s,f,g);
    }

    [Theory]
    [InlineData(2,8,false,PricingAnswer.Granted)]
    [InlineData(2,3,false,PricingAnswer.PrintDeadline)]
    [InlineData(6,8,false,PricingAnswer.EvidenceRequired)]
    [InlineData(6,8,true,PricingAnswer.Granted)]
    [InlineData(6,7,true,PricingAnswer.PrintDeadline)]
    public void Home_price_uses_a_real_supporter_mandate_a_separate_club_decision_and_existing_ticket_terms(
        int reduction,int lead,bool earlier,PricingAnswer expected)
    {
        var (w,s,f,g)=PriceStart(lead,earlier);
        var actor=w.Career!.CharacterId;
        var order=s.MatchdayPlanFor(g,f.Id)!;
        var ask=s.HomePriceBallot(g,f.Id,reduction)!;
        Assert.NotNull(ask);
        Assert.Equal(earlier,ask.Reference!=null);
        Assert.Null(s.HomePriceBallot(g,f.Id,4));
        Assert.Throws<InvalidOperationException>(()=>s.SubmitHomePrice(ask with {Proposed=0}));
        if(reduction==2 && lead==8 && Environment.GetEnvironmentVariable("TERRACE_QA_HOMEPRICE_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,"paid.json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(w,path,compress:false);
        }
        var charges=w.Transactions.Count;
        var vote=s.SubmitHomePrice(ask);
        Console.WriteLine($"PRICE {w.CurrentDate:yyyy-MM-dd} ask={reduction} home={f.Date:yyyy-MM-dd} earlier={earlier} paid={order.Cost} votes={vote.Yes}/{vote.Required}");
        Assert.True(vote.Mandate);
        Assert.DoesNotContain(vote.Ballot,b=>b.Person==actor && b.Supports);
        Assert.Equal(charges,w.Transactions.Count);
        Assert.Throws<InvalidOperationException>(()=>s.SubmitHomePrice(ask));
        s.SetPersonalMode(true);
        Assert.Equal(ask.Standard,s.PersonalTripOffers(f.Id).Single().Cost);
        var copy=CoastsLoad(w);
        var sim=CampaignSimulator.ForLivePilot(copy);
        Assert.Single(copy.OpenHomeAppeals);
        sim.AdvanceTo(vote.Due);
        Assert.Empty(copy.OpenHomeAppeals);
        Assert.Equal(expected,copy.PriceOrder(f.Id)!.AdmissionVote!.Reply);
        var charge=expected==PricingAnswer.Granted ? ask.Proposed : ask.Standard;
        var before=copy.PersonalBalance(actor);
        Assert.Equal(charge,sim.PersonalTripOffers(f.Id).Single().Cost);
        sim.BookPersonalTrip(f.Id,PersonalTravel.HomeTicket);
        Assert.Equal(before-charge,copy.PersonalBalance(actor));
        var after=CoastsLoad(copy);
        sim=CampaignSimulator.ForLivePilot(after);
        sim.AdvanceTo(earlier && expected==PricingAnswer.Granted ? f.Date.AddYears(5) : f.Date);
        var end=CoastsLoad(after);
        Assert.Single(end.PassportStamps,p=>p.CharacterId==actor && p.FixtureId==f.Id);
        Assert.Single(end.Transactions,t=>t.Id==end.Career!.Trips.Single().TransactionId && t.Amount==-charge);
        Assert.Single(end.History,h=>h.Type==HomeAppeal.LetterKind && h.RestrictedTo!.Single()==g);
        Assert.Single(end.Transactions,t=>t.Id==order.TransactionId && t.Amount==-order.Cost);
    }

    [Theory]
    [InlineData(0,true)]
    [InlineData(1,true)]
    [InlineData(1,false)]
    [InlineData(2,false)]
    public void Home_price_changes_new_sales_only_and_never_credits_a_pass(int level,bool booked)
    {
        var (w,s,f,g)=PriceStart();
        s.SetPersonalMode(true);
        Assert.Null(s.HomePriceBallot(g,f.Id,2));
        for(int i=0;i<level;i++) s.BuyHomeBook(s.PreviewHomeBook(f.Id)!);
        if(booked) s.BookPersonalTrip(f.Id,PersonalTravel.HomeTicket);
        s.SetPersonalMode(false);
        var vote=s.SubmitHomePrice(s.HomePriceBallot(g,f.Id,2)!);
        s.AdvanceTo(vote.Due);
        s.SetPersonalMode(true);
        var expected=level==2 ? 0m : level==0 ? 20.46m : booked ? 18.6m : 16.74m;
        Assert.Equal(expected,s.PersonalTripOffers(f.Id).Single().Cost);
        if(!booked) s.BookPersonalTrip(f.Id,PersonalTravel.HomeTicket);
        var reload=CoastsLoad(w);
        Assert.Equal(expected,reload.Career!.Trips.Single().Cost);
        Assert.DoesNotContain(reload.Transactions,t=>t.Category==PersonalRefund.Category);
        Assert.Single(reload.Transactions,t=>t.Id==reload.Career.Trips.Single().TransactionId);
    }

    [Theory]
    [InlineData(GovernanceKind.Democratic)]
    [InlineData(GovernanceKind.CollectiveCouncil)]
    [InlineData(GovernanceKind.SingleLeader)]
    public void Home_price_opposition_stops_the_request_under_each_constitution(GovernanceKind kind)
    {
        var (w,s,f,g)=PriceStart();
        var group=w.Organizations[g];
        w.Organizations[g]=group with {Governance=kind};
        foreach(var id in group.Members.Keys)
        {
            w.CharacterBeliefs.RemoveAll(b=>b.CharacterId==id && b.Dimension==BeliefDimension.InstitutionalTrust);
            w.CharacterBeliefs.Add(new CharacterBelief(id,BeliefDimension.InstitutionalTrust,-50,true));
        }
        var old=s.HomePriceBallot(g,f.Id,2)!;
        s.AdvanceTo(w.CurrentDate.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>s.SubmitHomePrice(old));
        var vote=s.SubmitHomePrice(s.HomePriceBallot(g,f.Id,2)!);
        Assert.False(vote.Mandate);
        Assert.Empty(w.OpenHomeAppeals);
        var after=CoastsLoad(w);
        var sim=CampaignSimulator.ForLivePilot(after);
        sim.AdvanceTo(vote.Due);
        Assert.Null(sim.HomePriceBallot(g,f.Id,6));
        Assert.Null(after.PriceOrder(f.Id)!.AdmissionVote!.Reply);
        Assert.DoesNotContain(after.History,h=>h.Type==HomeAppeal.LetterKind);
        sim.SetPersonalMode(true);
        Assert.Equal(old.Standard,sim.PersonalTripOffers(f.Id).Single().Cost);
    }

    [Fact]
    public void Home_price_ballot_and_proof_cannot_be_substituted()
    {
        var (w,s,f,g)=PriceStart();
        var vote=s.SubmitHomePrice(s.HomePriceBallot(g,f.Id,2)!);
        s.AdvanceTo(vote.Due);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path,compress:false);
            var baseline=File.ReadAllText(path);
            JsonNode Motion(JsonNode j)=>j["MatchdayPlans"]!.AsArray().Single(t=>t!["AdmissionVote"]!=null)!["AdmissionVote"]!;
            foreach(Action<JsonNode> edit in new Action<JsonNode>[]{
                j=>j["FormatVersion"]=154,
                j=>Motion(j)["Reply"]=1,
                j=>Motion(j)["Reduction"]=6,
                j=>Motion(j)["Filed"]="2026-07-12",
                j=>Motion(j)["Required"]=1,
                j=>Motion(j)["Ballot"]!.AsArray().RemoveAt(0),
                j=>Motion(j)["Previous"]=new JsonObject {["Value"]=Guid.Empty}})
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(155,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
