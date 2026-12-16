using System.Text.Json;
using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class LayerNameTests
{
    private static readonly OrganizationId Owner = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly FixtureId Home = new(Guid.Parse("40000000-0000-0000-0000-000000000001"));
    private static readonly DesignElement Cut = new(DesignElementKind.Cards,0,0,2,3,DesignColour.White,DesignMaterial.Card);
    private readonly string _path = Path.Combine(AppContext.BaseDirectory, $"layer-{Guid.NewGuid():N}.json");

    [Fact]
    public void Null_name_keeps_previous_legacy_and_identified_bytes_and_reader_version()
    {
        var old = new { Cut.Kind,Cut.Row,Cut.Column,Cut.Height,Cut.Width,Cut.Colour,Cut.Material,Cut.SecondaryColour,Cut.Text,Cut.Shape };
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(old),JsonSerializer.SerializeToUtf8Bytes(Cut));
        var layer = Cut with { LayerId = Guid.NewGuid(),LayerName = null };
        var identified = new { Cut.Kind,Cut.Row,Cut.Column,Cut.Height,Cut.Width,Cut.Colour,Cut.Material,layer.LayerId,Cut.SecondaryColour,Cut.Text,Cut.Shape };
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(identified),JsonSerializer.SerializeToUtf8Bytes(layer));
        var world = CampaignFactory.CreateNewCampaign();
        new CampaignSimulator(world).SaveStandDesign(Owner,null,"Original",StandDesignCatalog.LowerBlock,[layer]);
        var store = new JsonCampaignStore();
        store.Save(world,_path);
        var original = File.ReadAllBytes(_path);
        var json = JsonNode.Parse(original)!;
        Assert.Equal(29,json["FormatVersion"]!.GetValue<int>());
        json["StandDesigns"]![0]!["Revisions"]![0]!["Layers"]![0]!["LayerName"] = null;
        File.WriteAllText(_path,json.ToJsonString());
        var restored = store.Load(_path);
        store.Save(restored,_path);
        Assert.Equal(original,File.ReadAllBytes(_path));
    }

    [Fact]
    public void A_name_survives_its_later_removal_without_rewriting_paid_artwork()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var layer = Cut with { LayerId = Guid.NewGuid() };
        var design = sim.SaveStandDesign(Owner,null,"North bank",StandDesignCatalog.LowerBlock,[layer]);
        var paid = sim.ConfirmChoreography(Owner,Home,StandDesignCatalog.LayoutIdFor(design.Id,1));
        var named = layer with { LayerName = "Край / North" };
        sim.SaveStandDesign(Owner,design.Id,design.Name,StandDesignCatalog.LowerBlock,[named]);
        sim.SaveStandDesign(Owner,design.Id,design.Name,StandDesignCatalog.LowerBlock,[layer]);
        var store = new JsonCampaignStore();
        store.Save(world,_path);
        var json = JsonNode.Parse(File.ReadAllText(_path))!;
        Assert.Equal(47,json["FormatVersion"]!.GetValue<int>());
        var restored = store.Load(_path);
        var cuts = Assert.Single(restored.StandDesigns).Revisions.Select(r => Assert.Single(r.Layers)).ToArray();
        Assert.Equal(new[]{layer,named,layer},cuts);
        var order = Assert.Single(restored.Choreographies);
        Assert.Equal(paid.TransactionId,order.TransactionId);
        Assert.Equal(paid.Pattern,order.Pattern);
        Assert.Equal(1,order.Design!.Revision);
        json["FormatVersion"] = 46;
        File.WriteAllText(_path,json.ToJsonString());
        Assert.Throws<InvalidDataException>(() => store.Load(_path));
        json["FormatVersion"] = 47;
        json["StandDesigns"]![0]!["Revisions"]![1]!["Layers"]![0]!["LayerName"] = "Unsafe\nlabel";
        File.WriteAllText(_path,json.ToJsonString());
        Assert.Throws<InvalidDataException>(() => store.Load(_path));
    }

    [Fact]
    public void A_named_cut_requires_a_stable_id_and_a_bounded_single_line()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        foreach (var name in new[] { "", " ", " untrimmed", "line\nbreak", "\u202Eforce", new string('X',33) })
            Assert.Throws<InvalidOperationException>(() => sim.SaveStandDesign(Owner,null,"Test",StandDesignCatalog.LowerBlock,
                [Cut with { LayerId = Guid.NewGuid(),LayerName = name }]));
        Assert.Throws<InvalidOperationException>(() => sim.SaveStandDesign(Owner,null,"Test",StandDesignCatalog.LowerBlock,
            [Cut with { LayerName = "missing identity" }]));
        Assert.Empty(world.StandDesigns);
    }
}
