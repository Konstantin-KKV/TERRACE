using Terrace.Application;
using Terrace.Core;

namespace Terrace.Simulation.Tests;

public sealed class StandDeploymentTests
{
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
