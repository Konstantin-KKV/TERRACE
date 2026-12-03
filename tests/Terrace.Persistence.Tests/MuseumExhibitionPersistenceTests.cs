using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class MuseumExhibitionPersistenceTests
{
    [Fact]
    public void The_exhibition_keeps_its_objects_and_dated_closure_private_after_reloading()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = CampaignSimulator.ForLivePilot(world);
        var north = world.SelectedOrganizationId!.Value;
        var railway = world.Organizations.Keys.Single(id => id != north);
        var foreignArtifact = MakeBanner(world, simulator, north).Id.Value;
        simulator.AdvanceTo(new DateOnly(2026, 9, 25));
        var souvenir = Assert.Single(simulator.CollectiblesOf(railway));
        var idleSequence = world.IdentifierSequence;
        Assert.NotNull(Record.Exception(() => simulator.OpenMuseumExhibition(railway, new[] { souvenir.Id.Value })));
        Assert.Equal(idleSequence, world.IdentifierSequence);

        world.SelectOrganization(railway);
        var banner = MakeBanner(world, simulator, railway);
        var ids = new[] { souvenir.Id.Value, banner.Id.Value };
        var beforeOpening = world.IdentifierSequence;
        Assert.NotNull(Record.Exception(() => simulator.OpenMuseumExhibition(railway, new[] { foreignArtifact })));
        Assert.NotNull(Record.Exception(() => simulator.OpenMuseumExhibition(railway, new[] { banner.Id.Value, banner.Id.Value })));
        Assert.Equal(beforeOpening, world.IdentifierSequence);

        var transactionCount = world.Transactions.Count;
        simulator.OpenMuseumExhibition(railway, ids);
        var active = Assert.Single(simulator.MuseumExhibitionsOf(railway));
        Assert.Equal(ids, active.ArtifactIds.ToArray());
        Assert.Null(active.ClosedOn);
        Assert.Null(simulator.HistoryTextFor(active.Id, north));
        Assert.Equal(transactionCount, world.Transactions.Count);
        var nextSequence = world.IdentifierSequence;
        Assert.NotNull(Record.Exception(() => simulator.OpenMuseumExhibition(railway, ids)));
        Assert.Equal(nextSequence, world.IdentifierSequence);

        var directory = Directory.CreateTempSubdirectory("terrace-exhibition");
        try
        {
            var path = Path.Combine(directory.FullName, "campaign.json");
            var store = new JsonCampaignStore();
            store.Save(world, path);
            world = store.Load(path);
            simulator = CampaignSimulator.ForLivePilot(world);
            var reopened = Assert.Single(simulator.MuseumExhibitionsOf(railway));
            Assert.Equal(active.Id, reopened.Id);
            Assert.Equal(ids, reopened.ArtifactIds.ToArray());
            simulator.AdvanceTo(world.CurrentDate.AddDays(1));
            simulator.CloseMuseumExhibition(railway, active.Id);

            store.Save(world, path);
            world = store.Load(path);
            simulator = CampaignSimulator.ForLivePilot(world);
            var closed = Assert.Single(simulator.MuseumExhibitionsOf(railway));
            Assert.Equal(active.Id, closed.Id);
            Assert.Equal(active.OpenedOn, closed.OpenedOn);
            Assert.Equal(world.CurrentDate, closed.ClosedOn);
            Assert.Equal(ids, closed.ArtifactIds.ToArray());
            Assert.Empty(simulator.MuseumExhibitionsOf(north));
            Assert.Null(simulator.HistoryTextFor(active.Id, north));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static BannerArtifact MakeBanner(WorldState world, CampaignSimulator simulator, OrganizationId owner) =>
        simulator.CreateBanner(owner, new BannerSpecification("Exhibition cloth", "TERRACE", BannerMaterial.PaintedCloth,
            DesignColour.Red, DesignColour.White, 3, 1, world.Organizations[owner].LeaderId!.Value));
}
