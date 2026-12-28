using Terrace.Application;
using Terrace.Core;

namespace Terrace.Simulation.Tests;

public sealed class LetteringProofTests
{
    private static readonly StandSector Sector = StandDesignCatalog.FindSector(StandDesignCatalog.LowerBlock)!;
    private static readonly DesignElement Line = new(DesignElementKind.Text,1,1,1,3,DesignColour.Orange,DesignMaterial.Cloth)
        { Text = "Я A" };

    [Fact]
    public void Mixed_scripts_keep_paid_cell_offsets_after_rotation_and_mirroring()
    {
        const string text="ЎЇЂћŠǿΩ📷ЖAЪ";
        Assert.Equal(12,text.Length);
        foreach (var turn in new[]{0,1,2,3})
        foreach (var flip in new[]{true,false})
        {
            var line=Line with {Row=0,Column=0,Text=text,Width=turn%2==0?4:3,Height=turn%2==0?3:4,
                Mirrored=flip,QuarterTurns=turn};
            Assert.Null(StandDesignGeometry.ElementProblem(line,4,4));
            var printed=(from r in Enumerable.Range(0,line.Height) from c in Enumerable.Range(0,line.Width)
                select StandDesignGeometry.Letter(line,r,c)!.Value).ToArray();
            Assert.Equal(text.Order(),printed.Order());
            Assert.Equal(text,line.Text);
        }
        foreach(var broken in new[]{"A\ud83d","\udcf7A","\ud83dB"})
            Assert.NotNull(StandDesignGeometry.ElementProblem(Line with {Text=broken},4,4));
        var longLine=Line with {Row=0,Column=0,Width=12,Height=4,Text=new string('Я',46)+"📷"};
        Assert.Null(StandDesignGeometry.ElementProblem(longLine,4,12));
        Assert.NotNull(StandDesignGeometry.ElementProblem(longLine with {Text=longLine.Text+"A"},4,12));
    }

    private static LetteringProof Check(params DesignElement[] cuts) =>
        LetteringProof.Inspect(Sector,cuts,color => color == DesignColour.Orange ? 2 : 5,c => c != '無',12);

    [Fact]
    public void Text_measures_use_the_transformed_visible_cells_without_modifying_the_design()
    {
        var line = Line with { Text = "Я 無", Mirrored = true, Column = 0 };
        var cover = new DesignElement(DesignElementKind.Cards,1,2,1,1,DesignColour.Black,DesignMaterial.Card);
        var obscured = Check(line,cover);
        Assert.Equal(1,obscured.Printed);
        Assert.Equal(1,obscured.Covered);
        Assert.Equal(1,obscured.OnEdge);
        Assert.Equal(1,obscured.MissingGlyphs);
        Assert.Equal(1,obscured.LowContrast);
        Assert.True(obscured.Small);
        Assert.Equal(2,Check(cover,line).Printed);
        Assert.Equal(2,Check(line,cover with { Hidden = true }).Printed);
        Assert.Equal("Я 無",line.Text);
        Assert.Equal(0,Check(line with { Hidden = true }).Printed);
    }

    [Fact]
    public void Gaps_are_separate_from_overlap_and_unprintable_drafts_are_skipped()
    {
        var faded = Check(Line with { TransparencyPercent = 100 });
        Assert.Equal(2,faded.Gaps);
        Assert.Equal(0,faded.Covered);
        Assert.False(faded.Small);
        Assert.Equal(0,Check(Line with { Row = int.MaxValue }).Printed);
        var rotated = Line with { QuarterTurns = 1, Width = 1, Height = 3, Colour = DesignColour.Black };
        var proof = LetteringProof.Inspect(Sector,[rotated],_ => 7,_ => true,24);
        Assert.Equal(2,proof.Printed);
        Assert.Equal(1,proof.OnEdge);
        Assert.Equal(0,proof.LowContrast);
        Assert.False(proof.Small);
    }

    [Fact]
    public void Glyph_checks_follow_the_face_of_each_visible_cut_and_reject_non_text_styles()
    {
        var first = Line with { Typeface = StandTypeface.PTSans, QuarterTurns = 1, Width = 1, Height = 3 };
        var second = Line with { Typeface = StandTypeface.PTSerif, Column = 4, Mirrored = true };
        var proof = LetteringProof.Inspect(Sector,[first,second,Line with { Hidden = true }],_ => 7,
            (style,c) => style == StandTypeface.PTSerif || c == 'Я',24);
        Assert.Equal(4,proof.Printed);
        Assert.Equal(1,proof.MissingGlyphs);
        Assert.NotNull(StandDesignGeometry.ElementProblem(second with { Kind = DesignElementKind.Flags },6,16));
        Assert.NotNull(StandDesignGeometry.ElementProblem(second with { Typeface = (StandTypeface)(-1) },6,16));
    }
}
