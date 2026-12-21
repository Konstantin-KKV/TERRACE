using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class WorkshopGoodsTests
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
    public void Rehearsal_needs_exact_approval_and_never_charges_a_draft()
    {
        var (world, sim, owner, proof) = Start();
        var before = world.IdentifierSequence;
        var quote = sim.QuoteGoods(owner, proof, 6);
        Assert.Equal(GoodsLimit.None, quote.Limit);
        Assert.Equal((75,75,3,28m), (quote.Rate!.WidthMm, quote.Rate.HeightMm, quote.Rate.DailyCapacity, quote.Rate.Total(6)));
        foreach (var invalid in new[]{ proof with { Caption = " " }, proof with { Caption = "bad\nname" },
            proof with { Kind = GoodsKind.Cover }, proof with { Field = proof.Band }, proof with { Revision = 2 },
            proof with { Maker = default }, proof with { Kind = GoodsKind.Card, Fixture = sim.UpcomingMatchdays(owner).First().Id } })
            Assert.Equal(GoodsLimit.Proof, sim.QuoteGoods(owner, invalid, 6).Limit);
        Assert.Equal(GoodsLimit.Quantity, sim.QuoteGoods(owner, proof, 0).Limit);
        Assert.Equal(GoodsLimit.Account, sim.QuoteGoods(world.Organizations.Keys.First(o => o != owner), proof, 1).Limit);
        Assert.Throws<InvalidOperationException>(() => sim.CommissionGoods(quote, false));
        Assert.Throws<InvalidOperationException>(() => sim.CommissionGoods(quote with { CashAfter = 0 }, true));
        var group = world.Organizations[owner];
        world.Organizations[owner] = group with { Cash = 27 };
        Assert.Equal(GoodsLimit.Funds, sim.QuoteGoods(owner,proof,6).Limit);
        Assert.Throws<InvalidOperationException>(() => sim.CommissionGoods(quote, true));
        world.Organizations[owner] = group;
        Assert.Equal(before, world.IdentifierSequence);
        Assert.Empty(world.GoodsRuns);
        Reload(world, j => { Assert.True(j["FormatVersion"]!.GetValue<int>() < 58); Assert.False(j.ContainsKey("GoodsRuns")); });
    }

    [Theory]
    [InlineData(GoodsKind.Card, false, 105,148)]
    [InlineData(GoodsKind.Card, true, 148,210)]
    [InlineData(GoodsKind.Patch, true, 100,100)]
    [InlineData(GoodsKind.Scarf, true,1550,190)]
    [InlineData(GoodsKind.Scarf, false,1300,160)]
    [InlineData(GoodsKind.Cover, false,148,210)]
    [InlineData(GoodsKind.Cover, true,210,297)]
    public void Deliveries_are_physical_and_preserve_sources_after_revision_and_resume(GoodsKind kind, bool large, int width, int height)
    {
        var (world, sim, owner, proof) = Start();
        proof = proof with { Kind = kind, Large = large };
        if (kind == GoodsKind.Cover)
            proof = proof with { Issue = sim.PublishFanzine(owner,"Match notes","Real issue",20).Id };
        if (kind == GoodsKind.Card)
        {
            var match = sim.UpcomingMatchdays(owner).First();
            sim.AdvanceTo(match.Date);
            proof = proof with { Fixture = match.Id };
        }
        var quote = sim.QuoteGoods(owner, proof, 6);
        var run = sim.CommissionGoods(quote, true);
        Assert.Equal((width,height), (run.Rate.WidthMm,run.Rate.HeightMm));
        Assert.Equal(GoodsLimit.Busy, sim.QuoteGoods(owner, proof, 1).Limit);
        Assert.Throws<InvalidOperationException>(() => sim.CommissionGoods(quote, true));
        Assert.Equal(0,run.Received);
        sim.SaveStandDesign(owner, proof.Design, "North", StandSurface.LowerId, [Stripe with { Colour = DesignColour.Blue }]);
        var resumed = Reload(world);
        CampaignSimulator.ForLivePilot(resumed).AdvanceTo(run.Ready);
        sim.AdvanceTo(run.Ready);
        var settled = Reload(resumed);
        var held = Assert.Single(settled.GoodsRuns);
        Assert.Equal(6, held.Stock);
        Assert.False(held.Open);
        Assert.Equal(proof, held.Proof);
        Assert.Equal(2, Assert.Single(settled.StandDesigns).Latest.Number);
        Assert.Equal(held.Lots.SelectMany(l => l.Items), Assert.Single(world.GoodsRuns).Lots.SelectMany(l => l.Items));
        Assert.Equal(6, held.Lots.SelectMany(l => l.Items).Distinct().Count());
        Assert.Null(held.StopQuote);
        Assert.Throws<InvalidOperationException>(() => sim.StopGoods(run.StopQuote!));
        Assert.Single(world.Transactions, t => t.Category == GoodsRun.Cost);
        Assert.DoesNotContain(world.Transactions, t => t.Category == GoodsRun.Refund);
    }

    [Theory]
    [InlineData(0,24)]
    [InlineData(1,12)]
    public void Stop_only_refunds_unmade_stock_once(int days, int amount)
    {
        var (world, sim, owner, proof) = Start();
        var costBefore = world.Organizations[owner].Cash;
        var quote = sim.QuoteGoods(owner,proof,6);
        var job = sim.CommissionGoods(quote,true);
        sim.AdvanceTo(world.CurrentDate.AddDays(days));
        var stop = Assert.IsType<GoodsStopQuote>(Assert.Single(world.GoodsRuns).StopQuote);
        Assert.Equal(job.Id,stop.Run);
        Assert.Equal((decimal)amount,stop.Refund);
        Assert.Throws<InvalidOperationException>(() => sim.StopGoods(stop with { Refund = amount-1 }));
        sim.StopGoods(stop);
        Assert.Equal(costBefore - 28 + amount, world.Organizations[owner].Cash);
        Assert.Throws<InvalidOperationException>(() => sim.StopGoods(stop));
        Assert.Throws<InvalidOperationException>(() => sim.CommissionGoods(quote,true));
        var next = sim.CommissionGoods(sim.QuoteGoods(owner, proof, 1),true);
        sim.AdvanceTo(next.Ready.AddDays(1));
        var loaded = Reload(world);
        Assert.Equal(3*days,loaded.GoodsRuns[0].Stock);
        Assert.Equal(1,loaded.GoodsRuns[1].Stock);
        var totals = CampaignSimulator.ForLivePilot(loaded).ReadRevisionUse(proof.Design, 1).Inventory;
        Assert.Equal(new RevisionInventory(0, days + 1, 3 * days + 1, 3 * days + 1, 0), totals);
        Assert.Single(loaded.Transactions, t => t.Category == GoodsRun.Refund);
    }

    [Fact]
    public void The_private_counter_refuses_outsiders_and_stale_balances_but_a_leaver_keeps_their_own_copy()
    {
        var (world, sim, owner, proof) = Start();
        var run = sim.CommissionGoods(sim.QuoteGoods(owner, proof, 3), true);
        sim.AdvanceTo(run.Ready);
        var visitor = Reload(world);
        var outside = CampaignSimulator.ForLivePilot(visitor);
        outside.BeginPersonalCareer(outside.CareerChoices().First(c => !visitor.Organizations[owner].Members.ContainsKey(c.Id)).Id);
        Assert.False(outside.CanSeeCounter(Assert.Single(visitor.GoodsRuns)));
        Assert.Null(outside.QuoteCounter(run.Id));

        sim.BeginPersonalCareer(proof.Maker);
        var quote = sim.QuoteCounter(run.Id)!;
        sim.DoPersonalActivity(PersonalActionKind.Family);
        Assert.Throws<InvalidOperationException>(() => sim.BuyCounterCopy(quote));
        var current = sim.QuoteCounter(run.Id)!;
        Assert.True(current.CashAfter < quote.CashAfter);
        sim.BuyCounterCopy(current);
        world.Organizations[owner].Members[proof.Maker] = MembershipStatus.FormerMember;
        var copy = Assert.Single(world.GoodsRuns);
        Assert.True(sim.CanSeeCounter(copy));
        Assert.Null(sim.QuoteCounter(run.Id));
        Assert.Equal(proof.Maker, copy.Sale!.Buyer);
    }

    [Fact]
    public void A_personal_purchase_transfers_a_single_serial_without_changing_authorship_or_rights()
    {
        var (world,sim,owner,proof) = Start();
        var run = sim.CommissionGoods(sim.QuoteGoods(owner, proof, 6),true);
        Assert.Null(sim.QuoteCounter(run.Id));
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        var stop = Assert.IsType<GoodsStopQuote>(Assert.Single(world.GoodsRuns).StopQuote);
        Assert.Equal(12m,stop.Refund);
        sim.StopGoods(stop);
        var cash = world.Organizations[owner].Cash;
        var designer = Assert.Single(world.StandDesigns).DesignerId;
        sim.BeginPersonalCareer(proof.Maker);
        var balance = world.PersonalBalance(proof.Maker);
        var offer = sim.QuoteCounter(run.Id)!;
        Assert.Equal(GoodsLimit.Account,sim.QuoteGoods(owner,proof,3).Limit);
        Assert.Throws<InvalidOperationException>(() => sim.BuyCounterCopy(offer with { Price = 1 }));
        var sale = sim.BuyCounterCopy(offer);
        Assert.Throws<InvalidOperationException>(() => sim.BuyCounterCopy(offer));
        Assert.Null(sim.QuoteCounter(run.Id));
        var saved = Reload(world);
        Assert.Equal(cash + 4, saved.Organizations[owner].Cash);
        Assert.Equal(balance - 4, saved.PersonalBalance(proof.Maker));
        var stock = Assert.Single(saved.GoodsRuns);
        Assert.Equal((proof, sale, 2, true), (stock.Proof,stock.Sale,stock.Stock,stock.PrivateUse));
        var viewer = CampaignSimulator.ForLivePilot(saved);
        var personal = viewer.ReadRevisionUse(proof.Design, 1);
        Assert.Null(personal.Inventory);
        Assert.Equal(1, personal.CounterRuns);
        viewer.SetPersonalMode(false);
        Assert.Equal(new RevisionInventory(0, 1, 3, 2, 1), viewer.ReadRevisionUse(proof.Design, 1).Inventory);
        viewer.SetPersonalMode(true);
        Assert.Equal(stock.Lots[0].Items[0],sale.Item);
        Assert.Equal(designer, Assert.Single(saved.StandDesigns).DesignerId);
        Assert.NotEqual(designer,proof.Maker);
        Assert.All(saved.History.Where(h => h.Type.StartsWith("Goods")), h => Assert.Equal(owner,Assert.Single(h.RestrictedTo!)));
        foreach (Action<JsonNode> change in new Action<JsonNode>[] {
            j => j["PrivateUse"] = false, j => j["Quantity"] = 12, j => j["Proof"]!["Revision"] = 2,
            j => j["Proof"]!["Caption"] = "Another", j => j["Rate"]!["Material"] = 1,
            j => j["Lots"]![0]!["Items"]![1] = j["Lots"]![0]!["Items"]![0]!.DeepClone(),
            j => j["Lots"] = new JsonArray(), j => j["Stop"]!["Returned"] = 9, j => j["Stop"] = null,
            j => j["Sale"]!["Item"] = Guid.NewGuid(), j => j["Sale"]!["PersonalDebit"] = Guid.NewGuid(),
            j => j["Sale"]!["Price"] = 0, j => j["Sale"] = null })
            Assert.Throws<InvalidDataException>(() => Reload(world,j => change(j["GoodsRuns"]![0]!)));
        Assert.Throws<InvalidDataException>(() => Reload(world,j => j["FormatVersion"] = 56));
        Assert.Throws<InvalidDataException>(() => Reload(world,j => j.Remove("GoodsRuns")));
    }
}
