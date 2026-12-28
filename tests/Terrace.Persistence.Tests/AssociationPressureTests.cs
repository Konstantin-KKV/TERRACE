using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;
using static Terrace.Core.AssociationMinute;

namespace Terrace.Persistence.Tests;

public sealed partial class AssociationPressureTests
{
    private static WorldState Reload(WorldState world)
    {
        var path = Path.Join(Path.GetTempPath(), $"terrace-assembly-{Guid.NewGuid():N}.json");
        var store = new JsonCampaignStore();
        store.Save(world, path);
        try { return store.Load(path); }
        finally { File.Delete(path); }
    }

    private static void Months(WorldState world, int count, bool rent = true)
    {
        var sim = CampaignSimulator.ForLivePilot(world);
        var id = world.SelectedOrganizationId!.Value;
        for (int i = 0; i < count; i++)
        {
            if (sim.IsPlayerControlled(id))
            {
                foreach (var e in sim.PendingPlayerEvents())
                {
                    var choice = world.EventDefinitions[e.DefinitionId].Choices
                        .FirstOrDefault(c => sim.ChoiceUnavailableReason(e.Id, c.Id) == null);
                    if (choice != null) sim.ResolveEvent(e.Id, choice.Id);
                }
                if (rent && sim.PreviewHeadquarters(id).CanRent) sim.RentHeadquartersRoom(id);
            }
            sim.AdvanceTo(world.CurrentDate.AddMonths(1));
        }
    }

    [Theory]
    [InlineData(99)]
    [InlineData(2026)]
    public void Repeated_eviction_requires_new_evidence_and_revival_preserves_accounts(int seed)
    {
        var world = CampaignFactory.CreateNewCampaign(seed);
        var id = world.SelectedOrganizationId!.Value;
        Months(world, 51);
        world = Reload(world);
        var reviews = world.History.Where(h => h.Type is RoomWarning or RoomWalkout or RoomVacancy).ToList();
        Assert.Equal(new[] { RoomWarning, RoomWalkout, RoomVacancy }, reviews.Select(r => r.Type));
        Assert.Equal(3, reviews.Select(r => r.RelatedEntityIds.ElementAt(2)).Distinct().Count());
        Assert.Null(world.Organizations[id].LeaderId);
        Assert.Equal(OrganizationLifecycleStage.Declining, world.LifecycleStageOf(id));
        Months(world, 9);
        world = Reload(world);
        var closed = world.LatestLifecycleRecord(id)!;
        Assert.True(world.IsDissolved(id));
        var cash = world.Organizations[id].Cash;
        var sim = CampaignSimulator.ForLivePilot(world);
        Assert.Throws<InvalidOperationException>(() => sim.Spend(id, 1, "Closed books"));
        Assert.False(sim.CanReviveSelectedOrganization(id));
        sim.AdvanceTo(world.CurrentDate.AddDays(14));
        sim.ReviveSelectedOrganization(id);
        Assert.False(sim.CanReviveSelectedOrganization(id));
        world = Reload(world);
        Assert.False(world.IsDissolved(id));
        Assert.NotNull(world.Organizations[id].LeaderId);
        Assert.Equal(cash, world.Organizations[id].Cash);
        Assert.Equal(closed.Id.Value, world.LatestLifecycleRecord(id)!.RelatedEntityIds.ElementAt(1));
        var split = world.History.FindIndex(h => h.Type == RoomWalkout);
        var original = world.History[split];
        world.History[split] = original with { RelatedEntityIds = original.RelatedEntityIds.Take(3).ToArray() };
        Assert.Throws<InvalidDataException>(() => Reload(world));
        world.History[split] = original with { RestrictedTo = null };
        Assert.Throws<InvalidDataException>(() => Reload(world));
    }

    [Fact]
    public void Publishing_after_warning_prevents_the_walkout()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var id = world.SelectedOrganizationId!.Value;
        Months(world, 27);
        Assert.Single(world.History, h => h.Type == RoomWarning);
        Months(world, 6, rent: false);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.PublishFanzine(id, "North", "Our first issue since losing our meeting room.", 20);
        Months(world, 6);
        world = Reload(world);
        Assert.Single(world.History, h => h.Type == RoomRecovery);
        Assert.DoesNotContain(world.History, h => h.Type is RoomWalkout or RoomVacancy);
        Assert.NotNull(world.Organizations[id].LeaderId);
    }

    [Fact]
    public void Paid_commitments_can_resume_collections_but_a_small_order_cannot()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var id = world.SelectedOrganizationId!.Value;
        Months(world, 48, rent: false);
        world = Reload(world);
        var sim = CampaignSimulator.ForLivePilot(world);
        var group = world.Organizations[id];
        var rate = world.MonthlyDues(group, world.CurrentDate);
        Assert.True(sim.DuesCovered(id, world.CurrentDate));
        sim.Spend(id, group.Cash - 12 * rate, "Printing");
        Months(world, 1, rent: false);
        Assert.Equal(12 * rate, world.Organizations[id].Cash);
        sim.Spend(id, 1m, "Paper");
        Months(world, 1, rent: false);
        world = Reload(world);
        Assert.Equal(13 * rate - 1m, world.Organizations[id].Cash);
        Assert.Single(world.History, h => h.Type == DuesReturn && h.RelatedEntityIds.First() == id.Value);
    }
}
