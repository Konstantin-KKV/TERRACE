using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Final_sponsorship_day_is_protected_but_the_player_can_let_the_application_lapse(bool ask)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var group = world.SelectedOrganizationId!.Value;
        var member = world.Characters.Values.Single(c => c.Name == "Aida Karimova").Id;
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter, group, member);
        sim.DoCareerChoice(CareerCommitmentKind.Apply, group);
        var application = sim.OpenCandidacy(group, Nikita)!.Id;
        var review = new DateOnly(2026, 7, 8);
        Assert.Equal(review.AddDays(-1), sim.AdvanceToDecision(review).FinalDate);
        var deadline = sim.DecisionStop();
        Assert.NotNull(deadline);
        Assert.Equal(DecisionTopic.Recommendation, deadline.Topic);
        Assert.Equal(group, deadline.Group);
        Assert.Equal(review, deadline.Due);

        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var loaded = store.Load(path);
            var resumed = CampaignSimulator.ForLivePilot(loaded);
            Assert.Equal(deadline, resumed.DecisionStop());
            Assert.Equal(0, resumed.AdvanceToDecision().DaysAdvanced);
            Assert.Equal(application, resumed.OpenCandidacy(group, Nikita)!.Id);
            if (ask)
            {
                resumed.DoCareerChoice(CareerCommitmentKind.SeekSponsor, group, member);
                Assert.Null(resumed.DecisionStop());
                Assert.Equal(review, resumed.AdvanceToDecision().FinalDate);
            }
            else
            {
                // Manual time controls let the player leave the choice unanswered.
                resumed.AdvanceTo(review);
            }
            var outcome = loaded.MembershipCandidacies.Single(b => b.Id == application);
            Assert.Equal(review, outcome.ResolvedOn);
            Assert.Equal(ask ? CandidacyStatus.Admitted : CandidacyStatus.Declined, outcome.Status);
            Assert.Equal(ask ? DecisionTopic.Admission : DecisionTopic.Refusal, resumed.DecisionStop(true)!.Topic);
            Assert.Null(resumed.DecisionStop());
            Assert.Null(resumed.OpenCandidacy(group, Nikita));
            store.Save(loaded, path);
            var final = CampaignSimulator.ForLivePilot(store.Load(path));
            Assert.Equal(review.AddDays(1), final.AdvanceToDecision().FinalDate);
            Assert.Equal(DecisionTopic.PersonalTicket, final.DecisionStop()!.Topic);
        });
    }
}
