using Terrace.Application;
using Terrace.Core;

namespace Terrace.Simulation.Tests;

public sealed class WorkshopDraftTests
{
    private readonly string _folder = Path.Combine(AppContext.BaseDirectory,"WorkshopDraftTests",Guid.NewGuid().ToString("N"));

    [Fact]
    public void Unsaved_credit_roundtrips_but_cannot_replace_the_artist_of_an_existing_project()
    {
        var revision = Draft();
        var blank = revision with { Origin = revision.Origin with { Design = null, Revision = 0 } };
        var signed = blank with { Signatory = Guid.NewGuid() };
        Assert.False(signed.SameContent(blank));
        Assert.True(signed.Checkpoint(_folder));
        Assert.False((revision with { Signatory = signed.Signatory }).Checkpoint(_folder));
        Assert.False((blank with { Signatory = Guid.Empty }).Checkpoint(_folder));
        Assert.True(signed.SameContent(WorkshopDraft.Read(_folder,blank.Origin)!));
    }

    private static WorkshopDraft Draft()
    {
        var owner = new WorkshopOrigin(1,438,Guid.NewGuid(),Guid.NewGuid(),2);
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var shape = new DesignElement(DesignElementKind.Shape,0,1,3,3,DesignColour.White,DesignMaterial.Cloth)
            { Shape = DesignShape.Diamond, LayerId = first, Mirrored = true, QuarterTurns = 1 };
        return new WorkshopDraft(owner,new DateOnly(2026,7,5),"Север / North",StandDesignCatalog.LowerBlock,
            [shape,shape with { LayerId = second, Hidden = true }],1,[first],[first,second]);
    }

    [Fact]
    public void Draft_recovery_preserves_style_and_original_unprintable_letters()
    {
        var seed = Draft();
        var cut = seed.Layers[0] with { Kind = DesignElementKind.Text, Text = "ǿЯΩ漢", Shape = null, Typeface = StandTypeface.PTSerif };
        var original = seed with { Layers = [cut,seed.Layers[1]] };
        Assert.True(original.Checkpoint(_folder));
        var invalid = original with { Layers = [cut with { Typeface = (StandTypeface)222 }, seed.Layers[1]] };
        Assert.False(invalid.Checkpoint(_folder));
        var copy = Assert.IsType<WorkshopDraft>(WorkshopDraft.Read(_folder,original.Origin));
        Assert.True(original.SameContent(copy));
        Assert.False(original.SameContent(original with { Layers = [cut with { Typeface = StandTypeface.PTSans }, seed.Layers[1]] }));
    }

    [Fact]
    public void Restore_keeps_layer_marks_and_identity_and_requires_the_same_scope()
    {
        var original = Draft();
        Assert.True(original.Checkpoint(_folder));
        var key = original.Origin;
        var copy = Assert.IsType<WorkshopDraft>(WorkshopDraft.Read(_folder,key));
        Assert.True(original.SameContent(copy));
        Assert.Equal(original.EditedOn, copy.EditedOn);
        foreach (var other in new[] { key with { Slot = 2 }, key with { Seed = 1 }, key with { Organization = Guid.NewGuid() },
            key with { Design = null, Revision = 0 }, key with { Revision = 3 } })
            Assert.Null(WorkshopDraft.Read(_folder,other));
        var changed = original with { Title = "Next", Selected = 0 };
        Assert.True(changed.Checkpoint(_folder));
        Assert.True(changed.SameContent(WorkshopDraft.Read(_folder,key)!));
        WorkshopDraft.Retire(_folder,key);
        Assert.Null(WorkshopDraft.Read(_folder,key));
    }

    [Fact]
    public void A_bad_edit_preserves_the_last_usable_cut_and_invalid_files_are_ignored()
    {
        var original = Draft();
        Assert.True(original.Checkpoint(_folder));
        var layer = original.Layers[0];
        foreach (var bad in new[]
        {
            original with { Sector = "missing" }, original with { Selected = 9 }, original with { Layers = [layer,layer] },
            original with { Linked = [Guid.NewGuid()] }, original with { Locked = [original.Locked[0],original.Locked[0]] },
            original with { Layers = [layer with { Row = int.MaxValue },original.Layers[1]] },
            original with { Layers = [layer with { StencilId = "bad-resource" },original.Layers[1]] }
        }) Assert.False(bad.Checkpoint(_folder));
        Assert.True(original.SameContent(WorkshopDraft.Read(_folder,original.Origin)!));
        var path = Directory.GetFiles(_folder,"*.json").Single();
        File.WriteAllText(path,"{");
        Assert.Null(WorkshopDraft.Read(_folder,original.Origin));
        File.WriteAllBytes(path,new byte[65537]);
        Assert.Null(WorkshopDraft.Read(_folder,original.Origin));
    }
}
