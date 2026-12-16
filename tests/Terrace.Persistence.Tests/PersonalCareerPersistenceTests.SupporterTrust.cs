using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, CampaignSimulator Sim, OrganizationId Group) TransferDesk(int seed = 99)
    {
        var world = CampaignFactory.CreateNewCampaign(seed);
        var group = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var change = sim.FollowClubTransition(group);
        Assert.Null(sim.ConsultTrust(group,false));
        sim.AdvanceTo(change.TransferOn);
        return (world, sim, group);
    }

    [Theory]
    [InlineData(true,true,TrustDecision.Seated)]
    [InlineData(true,false,TrustDecision.NoDelegation)]
    [InlineData(false,true,TrustDecision.Shortfall)]
    public void SupporterTrust_reconciles_real_attendance_two_accounts_and_the_licence(bool donor,bool present,TrustDecision outcome)
    {
        var (world,sim,group) = TransferDesk();
        var proposal = sim.ConsultTrust(group,false)!;
        Assert.NotNull(proposal);
        var treasury = world.Organizations[group].Cash;
        Assert.Throws<InvalidOperationException>(() => sim.SubmitTrust(proposal with { Threshold = 0 }));
        var trust = sim.SubmitTrust(proposal);
        Assert.Throws<InvalidOperationException>(() => sim.SubmitTrust(proposal));
        Assert.True(trust.Approved());
        Assert.Equal(35,trust.Balance());
        Assert.Equal(treasury-35,world.Organizations[group].Cash);
        Assert.Throws<InvalidOperationException>(() => sim.RequestFederationReview(group));
        if (present)
        {
            sim.RequestSupporterCredentials(group);
            sim.ConfirmMatchdayPlan(group,trust.Fixture,MatchdayPlanCatalog.HomeBanner);
        }
        sim.BeginPersonalCareer(Nikita);
        var before = world.PersonalBalance(Nikita);
        var hours = sim.PersonalFreeHours(world.CurrentDate);
        if (donor)
        {
            sim.SubscribeTrust(trust.Minutes);
            Assert.Equal(before-15,world.PersonalBalance(Nikita));
            Assert.Equal(hours-1,sim.PersonalFreeHours(world.CurrentDate));
            Assert.Throws<InvalidOperationException>(() => sim.SubscribeTrust(trust.Minutes));
        }
        sim.SetPersonalMode(false);
        Assert.False(sim.CanSubscribeTrust());
        Assert.Equal(donor ? 50 : 35,world.ClubTrust!.Balance());
        var store = new JsonCampaignStore();
        WithSave(path =>
        {
            store.Save(world,path,compress:true);
            var active = store.Load(path);
            var run = CampaignSimulator.ForLivePilot(active);
            run.AdvanceTo(trust.Match);
            Assert.Null(active.ClubTrust!.Ruling);
            Assert.True(active.ClubCompetitionSuspended(trust.Club,trust.Match));
            var groupCash = active.Organizations[group].Cash;
            var privateCash = active.PersonalBalance(Nikita);
            run.AdvanceTo(trust.Hearing());
            var result = active.ClubTrust!.Ruling!;
            Assert.Equal(outcome,result.Decision);
            Assert.Equal(0,active.ClubTrust.Balance());
            var accepted = outcome == TrustDecision.Seated;
            Assert.Equal(groupCash + (accepted ? 0 : 35),active.Organizations[group].Cash);
            Assert.Equal(privateCash + (!accepted && donor ? 15 : 0),active.PersonalBalance(Nikita));
            Assert.Equal(!accepted,active.ClubCompetitionSuspended(trust.Club,trust.Hearing()));
            Assert.True(active.ClubCompetitionSuspended(trust.Club,trust.Match));
            Assert.Equal(accepted ? 1 : 0,active.AdministrationStanding(group,trust.Club));
            Assert.Equal(accepted,run.PreviewInternationalProgram(group,InternationalProgramKind.VisitAbroad).UnavailableReason == null);
            var cash = active.Transactions.Where(t => SupporterTrust.IsPayment(t.Category)).ToList();
            Assert.Equal(accepted ? 4 : donor ? 4 : 2,cash.Count);
            if (donor)
            {
                var history = run.PersonalHistory(Nikita);
                Assert.Contains(history,h => h.Type == SupporterTrust.PrivatePledge && h.RestrictedTo is { Count:0 });
                Assert.Equal(!accepted,history.Any(h => h.Type == SupporterTrust.PrivateRefund));
                Assert.DoesNotContain(Nikita.Value,active.History.Single(h => h.Id == result.Record).RelatedEntityIds);
            }
            if (!accepted) run.RequestFederationReview(group);
            else run.ArrangeInternationalProgram(group,InternationalProgramKind.VisitAbroad);
            run.AdvanceTo(trust.Hearing().AddDays(35));
            store.Save(active,path);
            var saved = store.Load(path);
            Assert.Equal(result,saved.ClubTrust!.Ruling);
            Assert.Equal(cash,saved.Transactions.Where(t => SupporterTrust.IsPayment(t.Category)));
            Assert.False(saved.ClubCompetitionSuspended(trust.Club,saved.CurrentDate));
            var original = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(85,original["FormatVersion"]!.GetValue<int>());
            foreach (var key in new[] {"FormatVersion","ClubTrust","Threshold","Minutes","Decision","Doubled","Cash","Privacy"})
            {
                if (!donor && key == "Privacy") continue;
                var edit = original.DeepClone();
                var bid = edit["ClubTrust"]!;
                switch (key)
                {
                    case "FormatVersion": edit[key] = 84; break;
                    case "ClubTrust": edit[key] = null; break;
                    case "Threshold": bid[key] = 1; break;
                    case "Minutes": bid[key]!["Value"] = Guid.Empty; break;
                    case "Decision": bid["Ruling"]![key] = accepted ? 0 : 3; break;
                    case "Doubled": bid["Roll"]!.AsArray().Add(bid["Roll"]![0]!.DeepClone()); break;
                    case "Cash": edit["Transactions"]!.AsArray().Single(t => t!["Id"]!.GetValue<Guid>() == trust.Deposit)!["Amount"] = -34; break;
                    case "Privacy": edit["History"]!.AsArray().Single(h => h!["Type"]!.GetValue<string>() == SupporterTrust.PrivatePledge)!["RestrictedTo"] = null; break;
                }
                File.WriteAllText(path,edit.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
        });
    }

    [Fact]
    public void SupporterTrust_refused_guarantee_keeps_the_ordinary_review_and_the_treasury()
    {
        var (world,sim,group) = TransferDesk();
        var cash = world.Organizations[group].Cash;
        var plan = sim.SubmitTrust(sim.ConsultTrust(group,true)!);
        Assert.False(plan.Approved());
        Assert.Null(plan.Deposit);
        Assert.Equal(cash,world.Organizations[group].Cash);
        Assert.Null(sim.ConsultTrust(group,false));
        sim.RequestFederationReview(group);
        sim.AdvanceTo(plan.Hearing());
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var restored = store.Load(path);
            Assert.Null(restored.ClubTrust!.Ruling);
            Assert.NotNull(restored.ClubTransitions.Single().Federation!.ClearanceId);
            Assert.DoesNotContain(restored.Transactions,t => SupporterTrust.IsPayment(t.Category));
        });
    }

    [Fact]
    public void SupporterTrust_a_changed_day_or_mandate_cannot_spend_either_account()
    {
        var (world,sim,group) = TransferDesk();
        var proposal = sim.ConsultTrust(group,false)!;
        sim.BeginPersonalCareer(Nikita);
        var before = world.Transactions.Count;
        Assert.Throws<InvalidOperationException>(() => sim.SubmitTrust(proposal));
        sim.SetPersonalMode(false);
        sim.AdvanceTo(proposal.Opened.AddDays(1));
        Assert.Throws<InvalidOperationException>(() => sim.SubmitTrust(proposal));
        Assert.Null(world.ClubTrust);
        Assert.DoesNotContain(world.Transactions.Skip(before),t => SupporterTrust.IsPayment(t.Category));
        var accepted = sim.SubmitTrust(sim.ConsultTrust(group,false)!);
        Assert.Throws<InvalidOperationException>(() => sim.SubscribeTrust(accepted.Minutes));
        sim.SetPersonalMode(true);
        var budget = world.PersonalBalance(Nikita);
        Assert.Throws<InvalidOperationException>(() => sim.SubscribeTrust(new EventId(Guid.Empty)));
        Assert.Equal(budget,world.PersonalBalance(Nikita));
        sim.AdvanceTo(accepted.Hearing());
        Assert.False(sim.CanSubscribeTrust());
        Assert.Throws<InvalidOperationException>(() => sim.SubscribeTrust(accepted.Minutes));
        Assert.Equal(TrustDecision.Shortfall,world.ClubTrust!.Ruling!.Decision);
        Assert.Null(world.ClubTrust.Subscription);
    }

    [Fact]
    public void SupporterTrust_a_ballot_cannot_reopen_after_ordinary_clearance_or_the_two_week_window()
    {
        var (direct,sim,group) = TransferDesk();
        var stale = sim.ConsultTrust(group,false)!;
        sim.RequestFederationReview(group);
        Assert.Throws<InvalidOperationException>(() => sim.SubmitTrust(stale));
        Assert.Null(direct.ClubTrust);
        var (late,other,sponsor) = TransferDesk();
        other.AdvanceTo(late.CurrentDate.AddDays(15));
        Assert.Null(other.ConsultTrust(sponsor,false));
        Assert.Null(late.ClubTrust);
        other.RequestFederationReview(sponsor);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(late,path);
            Assert.DoesNotContain("ClubTrust",File.ReadAllText(path));
            Assert.Null(store.Load(path).ClubTrust);
        });
    }
}
