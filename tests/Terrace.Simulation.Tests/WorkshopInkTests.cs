using Terrace.Application;
using Terrace.Core;

namespace Terrace.Simulation.Tests;

public sealed class WorkshopInkTests
{
    private static readonly OrganizationId Owner = new(Guid.NewGuid());
    private static readonly DesignElement Cut = new(DesignElementKind.Cards,0,0,2,4,DesignColour.Blue,DesignMaterial.Card)
        { LayerId = Guid.NewGuid(),LayerName = "Dawn / Заря",SecondaryColour = DesignColour.Yellow,TransparencyPercent = 25 };

    private static StandDesign Document(params DesignElement[] revisions) =>
        new StandDesign(new StandDesignId(Guid.NewGuid()),Owner,"Workshop",null,new DateOnly(2026,7,1))
        {
            Revisions = revisions.Select((layer,i) => new StandDesignRevision(i+1,new DateOnly(2026,7,1),
                "A","Sector",4,12,48,[layer],new EventId(Guid.NewGuid()))).ToArray()
        };

    [Fact]
    public void The_owner_and_the_latest_saved_name_determine_availability()
    {
        var other = Document(Cut) with { OwnerId = new OrganizationId(Guid.NewGuid()) };
        var revised = Document(Cut,Cut with { Colour = DesignColour.Orange });
        var cleared = Document(Cut,Cut with { LayerName = null });
        var preset = Assert.Single(WorkshopInk.Available(Owner,[other,Document(),cleared,revised]));
        Assert.Equal(revised.Id,preset.Design);
        Assert.Equal(Cut.LayerId,preset.Cut);
        Assert.Equal(2,preset.Revision);
        Assert.Equal(DesignColour.Orange,preset.Colour);
        Assert.Equal(DesignColour.Blue,revised.Revisions[0].Layers[0].Colour);
    }

    [Fact]
    public void Only_compatible_colours_and_coverage_transfer_to_an_independent_target()
    {
        var pair = Assert.Single(WorkshopInk.Available(Owner,[Document(Cut)]));
        var letters = new DesignElement(DesignElementKind.Text,2,3,1,6,DesignColour.Green,DesignMaterial.Cloth)
            { Text = "БЕРЕГ",LayerName = "Ink",LayerId = Guid.NewGuid(),Mirrored = true };
        Assert.Equal(letters with { Colour = DesignColour.Blue,TransparencyPercent = 25 },pair.Transfer(letters));
        var flags = new DesignElement(DesignElementKind.Flags,1,3,2,3,DesignColour.Orange,DesignMaterial.Foil)
            { LayerId = Guid.NewGuid(),SecondaryColour = DesignColour.Red,StencilId = "flags-v1",Hidden = true };
        Assert.Equal(flags with { Colour = DesignColour.Blue,SecondaryColour = DesignColour.Yellow,TransparencyPercent = 25 },
            pair.Transfer(flags));
        var one = Assert.Single(WorkshopInk.Available(Owner,[Document(letters)]));
        Assert.Equal(flags with { Colour = DesignColour.Green },one.Transfer(flags));
    }
}
