using Terrace.Application;
using Terrace.Core;

namespace Terrace.Simulation.Tests;

public sealed class StandDeploymentTests
{
    [Fact]
    public void Cloth_supports_split_at_holes_and_steps_and_never_hang_from_a_flag_or_card()
    {
        var sheet = new StandDeployment(["RYY.WW", "RRR.WW", "R..WWW"],
            (r,c) => r == 0 && c == 1 ? DesignMaterial.Card : DesignMaterial.Cloth,
            (r,c) => r == 0 && c == 2 ? DesignElementKind.Flags : null);
        Assert.Equal(new StandDeployment.ClothLine[] { new(0,0,0), new(0,4,5), new(1,1,2), new(2,3,3) },
            sheet.ClothLines.ToArray());
        Assert.False(sheet.UpperHem(2,4));
        Assert.False(sheet.Sewn(0,1));
        Assert.False(sheet.Sewn(0,2));
        Assert.True(sheet.Sewn(1,1));
        Assert.True(sheet.Sewn(1,2));
        Assert.Empty(new StandDeployment(["RR"], (_,_)=>DesignMaterial.Foil, null).ClothLines.ToArray());
    }

    [Fact]
    public void A_partial_cloth_run_stops_at_its_recorded_roll_with_no_support_over_the_gap()
    {
        var sheet = new StandDeployment([".RRR.R", ".RRR.R"], (_,_)=>DesignMaterial.HeavyFabric, null);
        var first = sheet.ClothLines[0];
        var second = sheet.ClothLines[1];
        Assert.Equal(1, sheet.LineEnd(first,0));
        Assert.Equal(2.5f, sheet.LineEnd(first,.375f));
        Assert.Equal(4, sheet.LineEnd(first,1));
        Assert.Equal(5, sheet.LineEnd(second,.75f));
        Assert.Equal(5.5f, sheet.LineEnd(second,.875f));
    }

    [Fact]
    public void Reaction_has_a_grounded_delay_and_landing_and_is_repeatable_when_seeking()
    {
        Assert.Equal(0, StandCueFrame.Jump(.04f, .4f, 1, 4));
        Assert.Equal(0, StandCueFrame.Jump(.2f, 0, 1, 4));
        Assert.Equal(0, StandCueFrame.Jump(1, .6f, 1, 4));
        Assert.Equal(0, StandCueFrame.Jump(.08f, 0, 0, 4));
        float first = StandCueFrame.Jump(.08f, 0, 1, 4);
        Assert.InRange(first, .09f, .094f);
        Assert.Equal(first * .5f, StandCueFrame.Jump(.08f, 0, .5f, 4));
        for (int i = 0; i <= 100; ++i)
            Assert.InRange(StandCueFrame.Jump(i/100f, .29f, 1.5f, 5), 0, .0941f);
        Assert.Equal(first, StandCueFrame.Jump(.08f, 0, 1, 4));
    }

    [Fact]
    public void Flag_follows_a_straight_pole_while_its_free_corner_moves()
    {
        var top = StandDeployment.Piece(DesignMaterial.Cloth,true,0,0,.4f,1);
        var foot = StandDeployment.Piece(DesignMaterial.Cloth,true,0,1,.4f,1);
        var mid = StandDeployment.Piece(DesignMaterial.Cloth,true,0,.5f,.4f,1);
        Assert.Equal((foot.X+top.X)*.5f,mid.X,.00001f);
        Assert.Equal((foot.Y+top.Y)*.5f,mid.Y,.00001f);
        var tip = StandDeployment.Piece(DesignMaterial.Cloth,true,1,1,.4f,1);
        Assert.NotEqual(tip,StandDeployment.Piece(DesignMaterial.Cloth,true,1,1,.4f,2));
        Assert.Equal(tip,StandDeployment.Piece(DesignMaterial.Cloth,true,1,1,.4f,1));
    }

    [Theory]
    [InlineData(DesignMaterial.Card)]
    [InlineData(DesignMaterial.Foil)]
    [InlineData(DesignMaterial.Paper)]
    public void Lower_edge_keeps_both_grips_during_lift_and_lowering(DesignMaterial stock)
    {
        foreach (var u in new[] { .12f, .5f, .88f })
        {
            var anchor = StandDeployment.Piece(stock, false, u, 1, .77f, 0);
            foreach (var t in new[] { 0f, .25f, .6f, 1.04f, 1, .6f, 0 })
            {
                Assert.Equal(anchor, StandDeployment.LiftPanel(stock, u, 1, .77f, 7*t, t));
                var top = StandDeployment.LiftPanel(stock, u, 0, .77f, 7*t, t);
                Assert.True(top.Y < anchor.Y);
                Assert.InRange(top.X, -.1f, 1.1f);
            }
        }
        var lifted = StandDeployment.LiftPanel(stock, .5f, 0, .77f, .25f, 1);
        var folded = StandDeployment.LiftPanel(stock, .5f, 0, .77f, .25f, 0);
        Assert.True(lifted.Y + .55f < folded.Y);
    }

