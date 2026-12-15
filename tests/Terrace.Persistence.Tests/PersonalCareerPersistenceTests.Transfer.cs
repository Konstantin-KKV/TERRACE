using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public void Transfer_requires_resignation_a_known_sponsor_and_current_service(bool serve, bool meet, bool joins)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var parent = world.SelectedOrganizationId!.Value;
        var aida = world.Characters.Values.Single(c => c.Name == "Aida Karimova").Id;
        var vera = CampaignFactory.PilotVeraId;
        sim.NominateCandidate(parent,vera);
        Assert.True(sim.SeekRecommendation(parent,vera,aida));
        sim.AdmitCandidate(parent,vera);
        Assert.True(sim.FoundBranch(parent,BranchPolicy.Kalinovka,vera,BranchAutonomy.Supervised));
        var branch = world.RegionalBranches.Single().BranchOrganizationId;
        sim.BeginPersonalCareer(Mikhail);
        Assert.Throws<InvalidOperationException>(() => sim.DoCareerChoice(CareerCommitmentKind.Apply,branch));
        if (serve) sim.DoCareerChoice(CareerCommitmentKind.HelpGroup,parent);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        sim.DoCareerChoice(CareerCommitmentKind.Resign,parent);
        if (meet) sim.DoCareerChoice(CareerCommitmentKind.MeetSupporter,branch,vera);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        sim.DoCareerChoice(CareerCommitmentKind.Apply,branch);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            var game = CampaignSimulator.ForLivePilot(active);
            Assert.Equal(serve,game.ServiceReference(branch) != null);
            game.DoCareerChoice(CareerCommitmentKind.SeekSponsor,branch,vera);
            Assert.Equal(joins,game.OpenCandidacy(branch,Mikhail)!.Recommendation != null);
            Assert.Throws<InvalidOperationException>(() => game.DoCareerChoice(CareerCommitmentKind.SeekSponsor,branch,vera));
            game.AdvanceTo(active.CurrentDate.AddDays(8));
            store.Save(active,path);
            var end = store.Load(path);
            Assert.Equal(MembershipStatus.FormerMember,end.Organizations[parent].Members[Mikhail]);
            Assert.Equal(joins, end.Organizations[branch].Members[Mikhail] == MembershipStatus.RegularMember);
            Assert.NotEqual(Mikhail,end.Organizations[parent].LeaderId);
            Assert.Single(end.Career!.Commitments.Where(c => c.Kind == CareerCommitmentKind.Resign));
            var later = CampaignSimulator.ForLivePilot(end);
            later.AdvanceTo(end.CurrentDate.AddDays(91));
            Assert.Null(later.ServiceReference(branch));
        });
    }
}
