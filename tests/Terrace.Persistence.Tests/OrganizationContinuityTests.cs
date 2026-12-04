using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class OrganizationContinuityTests
{
    [Fact]
    public void A_closed_group_needs_new_local_activity_and_willing_returners_and_keeps_its_identity_and_cash()
    {
        var world = RegionalCircuitCampaign.Create(1403);
        var region = RegionalLeagueCatalog.Enrolled(world).First();
        var group = world.Organizations.Values.Single(item => item.ClubId == region.Clubs[1]);
        var oldMembers = group.Members.Keys.ToArray();
        var openingCash = group.Cash;
        var sim = CampaignSimulator.ForLivePilot(world);
        foreach (var member in oldMembers)
            sim.ChangeMembershipStatus(group.Id, member, MembershipStatus.InactiveMember);
        foreach (var supporter in oldMembers.Skip(1))
            sim.SetRelationship(new SetRelationshipCommand(supporter, oldMembers[0], OrganizationLifecycle.RevivalTieTrust, 10, true));
        sim.AdvanceTo(new DateOnly(2026, 8, 1));
        Assert.Equal(OrganizationLifecycleStage.Declining, world.LifecycleStageOf(group.Id));
        sim.AdvanceTo(new DateOnly(2027, 1, 1));
        Assert.True(world.IsDissolved(group.Id));
        var closure = world.LatestLifecycleRecord(group.Id)!;
        Assert.Equal(openingCash, world.Organizations[group.Id].Cash);
        world.SelectOrganization(group.Id);
        Assert.False(sim.CanReviveSelectedOrganization(group.Id));
        Assert.False(sim.IsPlayerControlled(group.Id));
        Assert.Throws<InvalidOperationException>(() => sim.Spend(group.Id, 1m, "archive"));
        Assert.Throws<InvalidOperationException>(() => sim.ChangeMembershipStatus(group.Id, oldMembers[0], MembershipStatus.ActiveMember));
        var directory = Directory.CreateTempSubdirectory("terrace-group-continuity-");
        try
        {
            var path = Path.Combine(directory.FullName, "continuity.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            var restored = store.Load(path);
            Assert.True(restored.IsDissolved(group.Id));
            var live = CampaignSimulator.ForLivePilot(restored);
            live.AdvanceTo(new DateOnly(2027, 8, 1));
            Assert.True(live.CanReviveSelectedOrganization(group.Id));
            live.ReviveSelectedOrganization(group.Id);
            var revival = restored.LatestLifecycleRecord(group.Id)!;
            Assert.Equal(OrganizationLifecycle.RevivedHistoryType, revival.Type);
            Assert.Contains(closure.Id.Value, revival.RelatedEntityIds);
            Assert.True(restored.Organizations[group.Id].Members.Keys.ToHashSet().IsSupersetOf(oldMembers));
            Assert.Equal(openingCash, restored.Organizations[group.Id].Cash);
            Assert.True(live.IsPlayerControlled(group.Id));
            Assert.Throws<InvalidOperationException>(() => live.ReviveSelectedOrganization(group.Id));
            store.Save(restored, path);
            Assert.Equal(revival.Id, store.Load(path).LatestLifecycleRecord(group.Id)!.Id);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
