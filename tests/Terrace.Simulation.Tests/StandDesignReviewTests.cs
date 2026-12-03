using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class StandDesignReviewTests
{
    private static readonly OrganizationId NorthStand = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId RailwayTerrace = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly FixtureId Home = new(Guid.Parse("40000000-0000-0000-0000-000000000001"));

    [Fact]
    public void A_full_joint_design_reserves_a_place_for_its_partner()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var unattached = world.Characters.Keys.Where(id => world.Organizations.Values.All(organization => !organization.Members.ContainsKey(id)))
            .OrderBy(id => id.Value).Take(6).ToList();
        foreach (var character in unattached)
            simulator.RecruitMember(NorthStand, character);

        var layer = new DesignElement(DesignElementKind.Cards, 0, 0, 4, 12, DesignColour.Red, DesignMaterial.Card);
        var asset = simulator.SaveStandDesign(NorthStand, null, "Red block", StandDesignCatalog.LowerBlock, new[] { layer });
        var layoutId = StandDesignCatalog.LayoutIdFor(asset.Id, 1);
        var preview = Assert.Single(simulator.PreviewChoreographyOptions(NorthStand, Home),
            option => option.PartnerId == RailwayTerrace && option.Layout.Id == layoutId);
        Assert.Equal((7, 1), (preview.OrganizerParticipants, preview.PartnerParticipants));
        Assert.Equal(ProposalResponse.Accepted, simulator.ProposeJointChoreography(NorthStand, Home, layoutId, RailwayTerrace).Response);

        simulator.AdvanceTo(new DateOnly(2026, 7, 10));
        var outcome = Assert.Single(world.Choreographies).Outcome!;
        Assert.Equal((7, 1), (outcome.OrganizerParticipants.Count, outcome.PartnerParticipants.Count));
        Assert.Equal(ChoreographyResult.Complete, outcome.Result);
        Assert.Equal(preview.ProjectedQuality, outcome.Quality);
        Assert.Equal(6, simulator.OrganizationRelationshipBetween(NorthStand, RailwayTerrace)!.Trust);
    }

    [Fact]
    public void An_out_of_bounds_layer_cannot_wrap_to_a_false_position()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var impossible = new DesignElement(DesignElementKind.Cards, int.MaxValue, 0, 2, 1, DesignColour.Red, DesignMaterial.Card);
        var before = (world.IdentifierSequence, world.History.Count);
        Assert.Throws<InvalidOperationException>(() =>
            simulator.SaveStandDesign(NorthStand, null, "Impossible", StandDesignCatalog.LowerBlock, new[] { impossible }));
        Assert.Empty(world.StandDesigns);
        Assert.Equal(before, (world.IdentifierSequence, world.History.Count));
    }
}
