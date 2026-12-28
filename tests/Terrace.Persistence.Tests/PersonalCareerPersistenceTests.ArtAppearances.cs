using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    [Fact]
    public void Art_appearances_trace_each_rail_to_its_own_holders_and_edition_even_when_filed()
    {
        var world=CampaignFactory.CreateNewCampaign(99);
        var owner=world.SelectedOrganizationId!.Value;
        var sim=CampaignSimulator.ForLivePilot(world);
        var match=sim.UpcomingMatchdays(owner).First();
        var stripe=new DesignElement(DesignElementKind.Cards,1,2,2,5,DesignColour.Red,DesignMaterial.Card)
        {
            SecondaryColour=DesignColour.White,LayerId=Guid.Parse("93010000-0000-0000-0000-000000000221")
        };
        var first=sim.SaveStandDesign(owner,null,"North",StandSurface.LowerId,
            [stripe with {Height=1,Row=0,Column=0,Width=12}],Mikhail);
        var extra=sim.SaveStandDesign(owner,null,"Columns",StandSurface.LowerId,[stripe],Mikhail);
        sim.ConfirmChoreography(owner,match.Id,StandDesignCatalog.LayoutIdFor(first.Id,1));
        var rail=new SectorAssignment(extra.Id,1,StandSurface.CentreId,1,3,1,2);
        var paid=sim.OrderSecondSector(owner,match.Id,sim.QuoteSecondSector(owner,match.Id,rail));
        Assert.Empty(sim.ShownEditions(owner));
        Assert.Empty(sim.ArtAppearances(first.Id,1));
        Assert.Empty(sim.ArtAppearances(extra.Id,1));
        var changed=sim.SaveStandDesign(owner,extra.Id,extra.Name,StandSurface.LowerId,[stripe with {Colour=DesignColour.Blue}]);
        sim.AdvanceTo(match.Date);
        var read=ReopenMotion(world);
        var resume=CampaignSimulator.ForLivePilot(read);
        var main=Assert.Single(resume.ArtAppearances(first.Id,1));
        var side=Assert.Single(resume.ArtAppearances(extra.Id,1));
        Assert.Empty(resume.ArtAppearances(extra.Id,2));
        Assert.True(resume.ShownEditions(owner).SetEquals([first.Latest.HistoryId,extra.Latest.HistoryId]));
        Assert.Null(main.Extra);
        Assert.NotEqual(main.Report,side.Report);
        Assert.Equal(match.Date,side.Day);
        Assert.Equal(StandSurface.CentreId,side.Sector);
        Assert.Equal(match.Id,side.Match!.Id);
        Assert.Equal(extra.Latest.HistoryId,side.Edition.HistoryId);
        Assert.Equal(1,side.Extra!.Issued);
        Assert.Equal(paid.ItemIds,side.Extra.ItemIds);
        var layer=Assert.Single(side.DisplayLayers());
        Assert.Equal((DesignColour.Red,5,2,1,3),(layer.Colour,layer.Height,layer.Width,layer.Row,layer.Column));
        Assert.NotEqual(Assert.Single(main.Holders),Assert.Single(side.Holders));
        Assert.Equal(2,read.Organizations[owner].Members.Count);
        MotionSlot(read,"rails");
        resume.FileProject(owner,extra.Id.Value,changed.Latest.HistoryId,true);
        resume.AdvanceTo(match.Date.AddYears(5));
        var later=ReopenMotion(read);
        var kept=Assert.Single(CampaignSimulator.ForLivePilot(later).ArtAppearances(extra.Id,1));
        Assert.Contains(extra.Latest.HistoryId,CampaignSimulator.ForLivePilot(later).ShownEditions(owner));
        Assert.Equal(side.Report,kept.Report);
        Assert.Equal(side.Holders,kept.Holders);
        Assert.Equal(side.Extra.ItemIds,kept.Extra!.ItemIds);
        Assert.Equal(DesignColour.Red,Assert.Single(kept.DisplayLayers()).Colour);
        Assert.Equal(world.VenueOf(side.Match),later.VenueOf(kept.Match!));
    }
}
