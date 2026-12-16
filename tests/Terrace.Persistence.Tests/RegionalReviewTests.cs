using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class RegionalReviewTests
{
    [Fact]
    public void Repeated_relegation_reaches_the_stands_without_a_player_order_and_the_club_cannot_dictate_a_ruling()
    {
        var starts = CircuitStarts.LinkedOptions();
        var a = starts.First(s => s.City.Name == "Niš").Group;
        var b = starts.First(s => s.City.Name == "Dresden").Group;
        var world = CircuitStarts.CreateLinked(99, a);
        for (int year = 1; year <= 5; year++)
        {
            CampaignSimulator.ForLivePilot(world).AdvanceTo(world.CurrentDate.AddYears(1));
            world.SelectOrganization(year % 2 == 1 ? b : a);
        }
        var sim = CampaignSimulator.ForLivePilot(world);
        var day = new DateOnly(2031, 7, 25);
        sim.AdvanceTo(day.AddDays(-1));
        Assert.Empty(world.ClubTransitions);
        sim.AdvanceTo(day);
        var filing = Assert.Single(world.ClubTransitions);
        var facts = Assert.IsType<RegionalReview>(filing.Regional);
        Assert.Equal((2, 15, 3), (facts.Relegations, facts.HomeVisits, facts.HomeBookings));
        Assert.NotEqual(facts.PreviousDrop, facts.LatestDrop);
        Assert.Null(sim.DomesticInstitutionOf(b));
        Assert.NotNull(sim.DomesticInstitutionOf(a));
        Assert.False(world.ClubCompetitionSuspended(filing.ClubId, day));
        Assert.Single(filing.AccessReviews!);
        Assert.Empty(filing.Credentials);
        world.SelectOrganization(filing.ObserverId);
        Assert.Throws<InvalidOperationException>(() => sim.RequestSupporterCredentials(filing.ObserverId));
        sim.AdvanceTo(filing.TransferOn);
        var changed = Assert.Single(world.ClubTransitions);
        Assert.True(world.ClubCompetitionSuspended(changed.ClubId, world.CurrentDate));
        var cash = world.Organizations[changed.ObserverId].Cash;
        int count = sim.RequestSupporterCredentials(changed.ObserverId);
        Assert.True(count > 0);
        Assert.Equal(cash - count * ClubTransition.CredentialPrice, world.Organizations[changed.ObserverId].Cash);
        Assert.Null(changed.AccessReviews![0].Decision);
        Assert.Throws<InvalidOperationException>(() => sim.RequestSupporterCredentials(changed.ObserverId));
        sim.RequestFederationReview(changed.ObserverId);
        sim.AdvanceTo(day.AddDays(AccessInquiry.CommentDays));
        var ruling = Assert.Single(world.ClubTransitions).AccessReviews![0].Decision!;
        Assert.Null(ruling.Implemented);
        Assert.False(world.ClubCompetitionSuspended(changed.ClubId, world.CurrentDate));
        var path = Path.GetTempFileName();
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world, path, compress: true);
            var active = store.Load(path, out var timings);
            Assert.Equal(64, timings.FormatVersion);
            CampaignSimulator.ForLivePilot(active).AdvanceTo(ruling.EffectiveOn);
            var result = Assert.Single(active.ClubTransitions);
            Assert.Equal(facts, result.Regional);
            Assert.NotNull(result.AccessReviews![0].Decision!.Implemented);
            Assert.Equal(ruling.After, active.AccessOn(result, active.CurrentDate));
            foreach (var invalid in new[] {
                result with { Regional = null },
                result with { Regional = facts with { HomeVisits = facts.HomeVisits + 1 } },
                result with { Regional = facts with { PreviousDrop = facts.LatestDrop } },
                result with { IncomingOwner = "Unrelated buyer" } })
            {
                active.ClubTransitions[0] = invalid;
                store.Save(active, path, compress: true);
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
        }
        finally { File.Delete(path); }
    }
}
