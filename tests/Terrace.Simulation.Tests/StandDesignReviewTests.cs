using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class StandDesignReviewTests
{
    private static readonly OrganizationId NorthStand = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly OrganizationId RailwayTerrace = new(Guid.Parse("20000000-0000-0000-0000-000000000002"));
    private static readonly FixtureId Home = new(Guid.Parse("40000000-0000-0000-0000-000000000001"));

    [Theory]
    [InlineData(0, 3, 2, "АБВГДЕ")]
    [InlineData(1, 2, 3, "ГА ДБ ЕВ")]
    [InlineData(2, 3, 2, "ЕДГВБА")]
    [InlineData(3, 2, 3, "ВЕ БД АГ")]
    public void Rotated_text_uses_the_source_glyph_for_each_occupied_seat(int turns, int width, int height, string occupied)
    {
        var label = new DesignElement(DesignElementKind.Text, 1, 2, height, width, DesignColour.White, DesignMaterial.Paper)
            { Text = "АБВГДЕ", QuarterTurns = turns };
        var glyphs = new List<char>();
        for (var row = label.Row; row < label.Row + height; row++)
        for (var column = label.Column; column < label.Column + width; column++)
            glyphs.Add(StandDesignGeometry.Letter(label, row, column)!.Value);
        Assert.Equal(occupied.Replace(" ", string.Empty), new string(glyphs.ToArray()));
        Assert.Null(StandDesignGeometry.Letter(label, label.Row - 1, label.Column));
    }

    [Theory]
    [InlineData(0, 16)]
    [InlineData(25, 12)]
    [InlineData(50, 8)]
    [InlineData(75, 4)]
    [InlineData(100, 0)]
    public void Changing_coverage_reprices_the_physical_material(int transparency, int occupied)
    {
        var simulator = new CampaignSimulator(CampaignFactory.CreateNewCampaign());
        var layer = new DesignElement(DesignElementKind.Cards, 0, 0, 4, 4, DesignColour.Red, DesignMaterial.Card)
            { TransparencyPercent = transparency };
        var estimate = simulator.EstimateStandDesign(NorthStand, StandDesignCatalog.LowerBlock, new[] { layer });
        Assert.Equal(occupied, estimate.VisibleCells);
        var parts = estimate.QualityParts;
        Assert.Equal(estimate.EstimatedQuality, parts.Total);
        Assert.Equal(occupied == 0 ? 0 : 15, parts.Basis);
        Assert.Equal(0, parts.Variety + parts.Text);
        Assert.Equal(occupied == 0 ? 0 : StandDesignCatalog.Material(DesignMaterial.Card).Quality, parts.Material);
        Assert.Equal((int)Math.Round(35m * occupied / estimate.SectorCells, MidpointRounding.AwayFromZero), parts.Coverage);
        if (occupied == 0) Assert.Equal(default(StandQualityParts), parts);
        Assert.Equal(occupied, estimate.MaterialCells.GetValueOrDefault(DesignMaterial.Card));
        Assert.Equal(occupied * StandDesignCatalog.Material(DesignMaterial.Card).CostPerCell
            * StandDesignCatalog.Kind(DesignElementKind.Cards).CostFactor, estimate.Budget);
        Assert.Equal(occupied == 0, estimate.Problems.Count > 0);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(4, 0)]
    [InlineData(0, -1)]
    [InlineData(0, 101)]
    public void Invalid_transforms_do_not_create_a_design(int turns, int transparency)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var layer = new DesignElement(DesignElementKind.Cards, 0, 0, 1, 1, DesignColour.Red, DesignMaterial.Card)
            { QuarterTurns = turns, TransparencyPercent = transparency };
        Assert.Throws<InvalidOperationException>(() => simulator.SaveStandDesign(NorthStand, null,
            "Bad transform", StandDesignCatalog.LowerBlock, new[] { layer }));
        Assert.Empty(world.StandDesigns);
    }

    [Fact]
    public void Comparing_an_earlier_print_uses_its_own_terms_for_the_fixture()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var simulator = new CampaignSimulator(world);
        var layer = new DesignElement(DesignElementKind.Cards, 0, 0, 1, 4, DesignColour.Red, DesignMaterial.Card);
        var design = simulator.SaveStandDesign(NorthStand, null, "Old colours", StandDesignCatalog.LowerBlock, [layer]);
        simulator.SaveStandDesign(NorthStand, design.Id, design.Name, StandDesignCatalog.LowerBlock, [layer with { Height = 3 }]);
        var old = StandDesignCatalog.LayoutIdFor(design.Id, 1);
        Assert.DoesNotContain(simulator.PreviewChoreographyOptions(RailwayTerrace, Home, old), p => p.Layout.Id == old);
        var selected = Assert.Single(simulator.PreviewChoreographyOptions(NorthStand, Home, old), p => p.Layout.Id == old && p.PartnerId is null);
        Assert.Equal(simulator.EstimateStandDesign(design.Id, 1).Budget, selected.Layout.SoloCost);
        Assert.NotEqual(simulator.EstimateStandDesign(design.Id, 2).Budget, selected.Layout.SoloCost);
        simulator.ConfirmChoreography(NorthStand, Home, old);
        Assert.Equal(1, Assert.Single(world.Choreographies).Design!.Revision);
    }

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
