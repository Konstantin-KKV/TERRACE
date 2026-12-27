using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class WorkshopGoodsTests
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

    [Theory]
    [InlineData(GoodsKind.Shirt,12,94,6)]
    [InlineData(GoodsKind.Sticker,1,6.6,1)]
    [InlineData(GoodsKind.PinBadge,1,14,2)]
    public void Stock_range_checks_maker_limits_before_saving_a_template_and_signing_the_order(
        GoodsKind kind,int blocked,double total,int days)
    {
        var (world,sim,owner,original) = Start();
        var proof=original with {Kind=kind};
        var cash=world.Organizations[owner].Cash;
        Assert.Equal(GoodsLimit.Quantity,sim.QuoteGoods(owner,proof,blocked).Limit);
        Assert.Throws<InvalidOperationException>(()=>sim.SaveTemplate(owner,"North batch",proof,blocked));
        Assert.Empty(world.WorkshopProjects);
        var saved=sim.SaveTemplate(owner,"North batch",proof,6);
        Assert.Equal(cash,world.Organizations[owner].Cash);
        Assert.Throws<InvalidDataException>(()=>Reload(world,node=>node["FormatVersion"]=191));
        Assert.Throws<InvalidDataException>(()=>Reload(world,node=>node["WorkshopProjects"]![0]!["Quantity"]=blocked));
        var active=Reload(world);
        Assert.Equal(proof,Assert.Single(active.WorkshopProjects).Proof);
        var play=CampaignSimulator.ForLivePilot(active);
        var offer=play.QuoteGoods(owner,proof,6);
        Assert.Equal((decimal)total,offer.Rate!.Total(6));
        Assert.Equal(days,offer.Rate.Days(6));
        var job=play.CommissionGoods(offer,true,saved.Ticket);
        Assert.Equal(cash-(decimal)total,active.Organizations[owner].Cash);
        Assert.Equal(saved.Ticket,job.Template);
        Assert.Throws<InvalidOperationException>(()=>play.CommissionGoods(offer,true,saved.Ticket));
        Assert.Throws<InvalidDataException>(()=>Reload(active,node=>node["GoodsRuns"]![0]!["Rate"]!["DailyCapacity"]=20));
        Assert.Throws<InvalidDataException>(()=>Reload(active,node=>node["GoodsRuns"]![0]!["Proof"]!["Kind"]=(int)GoodsKind.Patch));
        play.AdvanceTo(job.Ready);
        Assert.Equal(6,Assert.Single(Reload(active).GoodsRuns).Stock);
    }

    [Theory]
    [InlineData(false,29,2,16)]
    [InlineData(true,49,1,35)]
    public void Poster_runs_keep_real_sheets_after_cancellation_and_reject_forged_formats(
        bool large,int total,int delivered,int returned)
    {
        var (world,sim,owner,original) = Start();
        var proof=original with {Kind=GoodsKind.Poster,Large=large};
        var quote=sim.QuoteGoods(owner,proof,6);
        Assert.Equal(total,quote.Rate!.Total(6));
        Assert.False((proof with {Fixture=sim.UpcomingMatchdays(owner).First().Id}).IsValid());
        var job=sim.CommissionGoods(quote,true);
        Assert.Throws<InvalidOperationException>(()=>sim.CommissionGoods(quote,true));
        sim.AdvanceTo(job.OrderedOn.AddDays(1));
        var active=Reload(world);
        var run=Assert.Single(active.GoodsRuns);
        Assert.Equal(delivered,run.Stock);
        var retained=run.Lots.SelectMany(l=>l.Items).ToArray();
        CampaignSimulator.ForLivePilot(active).StopGoods(run.StopQuote!);
        var restored=Reload(active);
        Assert.Equal(retained,Assert.Single(restored.GoodsRuns).Lots.SelectMany(l=>l.Items).ToArray());
        Assert.Equal(returned,Assert.Single(restored.Transactions,t=>t.Category==GoodsRun.Refund).Amount);
        Assert.Throws<InvalidDataException>(()=>Reload(active,node=>node["FormatVersion"]=184));
        Assert.Throws<InvalidDataException>(()=>Reload(active,node=>node["GoodsRuns"]![0]!["Proof"]!["Kind"]=(int)GoodsKind.Card));
        Assert.Throws<InvalidDataException>(()=>Reload(active,node=>node["GoodsRuns"]![0]!["Rate"]!["WidthMm"]=105));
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
    [InlineData(GoodsKind.Poster, false,297,420)]
    [InlineData(GoodsKind.Poster, true,420,594)]
    [InlineData(GoodsKind.Shirt, false,510,710)]
    [InlineData(GoodsKind.Shirt, true,580,760)]
    [InlineData(GoodsKind.PinBadge, false,32,32)]
    [InlineData(GoodsKind.PinBadge, true,56,56)]
    [InlineData(GoodsKind.Sticker, false,90,60)]
    [InlineData(GoodsKind.Sticker, true,140,90)]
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
        Assert.Equal(GoodsLimit.Busy, sim.QuoteGoods(owner, proof, 3).Limit);
        Assert.Throws<InvalidOperationException>(() => sim.CommissionGoods(quote, true));
        Assert.Equal(0,run.Received);
        sim.SaveStandDesign(owner, proof.Design, "North", StandSurface.LowerId, [Stripe with { Colour = DesignColour.Blue }]);
        var resumed = Reload(world);
        CampaignSimulator.ForLivePilot(resumed).AdvanceTo(run.Ready);
        sim.AdvanceTo(run.Ready);
        var settled = Reload(resumed);
        var held = Assert.Single(settled.GoodsRuns);
        Assert.Equal(6, held.Stock);
        var roll=CampaignSimulator.ForLivePilot(settled).GroupCollection(owner);
        var copies=roll.Where(e=>e.Run==held.Id).ToArray();
        Assert.Equal(6,copies.Length);
        Assert.Equal(6,copies.Select(e=>e.Serial).Distinct().Count());
        var type = kind switch
        {
            GoodsKind.Scarf=>CollectionType.Scarf,
            GoodsKind.Card=>CollectionType.Postcard,
            GoodsKind.Cover=>CollectionType.Jacket,
            GoodsKind.Poster=>CollectionType.Poster,
            GoodsKind.Shirt=>CollectionType.PrintedShirt,
            GoodsKind.Sticker=>CollectionType.Sticker,
            GoodsKind.PinBadge=>CollectionType.PinBadge,
            GoodsKind.Patch=>CollectionType.Patch,
            _=>throw new NotSupportedException()
        };
        Assert.All(copies,e=>
        {
            Assert.Equal(type,e.Kind);
            Assert.Equal(held.Proof.Caption,e.Title);
            Assert.Equal(held.Lots.Single(l=>l.Items.Contains(e.Serial)).On,e.Acquired);
        });
        Assert.Equal(kind==GoodsKind.Cover ? 1 : 0,roll.Count(e=>e.Kind==CollectionType.Fanzine));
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
        Assert.Empty(sim.GroupCollection(owner));
        Assert.Empty(sim.PrivateCollection());
        var sale = sim.BuyCounterCopy(offer);
        var acquired=Assert.Single(sim.PrivateCollection());
        Assert.Equal(sale.Item,acquired.Serial);
        Assert.Equal(sale.On,acquired.Acquired);
        var reopened=CampaignSimulator.ForLivePilot(Reload(world));
        Assert.Equal(acquired,Assert.Single(reopened.PrivateCollection()));
        reopened.SetPersonalMode(false);
        var remaining=reopened.GroupCollection(owner).Where(row=>row.Run==run.Id).ToArray();
        Assert.Equal(2,remaining.Length);
        Assert.DoesNotContain(remaining,row=>row.Serial==sale.Item);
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

    private static (WorldState World, CampaignSimulator Sim, OrganizationId Owner, GoodsProof Card) PlayedCard()
    {
        var (world, sim, owner, proof) = Start();
        var match = sim.UpcomingMatchdays(owner).First();
        var card = proof with { Kind=GoodsKind.Card, Fixture=match.Id };
        sim.ConfirmChoreography(owner,match.Id,StandDesignCatalog.LayoutIdFor(card.Design,1));
        Assert.Null(sim.TributeFor(owner,card));
        sim.AdvanceTo(match.Date);
        Assert.Equal(ChoreographyResult.Complete,Assert.Single(world.Choreographies).Outcome!.Result);
        return (world,sim,owner,card);
    }

    [Fact]
    public void Tribute_uses_the_performed_revision_and_follows_the_serial_to_a_buyer()
    {
        var (world,sim,owner,card) = PlayedCard();
        var quote = sim.QuoteGoods(owner,card,1,tribute:true);
        var source = Assert.IsType<GoodsTribute>(quote.Tribute);
        var match = world.Fixtures.Single(f=>f.Id==card.Fixture);
        var art = Assert.Single(world.StandDesigns);
        Assert.Equal(match.Date,source.On);
        Assert.Equal(match.Id,source.Game);
        Assert.Equal(match.Result!.Value,(source.HomeGoals,source.AwayGoals));
        Assert.Equal(art.Latest.HistoryId,source.Edition);
        Assert.Equal(Assert.Single(world.Choreographies).Outcome!.HistoryId,source.Display);
        Assert.Contains(world.History,h=>h.Type=="FixtureResult" && h.Id==source.Result &&
            h.RelatedEntityIds.Contains(match.Id.Value));

        // Editing creates a new edition. It cannot inherit r1's performance or
        // invalidate a genuine quote explicitly naming the old artwork.
        sim.SaveStandDesign(owner,art.Id,art.Name,StandSurface.LowerId,[Stripe with { Column=4 }]);
        var newer = card with { Revision=2 };
        Assert.Null(sim.TributeFor(owner,newer));
        Assert.Equal(GoodsLimit.Tribute,sim.QuoteGoods(owner,newer,1,tribute:true).Limit);
        var sequence = world.IdentifierSequence;
        Assert.Throws<InvalidOperationException>(()=>sim.CommissionGoods(quote with { Proof=newer },true));
        Assert.Throws<InvalidOperationException>(()=>sim.CommissionGoods(quote with { Tribute=source with { HomeGoals=source.HomeGoals+1 } },true));
        Assert.Throws<InvalidOperationException>(()=>sim.CommissionGoods(quote,false));
        Assert.Equal(sequence,world.IdentifierSequence);
        var cash = world.Organizations[owner].Cash;
        var job = sim.CommissionGoods(quote,true);
        Assert.Throws<InvalidOperationException>(()=>sim.CommissionGoods(quote,true));
        Assert.Equal(5m,job.NetCost);
        Assert.Empty(job.Lots);
        world = Reload(world,j=>Assert.Equal(177,j["FormatVersion"]!.GetValue<int>()));
        sim = CampaignSimulator.ForLivePilot(world);
        sim.AdvanceTo(job.Ready);
        sim.BeginPersonalCareer(card.Maker);
        var opening = world.PersonalBalance(card.Maker);
        var offer = sim.QuoteCounter(job.Id)!;
        var sold = sim.BuyCounterCopy(offer);
        Assert.Throws<InvalidOperationException>(()=>sim.BuyCounterCopy(offer));
        var saved = Reload(world);
        var owned = Assert.Single(saved.GoodsRuns);
        Assert.Equal(source,owned.Tribute);
        Assert.Equal(card,owned.Proof);
        Assert.Equal(0,owned.Stock);
        var lot = Assert.Single(owned.Lots);
        Assert.Equal(Assert.Single(lot.Items),sold.Item);
        Assert.Equal(sold,owned.Sale);
        Assert.Equal(opening-2m,saved.PersonalBalance(card.Maker));
        Assert.Equal(cash-3m,saved.Organizations[owner].Cash);
        foreach (var record in new[] {job.Receipt,lot.Record,sold.Record})
        {
            var receipt = saved.History.Single(e=>e.Id==record);
            Assert.Equal(owner,Assert.Single(receipt.RestrictedTo!));
            foreach (var id in new[]{source.Game.Value,source.Result.Value,source.Display.Value,source.Edition.Value,source.Seal})
                Assert.Contains(id,receipt.RelatedEntityIds);
        }
        void Fail(Action<JsonObject> edit) => Assert.Throws<InvalidDataException>(()=>Reload(saved,edit));
        static JsonNode Print(JsonObject j) => j["GoodsRuns"]![0]!;
        Fail(j=>j["FormatVersion"]=176);
        Fail(j=>Print(j).AsObject().Remove("Tribute"));
        Fail(j=>Print(j)["Proof"]!["Revision"]=2);
        foreach (var key in new[]{"Game","Result","Edition","Display"})
            Fail(j=>Print(j)["Tribute"]![key]!["Value"]=Guid.NewGuid());
        Fail(j=>Print(j)["Tribute"]!["HomeGoals"]=source.HomeGoals+1);
        Fail(j=>Print(j)["Tribute"]!["AwayGoals"]=source.AwayGoals+1);
        Fail(j=>Print(j)["Tribute"]!["Seal"]=Guid.NewGuid());
        Fail(j=>Print(j)["Tribute"]!["On"]=source.On.AddDays(-1).ToString("yyyy-MM-dd"));
        foreach (var kind in new[]{GoodsRun.Paid,GoodsRun.Delivered,GoodsRun.Sold})
            Fail(j=>{
                var links = j["History"]!.AsArray().Single(h=>h!["Type"]!.GetValue<string>()==kind)!["RelatedEntityIds"]!.AsArray();
                links.RemoveAt(links.Count-1);
            });
        int shown = saved.History.FindIndex(h=>h.Id==source.Display);
        int ordered = saved.History.FindIndex(h=>h.Id==job.Receipt);
        (saved.History[shown],saved.History[ordered])=(saved.History[ordered],saved.History[shown]);
        Assert.Throws<InvalidDataException>(()=>Reload(saved));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tribute_is_never_inferred_from_an_ordinary_postcard_or_cancelled_display(bool cancel)
    {
        var (world,sim,owner,proof) = Start();
        var match = sim.UpcomingMatchdays(owner).First();
        if (cancel)
        {
            sim.ConfirmChoreography(owner,match.Id,StandDesignCatalog.LayoutIdFor(proof.Design,1));
            sim.CancelChoreography(owner,match.Id,"Stand closed");
        }
        sim.AdvanceTo(match.Date);
        var card = proof with { Kind=GoodsKind.Card,Fixture=match.Id };
        var unavailable = sim.QuoteGoods(owner,card,1,tribute:true);
        Assert.Equal(GoodsLimit.Tribute,unavailable.Limit);
        Assert.Throws<InvalidOperationException>(()=>sim.CommissionGoods(unavailable,true));
        var regular = sim.CommissionGoods(sim.QuoteGoods(owner,card,1),true);
        sim.AdvanceTo(regular.Ready);
        var saved = Reload(world,j=>{
            Assert.True(j["FormatVersion"]!.GetValue<int>()<177);
            Assert.False(j["GoodsRuns"]![0]!.AsObject().ContainsKey("Tribute"));
        });
        Assert.Null(Assert.Single(saved.GoodsRuns).Tribute);
        Assert.Throws<InvalidDataException>(()=>Reload(saved,j=>j["FormatVersion"]=177));
    }

    [Fact]
    public void Tribute_hold_preserves_the_original_after_a_later_balance_payment()
    {
        var (world,sim,owner,card) = PlayedCard();
        var offer = sim.QuoteGoods(owner,card,3,deposit:true,tribute:true);
        var held = sim.CommissionGoods(offer,true);
        sim.AdvanceTo(held.Deposit!.Due);
        world = Reload(world);
        var pending = Assert.Single(world.GoodsRuns);
        Assert.Equal(5m,pending.NetCost);
        Assert.Equal(4m,pending.Outstanding);
        Assert.Empty(pending.Lots);
        sim = CampaignSimulator.ForLivePilot(world);
        var paid = sim.SettleGoods(pending.Id,pending.Outstanding);
        Assert.Empty(paid.Lots);
        sim.AdvanceTo(paid.Ready);
        var saved = Reload(world);
        var job = Assert.Single(saved.GoodsRuns);
        Assert.Equal(9m,job.NetCost);
        Assert.Equal(offer.Tribute,Assert.IsType<GoodsTribute>(job.Tribute));
        Assert.Equal(3,job.Stock);
        Assert.Equal(held.Deposit.Due.AddDays(1),Assert.Single(job.Lots).On);
    }
}
