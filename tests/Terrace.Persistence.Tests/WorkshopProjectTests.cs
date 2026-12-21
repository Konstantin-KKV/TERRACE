using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class WorkshopProjectTests
{
    private static readonly DesignElement Stripe = new(DesignElementKind.Cards, 0, 0, 2, 5, DesignColour.Red, DesignMaterial.Card)
        { SecondaryColour = DesignColour.White };

    private static (WorldState World, CampaignSimulator Sim, OrganizationId Owner, GoodsProof Proof) Start()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var artist = world.Organizations[owner].Members.Keys.First();
        var design = sim.SaveStandDesign(owner, null, "North", StandSurface.LowerId, [Stripe], artist);
        return (world, sim, owner, new GoodsProof(design.Id, 1, GoodsKind.Patch, false,
            DesignColour.Red, DesignColour.White, "Наш сектор", world.Organizations[owner].Members.Keys.Last()));
    }

    private static WorldState Reload(WorldState world, Action<JsonObject>? alter = null)
    {
        var path = Path.GetTempFileName();
        try
        {
            var store = new JsonCampaignStore();
            store.Save(world, path, compress: alter == null);
            if (alter != null)
            {
                var node = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
                alter(node);
                File.WriteAllText(path, node.ToJsonString());
            }
            return store.Load(path);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void First_save_and_filed_original_preserve_the_member_credit_without_signing_a_derivative()
    {
        var (world, sim, owner, proof)=Start();
        var drawing=sim.CopyDrawing(owner,"Rail",null,0,StandSurface.LowerId,[Stripe],proof.Maker);
        Assert.Equal(proof.Maker,drawing.DesignerId);
        Assert.Throws<InvalidOperationException>(()=>sim.CopyDrawing(owner,"Relabel",drawing.Id,1,author:proof.Maker));
        world.Organizations[owner].Members[proof.Maker]=MembershipStatus.FormerMember;
        Assert.Throws<InvalidOperationException>(()=>sim.CopyDrawing(owner,"Late",null,0,StandSurface.LowerId,[Stripe],proof.Maker));
        var amended=sim.SaveStandDesign(owner,drawing.Id,drawing.Name,StandSurface.LowerId,[Stripe with { Column=1 }]);
        var copy=sim.CopyDrawing(owner,"Copy",amended.Id,1);
        var loaded=Reload(world);
        Assert.Equal(proof.Maker,loaded.StandDesigns.Single(d=>d.Id==drawing.Id).DesignerId);
        Assert.Equal(proof.Maker,loaded.StandDesigns.Single(d=>d.Id==copy.Id).DesignerId);
        Assert.Empty(loaded.GoodsRuns);
    }

    [Fact]
    public void Branches_preserve_paid_art_and_unpublished_changes()
    {
        var (world, sim, owner, proof) = Start();
        var design = sim.GetStandDesign(proof.Design);
        var match = sim.UpcomingMatchdays(owner).First();
        var order = sim.ConfirmChoreography(owner,match.Id,StandDesignCatalog.LayoutIdFor(design.Id,1));
        var paid = world.Transactions.ToArray();
        var next = sim.SaveStandDesign(owner,design.Id,design.Name,StandSurface.LowerId,[Stripe with { Colour=DesignColour.Blue }]);
        var old = sim.CopyDrawing(owner,"Первый выпуск",design.Id,1);
        var board = sim.CopyDrawing(owner,"Другая трибуна",design.Id,2,StandSurface.CentreId,
            [Stripe with { Row=1, LayerId=Guid.NewGuid(),LayerName="Центр" },
             Stripe with { LayerId=Guid.NewGuid(),LayerName="Оборот",Hidden=true }]);
        sim.FileProject(owner,design.Id.Value,next.Latest.HistoryId,true);
        var before = world.IdentifierSequence;
        Assert.Throws<InvalidOperationException>(() => sim.SaveStandDesign(owner,design.Id,design.Name,StandSurface.LowerId,[Stripe]));
        Assert.Throws<InvalidOperationException>(() => sim.FileProject(owner,design.Id.Value,design.Latest.HistoryId,false));
        Assert.Throws<InvalidOperationException>(() => sim.FileProject(owner,design.Id.Value,next.Latest.HistoryId,true));
        Assert.Equal(before,world.IdentifierSequence);
        var loaded = Reload(world);
        Assert.True(loaded.FiledProject(design.Id.Value));
        Assert.Equal(paid,loaded.Transactions);
        var resumed = CampaignSimulator.ForLivePilot(loaded);
        Assert.Equal(design.DesignerId,resumed.GetStandDesign(old.Id).DesignerId);
        Assert.Equal(design.Latest.Layers,resumed.GetStandDesign(old.Id).Latest.Layers);
        Assert.Equal(board.Latest.Layers,resumed.GetStandDesign(board.Id).Latest.Layers);
        resumed.FileProject(owner,design.Id.Value,next.Latest.HistoryId,false);
        resumed.SaveStandDesign(owner,design.Id,design.Name,StandSurface.LowerId,[Stripe]);
        resumed.AdvanceTo(match.Date);
        var final = Reload(loaded);
        Assert.False(final.FiledProject(design.Id.Value));
        var retained = Assert.Single(final.Choreographies.Where(c => c.Id == order.Id));
        Assert.Equal(order.Design,retained.Design);
        Assert.NotNull(retained.Outcome);
        Assert.Equal(1,retained.Design!.Revision);
    }

    [Fact]
    public void Proofs_can_evolve_during_production_without_a_second_debit_or_changed_delivery()
    {
        var (world, sim, owner, proof) = Start();
        var first = sim.SaveTemplate(owner,"Белый",proof,6);
        Assert.Throws<InvalidOperationException>(() => sim.CommissionGoods(sim.QuoteGoods(owner,proof,3),true,first.Ticket));
        var run = sim.CommissionGoods(sim.QuoteGoods(owner,first.Proof!,first.Quantity),true,first.Ticket);
        var debit = world.Transactions.ToArray();
        var next = sim.SaveTemplate(owner,first.Name,proof with { Large=true },3,first.Ticket,true);
        sim.FileProject(owner,first.Project,next.Ticket,true);
        var copy = sim.DuplicateTemplate(owner,"История",first.Ticket);
        var branch = sim.SaveTemplate(owner,"Малый",proof,1,first.Ticket);
        Assert.Equal(debit,world.Transactions);
        var loaded = Reload(world);
        var resumed = CampaignSimulator.ForLivePilot(loaded);
        Assert.True(loaded.FiledProject(first.Project));
        Assert.Equal(next,loaded.LatestTemplate(first.Project));
        Assert.Equal(first.Proof,loaded.LatestTemplate(copy.Project)!.Proof);
        Assert.Equal(1,loaded.LatestTemplate(branch.Project)!.Quantity);
        resumed.FileProject(owner,first.Project,next.Ticket,false);
        resumed.AdvanceTo(run.Ready);
        var final = Reload(loaded);
        var sold = Assert.Single(final.GoodsRuns);
        Assert.Equal((6,proof),(sold.Stock,sold.Proof));
        Assert.Equal(run.Debit,sold.Debit);
        Assert.Equal(first.Ticket,sold.Template);
        Assert.Throws<InvalidDataException>(() => Reload(final,j => j["GoodsRuns"]![0]!.AsObject().Remove("Template")));
        Assert.Throws<InvalidDataException>(() => Reload(final,j => j["GoodsRuns"]![0]!["Template"] = j["WorkshopProjects"]![1]!["Ticket"]!.DeepClone()));
        Assert.Single(final.Transactions.Where(t => t.Category == GoodsRun.Cost));
        Assert.Equal(first.Ticket,final.LatestTemplate(branch.Project)!.Source);
    }

    [Fact]
    public void Rejects_stale_receipts_cross_group_edits_and_missing_sources_before_mutation()
    {
        var (world, sim, owner, proof) = Start();
        var other = world.Organizations.Keys.First(o => o != owner);
        var old = sim.SaveTemplate(owner,"Edition",proof,3);
        var next = sim.SaveTemplate(owner,old.Name,proof,6,old.Ticket,true);
        var before = world.IdentifierSequence;
        Assert.Throws<InvalidOperationException>(() => sim.SaveTemplate(owner,old.Name,proof,1,old.Ticket,true));
        Assert.Throws<InvalidOperationException>(() => sim.SaveTemplate(owner,old.Name,proof,6,next.Ticket,true));
        Assert.Throws<InvalidOperationException>(() => sim.CopyDrawing(owner,"North",proof.Design,1));
        Assert.Throws<InvalidOperationException>(() => sim.CopyDrawing(owner,"Late",proof.Design,2));
        Assert.Throws<InvalidOperationException>(() => sim.CopyDrawing(other,"Stolen",proof.Design,1));
        Assert.Throws<InvalidOperationException>(() => sim.SaveTemplate(other,"Foreign",proof,3,old.Ticket));
        Assert.Throws<InvalidOperationException>(() => sim.DuplicateTemplate(owner,"edition",next.Ticket));
        Assert.Throws<InvalidOperationException>(() => sim.DuplicateTemplate(owner,"\u202eabc",next.Ticket));
        Assert.Throws<InvalidOperationException>(() => sim.FileProject(other,next.Project,next.Ticket,true));
        Assert.Equal(before,world.IdentifierSequence);
        var group = world.Organizations[owner];
        world.Organizations[owner] = group with { Cash = 0 };
        Assert.Equal(GoodsLimit.Funds,sim.QuoteGoods(owner,proof,1).Limit);
        sim.SaveTemplate(owner,"No cost",proof,1);
        Assert.Equal(0,world.Organizations[owner].Cash);
        Assert.Empty(world.GoodsRuns);
    }

    [Fact]
    public void Departed_credits_and_private_trace_survive_a_copy_without_new_permission()
    {
        var (world, sim, owner, proof) = Start();
        var group = world.Organizations[owner];
        var trace = Stripe with { LayerName = "Личный", LayerId = Guid.NewGuid(), StencilId = LocalMosaic.Stencil,
            LocalMosaic = new(new string('F',64),64,3,2,2,3,"101111",true,LocalMosaic.PrivateStatus) };
        var original = sim.SaveStandDesign(owner,null,"Local",StandSurface.LowerId,[trace],proof.Maker);
        var draft = sim.SaveTemplate(owner,"Local",proof with { Design = original.Id },1);
        group.Members[proof.Maker] = MembershipStatus.FormerMember;
        var duplicate = sim.CopyDrawing(owner,"Copy",original.Id,1);
        var copy = sim.DuplicateTemplate(owner,"Copy",draft.Ticket);
        Assert.Equal(GoodsLimit.Signature,sim.QuoteGoods(owner,copy.Proof!,copy.Quantity).Limit);
        var loaded = Reload(world);
        var retained = loaded.StandDesigns.Single(d => d.Id == duplicate.Id);
        Assert.Equal(proof.Maker,retained.DesignerId);
        Assert.Equal(trace,Assert.Single(retained.Latest.Layers));
        Assert.Equal(draft.Proof,loaded.LatestTemplate(copy.Project)!.Proof);
        Assert.Empty(loaded.GoodsRuns);
    }

    [Fact]
    public void Legacy_one_off_print_keeps_its_snapshot_without_a_project()
    {
        var (world, sim, owner, proof) = Start();
        sim.CommissionGoods(sim.QuoteGoods(owner,proof,3),true);
        var loaded = Reload(world,j =>
        {
            Assert.Equal(58,j["FormatVersion"]!.GetValue<int>());
            Assert.False(j.ContainsKey("WorkshopProjects"));
            Assert.False(j["GoodsRuns"]![0]!.AsObject().ContainsKey("Template"));
        });
        Assert.Null(Assert.Single(loaded.GoodsRuns).Template);
    }

    [Fact]
    public void Register_is_optional_and_rejects_lost_or_substituted_receipts()
    {
        var (world, sim, owner, proof) = Start();
        Reload(world,j => Assert.False(j.ContainsKey("WorkshopProjects")));
        var old = sim.SaveTemplate(owner,"Edition",proof,3);
        sim.FileProject(owner,old.Project,old.Ticket,true);
        sim.CopyDrawing(owner,"Historic",proof.Design,1);
        Assert.Equal(world.WorkshopProjects,Reload(world).WorkshopProjects);
        void Fail(Action<JsonObject> edit) => Assert.Throws<InvalidDataException>(() => Reload(world,edit));
        Fail(j => j["FormatVersion"]=58);
        Fail(j => j.Remove("WorkshopProjects"));
        Fail(j => j["WorkshopProjects"]![0]!["Proof"]!["Caption"]="Swapped");
        Fail(j => j["WorkshopProjects"]![1]!["Name"]=null);
        Fail(j => j["WorkshopProjects"]![2]!["Source"]=null);
        Fail(j => j["WorkshopProjects"]![1]!["Action"]=(int)ProjectAction.Restore);
        Fail(j => j["WorkshopProjects"]![0]!["Quantity"]=6);
        Fail(j => j["WorkshopProjects"]!.AsArray().RemoveAt(1));
    }
}
