using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Settling_a_personal_stub_does_not_consume_group_stock_or_mask_a_damaged_receipt()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        var group = world.SelectedOrganizationId!.Value;
        var artist = world.Organizations[group].Members.Keys.First();
        var design = sim.SaveStandDesign(group, null, "North", StandSurface.LowerId,
            [new(DesignElementKind.Cards, 0, 0, 2, 5, DesignColour.Red, DesignMaterial.Card)
                { SecondaryColour = DesignColour.White }], artist);
        var proof = new GoodsProof(design.Id, 1, GoodsKind.Patch, false,
            DesignColour.Red, DesignColour.White, "Наш сектор", artist);
        var order = sim.CommissionGoods(sim.QuoteGoods(group, proof, 3), true);
        sim.BeginPersonalCareer(Nikita);
        sim.BookPersonalTrip(sim.UpcomingPersonalFixtures().First().Id, PersonalTravel.HomeTicket);
        sim.AdvanceTo(new DateOnly(2026, 7, 15));
        var lot = Assert.Single(Assert.Single(world.GoodsRuns).Lots);
        var stub = Assert.Single(sim.PersonalTickets()).Stub;
        var auction = sim.OfferTicketForCharity(stub.Id, StubReserve.Open);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world, path, compress: true);
            var active = store.Load(path);
            var live = CampaignSimulator.ForLivePilot(active);
            live.SetPersonalMode(false);
            live.AdvanceTo(auction.Ends());
            var grant = Assert.Single(active.Career!.Charity!.Auctions).Result;
            Assert.NotNull(grant);
            Assert.True(grant.Amount > 0);
            store.Save(active, path);
            var copy = store.Load(path);
            var job = Assert.Single(copy.GoodsRuns);
            Assert.Equal((order.Id, 3, proof), (job.Id, job.Stock, job.Proof));
            Assert.Equal(lot.Items, Assert.Single(job.Lots).Items);
            Assert.Equal(grant, Assert.Single(copy.Career!.Charity!.Auctions).Result);
            Assert.Equal(active.Transactions, copy.Transactions);
            var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            Assert.Equal(59, root["FormatVersion"]!.GetValue<int>());
            foreach (var missing in new[] { "stock", "fund", "version" })
            {
                var broken = root.DeepClone().AsObject();
                if (missing == "stock") Assert.True(broken.Remove("GoodsRuns"));
                if (missing == "fund") Assert.True(broken["PersonalCareer"]!.AsObject().Remove("Charity"));
                if (missing == "version") broken["FormatVersion"] = 58;
                File.WriteAllText(path, broken.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
        });
    }
}
