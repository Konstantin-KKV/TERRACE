using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, OrganizationId Office, CharacterId Mentor) SeniorChairCareer()
    {
        var world = CampaignFactory.CreateNewCampaign(2026);
        var stand = new OrganizationId(Guid.Parse("20000000-0000-0000-0000-000000000002"));
        var member = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000004"));
        var other = new CharacterId(Guid.Parse("30000000-0000-0000-0000-000000000007"));
        var founder = world.Organizations[stand].LeaderId!.Value;
        world.SelectOrganization(stand);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(member);
        sim.SetPersonalMode(false);
        world.Characters[founder] = world.Characters[founder] with { BirthDate = world.CurrentDate.AddYears(-65) };
        world.Characters[other] = world.Characters[other] with { BirthDate = world.CurrentDate.AddYears(-71) };
        sim.NominateCandidate(stand, other);
        Assert.True(sim.SeekRecommendation(stand, other, founder));
        sim.AdmitCandidate(stand, other);
        sim.SetPersonalMode(true);
        return (world, stand, other);
    }

    [Theory]
    [InlineData(MembershipStatus.FormerMember)]
    [InlineData(MembershipStatus.Candidate)]
    [InlineData(MembershipStatus.ExpelledMember)]
    public void SeniorChair_does_not_show_internal_duties_to_applicants_or_past_members(MembershipStatus status)
    {
        var (world, group, _) = SeniorChairCareer();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(new DateOnly(2035, 6, 1));
        Assert.NotNull(sim.CareerSuccessionAt(group));
        sim.SetPersonalMode(false);
        Assert.Null(sim.CareerSuccessionAt(group));
        sim.SetPersonalMode(true);
        var roll = world.Organizations[group].Members;
        roll[world.Career!.CharacterId] = status;
        Assert.Null(sim.CareerSuccessionAt(group));
        roll.Remove(world.Career.CharacterId);
        Assert.Null(sim.CareerSuccessionAt(group));
    }

    [Fact]
    public void SeniorChair_keeps_actual_duties_and_hands_over_once_after_resuming()
    {
        var (world, group, mentor) = SeniorChairCareer();
        CampaignSimulator.ForLivePilot(world).AdvanceTo(new DateOnly(2035, 6, 1));
        var on = Assert.Single(world.History, h => h.Type == "NpcLeaderSteppedBack"
            && h.RelatedEntityIds.Contains(group.Value)).Date;
        var (prior, _, _) = SeniorChairCareer();
        CampaignSimulator.ForLivePilot(prior).AdvanceTo(on.AddDays(-1));
        var restored = ReopenMotion(prior);
        var trainee = Assert.Single(restored.MembershipCandidacies, b => b.OrganizationId == group && b.NominatedByNpc);
        Assert.Equal(mentor, restored.Organizations[group].LeaderId);
        Assert.Equal(MembershipStatus.RegularMember, restored.Organizations[group].Members[trainee.CharacterId]);
        Assert.Single(restored.History, h => h.Type == CampaignSimulator.NpcSupporterDutyType
            && h.RelatedEntityIds.Contains(group.Value));
        var training = CampaignSimulator.ForLivePilot(restored).CareerSuccessionAt(group);
        Assert.NotNull(training);
        Assert.Equal(mentor, training.Sponsor);
        Assert.Equal(trainee.CharacterId, training.Pupil);
        Assert.Single(training.Service);
        Assert.Null(training.TookOffice);
        SavePriorities(restored, "last-duty");
        CampaignSimulator.ForLivePilot(restored).AdvanceTo(on);
        var after = ReopenMotion(restored);
        Assert.Equal(trainee.CharacterId, after.Organizations[group].LeaderId);
        Assert.Equal(on, after.Characters[mentor].SteppedBackOn);
        Assert.Equal(MembershipStatus.Veteran, after.Organizations[group].Members[mentor]);
        Assert.Equal(MembershipStatus.ActiveMember, after.Organizations[group].Members[after.Career!.CharacterId]);
        Assert.Empty(after.Career.Commitments);
        Assert.Equal(prior.Career!.CharacterId, after.Career.CharacterId);
        Assert.Equal(world.History.Where(h => h.Date <= on).Select(h => (h.Id, h.Type)), after.History.Select(h => (h.Id,h.Type)));
        Assert.Equal(world.Transactions.Where(t => t.Date <= on).Select(t => t.Id), after.Transactions.Select(t => t.Id));
        var receipt = CampaignSimulator.ForLivePilot(after).CareerSuccessionAt(group);
        Assert.NotNull(receipt);
        Assert.Equal(mentor, receipt.Sponsor);
        Assert.Equal(trainee.CharacterId, receipt.Pupil);
        Assert.Equal(on, receipt.TookOffice);
        Assert.Equal(new[]{training.Service[0],on}, receipt.Service);
        SavePriorities(after, "first-day");
        CampaignSimulator.ForLivePilot(after).AdvanceTo(world.CurrentDate);
        var reloaded = ReopenMotion(after);
        Assert.Equal(world.History.Select(h => h.Id), reloaded.History.Select(h => h.Id));
        Assert.Equal(world.Organizations[group].Cash, reloaded.Organizations[group].Cash);
        Assert.Equal(world.PersonalBalance(after.Career.CharacterId), reloaded.PersonalBalance(after.Career.CharacterId));
    }
}
