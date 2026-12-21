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

    // The scarf printer hands over one piece each morning. The evening lift is
    // a separate obligation, so it can only affect the following morning.
    private static (WorldState World, Fixture Match, GoodsRun Order) AtRail(bool flag, bool deposit, string scenario = "")
    {
        var (world, sim, owner, proof) = Start();
        var match = sim.UpcomingMatchdays(owner).First();
        sim.ConfirmMatchdayPlan(owner, match.Id, MatchdayPlanCatalog.HomeBanner);
        var crew = sim.BannerCrew(owner, match.Id);
        Assert.Equal(2, crew.Count);
        var maker = crew[scenario == "spectator" ? 1 : 0];
        var cloth = sim.CreateBanner(owner, new("Visiting end", "EAST", BannerMaterial.PaintedCloth,
            DesignColour.Red, DesignColour.White, scenario == "rolled" ? 6 : 2, 1, maker));
        sim.BookBanner(owner, cloth.Id, match.Id, handFlag: flag);
        sim.AdvanceTo(match.Date.AddDays(scenario == "finished" ? -3 : -2));
        if (scenario == "rolled") world.Organizations[owner].Members[crew[1]] = MembershipStatus.InactiveMember;
        int quantity = scenario == "finished" ? 3 : 6;
        var order = sim.CommissionGoods(sim.QuoteGoods(owner, proof with { Maker = maker }, quantity, deposit: deposit), true);
        if (deposit && scenario != "unpaid") order = sim.SettleGoods(order.Id, order.Outstanding);
        sim.AdvanceTo(match.Date.AddDays(-1));
        if (scenario == "stopped") sim.StopGoods(Assert.Single(world.GoodsRuns).StopQuote!);
        return (world, match, order);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Actual_carrier_misses_one_handover_and_resumes_at_the_normal_rate(bool flag, bool deposit)
    {
        var (world, match, order) = AtRail(flag, deposit);
        var day = match.Date;
        var branch = Reload(world, j => Assert.True(j["FormatVersion"]!.GetValue<int>() < 172));
        CampaignSimulator.ForLivePilot(world).AdvanceTo(order.Ready.AddDays(1));
        CampaignSimulator.ForLivePilot(branch).AdvanceTo(day);
        var after = Reload(branch, j => Assert.Equal(172, j["FormatVersion"]!.GetValue<int>()));
        var active = Assert.Single(after.GoodsRuns);
        var delay = Assert.IsType<GoodsDelay>(active.Delay);
        var lift = Assert.Single(Assert.Single(after.Banners).Appearances);
        Assert.Equal(order.Proof.Maker, Assert.Single(lift.Assigned!));
        Assert.Equal((day, lift.HistoryId, day.AddDays(1)), (delay.On, delay.Duty, delay.Skip));
        Assert.Equal((2, day, order.Ready.AddDays(1)), (active.Received, active.Lots[^1].On, active.Ready));
        var entry = Assert.Single(after.History, h => h.Type == GoodsRun.Deferred);
        Assert.Equal((delay.Record, day, order.Owner), (entry.Id, entry.Date, Assert.Single(entry.RestrictedTo!)));
        Assert.Contains(active.Lots[^1].Record.Value, entry.RelatedEntityIds);
        Assert.Contains(lift.HistoryId.Value, entry.RelatedEntityIds);
        Assert.Contains(order.Proof.Maker.Value, entry.RelatedEntityIds);
        if (active.Deposit?.Paid is { } paid) Assert.Contains(paid.Record.Value, entry.RelatedEntityIds);

        var play = CampaignSimulator.ForLivePilot(after);
        var terms = Assert.IsType<GoodsStopQuote>(active.StopQuote);
        Assert.Equal(delay.Record, terms.Deferred);
        Assert.Throws<InvalidOperationException>(() => play.StopGoods(terms with { Deferred = null }));
        play.AdvanceTo(delay.Skip);
        var resumed = Reload(after);
        var paused = Assert.Single(resumed.GoodsRuns);
        Assert.Equal(2, paused.Received);
        Assert.Equal(terms, paused.StopQuote);
        Assert.Equal(delay, paused.Delay);
        var stop = play.StopGoods(terms);
        Assert.Equal(4 * order.Rate.Unit, stop.Stop!.Returned);
        Assert.False(Assert.Single(Reload(after).GoodsRuns).Open);

        var live = CampaignSimulator.ForLivePilot(resumed);
        for (int n = 3; n <= 6; n++)
        {
            live.AdvanceTo(resumed.CurrentDate.AddDays(1));
            var job = Assert.Single(resumed.GoodsRuns);
            Assert.Equal((n, n < 6), (job.Received, job.Open));
            Assert.Equal(resumed.CurrentDate, job.Lots[^1].On);
        }
        var final = Assert.Single(Reload(resumed).GoodsRuns);
        var direct = Assert.Single(world.GoodsRuns);
        Assert.Equal(final.Ready, resumed.CurrentDate);
        Assert.Equal(direct.Delay, final.Delay);
        Assert.Equal(direct.Lots.Select(l => (l.On, l.Record, Assert.Single(l.Items))),
            final.Lots.Select(l => (l.On, l.Record, Assert.Single(l.Items))));
        Assert.Equal(order.NetCost, final.NetCost);
        Assert.Single(resumed.History, h => h.Type == GoodsRun.Deferred);
        Assert.Equal(world.Transactions, resumed.Transactions);
    }

    [Theory]
    [InlineData("spectator")]
    [InlineData("rolled")]
    [InlineData("finished")]
    [InlineData("unpaid")]
    [InlineData("stopped")]
    public void Attendance_or_an_ineligible_run_never_costs_a_working_day(string scenario)
    {
        var (world, match, order) = AtRail(scenario != "rolled", scenario == "unpaid", scenario);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(match.Date);
        var cloth = Assert.Single(world.Banners);
        if (scenario == "rolled") Assert.Empty(cloth.Appearances);
        else Assert.Equal(scenario != "spectator", Assert.Single(cloth.Appearances).Assigned!.Contains(order.Proof.Maker));
        if (scenario == "unpaid") order = sim.SettleGoods(order.Id, order.Outstanding);
        sim.AdvanceTo(order.Ready);
        var saved = Reload(world, j => Assert.True(j["FormatVersion"]!.GetValue<int>() < 172));
        var run = Assert.Single(saved.GoodsRuns);
        Assert.Null(run.Delay);
        Assert.DoesNotContain(saved.History, h => h.Type == GoodsRun.Deferred);
        Assert.Equal(scenario == "stopped" ? 1 : order.Quantity, run.Received);
        Assert.Equal(order.Ready, run.Ready);
    }

    [Fact]
    public void A_historic_flag_does_not_remove_a_workday_from_an_old_running_order()
    {
        var (world, match, order) = AtRail(true, false);
        CampaignSimulator.ForLivePilot(world).AdvanceTo(match.Date);
        var legacy = Reload(world, j =>
        {
            // A pre-delay reader had the same dated booking and assignment, but no deferral record.
            j["FormatVersion"] = 171;
            j["GoodsRuns"]![0]!.AsObject().Remove("Delay");
            var log = j["History"]!.AsArray();
            log.Remove(log.Single(h => h!["Type"]!.GetValue<string>() == GoodsRun.Deferred));
        });
        CampaignSimulator.ForLivePilot(legacy).AdvanceTo(order.Ready);
        var job = Assert.Single(Reload(legacy, j => Assert.Equal(171, j["FormatVersion"]!.GetValue<int>())).GoodsRuns);
        Assert.Null(job.Delay);
        Assert.Equal(match.Date.AddDays(1), job.Lots[2].On);
        Assert.Equal(order.Quantity, job.Received);
    }

    [Theory]
    [InlineData("format")]
    [InlineData("missing")]
    [InlineData("duty")]
    [InlineData("record")]
    [InlineData("order")]
    [InlineData("lot")]
    public void Deferral_requires_the_original_receipt_lift_and_one_real_gap(string field)
    {
        var (world, match, _) = AtRail(true, true);
        CampaignSimulator.ForLivePilot(world).AdvanceTo(match.Date.AddDays(2));
        var job = Assert.Single(world.GoodsRuns);
        var delay = Assert.IsType<GoodsDelay>(job.Delay);
        Assert.Throws<InvalidDataException>(() => Reload(world, json =>
        {
            var run = json["GoodsRuns"]![0]!;
            var history = json["History"]!.AsArray();
            int Row(EventId id) => history.IndexOf(history.Single(h => h!["Id"]!.GetValue<Guid>() == id.Value));
            int note = Row(delay.Record);
            switch (field)
            {
                case "format": json["FormatVersion"] = 171; break;
                case "missing": run.AsObject().Remove("Delay"); break;
                case "duty":
                    run["Delay"]!["Duty"]!["Value"] = job.Receipt.Value;
                    history[note]!["RelatedEntityIds"]!.AsArray()[^1] = job.Receipt.Value;
                    break;
                case "record": history.RemoveAt(note); break;
                case "order":
                    int lift = Row(delay.Duty);
                    Assert.True(lift < note);
                    var copy = history[note]!.DeepClone();
                    history[note] = history[lift]!.DeepClone();
                    history[lift] = copy;
                    break;
                case "lot":
                    run["Lots"]![2]!["On"] = delay.Skip.ToString("yyyy-MM-dd");
                    history[Row(job.Lots[2].Record)]!["Date"] = delay.Skip.ToString("yyyy-MM-dd");
                    break;
            }
        }));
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
