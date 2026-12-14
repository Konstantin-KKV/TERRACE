using Terrace.Application;
using Terrace.Core;

namespace Terrace.Simulation.Tests;

public class EndAtmosphereTests
{
    private static readonly FixtureId Game = new(Guid.Parse("0a81132b-1580-44bb-8c3f-7a201661e38a"));

    [Fact]
    public void Adjacent_faces_do_not_repeat_even_with_a_weighted_seasonal_palette()
    {
        int[] palette = [20, 20, 15, 16, 22, 23, 24, 25, 16];
        ulong blocked = 0;
        foreach (var face in new[] {20, 15, 16, 22, 23, 24}) blocked |= 1UL << face;
        for (uint site = 0; site < 100; site++)
            Assert.Equal(25, EndAtmosphere.SelectPose(palette, site, blocked));
        Assert.Equal(20, EndAtmosphere.SelectPose(palette, 0, ulong.MaxValue));
        Assert.Equal(15, EndAtmosphere.SelectPose(palette, 2, 0));
    }

    [Fact]
    public void Central_rows_fill_earlier_without_reshuffling_departing_spectators()
    {
        Assert.True(EndAtmosphere.BankDensity(.4f,.5f,.5f) > EndAtmosphere.BankDensity(.4f,1,.5f));
        Assert.True(EndAtmosphere.BankDensity(.4f,.5f,.5f) > EndAtmosphere.BankDensity(.4f,.5f,0));
        foreach (var x in new[] {-.5f,0,.25f,.5f,1,1.5f})
            foreach (var depth in new[] {0,.5f,1})
            {
                float previous = 0;
                Assert.Equal(0f,EndAtmosphere.BankDensity(0,x,depth));
                for (int step = 1; step <= 20; step++)
                {
                    float next = EndAtmosphere.BankDensity(step*.05f,x,depth);
                    Assert.InRange(next,previous,1f);
                    previous = next;
                }
                Assert.Equal(1f,previous);
            }
    }

    [Fact]
    public void RanksFillInPlaceWithLocalClustersAndPredictableVacancies()
    {
        var bank = EndAtmosphere.ForFixture(Game, null, null, false);
        var sites = from r in Enumerable.Range(0, 40) from c in Enumerable.Range(0, 100) select (r, c);
        int half = 0, pairs = 0;
        foreach (var (r, c) in sites)
        {
            Assert.False(bank.Occupied(r,c,0));
            Assert.True(bank.Occupied(r,c,1));
            Assert.Equal(bank.Site(r,c), (bank with { GroupPresent = 200 }).Site(r,c));
            Assert.False(bank.Occupied(r,c,.2f) && !bank.Occupied(r,c,.7f));
            if (!bank.Occupied(r,c,.5f)) continue;
            half++;
            if (bank.Occupied(r,c+1,.5f)) pairs++;
        }
        Assert.InRange(half, 1800, 2200);
        Assert.InRange((float)pairs / half, .53f, .8f);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(10)]
    [InlineData(50)]
    [InlineData(200)]
    public void BackgroundDoesNotManufactureAttendanceOrDependOnGroupSize(int n)
    {
        var group = Enumerable.Range(0,n).Select(_ => new CharacterId(Guid.NewGuid())).ToArray();
        var unknown = EndAtmosphere.ForFixture(Game, null, null, false);
        var recorded = EndAtmosphere.ForFixture(Game, new MatchdayOutcome(default, n, group, [], default), null, false);
        Assert.Null(unknown.GroupPresent);
        Assert.Equal(n, recorded.GroupPresent);
        Assert.Null(recorded.GroundAttendance);
        Assert.Null(recorded.OtherGroups);
        Assert.Null(recorded.Holders);
        foreach (var away in new[] { false, true })
        {
            var match = recorded.Density(EndPhase.Match, away);
            Assert.Equal(0f, recorded.Density(EndPhase.Closed, away));
            Assert.InRange(match, .01f, .99f);
            Assert.True(recorded.Density(EndPhase.Arrival, away) < match);
            Assert.True(recorded.Density(EndPhase.Departure, away) < match);
            Assert.Equal(unknown.Density(EndPhase.Match, away), match);
        }
    }

    [Fact]
    public void HistoricalClothRequiresAnAppearanceByThatGroupAtThatMatch()
    {
        var group = new OrganizationId(Guid.NewGuid());
        var flag = new BannerArtifact(new BannerId(Guid.NewGuid()), "End", group, default, default, "STAND",
            default, default, default, 5, 1, 0, Guid.NewGuid(), default)
            { Bookings = [new BannerBooking(Game, default, default)] };
        Assert.Same(flag, Assert.Single(EndAtmosphere.ClothAt([flag], group, Game, false)));
        Assert.Empty(EndAtmosphere.ClothAt([flag], group, Game, true));
        var raised = flag with { Appearances = [new BannerAppearance(Game, default, MatchdayVenue.Away,
            "Park", "City", 2, 0, 100, null, default)] };
        Assert.Empty(EndAtmosphere.ClothAt([raised], group, new FixtureId(Guid.NewGuid()), true));
        Assert.Empty(EndAtmosphere.ClothAt([raised], new OrganizationId(Guid.NewGuid()), Game, true));
        Assert.Same(raised, Assert.Single(EndAtmosphere.ClothAt([raised], group, Game, true)));
    }

    [Fact]
    public void JointDeploymentIsNotAVisit()
    {
        var result = new ChoreographyOutcome(default, ChoreographyResult.Partial,
            [new(Guid.NewGuid()), new(Guid.NewGuid())], [new(Guid.NewGuid())], default, null);
        var partner = EndAtmosphere.ForFixture(Game, null, result, true);
        Assert.Equal(1, partner.Holders);
        Assert.Equal(2, partner.PartnerHolders);
        Assert.Null(partner.GroupPresent);
        Assert.Null(partner.EligibleForVisit);
    }
}
