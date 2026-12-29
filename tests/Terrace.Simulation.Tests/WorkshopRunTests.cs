using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

namespace Terrace.Simulation.Tests;

public sealed class WorkshopRunTests
{
    private static readonly OrganizationId Owner = new(Guid.Parse("20000000-0000-0000-0000-000000000001"));
    private static readonly FixtureId Home = new(Guid.Parse("40000000-0000-0000-0000-000000000001"));
    private static readonly StandSector Sector = StandDesignCatalog.FindSector(StandDesignCatalog.LowerBlock)!;
    private static DesignElement Row(int index) =>
        new(DesignElementKind.Cards,index,0,1,12,(DesignColour)index,DesignMaterial.Card) { LayerId = Guid.NewGuid() };

    [Fact]
    public void Rehearsal_respects_locks_and_hidden_layers_and_never_reserves_or_spends()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var group = world.Organizations[Owner];
        var draft = new[]{Row(0),Row(1),Row(2),Row(3) with { Hidden = true }};
        var locked = new HashSet<Guid> { draft[0].LayerId!.Value };
        var before = draft.ToArray();
        var runs = WorkshopRun.Compare(sim,group,Sector,draft,locked,2,9);
        var original = Assert.Single(runs,r=>r.Option==RunOption.Original);
        Assert.Equal((72m,3,2,24,0,12),(original.Cost,original.Minimum,original.Hands,original.Full,original.Partial,original.Missing));
        var economy = Assert.Single(runs,r=>r.Option==RunOption.Economy);
        Assert.Equal((48m,3,false),(economy.Cost,economy.Minimum,economy.Complete));
        Assert.Equal(original.Pattern,economy.Pattern);
        Assert.True(economy.Quality<original.Quality);
        var reduced = Assert.Single(runs,r=>r.Option==RunOption.Reduced);
        Assert.Equal((48m,2,true,24),(reduced.Cost,reduced.Minimum,reduced.Complete,reduced.Full));
        foreach (var run in runs)
        {
            Assert.Equal(draft[0],run.Layers[0]);
            Assert.Equal(draft[3],run.Layers[3]);
            Assert.Equal(before.Select(c=>c.LayerId),run.Layers.Select(c=>c.LayerId));
        }
        Assert.Equal(before,draft);
        Assert.Equal(group,world.Organizations[Owner]);
        Assert.Empty(world.StandDesigns);
        Assert.Empty(world.Choreographies);
    }

    [Fact]
    public void Only_offer_reductions_that_fit_the_actual_deadline_funds_and_crew()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var draft = new[]{Row(0),Row(1),Row(2)};
        var group = world.Organizations[Owner] with { Cash = 36m };
        var locked = new HashSet<Guid> { draft[0].LayerId!.Value };
        var runs = WorkshopRun.Compare(sim,group,Sector,draft,locked,2,1);
        Assert.False(runs[0].Affordable);
        Assert.False(runs[0].InTime);
        Assert.Equal(0,runs[0].Full);
        Assert.Equal(0,runs[0].ProjectedQuality);
        var fit = Assert.Single(runs,r=>r.Option==RunOption.Reduced);
        Assert.Equal((36m,1,2,true),(fit.Cost,fit.PreparationDays,fit.Minimum,fit.Complete));
        Assert.Equal(DesignMaterial.Card,fit.Layers[0].Material);
        Assert.Single(fit.Layers,c=>!c.Hidden && c.Material==DesignMaterial.Paper);
        Assert.DoesNotContain(WorkshopRun.Compare(sim,group,Sector,draft,locked,1,0),r=>r.Complete);
        Assert.DoesNotContain(WorkshopRun.Compare(sim,group,Sector,draft,locked,0,3),r=>r.Complete);
        Assert.DoesNotContain(WorkshopRun.Compare(sim,group with { Cash = 23m },Sector,draft,locked,2,9),r=>r.Complete);
        Assert.Single(WorkshopRun.Compare(sim,group,Sector,draft,draft.Select(c=>c.LayerId!.Value).ToHashSet(),2,9));
    }

    [Fact]
    public void Text_survives_before_background_and_rollout_uses_only_exposed_cells()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var group = world.Organizations[Owner];
        var letters = new DesignElement(DesignElementKind.Text,0,0,1,2,DesignColour.Black,DesignMaterial.Paper)
            { Text="ЮГ", LayerId=Guid.NewGuid() };
        var runs = WorkshopRun.Compare(sim,group,Sector,[Row(0),letters],new HashSet<Guid>(),1,3);
        var fit = Assert.Single(runs,r=>r.Option==RunOption.Reduced);
        Assert.True(fit.Layers[0].Hidden);
        Assert.Equal(letters,fit.Layers[1]);
        Assert.Equal(12,runs[0].Full+runs[0].Missing);
        Assert.Equal(10,runs[0].Lift[0].Visible);
        var cloth = new DesignElement(DesignElementKind.FabricBanner,0,0,3,9,DesignColour.Red,DesignMaterial.Cloth)
            { LayerId=Guid.NewGuid() };
        var partial = WorkshopRun.Compare(sim,group,Sector,[cloth],new HashSet<Guid>(),1,4)[0];
        Assert.Equal((12,3,12),(partial.Full,partial.Partial,partial.Missing));
    }

    [Fact]
    public void Maximum_layer_search_is_deterministic_and_preserves_every_cut()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var group = world.Organizations[Owner];
        var draft = Enumerable.Range(0,8).Select(i=>Row(i % 4) with { Column=i/4*6, Width=6 }).ToArray();
        IReadOnlyList<WorkshopRun> Compare() => WorkshopRun.Compare(sim,group,Sector,draft,new HashSet<Guid>(),2,8);
        var runs = Compare();
        var original = Assert.Single(runs,r=>r.Option==RunOption.Original);
        var reduced = Assert.Single(runs,r=>r.Option==RunOption.Reduced);
        Assert.Equal(24,original.Fractions.Count(v=>v>0));
        Assert.Equal(24,original.Missing);
        Assert.Equal((24,0,2,true),(reduced.Full,reduced.Missing,reduced.Minimum,reduced.Complete));
        Assert.Equal(4,reduced.Layers.Count(c=>c.Hidden));
        Assert.Equal(draft,reduced.Layers.Select(c=>c with { Hidden = false }));
        Assert.Equal(reduced.Layers,Assert.Single(Compare(),r=>r.Option==RunOption.Reduced).Layers);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Actual_matchday_quality_tracks_forecast_for_matching_solo_and_joint_rosters(bool joint)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        var partner = new OrganizationId(Guid.Parse("20000000-0000-0000-0000-000000000002"));
        var layers = new[] { Row(0),Row(1),Row(2) };
        var rehearsed = WorkshopRun.Compare(sim,world.Organizations[Owner],Sector,layers,new HashSet<Guid>(),2,9)[0];
        var design = sim.SaveStandDesign(Owner,null,"Forecast",Sector.Id,layers);
        string layout = StandDesignCatalog.LayoutIdFor(design.Id,1);
        if (joint) Assert.Equal(ProposalResponse.Accepted,sim.ProposeJointChoreography(Owner,Home,layout,partner).Response);
        else sim.ConfirmChoreography(Owner,Home,layout);
        var paid = Assert.IsType<WorkshopRun>(WorkshopRun.Reserved(sim,Owner,Home));
        if (joint)
        {
            var other = Assert.IsType<WorkshopRun>(WorkshopRun.Reserved(sim,partner,Home));
            Assert.Equal((paid.OrderId,paid.Hands,paid.Cost),(other.OrderId,other.Hands,other.Cost));
            Assert.True(paid.Hands>rehearsed.Hands);
        }
        else
        {
            Assert.True(rehearsed.ProjectedQuality<rehearsed.Quality);
            Assert.Equal((rehearsed.ProjectedQuality,rehearsed.Cost),(paid.ProjectedQuality,paid.Cost));
        }
        sim.AdvanceTo(new DateOnly(2026,7,10));
        var order = Assert.Single(world.Choreographies);
        Assert.Equal(paid.OrderId,order.Id);
        Assert.Equal(paid.Cost,order.Cost+(order.Partner?.Cost ?? 0));
        Assert.Equal(paid.Hands,order.Outcome!.OrganizerParticipants.Count+order.Outcome.PartnerParticipants.Count);
        Assert.Equal(paid.ProjectedQuality,order.Outcome.Quality);
        Assert.Null(WorkshopRun.Reserved(sim,Owner,Home));
    }

    [Fact]
    public void Unpaid_review_preserves_the_selected_revision_and_spends_nothing()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var original = sim.SaveStandDesign(Owner,null,"Top three",Sector.Id,[Row(0),Row(1),Row(2)]);
        sim.SaveStandDesign(Owner,original.Id,original.Name,Sector.Id,[Row(0)]);
        var before = (world.Transactions.Count,world.Organizations[Owner].Cash,world.History.Count);
        string Layout(int revision) => StandDesignCatalog.LayoutIdFor(original.Id,revision);
        Assert.Null(WorkshopRun.Quoted(sim,Owner,Home,"unknown"));
        Assert.Null(WorkshopRun.Quoted(sim,Owner,Home,Layout(3)));
        Assert.Null(WorkshopRun.Quoted(sim,Owner,Home,Layout(1),Owner));
        var run = Assert.IsType<WorkshopRun>(WorkshopRun.Quoted(sim,Owner,Home,Layout(1)));
        Assert.Equal(RunOption.Quoted,run.Option);
        Assert.Equal(original.Id,run.DesignId);
        Assert.Equal(1,run.Revision);
        Assert.Null(run.OrderId);
        Assert.Equal((72m,3,2,24,12),(run.Cost,run.Minimum,run.Hands,run.Full,run.Missing));
        Assert.Equal(24m,WorkshopRun.Quoted(sim,Owner,Home,Layout(2))!.Cost);
        Assert.Null(WorkshopRun.Reserved(sim,Owner,Home));
        Assert.Equal(before,(world.Transactions.Count,world.Organizations[Owner].Cash,world.History.Count));
        var order = sim.ConfirmChoreography(Owner,Home,Layout(1));
        Assert.Null(WorkshopRun.Quoted(sim,Owner,Home,Layout(1)));
        var paid = Assert.IsType<WorkshopRun>(WorkshopRun.Reserved(sim,Owner,Home));
        Assert.Equal(order.Id,paid.OrderId);
        Assert.Equal((run.Minimum,run.Cost,run.Hands,run.Full),(paid.Minimum,paid.Cost,paid.Hands,paid.Full));
    }

    [Fact]
    public void Reserved_order_keeps_its_original_revision_and_disappears_on_cancellation()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        var design = sim.SaveStandDesign(Owner,null,"Top three",Sector.Id,[Row(0),Row(1),Row(2)]);
        var order = sim.ConfirmChoreography(Owner,Home,StandDesignCatalog.LayoutIdFor(design.Id,1));
        sim.SaveStandDesign(Owner,design.Id,design.Name,Sector.Id,[Row(0)]);
        var run = Assert.IsType<WorkshopRun>(WorkshopRun.Reserved(sim,Owner,Home));
        Assert.Equal(order.Id,run.OrderId);
        Assert.Equal(design.Id,run.DesignId);
        Assert.Equal(1,run.Revision);
        Assert.Equal(order.Pattern,run.Pattern);
        Assert.Equal((72m,3,2,24,12),(run.Cost,run.Minimum,run.Hands,run.Full,run.Missing));
        sim.CancelChoreography(Owner,Home,"Keep the prepared pieces in custody.");
        Assert.Null(WorkshopRun.Reserved(sim,Owner,Home));
    }
}
