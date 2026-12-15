using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void A_carer_recovers_after_a_failed_project_split_council_and_stepping_down_without_reclaiming_office()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.Organizations.Values.Single(g => g.Name == "Railway Terrace Group").Id;
        var actor = world.Organizations[group].LeaderId!.Value;
        world.SelectOrganization(group);
        var game = CampaignSimulator.ForLivePilot(world);

        // The group risks ordinary cash on an open evening. The chair's
        // personal savings start separately and cannot cover that payment.
        var project = game.ScheduleCommunityEvent(group, CommunityEventKind.Culture, CommunityEventScale.Open,
            new DateOnly(2026, 7, 19), null);
        game.BeginPersonalCareer(actor, CareerOpening.Carer);
        Assert.Equal(130m, world.PersonalBalance(actor));
        Assert.Equal(7, game.PersonalFreeHours(new DateOnly(2026, 7, 4)));
        game.ChangePersonalEmployment(PersonalEmployment.Unemployed);
        var motion = game.TablePersonalQuestion(group, GovernancePolicy.ClubFundedMaterials);
        for (var round = 0; round < PolicyDispute.MaximumInconclusiveBallots; round++)
        {
            game.AdvanceTo(world.CurrentDate.AddDays(7));
            var split = game.VoteInPersonalCouncil(group, PolicyPosition.Against);
            Assert.Equal((1, 1), (split.For, split.Against));
            Assert.Null(split.Decision);
        }
        Assert.Equal(PolicyDisputeStatus.Lapsed, world.PolicyDisputes.Single(q => q.Id == motion.Id).Status);
        var eventResult = world.CommunityEvents.Single(e => e.Id == project.Id).Outcome!;
        Assert.Equal(CommunityEventResult.Understaffed, eventResult.Result);
        Assert.Equal((2, 4), (eventResult.Participants.Count, project.RequiredParticipants));
        Assert.Null(eventResult.CollectibleId);

        game.AdvanceTo(new DateOnly(2026, 8, 26));
        Assert.Equal(0m, world.PersonalBalance(actor));
        Assert.Equal(10m, Assert.Single(world.Career!.Contributions!).Paid);
        Assert.Equal(20m, game.PreviewHousehold()!.LastShortfall);
        Assert.Equal(actor, world.Organizations[group].LeaderId);
        Assert.Null(game.PersonalDutyBlock(group, CareerDutyKind.ReviewPayment));
        game.DoCareerChoice(CareerCommitmentKind.Retire, group);
        Assert.Null(world.Organizations[group].LeaderId);
        Assert.Throws<InvalidOperationException>(() => game.ReviewPersonalCouncilPayment(group, project.TransactionId));

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var active = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(active);
            Assert.True(active.Career!.IsRetired);
            Assert.Equal(20m, resumed.PreviewHousehold()!.LastShortfall);
            Assert.Throws<InvalidOperationException>(() => resumed.DoCareerChoice(CareerCommitmentKind.ReturnToActivity, group));
            resumed.ChangePersonalEmployment(PersonalEmployment.FullTime);
            resumed.DoPersonalActivity(PersonalActionKind.Housework);
            var budget = resumed.PreviewHousehold()!;
            Assert.Equal(20m, budget.Cost);
            Assert.True(budget.Remaining > 0);
            resumed.AdvanceTo(resumed.PersonalReturnAvailableOn()!.Value);
            Assert.Equal(0m, resumed.PreviewHousehold()!.LastShortfall);
            Assert.Equal(budget.Remaining, active.PersonalBalance(actor));
            Assert.Null(resumed.PreviewMemberDues());
            var successor = active.Organizations[group].LeaderId;
            Assert.NotNull(successor);
            Assert.NotEqual(actor, successor);
            resumed.DoCareerChoice(CareerCommitmentKind.ReturnToActivity, group);
            resumed.ReviewPersonalCouncilPayment(group, project.TransactionId);
            // Check another month of bills. Returning as a veteran restores
            // duties while preserving the original active member's receipt.
            resumed.AdvanceTo(new DateOnly(2026, 10, 1));
            var balance = active.PersonalBalance(actor);
            Assert.True(balance > budget.Remaining);
            Assert.Equal(0m, resumed.PreviewHousehold()!.LastShortfall);

            store.Save(active, path);
            var recovered = store.Load(path);
            Assert.False(recovered.Career!.IsRetired);
            Assert.Equal(successor, recovered.Organizations[group].LeaderId);
            Assert.Equal(MembershipStatus.Veteran, recovered.Organizations[group].Members[actor]);
            Assert.Equal(balance, recovered.PersonalBalance(actor));
            Assert.Equal(Assert.Single(world.Career.Contributions!), Assert.Single(recovered.Career.Contributions!));
            Assert.Equal(-project.Cost, Assert.Single(recovered.Transactions, t => t.Id == project.TransactionId).Amount);
            Assert.Single(recovered.Career.Duties!, d => d.Kind == CareerDutyKind.ReviewPayment && d.Subject == project.TransactionId);
            Assert.Equal(eventResult.HistoryId, recovered.CommunityEvents.Single(e => e.Id == project.Id).Outcome!.HistoryId);
            Assert.Equal(PolicyDisputeStatus.Lapsed, recovered.PolicyDisputes.Single(q => q.Id == motion.Id).Status);
        });
    }
}
