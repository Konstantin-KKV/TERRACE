using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class GoodsFinishingTests
{
    private static (WorldState World, CampaignSimulator Sim, OrganizationId Owner, GoodsProof Proof) Start()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var artist = world.Organizations[owner].Members.Keys.First();
        var stripe = new DesignElement(DesignElementKind.Cards, 0, 0, 2, 5, DesignColour.Red, DesignMaterial.Card)
            { SecondaryColour = DesignColour.White };
        var design = sim.SaveStandDesign(owner, null, "North", StandSurface.LowerId, [stripe], artist);
        return (world, sim, owner, new GoodsProof(design.Id, 1, GoodsKind.Scarf, false,
            DesignColour.Red, DesignColour.White, "North rail", artist));
    }

    private static WorldState Reload(WorldState world, Action<JsonNode>? edit = null)
    {
        var path = Path.GetTempFileName();
        try
        {
            new JsonCampaignStore().Save(world, path, compress: edit == null);
            if (edit != null)
            {
                var json = JsonNode.Parse(File.ReadAllText(path))!;
                edit(json["GoodsRuns"]![0]!);
                File.WriteAllText(path, json.ToJsonString());
            }
            return new JsonCampaignStore().Load(path);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void No_rented_room_or_no_day_saved_leaves_the_ordinary_quote_untouched()
    {
        var (world, sim, owner, proof) = Start();
        var sequence = world.IdentifierSequence;
        var missing = sim.QuoteGoods(owner, proof, 12, finish: true);
        Assert.Equal(GoodsLimit.Bench, missing.Limit);
        Assert.Throws<InvalidOperationException>(() => sim.CommissionGoods(missing, true));
        Assert.Equal(sequence, world.IdentifierSequence);
        sim.RentHeadquartersRoom(owner);
        var patch = proof with { Kind = GoodsKind.Patch };
        // A 6-piece patch order still takes two days at either 3 or 4 pieces a day.
        Assert.Equal(GoodsLimit.Bench, sim.QuoteGoods(owner, patch, 6, finish: true).Limit);
        Assert.Equal(GoodsLimit.Bench, sim.QuoteGoods(owner, proof, 1, finish: true).Limit);
        Assert.Empty(world.GoodsRuns);
        var normal = sim.QuoteGoods(owner, proof, 12);
        Assert.Equal(GoodsLimit.None, normal.Limit);
        Assert.Null(normal.Bench);
        var job = sim.CommissionGoods(normal, true);
        Assert.Equal(GoodsRate.Pilot(proof), job.Rate);
        Assert.Equal(126m, job.NetCost);
        Assert.Null(Assert.Single(Reload(world).GoodsRuns).Bench);
    }

    [Fact]
    public void Ready_day_changes_the_offer_and_a_stale_or_altered_quote_cannot_pay()
    {
        var (world, sim, owner, proof) = Start();
        sim.RentHeadquartersRoom(owner);
        var ready = sim.FitOutHeadquartersRoom(owner).Project.ReadyOn;
        sim.AdvanceTo(ready.AddDays(-1));
        var before = sim.QuoteGoods(owner, proof, 12, finish: true);
        Assert.Equal(GoodsLimit.None, before.Limit);
        Assert.NotNull(before.Bench);
        Assert.Equal((2, 9m, 10m, 6), (before.Rate!.DailyCapacity, before.Rate.Setup, before.Rate.Unit, before.Rate.Days(12)));
        sim.AdvanceTo(ready);
        var balance = world.Organizations[owner].Cash;
        var sequence = world.IdentifierSequence;
        var fitted = sim.QuoteGoods(owner, proof, 12, finish: true);
        Assert.Equal(GoodsLimit.None, fitted.Limit);
        Assert.NotNull(fitted.Bench);
        Assert.Equal((3, 12m, 10m, 4), (fitted.Rate!.DailyCapacity, fitted.Rate.Setup, fitted.Rate.Unit, fitted.Rate.Days(12)));
        Assert.Equal(balance - 132m, fitted.CashAfter);
        Assert.Throws<InvalidOperationException>(() => sim.CommissionGoods(before, true));
        Assert.Throws<InvalidOperationException>(() => sim.CommissionGoods(fitted with { Bench = null }, true));
        Assert.Throws<InvalidOperationException>(() => sim.CommissionGoods(fitted with { Rate = before.Rate }, true));
        Assert.Equal(sequence, world.IdentifierSequence);
        Assert.Equal(balance, world.Organizations[owner].Cash);
        var job = sim.CommissionGoods(fitted, true);
        Assert.Equal(fitted.Bench, job.Bench);
        Assert.Equal(ready.AddDays(4), job.Ready);
        Assert.Throws<InvalidOperationException>(() => sim.CommissionGoods(fitted, true));
        Assert.Equal(-132m, Assert.Single(world.Transactions, t => t.Id == job.Debit).Amount);
    }

    [Fact]
    public void Finishing_the_room_mid_run_cannot_reprice_or_double_deliver_the_paid_lots()
    {
        var (world, sim, owner, proof) = Start();
        sim.RentHeadquartersRoom(owner);
        var ready = sim.FitOutHeadquartersRoom(owner).Project.ReadyOn;
        sim.AdvanceTo(ready.AddDays(-1));
        var job = sim.CommissionGoods(sim.QuoteGoods(owner, proof, 12, finish: true), true);
        Assert.Equal(129m, job.NetCost);
        sim.AdvanceTo(ready);
        var resumed = Reload(world);
        Assert.Equal(2, Assert.Single(resumed.GoodsRuns).Received);
        sim.AdvanceTo(job.Ready);
        CampaignSimulator.ForLivePilot(resumed).AdvanceTo(job.Ready.AddDays(1));
        var loaded = Reload(resumed);
        var run = Assert.Single(loaded.GoodsRuns);
        Assert.Equal(job.Bench, run.Bench);
        Assert.Equal(job.Rate, run.Rate);
        Assert.False(run.Open);
        Assert.Equal(12, run.Stock);
        Assert.Equal(6, run.Lots.Count);
        Assert.All(run.Lots, lot => Assert.Equal(2, lot.Items.Count));
        Assert.Equal(12, run.Lots.SelectMany(l => l.Items).Distinct().Count());
        Assert.Equal(Assert.Single(world.GoodsRuns).Lots.SelectMany(l => l.Items), run.Lots.SelectMany(l => l.Items));
        Assert.Single(loaded.Transactions, t => t.Category == GoodsRun.Cost);
        Assert.DoesNotContain(loaded.Transactions, t => t.Category == GoodsRun.Refund);
    }

    [Theory]
    [InlineData(0, 120)]
    [InlineData(1, 100)]
    public void Stopping_returns_only_unmade_units_and_never_the_bench_setup(int days, int refund)
    {
        var (world, sim, owner, proof) = Start();
        sim.RentHeadquartersRoom(owner);
        var job = sim.CommissionGoods(sim.QuoteGoods(owner, proof, 12, finish: true), true);
        sim.AdvanceTo(job.OrderedOn.AddDays(days));
        var cash = world.Organizations[owner].Cash;
        var stop = Assert.IsType<GoodsStopQuote>(Assert.Single(world.GoodsRuns).StopQuote);
        Assert.Equal((decimal)refund,stop.Refund);
        Assert.Throws<InvalidOperationException>(() => sim.StopGoods(stop with { Refund = refund + 9m }));
        var stopped = sim.StopGoods(stop);
        Assert.Equal(129m - refund, stopped.NetCost);
        Assert.Equal(cash + refund, world.Organizations[owner].Cash);
        var resumed = Reload(world);
        var play = CampaignSimulator.ForLivePilot(resumed);
        Assert.Throws<InvalidOperationException>(() => play.StopGoods(stop));
        play.AdvanceTo(job.Ready);
        var loaded = Reload(resumed);
        Assert.Equal(days * 2, Assert.Single(loaded.GoodsRuns).Stock);
        Assert.Equal((decimal)refund, Assert.Single(loaded.Transactions, t => t.Category == GoodsRun.Refund).Amount);
    }

    [Fact]
    public void Approval_precedes_same_day_return_and_a_new_lease_starts_without_the_old_fit_out()
    {
        var (world, sim, owner, proof) = Start();
        var first = sim.RentHeadquartersRoom(owner).Decision;
        sim.FitOutHeadquartersRoom(owner);
        sim.AdvanceTo(first.EffectiveOn.AddDays(HeadquartersCatalog.DecisionIntervalDays));
        var run = sim.CommissionGoods(sim.QuoteGoods(owner, proof, 12, finish: true), true);
        var exit = sim.ReturnToInformalPremises(owner).Decision;
        Assert.Equal(run.OrderedOn, exit.EffectiveOn);
        var resumed = Reload(world);
        var play = CampaignSimulator.ForLivePilot(resumed);
        play.AdvanceTo(run.Ready);
        var final = Assert.Single(resumed.GoodsRuns);
        Assert.Equal(12, final.Stock);
        Assert.Equal(4, final.Lots.Count);
        Assert.All(final.Lots, l => Assert.Equal(3, l.Items.Count));
        Assert.Equal(GoodsLimit.Bench, play.QuoteGoods(owner, proof, 12, finish: true).Limit);
        play.AdvanceTo(exit.EffectiveOn.AddDays(HeadquartersCatalog.DecisionIntervalDays));
        var next = play.RentHeadquartersRoom(owner).Decision;
        Assert.NotEqual(first.Id, next.Id);
        var offer = play.QuoteGoods(owner, proof, 12, finish: true);
        Assert.Equal(GoodsLimit.None, offer.Limit);
        Assert.Equal((2, 9m), (offer.Rate!.DailyCapacity, offer.Rate.Setup));
        play.CommissionGoods(offer, true);
        var saved = Reload(resumed);
        Assert.Equal(run.Bench, saved.GoodsRuns[0].Bench);
        Assert.Equal(offer.Bench, saved.GoodsRuns[1].Bench);
    }

    [Theory]
    [InlineData("Bench")]
    [InlineData("DailyCapacity")]
    [InlineData("Setup")]
    public void An_approved_run_cannot_lose_its_bench_or_change_the_signed_rate(string field)
    {
        var (world, sim, owner, proof) = Start();
        sim.RentHeadquartersRoom(owner);
        sim.CommissionGoods(sim.QuoteGoods(owner, proof, 12, finish: true), true);
        Assert.Throws<InvalidDataException>(() => Reload(world, run =>
        {
            Assert.NotNull(run["Bench"]);
            if (field == "Bench") run["Bench"] = null;
            else run["Rate"]![field] = 3;
        }));
    }
}
