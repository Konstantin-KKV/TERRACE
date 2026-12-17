using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class GuestAdmissionTests
{
    private static GuestMotion Motion(CampaignSimulator sim,OrganizationId g,Fixture f,int seats)
    {
        Assert.Null(sim.PreviewGuestMotion(g,f.Id,seats));
        sim.SetPersonalMode(false);
        var ask=sim.PreviewGuestMotion(g,f.Id,seats);
        Assert.NotNull(ask);
        return ask;
    }

    [Theory]
    [InlineData(1,GuestRuling.ExtraPlaces,1)]
    [InlineData(2,GuestRuling.NoReserve,0)]
    public void One_paid_group_can_request_a_place_or_risk_a_pair_but_cannot_assign_tickets(int number,GuestRuling result,int added)
    {
        var (w,s,a,b,f,_)=Start(first:8);
        var plan=Pay(w,s,a,f);
        Assert.Null(s.PreviewGuestMotion(b,f.Id,1));
        var request=Motion(s,a,f,number);
        Assert.Equal(3,request.Waiting);
        Assert.Null(s.PreviewGuestMotion(b,f.Id,1));
        Assert.Null(s.PreviewGuestMotion(a,f.Id,3));
        var cash=w.Organizations[a].Cash;
        Assert.Throws<InvalidOperationException>(()=>s.PutGuestMotion(request with {Fee=0}));
        var letter=s.PutGuestMotion(request);
        Assert.Equal(5,letter.Required);
        Assert.True(letter.Mandate);
        Assert.Null(letter.Answer);
        Assert.Equal(plan.TransactionId,letter.Order);
        Assert.Equal(cash-GuestPetition.Fee(number),w.Organizations[a].Cash);
        Assert.Throws<InvalidOperationException>(()=>s.PutGuestMotion(request));
        Assert.Equal(6,s.GuestTickets(f.Id)!.Capacity);
        var pending=Reload(w);
        Assert.Equal(f.Id,Assert.Single(pending.PendingGuestPetitions));
        var sim=CampaignSimulator.ForLivePilot(pending);
        sim.AdvanceTo(letter.Due);
        var answered=Reload(pending);
        Assert.Empty(answered.PendingGuestPetitions);
        var pool=answered.GuestSectors[f.Id];
        Assert.Equal(new GuestAnswer(letter.Due,result,added),pool.Petition!.Answer);
        Assert.Equal(6,pool.Capacity);
        var current=pool.Availability(letter.Due,a);
        Assert.Equal((6+added,5+added,1),(current.Capacity,current.Allocated,current.Protected));
        Assert.Equal(5,Assert.Single(pool.Orders).Guaranteed);
        Assert.Equal(6,pool.Availability(letter.Filed,a).Capacity);
        sim=CampaignSimulator.ForLivePilot(answered);
        Assert.Null(sim.PreviewGuestMotion(a,f.Id,1));
        sim.SetPersonalMode(true);
        var price=sim.PersonalTripOffers(f.Id).First(o=>o.Travel==PersonalTravel.AwayRail).Cost;
        var person=answered.Career!.CharacterId;
        var personal=answered.PersonalBalance(person);
        sim.BookPersonalTrip(f.Id,PersonalTravel.AwayRail);
        Assert.Equal(personal-price,answered.PersonalBalance(person));
        sim.AdvanceTo(f.Date);
        var end=Reload(answered);
        var stamps=end.PassportStamps.Where(p=>p.FixtureId==f.Id).ToArray();
        Assert.Equal(6+added,stamps.Length);
        Assert.Single(stamps,p=>p.CharacterId==person);
        Assert.Equal(5+added,stamps.Count(p=>p.OrganizationId==a));
        Assert.Single(end.Transactions,t=>t.Category==GuestPetition.Category);
        Assert.Single(end.History,h=>h.Type==GuestPetition.DecisionType);
        Console.WriteLine($"GUEST {number} {result} seats={stamps.Length} paid={price} group={plan.Cost} fee={request.Fee}");
        sim=CampaignSimulator.ForLivePilot(end);
        sim.AdvanceTo(f.Date.AddYears(5));
        var restored=Reload(end);
        Assert.Equal(stamps,restored.PassportStamps.Where(p=>p.FixtureId==f.Id).ToArray());
        Assert.Equal(pool.Petition.Answer,restored.GuestSectors[f.Id].Petition!.Answer);
    }

    [Theory]
    [InlineData(false,GuestRuling.ExtraPlaces,2)]
    [InlineData(true,GuestRuling.Withdrawn,0)]
    public void Two_orders_or_a_same_day_withdrawal_change_the_host_decision(bool cancel,GuestRuling reason,int count)
    {
        var (w,s,a,b,f,_)=Start();
        Pay(w,s,a,f);
        Pay(w,s,b,f);
        var letter=s.PutGuestMotion(Motion(s,b,f,2));
        if(cancel) s.CancelAwayTravel(b,f.Id);
        s.SetPersonalMode(true);
        s.BookPersonalTrip(f.Id,PersonalTravel.AwayRail);
        var copy=Reload(w);
        var sim=CampaignSimulator.ForLivePilot(copy);
        sim.AdvanceTo(f.Date);
        var saved=Reload(copy);
        var block=saved.GuestSectors[f.Id];
        Assert.Equal(new GuestAnswer(letter.Due,reason,count),block.Petition!.Answer);
        Assert.Equal(3,block.Availability(f.Date,a).Allocated);
        Assert.Equal(cancel?0:4,block.Availability(f.Date,b).Allocated);
        Assert.Equal(cancel?4:8,saved.PassportStamps.Count(p=>p.FixtureId==f.Id));
        Assert.Single(saved.Transactions,t=>t.Id==letter.Payment && t.Amount==-5);
    }

    [Theory]
    [InlineData(false,GuestRuling.TooLate)]
    [InlineData(true,GuestRuling.QueueCleared)]
    public void Release_before_the_club_reply_cannot_reissue_a_free_place(bool relieved,GuestRuling result)
    {
        var (w,s,a,b,f,_)=Start(first:relieved ? 6 : 8);
        Pay(w,s,a,f);
        var cutoff=relieved?s.GuestTickets(f.Id)!.Release.AddDays(-1):f.Date.AddDays(-2);
        s.AdvanceTo(cutoff);
        var letter=s.PutGuestMotion(Motion(s,a,f,1));
        s.AdvanceTo(letter.Due);
        var after=Reload(w);
        Assert.Equal(new GuestAnswer(letter.Due,result,0),after.GuestSectors[f.Id].Petition!.Answer);
        Assert.Equal(6,after.GuestSectors[f.Id].Availability(f.Date,a).Allocated);
    }

    [Theory]
    [InlineData(GovernanceKind.Democratic)]
    [InlineData(GovernanceKind.SingleLeader)]
    [InlineData(GovernanceKind.CollectiveCouncil)]
    public void A_recorded_objection_can_stop_the_delegation_without_spending_or_changing_tickets(GovernanceKind form)
    {
        var (w,s,a,b,f,_)=Start(first:8);
        var group=w.Organizations[a];
        w.Organizations[a]=group with {Governance=form};
        foreach(var member in group.Members.Keys)
            w.CharacterBeliefs.Add(new CharacterBelief(member,BeliefDimension.InstitutionalTrust,-50,true));
        Pay(w,s,a,f);
        var draft=Motion(s,a,f,1);
        var cash=w.Organizations[a].Cash;
        var rejected=s.PutGuestMotion(draft);
        Assert.False(rejected.Mandate);
        Assert.Null(rejected.Payment);
        Assert.Empty(w.PendingGuestPetitions);
        Assert.Equal(cash,w.Organizations[a].Cash);
        Assert.Equal(0,rejected.Support);
        Assert.Equal(form,rejected.Governance);
        Assert.Equal(8,rejected.Ballot.Count);
        if(form==GovernanceKind.SingleLeader) Assert.True(rejected.Required>8);
        else Assert.Equal(form==GovernanceKind.Democratic ? 5 : 6,rejected.Required);
        Assert.Single(w.History,h=>h.Type==GuestPetition.FiledType && h.RestrictedTo!.Single()==a);
        Assert.Null(s.PreviewGuestMotion(a,f.Id,1));
        Assert.Throws<InvalidOperationException>(()=>s.PutGuestMotion(draft));
        var after=Reload(w);
        CampaignSimulator.ForLivePilot(after).AdvanceTo(f.Date);
        var end=Reload(after);
        Assert.Null(end.GuestSectors[f.Id].Petition!.Answer);
        Assert.DoesNotContain(end.Transactions,t=>t.Category==GuestPetition.Category);
        Assert.DoesNotContain(end.History,h=>h.Type==GuestPetition.DecisionType);
        Assert.Equal(6,end.PassportStamps.Count(p=>p.FixtureId==f.Id));
    }

    [Fact]
    public void An_unaffordable_or_expired_quote_cannot_call_a_vote()
    {
        var (w,s,a,b,f,_)=Start(first:8);
        Pay(w,s,a,f);
        var draft=Motion(s,a,f,1);
        var funded=w.Organizations[a];
        w.Organizations[a]=funded with {Cash=2m};
        var poor=s.PreviewGuestMotion(a,f.Id,1)!;
        Assert.False(poor.Affordable);
        Assert.Throws<InvalidOperationException>(()=>s.PutGuestMotion(poor));
        Assert.Throws<InvalidOperationException>(()=>s.PutGuestMotion(draft));
        w.Organizations[a]=funded;
        s.AdvanceTo(w.CurrentDate.AddDays(1));
        Assert.Throws<InvalidOperationException>(()=>s.PutGuestMotion(draft));
        Assert.Null(w.GuestSectors[f.Id].Petition);
        Assert.DoesNotContain(w.Transactions,t=>t.Category==GuestPetition.Category);
    }

    [Fact]
    public void Altered_ballot_other_payment_answer_or_file_date_cannot_create_extra_seats()
    {
        var (w,s,a,b,f,_)=Start(first:8);
        var plan=Pay(w,s,a,f);
        var letter=s.PutGuestMotion(Motion(s,a,f,1));
        JsonNode Form(JsonNode j)=>j["GuestSectors"]![0]!["Petition"]!;
        void Reject(Action<JsonNode> edit)=>Assert.Throws<InvalidDataException>(()=>Reload(w,edit,152));
        Reject(j=>j["FormatVersion"]=51);
        Reject(j=>j["GuestSectors"]![0]!.AsObject().Remove("Petition"));
        Reject(j=>Form(j)["Requested"]=2);
        Reject(j=>Form(j)["Waiting"]=4);
        Reject(j=>Form(j)["Ballot"]![0]!["Supports"]=false);
        Reject(j=>Form(j)["Ballot"]![0]!["Weight"]=2);
        Reject(j=>Form(j)["Required"]=1);
        Reject(j=>Form(j)["Payment"]=plan.TransactionId);
        Reject(j=>Form(j)["Filed"]="2026-07-14");
        s.AdvanceTo(letter.Due);
        Reject(j=>Form(j)["Answer"]=null);
        Reject(j=>Form(j)["Answer"]!["Added"]=2);
        Reject(j=>Form(j)["Answer"]!["Reason"]=1);
        Reject(j=>Form(j)["Answer"]!["On"]="2026-07-16");
        Assert.Equal(7,Reload(w).GuestSectors[f.Id].Availability(f.Date,a).Capacity);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Seven_travellers_from_Varzea_vote_in_their_normal_campaign(int number)
    {
        var g=EditorialRegister.Group(1505);
        var w=CircuitStarts.CreateCountry(CircuitStarts.Brazil,99,g);
        var team=w.Organizations[g];
        var f=w.Fixtures.Where(t=>t.AwayClubId==team.ClubId).OrderBy(t=>t.Date).First();
        var sim=CampaignSimulator.ForLivePilot(w);
        sim.AdvanceTo(f.Date.AddDays(-6));
        var plan=sim.ConfirmMatchdayPlan(g,f.Id,MatchdayPlanCatalog.AwayCharter);
        var draft=sim.PreviewGuestMotion(g,f.Id,number);
        Assert.NotNull(draft);
        Assert.Equal(2,draft.Waiting);
        if(number==1 && Environment.GetEnvironmentVariable("TERRACE_QA_GUEST_MOTION_OUT") is {Length:>0} folder)
        {
            var path=Path.Combine(folder,"paid.json");
            Assert.True(Path.IsPathFullyQualified(folder) && Directory.Exists(folder) && !File.Exists(path));
            new JsonCampaignStore().Save(w,path,compress:false);
        }
        var vote=sim.PutGuestMotion(draft);
        Console.WriteLine($"GUEST BR {f.Date} {team.Name} {team.Governance} {plan.Cost} consent={vote.Support}/{vote.Required}");
        Assert.True(vote.Mandate);
        var copy=Reload(w);
        CampaignSimulator.ForLivePilot(copy).AdvanceTo(f.Date);
        var end=Reload(copy);
        Assert.Equal(number==1 ? 7 : 6,end.MatchdayPlans.Single(p=>p.Id==plan.Id).Outcome!.Attendance);
    }
}