    [Fact]
    public void Rigid_card_bows_less_than_paper_or_foil_on_the_same_tread()
    {
        static float Bow(DesignMaterial material)
        {
            float Height(float u) => StandDeployment.Piece(material,false,u,.5f,.4f,0).Y;
            return Math.Abs(Height(.5f) - (Height(0)+Height(1))*.5f);
        }
        Assert.True(Bow(DesignMaterial.Card)<Bow(DesignMaterial.Paper));
        Assert.True(Bow(DesignMaterial.Paper)<Bow(DesignMaterial.Foil));
    }

    [Fact]
    public void Mixed_cloth_meets_at_a_common_seam_including_a_blank_corner()
    {
        var sheet = new StandDeployment(["RW",".R"], (_,c) => c == 0 ? DesignMaterial.HeavyFabric : DesignMaterial.Cloth, null);
        Assert.Equal(1f, sheet.FabricLoad(0,0));
        Assert.Equal(.5f, sheet.FabricLoad(.5f,0));
        Assert.Equal(1f/3, sheet.FabricLoad(.5f,.5f),.00001f);
        Assert.Equal(0f, sheet.FabricLoad(1,1));
        Assert.Equal(sheet.FabricLoad(.49999f,.4f), sheet.FabricLoad(.50001f,.4f),.0001f);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(.1f)]
    [InlineData(.5f)]
    [InlineData(.667f)]
    [InlineData(1)]
    public void Cloth_consumes_exactly_the_printed_area_even_when_offset(float extent)
    {
        string[] pattern = ["....R..", "...RRR.", "...RRRR"];
        var roll = new StandDeployment(pattern, (_, _) => DesignMaterial.HeavyFabric, null);
        float opened = 0;
        for (int r = 0; r < 3; r++)
            for (int c = 0; c < 7; c++)
            {
                float visible = roll.Fraction(r, c, extent);
                if (pattern[r][c] == '.') Assert.Equal(0, visible);
                opened += visible;
            }
        Assert.Equal(8 * extent, opened, 0.00001f);
        Assert.Equal(roll.Fraction(0, 4, extent), roll.Fraction(2, 4, extent));
    }

    [Fact]
    public void Camera_tracks_printed_bounds_across_gaps_and_blank_margins()
    {
        var sheet = new StandDeployment(["..Y..YY."], (_, _) => DesignMaterial.Paper, null);
        Assert.Equal((0f, 1f), sheet.HorizontalBounds(0));
        Assert.Equal((.25f, .375f), sheet.HorizontalBounds(1 / 3f));
        Assert.Equal((.25f, .875f), sheet.HorizontalBounds(1));
    }

    [Fact]
    public void Separate_flags_and_cards_lift_whole_in_the_same_order_after_reload()
    {
        static StandDeployment Sheet() => new(["BBBB", "YYYY", "WWWW"], (r, _) => r == 1 ? DesignMaterial.Foil : DesignMaterial.Cloth,
            (r, _) => r == 1 ? DesignElementKind.Cards : DesignElementKind.Flags);
        var first = Sheet();
        var second = Sheet();
        for (int n = 0; n <= 12; n++)
        {
            int lifted = 0;
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 4; c++)
                {
                    float value = first.Fraction(r, c, n / 12f);
                    Assert.True(value is 0 or 1);
                    Assert.Equal(value, second.Fraction(r, c, n / 12f));
                    Assert.True(first.Fraction(r, c, (n - 1) / 12f) <= value);
                    lifted += (int)value;
                }
            Assert.Equal(n, lifted);
        }
    }

    [Fact]
    public void Withdrawn_or_failed_projections_raise_nothing_even_in_a_mixed_design()
    {
        var sheet = new StandDeployment(["RYY"], (_, c) => c == 0 ? DesignMaterial.Paper : DesignMaterial.Cloth, null);
        var withdrawn = StandProjection.FromRecord(null, 2, 20, [], true);
        var outcome = new ChoreographyOutcome(default, ChoreographyResult.NotDisplayed, [], [], default, null);
        var failed = StandProjection.FromRecord(outcome, 2, 20, [new CharacterId(Guid.NewGuid())], false);
        for (int c = 0; c < 3; c++)
        {
            Assert.Equal(0, sheet.Fraction(0, c, withdrawn.Extent));
            Assert.Equal(0, sheet.Fraction(0, c, failed.Extent));
        }
        Assert.Throws<ArgumentException>(() => new StandDeployment(["R", "RR"], null, null));
    }
}
