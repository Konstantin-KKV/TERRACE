using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed class GoodsDepositTests
{
    private static (WorldState World, CampaignSimulator Sim, OrganizationId Owner, GoodsProof Proof) Start()
    {
        var world = CampaignFactory.CreateNewCampaign(99);
        var owner = world.SelectedOrganizationId!.Value;
        var sim = CampaignSimulator.ForLivePilot(world);
        var maker = world.Organizations[owner].Members.Keys.First();
        var stripe = new DesignElement(DesignElementKind.Cards, 0, 0, 2, 5, DesignColour.Red, DesignMaterial.Card)
            { SecondaryColour = DesignColour.White };
        var art = sim.SaveStandDesign(owner, null, "North", StandSurface.LowerId, [stripe], maker);
        var proof = new GoodsProof(art.Id, 1, GoodsKind.Scarf, false, DesignColour.Red, DesignColour.White, "North rail", maker);
        return (world, sim, owner, proof);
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
                edit(json);
                File.WriteAllText(path, json.ToJsonString());
            }
            return new JsonCampaignStore().Load(path);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void The_deposit_may_fit_the_budget_even_when_the_balance_does_not()
    {
        var (world, sim, owner, proof) = Start();
        world.Organizations[owner] = world.Organizations[owner] with { Cash = 16m };
        Assert.NotEqual(GoodsLimit.None, sim.QuoteGoods(owner, proof, 1, deposit: true).Limit);
        Assert.Equal(GoodsLimit.Funds, sim.QuoteGoods(owner, proof, 6).Limit);
        var quote = sim.QuoteGoods(owner, proof, 6, deposit: true);
        Assert.Equal(GoodsLimit.None, quote.Limit);
        Assert.Equal(0m, quote.CashAfter);
        var job = sim.CommissionGoods(quote, true);
        Assert.Equal(16m, job.NetCost);
        Assert.Equal(50m, job.Outstanding);
        Assert.Equal(10m, job.Returnable);
        Assert.Equal(0m, world.Organizations[owner].Cash);
        var sequence = world.IdentifierSequence;
        Assert.Throws<InvalidOperationException>(() => sim.CommissionGoods(quote, true));
        Assert.Throws<InvalidOperationException>(() => sim.SettleGoods(job.Id, 50m));
        var stop = Assert.IsType<GoodsStopQuote>(job.StopQuote);
        Assert.Throws<InvalidOperationException>(() => sim.StopGoods(stop with { Refund = 16m }));
        Assert.Equal(sequence, world.IdentifierSequence);
        Assert.Equal(10m,stop.Refund);
        var stopped = sim.StopGoods(stop);
        Assert.False(stopped.Open);
        Assert.False(stopped.Awaiting);
        Assert.Equal(6m, stopped.NetCost);
        Assert.Equal(10m, world.Organizations[owner].Cash);
        var saved = Reload(world);
        Assert.Empty(Assert.Single(saved.GoodsRuns).Lots);
        Assert.Equal(new RevisionInventory(0, 0, 0, 0, 0),
            CampaignSimulator.ForLivePilot(saved).ReadRevisionUse(proof.Design, 1).Inventory);
        Assert.Equal(-16m, Assert.Single(saved.Transactions, t => t.Category == GoodsRun.Cost).Amount);
        Assert.Equal(10m, Assert.Single(saved.Transactions, t => t.Category == GoodsRun.Refund).Amount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Only_the_owner_can_settle_and_the_first_bench_lot_waits_until_tomorrow(int delay)
    {
        var (world, sim, owner, proof) = Start();
        sim.RentHeadquartersRoom(owner);
        var cash = world.Organizations[owner].Cash;
        var offer = sim.QuoteGoods(owner, proof, 6, finish: true, deposit: true);
        var job = sim.CommissionGoods(offer, true);
        Assert.NotNull(job.Bench);
        Assert.Equal(19m, job.NetCost);
        Assert.Equal(cash - 19m, world.Organizations[owner].Cash);
        Assert.True(job.Awaiting);
        Assert.Equal(job.OrderedOn.AddDays(3), job.Deposit!.Due);
        Assert.Equal(job.Deposit.Due.AddDays(3), job.Ready);
        Assert.Equal(GoodsLimit.Busy, sim.QuoteGoods(owner, proof, 6).Limit);
        if (delay > 0) sim.AdvanceTo(job.OrderedOn.AddDays(delay));
        var pending = Reload(world);
        var play = CampaignSimulator.ForLivePilot(pending);
        var waiting = Assert.Single(pending.GoodsRuns);
        Assert.True(waiting.Awaiting);
        Assert.Equal(50m, waiting.Outstanding);
        Assert.Empty(waiting.Lots);
        var sequence = pending.IdentifierSequence;
        pending.SelectOrganization(pending.Organizations.Keys.First(id => id != owner));
        Assert.Throws<InvalidOperationException>(() => play.SettleGoods(job.Id, 50m));
        pending.SelectOrganization(owner);
        Assert.Throws<InvalidOperationException>(() => play.SettleGoods(job.Id, 49m));
        Assert.Throws<InvalidOperationException>(() => play.SettleGoods(job.Id, 51m));
        Assert.Equal(sequence, pending.IdentifierSequence);
        var paid = play.SettleGoods(job.Id, 50m);
        var balance = paid.Deposit!.Paid!;
        Assert.Equal((pending.CurrentDate, 50m), (balance.On, balance.Amount));
        Assert.False(paid.Awaiting);
        Assert.Equal(0m, paid.Outstanding);
        Assert.Equal(69m, paid.NetCost);
        Assert.Equal(60m, paid.Returnable);
        Assert.Equal(cash - 69m, pending.Organizations[owner].Cash);
        Assert.Empty(paid.Lots);
        Assert.Equal(balance.On.AddDays(3), paid.Ready);
        Assert.Throws<InvalidOperationException>(() => play.SettleGoods(job.Id, 50m));
        var receipt = Assert.Single(pending.History, h => h.Id == balance.Record && h.Type == GoodsRun.Final);
        Assert.Contains(job.Receipt.Value, receipt.RelatedEntityIds);
        Assert.Contains(balance.Debit, receipt.RelatedEntityIds);
        Assert.True(pending.History.FindIndex(h => h.Id == job.Receipt) < pending.History.IndexOf(receipt));
        Assert.Equal(-50m, Assert.Single(pending.Transactions, t => t.Id == balance.Debit).Amount);
        var resumed = Reload(pending);
        var again = CampaignSimulator.ForLivePilot(resumed);
        Assert.Throws<InvalidOperationException>(() => again.SettleGoods(job.Id, 50m));
        again.AdvanceTo(balance.On.AddDays(1));
        Assert.Equal(2, Assert.Single(resumed.GoodsRuns).Received);
        again.AdvanceTo(paid.Ready);
        play.AdvanceTo(paid.Ready);
        var settled = Reload(resumed);
        var final = Assert.Single(settled.GoodsRuns);
        Assert.Equal(6, final.Stock);
        Assert.Equal(3, final.Lots.Count);
        Assert.Equal(balance.On.AddDays(1), final.Lots[0].On);
        Assert.Equal(6, final.Lots.SelectMany(l => l.Items).Distinct().Count());
        Assert.Equal(Assert.Single(pending.GoodsRuns).Lots.SelectMany(l => l.Items), final.Lots.SelectMany(l => l.Items));
        Assert.Equal(2, settled.Transactions.Count(t => t.Category == GoodsRun.Cost));
        Assert.DoesNotContain(settled.Transactions, t => t.Category == GoodsRun.Refund);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_unpaid_order_expires_once_even_while_the_player_is_in_personal_mode(bool personal)
    {
        var (world, sim, owner, proof) = Start();
        var job = sim.CommissionGoods(sim.QuoteGoods(owner, proof, 3, deposit: true), true);
        if (personal) sim.BeginPersonalCareer(proof.Maker);
        var due = job.Deposit!.Due;
        sim.AdvanceTo(due);
        Assert.True(Assert.Single(world.GoodsRuns).Awaiting);
        Assert.DoesNotContain(world.Transactions, t => t.Category == GoodsRun.Refund);
        var resumed = Reload(world);
        var play = CampaignSimulator.ForLivePilot(resumed);
        play.AdvanceTo(due.AddDays(1));
        var stopped = Assert.Single(resumed.GoodsRuns);
        Assert.False(stopped.Awaiting);
        Assert.False(stopped.Open);
        Assert.Equal(due.AddDays(1), stopped.Stop!.On);
        Assert.Equal(10m, stopped.Stop.Returned);
        Assert.Equal(6m, stopped.NetCost);
        Assert.Empty(stopped.Lots);
        if (personal) play.SetPersonalMode(false);
        Assert.Throws<InvalidOperationException>(() => play.SettleGoods(job.Id, 20m));
        Assert.Throws<InvalidOperationException>(() => play.StopGoods(job.StopQuote!));
        var repeat = play.CommissionGoods(play.QuoteGoods(owner, proof, 3), true);
        var later = Reload(resumed);
        CampaignSimulator.ForLivePilot(later).AdvanceTo(repeat.Ready.AddDays(2));
        var saved = Reload(later);
        Assert.Empty(saved.GoodsRuns[0].Lots);
        Assert.Equal(3, saved.GoodsRuns[1].Stock);
        Assert.Equal(10m, Assert.Single(saved.Transactions, t => t.Category == GoodsRun.Refund).Amount);
        Assert.Single(saved.History, h => h.Type == GoodsRun.Cancelled);
        Assert.DoesNotContain(saved.History, h => h.Type == GoodsRun.Final);
    }

    [Fact]
    public void A_hold_quote_cannot_stop_a_settled_run_for_the_same_refund()
    {
        var (world, sim, owner, proof) = Start();
        var job = sim.CommissionGoods(sim.QuoteGoods(owner, proof, 3, deposit: true), true);
        var hold = Assert.IsType<GoodsStopQuote>(job.StopQuote);
        Assert.True(hold.Awaiting);
        Assert.Equal(10m,hold.Refund);
        Assert.Equal(16m,job.NetCost);
        sim.SettleGoods(job.Id,20m);
        sim.AdvanceTo(job.OrderedOn.AddDays(1));
        var oneDone = Assert.IsType<GoodsStopQuote>(Assert.Single(world.GoodsRuns).StopQuote);
        Assert.Equal(20m,oneDone.Refund);
        sim.AdvanceTo(job.OrderedOn.AddDays(2));

        var loaded = Reload(world);
        var again = CampaignSimulator.ForLivePilot(loaded);
        var live = Assert.Single(loaded.GoodsRuns);
        var last = Assert.IsType<GoodsStopQuote>(live.StopQuote);
        Assert.False(last.Awaiting);
        Assert.Equal(hold.Refund,last.Refund);
        Assert.Equal(2,last.Received);
        Assert.Equal(2,last.Deliveries);
        Assert.Equal(live.Lots[^1].Record,last.LastDelivery);
        Assert.Equal(live.Deposit!.Paid!.Record,last.Settlement);
        var before = (loaded.IdentifierSequence, Cash: loaded.Organizations[owner].Cash,
            History: loaded.History.Count, Debits: loaded.Transactions.Count);
        Assert.Throws<InvalidOperationException>(() => again.StopGoods(hold));
        Assert.Throws<InvalidOperationException>(() => again.StopGoods(oneDone));
        Assert.Throws<InvalidOperationException>(() => again.StopGoods(last with { Settlement = null }));
        Assert.Throws<InvalidOperationException>(() => again.StopGoods(last with { LastDelivery = live.Lots[0].Record }));
        Assert.Throws<InvalidOperationException>(() => again.StopGoods(last with { Refund = 20m }));
        Assert.Same(live,Assert.Single(loaded.GoodsRuns));
        Assert.Equal(before,(loaded.IdentifierSequence, loaded.Organizations[owner].Cash,
            loaded.History.Count, loaded.Transactions.Count));

        var stopped = again.StopGoods(last);
        Assert.Null(stopped.StopQuote);
        Assert.Equal(26m,stopped.NetCost);
        Assert.Equal(before.Cash+10m,loaded.Organizations[owner].Cash);
        Assert.Throws<InvalidOperationException>(() => again.StopGoods(last));
        var retained = Reload(loaded);
        CampaignSimulator.ForLivePilot(retained).AdvanceTo(live.Ready.AddDays(1));
        var final = Assert.Single(Reload(retained).GoodsRuns);
        Assert.Equal(2,final.Stock);
        Assert.Equal(live.Lots.SelectMany(l=>l.Items),final.Lots.SelectMany(l=>l.Items));
        Assert.Equal(10m,Assert.Single(retained.Transactions,t=>t.Category==GoodsRun.Refund).Amount);
        Assert.Equal(final.Stop!.Record,Assert.Single(retained.History,h=>h.Type==GoodsRun.Cancelled).Id);
    }

    [Fact]
    public void Partial_cancellation_keeps_the_two_made_scarves_and_refunds_the_other_four()
    {
        var (world, sim, owner, proof) = Start();
        sim.RentHeadquartersRoom(owner);
        var start = world.Organizations[owner].Cash;
        var job = sim.CommissionGoods(sim.QuoteGoods(owner, proof, 6, finish: true, deposit: true), true);
        sim.AdvanceTo(job.OrderedOn.AddDays(1));
        sim.SettleGoods(job.Id, job.Outstanding);
        sim.AdvanceTo(job.OrderedOn.AddDays(2));
        Assert.Throws<InvalidOperationException>(() => sim.StopGoods(job.StopQuote!));
        var quote = Assert.IsType<GoodsStopQuote>(Assert.Single(world.GoodsRuns).StopQuote);
        Assert.Equal(40m,quote.Refund);
        var stopped = sim.StopGoods(quote);
        Assert.Equal(29m, stopped.NetCost);
        Assert.Equal(start - 29m, world.Organizations[owner].Cash);
        var loaded = Reload(world);
        CampaignSimulator.ForLivePilot(loaded).AdvanceTo(job.Ready.AddDays(2));
        var final = Assert.Single(loaded.GoodsRuns);
        Assert.Equal(2, final.Stock);
        Assert.Equal(40m, Assert.Single(loaded.Transactions, t => t.Category == GoodsRun.Refund).Amount);
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, false)]
    [InlineData(false, true, false)]
    public void Same_day_replacement_requires_the_previous_printer_release_first(
        bool firstDeposit, bool nextDeposit, bool cancel)
    {
        var (world, sim, owner, proof) = Start();
        var first = sim.CommissionGoods(sim.QuoteGoods(owner, proof, 3, deposit: firstDeposit), true);
        if (cancel)
            sim.StopGoods(first.StopQuote!);
        else
        {
            if (firstDeposit) first = sim.SettleGoods(first.Id, first.Outstanding);
            sim.AdvanceTo(first.Ready);
        }
        var finished = Assert.Single(world.GoodsRuns);
        var release = finished.Stop?.Record ?? finished.Lots[^1].Record;
        var next = sim.CommissionGoods(sim.QuoteGoods(owner, proof, 3, deposit: nextDeposit), true);
        Assert.Equal(finished.Stop?.On ?? finished.Ready, next.OrderedOn);

        var loaded = Reload(world);
        Assert.False(loaded.GoodsRuns[0].Open);
        Assert.Equal(next.Receipt, loaded.GoodsRuns[1].Receipt);
        Assert.True(loaded.GoodsRuns[1].Open);
        Assert.Equal(world.Transactions, loaded.Transactions);
        Assert.Throws<InvalidDataException>(() => Reload(world, json =>
        {
            var history = json["History"]!.AsArray();
            int Row(EventId id) => history.IndexOf(history.Single(h => h!["Id"]!.GetValue<Guid>() == id.Value));
            int end = Row(release), start = Row(next.Receipt);
            Assert.True(end < start);
            var approval = history[start]!.DeepClone();
            history[start] = history[end]!.DeepClone();
            history[end] = approval;
        }));
    }

    [Theory]
    [InlineData("due")]
    [InlineData("amount")]
    [InlineData("debit")]
    [InlineData("late")]
    [InlineData("missing")]
    [InlineData("references")]
    public void A_receipt_cannot_be_reassigned_reordered_or_removed(string field)
    {
        var (world, sim, owner, proof) = Start();
        var job = sim.CommissionGoods(sim.QuoteGoods(owner, proof, 6, deposit: true), true);
        sim.SettleGoods(job.Id, job.Outstanding);
        Assert.Throws<InvalidDataException>(() => Reload(world, json =>
        {
            var run = json["GoodsRuns"]![0]!;
            var deposit = run["Deposit"]!;
            var balance = deposit["Paid"]!;
            switch (field)
            {
                case "due": deposit["Due"] = job.OrderedOn.AddDays(4).ToString("yyyy-MM-dd"); break;
                case "amount": balance["Amount"] = 49m; break;
                case "debit": balance["Debit"] = run["Debit"]!.DeepClone(); break;
                case "late": balance["On"] = job.OrderedOn.AddDays(4).ToString("yyyy-MM-dd"); break;
                case "missing": deposit["Paid"] = null; break;
                case "references":
                    var links = json["History"]!.AsArray().Single(h => h!["Type"]!.GetValue<string>() == GoodsRun.Final)!
                        ["RelatedEntityIds"]!.AsArray();
                    var first = links[0]!.DeepClone();
                    links[0] = links[1]!.DeepClone();
                    links[1] = first;
                    break;
            }
        }));
    }
}
