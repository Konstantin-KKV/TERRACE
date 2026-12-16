using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Typeface_paid_on_a_mirrored_layer_survives_a_restylized_reprint_and_a_return_to_standard()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var sim = CampaignSimulator.ForLivePilot(world);
        var owner = new OrganizationId(Guid.Parse("20000000-0000-0000-0000-000000000001"));
        var home = new FixtureId(Guid.Parse("40000000-0000-0000-0000-000000000001"));
        var layer = new DesignElement(DesignElementKind.Text,1,1,1,5,DesignColour.Red,DesignMaterial.Cloth)
            { Text = "ЯaЁž無", LayerId = Guid.NewGuid(), Mirrored = true };
        var first = sim.SaveStandDesign(owner,null,"North bank",StandDesignCatalog.LowerBlock,[layer]);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var prior = File.ReadAllText(path);
            Assert.DoesNotContain("Typeface",prior);
            Assert.Equal(30,JsonNode.Parse(prior)!["FormatVersion"]!.GetValue<int>());
            var original = Assert.Single(store.Load(path).StandDesigns);
            Assert.Equal(StandTypeface.Campaign,Assert.Single(original.Latest.Layers).Typeface);
            var serif = layer with { Typeface = StandTypeface.PTSerif };
            var sans = layer with { Typeface = StandTypeface.IBMPlexSans };
            sim.SaveStandDesign(owner,first.Id,first.Name,StandDesignCatalog.LowerBlock,[serif]);
            var paid = sim.ConfirmChoreography(owner,home,StandDesignCatalog.LayoutIdFor(first.Id,2));
            sim.SaveStandDesign(owner,first.Id,first.Name,StandDesignCatalog.LowerBlock,[sans]);
            sim.SaveStandDesign(owner,first.Id,first.Name,StandDesignCatalog.LowerBlock,[layer]);
            sim.AdvanceTo(world.Fixtures.Single(f => f.Id == home).Date);
            store.Save(world,path);
            var restored = store.Load(path);
            var outcome = Assert.Single(restored.Choreographies);
            Assert.NotNull(outcome.Outcome);
            Assert.Equal(paid.TransactionId,outcome.TransactionId);
            Assert.Equal(2,outcome.Design!.Revision);
            var saved = Assert.Single(restored.StandDesigns);
            Assert.Equal(new[]{layer,serif,sans,layer},saved.Revisions.Select(r => Assert.Single(r.Layers)));
            var receipt = saved.Revisions.Single(r => r.Number == outcome.Design.Revision);
            Assert.Equal(StandTypeface.PTSerif,Assert.Single(receipt.Layers).Typeface);
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(82,json["FormatVersion"]!.GetValue<int>());
            json["FormatVersion"] = 77;
            File.WriteAllText(path,json.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            json["FormatVersion"] = 82;
            var cuts = json["StandDesigns"]![0]!["Revisions"]!;
            cuts[1]!["Layers"]![0]!["Typeface"] = 999;
            File.WriteAllText(path,json.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
            cuts[1]!["Layers"]![0]!["Typeface"] = 0;
            cuts[2]!["Layers"]![0]!["Typeface"] = 0;
            File.WriteAllText(path,json.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
    }
}
