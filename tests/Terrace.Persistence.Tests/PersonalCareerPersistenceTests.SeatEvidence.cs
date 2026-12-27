using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(0,true,false)]
    [InlineData(2,true,true)]
    [InlineData(2,false,false)]
    public void SeatEvidence_a_paid_boycott_is_not_an_identification_failure(int seed,bool contribute,bool permitted)
    {
        var w=CivicPilot.Create(seed,AccessClimate.Volatile);
        var id=w.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(w);
        var handover=sim.FollowClubTransition(id,AccessClimate.Volatile);
        sim.AdvanceTo(handover.TransferOn);
        var seat=sim.SubmitTrust(sim.ConsultTrust(id,false)!);
        sim.RequestSupporterCredentials(id);
        sim.ConfirmMatchdayPlan(id,seat.Fixture,MatchdayPlanCatalog.HomeBanner);
        sim.BeginPersonalCareer(Nikita);
        if(contribute) sim.SubscribeTrust(seat.Minutes);
        sim.SetPersonalMode(false);
        sim.AdvanceTo(seat.Hearing());
        Assert.Equal(contribute ? TrustDecision.Seated : TrustDecision.Shortfall,w.ClubTrust!.Ruling!.Decision);
        sim.RecruitMember(id,new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000007")));
        sim.RequestSupporterCredentials(id);
        ClubTransition Law()=>sim.DomesticInstitutionOf(id)!;
        sim.AdvanceTo(Law().AccessReviews!.Single().DecisionOn);
        var first=Law().AccessReviews!.Single().Decision!;
        Assert.False(first.After is AccessScope.Repealed or AccessScope.Suspended);
        sim.AdvanceTo(first.EffectiveOn);
        var match=sim.NextBoycottFixture(id)!;
        var revisit=first.RevisitOn!.Value;
        var paid=sim.ConfirmMatchdayPlan(id,match.Id,MatchdayPlanCatalog.HomeBanner);
        var proposed=sim.ProposeBoycott(id);
        Assert.True(proposed.Approved);
        sim.AdvanceTo(revisit);
        var hearing=Law().AccessReviews!.Last();
        var binding=Law().AccessReviews!.First().Decision!;
        Assert.NotNull(binding.Implemented);
        Assert.Equal(first,binding with {Implemented=null});
        var paper=w.CivicOn(Law().CountryId,revisit)!;
        var protest=Law().Boycotts.Single().Result!;
        Console.WriteLine($"SEAT seed={seed} last={first.After} date={revisit} agenda={paper.Priority()} protest={protest.Participation.Count} seat={w.ClubTrust.Ruling.Decision}");
        Assert.Equal(seed==2 ? PublicPriority.Consultation : PublicPriority.Oversight,paper.Priority());
        Assert.Equal(2,protest.Participation.Count);
        var settled=w.MatchdayPlans.Single(p=>p.Id==paid.Id);
        Assert.DoesNotContain(settled.Outcome!.LeftBehind,p=>w.RequiresIdentification(match,p));
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        SavePriorities(w,permitted ? "delegate" : contribute ? "oversight" : "shortfall");
        var old=w.History.Select(e=>e.Id).ToArray();
        var payments=w.Transactions.ToArray();
        Assert.False(w.CanSubmitAccessEvidence(Law(),settled,w.CurrentDate));
        if(!permitted)
        {
            Assert.Null(sim.AccessEvidence(id));
            Assert.Throws<InvalidOperationException>(()=>sim.SubmitAccessEvidence(id,paid.Id));
            Assert.Equal(old,w.History.Select(e=>e.Id));
            return;
        }
        Assert.Equal(paid.Id,sim.AccessEvidence(id)?.Id);
        var baseline=CoastsLoad(w);
        var estimate=sim.PreviewAccessReport(id)!;
        var report=sim.SubmitAccessEvidence(id,paid.Id);
        Assert.Equal(new StandTestimony(paper.Record,w.ClubTrust!.Ruling!.Record,protest.RecordId),report.Testimony);
        Assert.Throws<InvalidOperationException>(()=>sim.SubmitAccessEvidence(id,paid.Id));
        Assert.Equal(payments,w.Transactions);
        var receipt=w.History.Single(e=>e.Id==report.Record);
        Assert.Null(receipt.RestrictedTo);
        Assert.DoesNotContain(seat.Delegate.Value,receipt.RelatedEntityIds);
        Assert.DoesNotContain(Nikita.Value,receipt.RelatedEntityIds);
        Assert.Contains(protest.RecordId.Value,receipt.RelatedEntityIds);
        Assert.Equal(old,w.History.Take(old.Length).Select(e=>e.Id));
        w=CoastsLoad(w);
        sim=CampaignSimulator.ForLivePilot(w);
        Assert.Null(sim.AccessEvidence(id));
        Assert.Equal(binding,Law().AccessReviews!.First().Decision);
        sim.AdvanceTo(hearing.DecisionOn);
        CampaignSimulator.ForLivePilot(baseline).AdvanceTo(hearing.DecisionOn);
        var after=Law().AccessReviews!.Last().Decision!;
        var without=baseline.ClubTransitions.Single().AccessReviews!.Last().Decision!;
        Assert.Equal(without.Indicators.Submissions+1,after.Indicators.Submissions);
        Assert.Equal(without.Indicators.Protests,after.Indicators.Protests);
        Console.WriteLine($"SEAT compare base={without.After} with={after.After} pressure={without.Indicators.Submissions}->{after.Indicators.Submissions}");
        Assert.NotEqual(estimate.Current.Percent(AccessRuling.Repeal,AccessRuling.Suspend,AccessRuling.Relax),
            estimate.WithReport.Percent(AccessRuling.Repeal,AccessRuling.Suspend,AccessRuling.Relax));
        sim.AdvanceTo(after.EffectiveOn);
        w=CoastsLoad(w);
        WithSave(path=>
        {
            var store=new JsonCampaignStore();
            store.Save(w,path);
            var original=File.ReadAllText(path);
            void Reject(Action<JsonNode> edit)
            {
                var j=JsonNode.Parse(original)!;
                Assert.Equal(226,j["FormatVersion"]!.GetValue<int>());
                edit(j);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            }
            JsonNode Filing(JsonNode j)=>j["ClubTransitions"]![0]!["AccessReviews"]![1]!["Submissions"]!.AsArray()
                .Single(r=>r!["Record"]!["Value"]!.GetValue<Guid>()==report.Record.Value)!;
            Reject(j=>j["FormatVersion"]=225);
            Reject(j=>Filing(j)["Testimony"]=null);
            foreach(var field in new[]{"Seat","Boycott","Mandate"})
                Reject(j=>Filing(j)["Testimony"]![field]!["Value"]=first.Record.Value);
        });
    }
}
