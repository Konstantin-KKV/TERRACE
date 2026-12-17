using System.Text.Json.Nodes;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static AccessDecision FirstGate(WorldState world) => world.ClubTransitions.Single().AccessReviews![0].Decision!;

    [Theory]
    [InlineData(true,false)]
    [InlineData(false,false)]
    [InlineData(true,true)]
    public void Gate_review_counts_independent_entry_once_and_an_unused_ticket_as_paid(bool alone,bool sick)
    {
        var (w,sim,f,_)=PaidPledge();
        sim.ReplyToBoycott(sim.PreviewBoycottReply(f.Id)!,alone);
        var hearing=w.ClubTransitions.Single().AccessReviews![0];
        sim.AdvanceTo(f.Date.AddDays(-1));
        if(sick) w.Career!.Health=1;
        sim.AdvanceTo(hearing.DecisionOn);
        var decision=FirstGate(w);
        var g=decision.Indicators.Gate!;
        int entered=alone && !sick ? 1 : 0;
        Assert.Equal(1,g.Tickets);
        Assert.Equal(entered,g.Independent);
        Assert.Equal(1-entered,g.Unused);
        Assert.Equal(0,g.Shared+g.Returned);
        Assert.Equal(1+entered,decision.Indicators.Attendance);
        Assert.Equal(alone ? 1 : 2,decision.Indicators.Protests);
        Assert.Equal(20,g.Charged);
        Assert.Equal(20,g.Retained());
        Assert.Equal(0,g.Pressure());
        var report=w.History.Single(e=>e.Id==decision.Record);
        Assert.Equal(5,report.RelatedEntityIds.Count);
        Assert.Equal(g.Seal,report.RelatedEntityIds.Last());
        Assert.DoesNotContain(Mikhail.Value,report.RelatedEntityIds);
        var t=w.Career!.Trips[0];
        Assert.DoesNotContain(t.TransactionId,report.RelatedEntityIds);
        Assert.DoesNotContain(t.OutcomeId!.Value.Value,report.RelatedEntityIds);
        var copy=CoastsLoad(w);
        Assert.Equal(decision,FirstGate(copy));
        CampaignSimulator.ForLivePilot(copy).AdvanceTo(f.Date.AddYears(sick ? 25 : 5));
        var later=CoastsLoad(copy);
        Assert.Equal(decision,FirstGate(later) with { Implemented=null });
        Assert.NotNull(FirstGate(later).Implemented);
    }

    [Theory]
    [InlineData(0,22)]
    [InlineData(1,20)]
    [InlineData(2,13)]
    public void Gate_review_uses_only_the_released_share_and_can_change_a_ruling(int level,int amount)
    {
        var (w,sim,f,_)=AtHomeAccess(level);
        var policy=w.ClubTransitions.Single();
        var hearing=policy.AccessReviews![0];
        sim.AdvanceTo(policy.TransferOn);
        sim.ReturnPersonalTicket(f.Id,sim.PreviewTicketReturn(f.Id)!);
        sim.AdvanceTo(hearing.DecisionOn);
        var decision=FirstGate(CoastsLoad(w));
        var inputs=decision.Indicators;
        var g=inputs.Gate!;
        Assert.Equal(1,g.Tickets);
        Assert.Equal(1,g.Returned);
        Assert.Equal(0,g.Unused+g.Shared+g.Independent);
        Assert.Equal(amount,g.Charged);
        Assert.Equal(amount,g.Credits);
        Assert.Equal(0,g.Retained());
        Assert.Equal(4,g.Pressure());
        AccessRuling Rule(int seed,decimal refund) =>
            AccessReview.Decide(seed,policy.CountryId,policy.TransferOn,decision.Before,decision.Predecessor,
                hearing,inputs with {Gate=g with {Credits=refund}},decision.Record).Ruling;
        int changed=Enumerable.Range(1,256).Count(seed=>Rule(seed,0)!=Rule(seed,amount));
        Assert.InRange(changed,1,255);
        Console.WriteLine($"GATE {amount} changed={changed}/256");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gate_review_combines_prepaid_pass_and_collective_without_a_second_visit(bool group)
    {
        var (w,sim,f,id)=AtHomeAccess(2);
        var policy=w.ClubTransitions.Single();
        sim.AdvanceTo(policy.TransferOn);
        sim.SetPersonalMode(false);
        sim.RequestSupporterCredentials(id);
        if(group) sim.ConfirmMatchdayPlan(id,f.Id,MatchdayPlanCatalog.HomeBanner);
        sim.AdvanceTo(policy.AccessReviews![0].DecisionOn);
        var a=FirstGate(CoastsLoad(w)).Indicators;
        Assert.Equal(group ? 1 : 0,a.Gate!.Shared);
        Assert.Equal(group ? 0 : 1,a.Gate.Independent);
        Assert.Equal(13,a.Gate.Retained());
        Assert.Equal(w.PassportStamps.Count(m=>m.FixtureId==f.Id),a.Attendance);
        Assert.Single(w.PassportStamps,m=>m.CharacterId==Mikhail && m.FixtureId==f.Id);
    }

    [Fact]
    public void Gate_review_rejects_rewritten_admissions_revenue_links_or_version()
    {
        var (w,sim,f,_)=PaidPledge();
        sim.ReplyToBoycott(sim.PreviewBoycottReply(f.Id)!,true);
        sim.AdvanceTo(w.ClubTransitions.Single().AccessReviews![0].DecisionOn);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path,compress:false);
            var baseline=File.ReadAllText(path);
            JsonNode Inputs(JsonNode j)=>j["ClubTransitions"]![0]!["AccessReviews"]![0]!["Decision"]!["Indicators"]!;
            JsonNode Note(JsonNode j)=>j["History"]!.AsArray().Single(n=>n!["Type"]!.GetValue<string>()==AccessInquiry.Adopted)!;
            foreach(Action<JsonNode> edit in new Action<JsonNode>[]{
                j=>j["FormatVersion"]=156,
                j=>Inputs(j)["Attendance"]=1,
                j=>Inputs(j)["Gate"]=null,
                j=>Inputs(j)["Gate"]!["Independent"]=0,
                j=>Inputs(j)["Gate"]!["Charged"]=22,
                j=>Inputs(j)["Gate"]!["Credits"]=20,
                j=>Inputs(j)["Gate"]!["Seal"]=Guid.Empty,
                j=>Note(j)["RelatedEntityIds"]![4]=Guid.Empty,
                j=>{j["FormatVersion"]=156;Inputs(j)["Attendance"]=1;Inputs(j)["Gate"]=null;}})
            {
                var j=JsonNode.Parse(baseline)!;
                Assert.Equal(157,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
        });
    }
}
