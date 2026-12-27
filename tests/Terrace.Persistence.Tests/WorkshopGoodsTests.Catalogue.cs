using Terrace.Core;

namespace Terrace.Persistence.Tests;

public sealed partial class WorkshopGoodsTests
{
    [Fact]
    public void Catalogue_accepts_only_cut_and_size_ignoring_user_proofs_and_imprints()
    {
        var (_,_,_,original)=Start();
        var cuts=new HashSet<GoodsBlank>();
        foreach (var kind in Enum.GetValues<GoodsKind>())
        foreach (var large in new[]{true,false})
        {
            var proof=original with { Kind=kind, Large=large };
            var other=proof with { Caption="Private workshop name", Revision=999, Design=default, Maker=default,
                Field=DesignColour.Blue, Band=DesignColour.Black, Imprint=new EventId(Guid.NewGuid()),
                Fixture=new FixtureId(Guid.NewGuid()), Issue=new FanzineIssueId(Guid.NewGuid()) };
            var blank=GoodsBlank.From(proof);
            Assert.Equal(blank,GoodsBlank.From(other));
            Assert.Equal(GoodsRate.Pilot(proof),blank.Rate);
            Assert.True(cuts.Add(blank));
        }
        Assert.Equal(16,cuts.Count);
        Assert.Throws<ArgumentOutOfRangeException>(()=>GoodsRate.Stock((GoodsKind)912,true));
    }
}
