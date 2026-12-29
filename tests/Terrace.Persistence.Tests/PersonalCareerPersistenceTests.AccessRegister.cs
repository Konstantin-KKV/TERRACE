using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void AccessRegister_follows_changes_of_scope_separately_from_the_original_policy()
    {
        var w = CampaignFactory.CreateNewCampaign(83);
        var group = w.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(w);
        var home = sim.UpcomingMatchdays(group).First();
        var ticket = sim.ConfirmMatchdayPlan(group, home.Id, MatchdayPlanCatalog.HomeBanner);
        sim.FollowClubTransition(group, AccessClimate.Volatile);
        sim.AdvanceTo(home.Date);
        sim.SubmitAccessEvidence(group, ticket.Id);
        sim.AdvanceTo(new DateOnly(2031, 10, 22));
        SavePriorities(w, "discussion");
        sim.AdvanceTo(new DateOnly(2031, 11, 24));
        var pending = CoastsLoad(w);
        var policy = pending.ClubTransitions.Single();
        var decisions = policy.AccessReviews!.Select(h => h.Decision!).ToArray();
        Assert.Equal(new[] {AccessRuling.Repeal, AccessRuling.Restore, AccessRuling.Retain, AccessRuling.Repeal},
            decisions.Select(d => d.Ruling));
        var restored = decisions[1];
        var gone = decisions[3];
        Assert.Equal(AccessScope.HomeLeague, pending.AccessOn(policy, pending.CurrentDate));
        Assert.Null(AccessContext.At(policy, restored.Record, restored.AdoptedOn.AddDays(-1)));
        Assert.Null(AccessContext.At(policy, restored.Record, gone.AdoptedOn.AddDays(-1))!.NextChange);
        Assert.Null(AccessContext.At(policy, policy.AnnouncementId, pending.CurrentDate));
        var trace = AccessContext.At(policy, restored.Record, pending.CurrentDate)!;
        Assert.Equal(decisions[0].Record, trace.PreviousChange!.Record);
        Assert.NotEqual(restored.Predecessor, trace.PreviousChange.Record);
        Assert.Equal(gone.Record, trace.NextChange!.Record);
        Assert.Null(trace.NextChange.Implemented);
        SavePriorities(pending, "announced");
        sim.AdvanceTo(gone.EffectiveOn);
        var final = CoastsLoad(w);
        policy = final.ClubTransitions.Single();
        Assert.Equal(AccessScope.Repealed, final.AccessOn(policy, final.CurrentDate));
        var applied = AccessContext.At(policy, restored.Record, final.CurrentDate)!.NextChange!;
        Assert.NotNull(applied.Implemented);
        Assert.Equal(gone.Record, applied.Record);
        Assert.Equal(restored.Record, AccessContext.At(policy, applied.Record, final.CurrentDate)!.PreviousChange!.Record);
        SavePriorities(final, "implemented");
    }

    [Fact]
    public void AccessRegister_the_offer_uses_the_same_facts_as_a_filed_report_and_no_redraw()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var id=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var fixture=sim.UpcomingMatchdays(id).First();
        var ticket=sim.ConfirmMatchdayPlan(id,fixture.Id,MatchdayPlanCatalog.HomeBanner);
        sim.FollowClubTransition(id);
        Assert.Null(sim.PreviewAccessReport(id));
        sim.AdvanceTo(fixture.Date);
        var state=(world.IdentifierSequence,world.History.Count,world.Transactions.Count);
        var preview=sim.PreviewAccessReport(id)!;
        Assert.NotNull(preview);
        Assert.Equal(preview.Current.Choices,sim.PreviewAccessReport(id)!.Current.Choices);
        Assert.Equal(state,(world.IdentifierSequence,world.History.Count,world.Transactions.Count));
        decimal Relief(AccessReview.Options o)=>o.Percent(AccessRuling.Relax,AccessRuling.Suspend,AccessRuling.Repeal);
        Assert.True(Relief(preview.WithReport)>Relief(preview.Current));
        Assert.True(preview.WithReport.Deferral<=preview.Current.Deferral);
        SavePriorities(world,"evidence");
        sim.SubmitAccessEvidence(id,ticket.Id);
        Assert.Null(sim.PreviewAccessReport(id));
        var copy=CoastsLoad(world);
        var policy=copy.ClubTransitions.Single();
        var caseFile=policy.AccessReviews!.Single();
        var after=AccessReview.Weigh(copy.RandomSeed,policy.CountryId,policy.TransferOn,copy.AccessOn(policy,caseFile.DecisionOn),
            caseFile,copy.AccessFacts(policy,caseFile),copy.CivicOn(policy.CountryId,caseFile.OpenedOn));
        Assert.Equal(preview.WithReport.Choices,after.Choices);
        Assert.Equal(preview.WithReport.Deferral,after.Deferral);
        Assert.Equal(100m,after.Percent(Enum.GetValues<AccessRuling>()));
        Console.WriteLine($"GATE EVIDENCE before={Relief(preview.Current)} after={Relief(after)}");
    }

    [Fact]
    public void AccessRegister_reinstatement_has_its_own_policy_and_keeps_old_receipts_with_their_dates()
    {
        // Seeds drawn from the 512-seed controlled study. Live admissions and
        // subsequent autonomous activity are allowed to alter the outcome.
        foreach(int seed in new[]{83,202,207,240,258,387,418,466,507,509})
        {
            var w=CampaignFactory.CreateNewCampaign(seed);
            var id=w.SelectedOrganizationId!.Value;
            var sim=CampaignSimulator.ForLivePilot(w);
            var home=sim.UpcomingMatchdays(id).First();
            var ticket=sim.ConfirmMatchdayPlan(id,home.Id,MatchdayPlanCatalog.HomeBanner);
            sim.FollowClubTransition(id,AccessClimate.Volatile);
            sim.AdvanceTo(home.Date);
            sim.SubmitAccessEvidence(id,ticket.Id);
            sim.AdvanceTo(w.CurrentDate.AddYears(8));
            var copy=CoastsLoad(w);
            var policy=copy.ClubTransitions.Single();
            var chain=policy.AccessReviews!.Where(h=>h.Decision?.Implemented!=null).Select(h=>h.Decision!).ToArray();
            if(chain.FirstOrDefault(d=>d.Before==AccessScope.Repealed && d.Ruling==AccessRuling.Restore) is not {} restored) continue;
            var repealed=chain.Last(d=>d.Ruling==AccessRuling.Repeal && d.EffectiveOn<restored.AdoptedOn);
            Assert.Equal(repealed.PolicyId,restored.Predecessor);
            Assert.NotEqual(restored.Predecessor,restored.PolicyId);
            Assert.Equal(restored.Record,restored.PolicyId);
            Assert.Equal(AccessScope.HomeLeague,restored.After);
            Assert.Null(copy.StadiumIdentificationOn(home with {Date=restored.EffectiveOn.AddDays(-1)}));
            Assert.NotNull(copy.StadiumIdentificationOn(home with {Date=restored.EffectiveOn}));
            Assert.Null(copy.StadiumIdentificationOn(home with {Date=restored.EffectiveOn,Kind=FootballFixtureKind.InternationalClubFriendly}));
            Assert.NotNull(copy.StadiumIdentificationOn(home));
            Assert.Contains(copy.History,h=>h.Id==repealed.Implemented && h.Date==repealed.EffectiveOn);
            Assert.Contains(copy.History,h=>h.Id==restored.Record && h.Date==restored.AdoptedOn);
            Assert.Contains(copy.History,h=>h.Id==restored.Implemented && h.Date==restored.EffectiveOn);
            var again=CampaignSimulator.ForLivePilot(copy);
            Assert.NotNull(again.HistoryTextFor(restored.Record,id));
            Assert.NotNull(again.HistoryTextFor(restored.Predecessor,id));
            Assert.NotNull(again.HistoryTextFor(restored.Implemented!.Value,id));
            Assert.Single(copy.Transactions,t=>t.Id==ticket.TransactionId);
            WithSave(path=>
            {
                var store=new JsonCampaignStore();
                store.Save(copy,path,compress:false);
                var json=JsonNode.Parse(File.ReadAllText(path))!;
                var review=json["ClubTransitions"]![0]!["AccessReviews"]![Array.IndexOf(chain,restored)]!;
                review["Decision"]!["Predecessor"]=review["Decision"]!["PolicyId"]!.DeepClone();
                File.WriteAllText(path,json.ToJsonString());
                Assert.Throws<InvalidDataException>(()=>store.Load(path));
            });
            SavePriorities(copy,"reinstated");
            Console.WriteLine($"GATE RESTORED seed={seed} repeal={repealed.EffectiveOn} adoption={restored.AdoptedOn} binding={restored.EffectiveOn}");
            return;
        }
        Assert.Fail("No repeal and reinstatement in the live comparison.");
    }
}
