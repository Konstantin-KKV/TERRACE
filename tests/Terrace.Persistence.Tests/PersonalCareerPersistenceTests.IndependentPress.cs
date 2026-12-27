using System.Text.Json.Nodes;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

namespace Terrace.Persistence.Tests;

public sealed partial class PersonalCareerPersistenceTests
{
    private static (WorldState World, CampaignSimulator Sim, Fixture Game) IndependentPressStart(bool shared = true)
    {
        var (world, sim, game) = ReportStart(shared);
        sim.AdvanceTo(game.Date.AddDays(shared ? 0 : 1));
        sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"An early song in the end.");
        Assert.Equal(PrintBlock.Share,sim.QuotePublication(game.Id,8,3).Block);
        sim.PublishDispatch(game.Id);
        Assert.Throws<InvalidOperationException>(() => sim.OrderPublication(game.Id,8,3));
        sim.ShareDispatch(game.Id);
        Assert.Equal(PrintBlock.Morning,sim.QuotePublication(game.Id,8,3).Block);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        return (world,sim,game);
    }

    [Fact]
    public void IndependentPressEarnedReadersSmallRunProfitAndSingleDrawRemainSeparateFromGroupCash()
    {
        var (world,sim,game) = IndependentPressStart();
        var group = world.Organizations[world.SelectedOrganizationId!.Value];
        var cash = group.Cash;
        var start = world.PersonalBalance(Mikhail);
        var hours = sim.PersonalFreeHours(world.CurrentDate);
        var sequence = world.IdentifierSequence;
        var offer = sim.QuotePublication(game.Id,8,3);
        Assert.Null(offer.Block);
        Assert.Equal(1,offer.Readers);
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.OrderPublication(game.Id,9,3));
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.OrderPublication(game.Id,8,1));
        var order = sim.OrderPublication(game.Id,8,3);
        Assert.Equal(hours-2,sim.PersonalFreeHours(world.CurrentDate));
        Assert.Equal(start-offer.Required,world.PersonalBalance(Mikhail));
        Assert.Equal(0,order.Till);
        Assert.Equal(0,order.Stock);
        Assert.Equal(sequence,world.IdentifierSequence);
        Assert.Throws<InvalidOperationException>(() => sim.OrderPublication(game.Id,8,3));
        Assert.Throws<InvalidOperationException>(() => sim.ManagePublication(PrintAction.OpeningSale));
        Assert.Throws<InvalidOperationException>(() => sim.ManagePublication(PrintAction.Draw));
        Assert.Equal(cash,group.Cash);
        Assert.DoesNotContain(sim.PersonalHistory(Nikita),e => e.Id == order.Id);
        Assert.Null(sim.PublishedNewsItem(group.Id,order.Id));
        sim.SetPersonalMode(false);
        sim.AdvanceTo(order.Due!.Value);
        Assert.Throws<InvalidOperationException>(() => sim.ManagePublication(PrintAction.Draw));
        sim.SetPersonalMode(true);
        var sale = world.Career!.Press!.Publication!.Last();
        Assert.Equal(PrintAction.OpeningSale,sale.Action);
        Assert.Equal(8,sale.Sold);
        Assert.Equal(24m,sale.Till);
        Assert.True(sale.Till > offer.Cost);
        Assert.Null(sale.Due);
        var balance = world.PersonalBalance(Mikhail);
        var groupToday = world.Organizations[group.Id].Cash;
        var draw = sim.ManagePublication(PrintAction.Draw);
        Assert.Equal(sale.Till,draw.Transfer);
        Assert.Equal(balance + sale.Till,world.PersonalBalance(Mikhail));
        Assert.Equal(groupToday,world.Organizations[group.Id].Cash);
        Assert.Throws<InvalidOperationException>(() => sim.ManagePublication(PrintAction.Draw));
        Assert.Equal(0m,sim.ManagePublication(PrintAction.Close).Transfer);
        Assert.Throws<InvalidOperationException>(() => sim.ManagePublication(PrintAction.Close));
        Assert.Equal(PrintBlock.AlreadyPrinted,sim.QuotePublication(game.Id,8,3).Block);
        Console.WriteLine($"PRINT_SMALL cost={offer.Cost} revenue={sale.Revenue} readers={sale.Readers} sold={sale.Sold} profit={sale.Till-offer.Cost}");
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,false,true);
            var active = store.Load(path);
            Assert.Equal(world.PersonalBalance(Mikhail),active.PersonalBalance(Mikhail));
            Assert.Equal(world.Career.Press.Publication,active.Career!.Press!.Publication);
        });
    }

    [Fact]
    public void IndependentPressLargeRunHasUnsoldStockDiscountAndDatedReplayUnderObserverControl()
    {
        var (world,sim,game) = IndependentPressStart();
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            Assert.InRange(JsonNode.Parse(File.ReadAllText(path))!["FormatVersion"]!.GetValue<int>(),42,61);
            var prior = store.Load(path);
            var simulator = new CampaignSimulator(prior);
            var order = simulator.OrderPublication(game.Id,40,4);
            Assert.True(order.Due > world.CurrentDate.AddDays(2));
            store.Save(prior,path);
            var resumed = store.Load(path);
            var other = new CampaignSimulator(resumed);
            other.SetPersonalMode(false);
            other.AdvanceTo(order.Due!.Value);
            other.SetPersonalMode(true);
            var ledger = resumed.Career!.Press!.Publication!;
            Assert.Equal(40,ledger[^1].Sold + ledger[^1].Stock);
            Assert.True(ledger[^1].CanDiscount);
            var hours = other.PersonalFreeHours(resumed.CurrentDate);
            var marked = other.ManagePublication(PrintAction.Markdown);
            Assert.Equal(3,marked.Price);
            Assert.Equal(hours-1,other.PersonalFreeHours(resumed.CurrentDate));
            Assert.Throws<InvalidOperationException>(() => other.ManagePublication(PrintAction.Markdown));
            store.Save(resumed,path,false,true);
            var branch = store.Load(path);
            var end = marked.Due!.Value.AddDays(7);
            other.AdvanceTo(end);
            var replay = new CampaignSimulator(branch);
            for (var day = branch.CurrentDate.AddDays(1); day <= end; day = day.AddDays(1)) replay.AdvanceTo(day);
            Assert.Equal(ledger,branch.Career!.Press!.Publication);
            Assert.Equal(4,ledger.Count);
            var final = ledger[^1];
            Assert.Equal(PrintAction.LastSale,final.Action);
            Assert.True(final.Discarded > 0);
            Assert.Equal(40,ledger.Sum(e => e.Sold) + final.Discarded);
            Assert.Equal(0,final.Stock);
            Assert.Null(final.Due);
            Assert.True(final.Till < order.Expense);
            Assert.Equal(final.Till,other.ManagePublication(PrintAction.Close).Transfer);
            Console.WriteLine($"PRINT_LARGE cost={order.Expense} sold={40-final.Discarded} unsold={final.Discarded} revenue={final.Till} profit={final.Till-order.Expense}");
            store.Save(resumed,path);
            Assert.Equal(ledger,store.Load(path).Career!.Press!.Publication);
        });
    }

    [Fact]
    public void IndependentPressUnwitnessedCopyCanFailAndClosingThePressCancelsAnObligationWithoutARefund()
    {
        var (world,sim,game) = IndependentPressStart(false);
        Assert.Equal(0,sim.QuotePublication(game.Id,20,3).Readers);
        var order = sim.OrderPublication(game.Id,20,3);
        var balance = world.PersonalBalance(Nikita);
        var closed = sim.ManagePublication(PrintAction.Close);
        Assert.Equal(20,closed.Discarded);
        Assert.Null(closed.Due);
        Assert.Equal(0,closed.Transfer);
        Assert.Equal(balance,world.PersonalBalance(Nikita));
        sim.AdvanceTo(order.Day.AddDays(30));
        Assert.Equal(2,world.Career!.Press!.Publication!.Count);
        Assert.Equal(PrintBlock.Stale,sim.QuotePublication(game.Id,20,3).Block);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            Assert.Equal(closed,store.Load(path).Career!.Press!.Publication!.Last());
        });
    }

    [Fact]
    public void IndependentPressRejectsBadDatesSourceStockPaymentsPrivateReceiptsAndMissingSettlements()
    {
        var (world,sim,game) = IndependentPressStart();
        var order = sim.OrderPublication(game.Id,8,3);
        sim.AdvanceTo(order.Due!.Value);
        sim.ManagePublication(PrintAction.Draw);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var original = File.ReadAllText(path);
            Assert.Equal(62,JsonNode.Parse(original)!["FormatVersion"]!.GetValue<int>());
            void Reject(Action<JsonNode,JsonArray> mutate)
            {
                var root = JsonNode.Parse(original)!;
                var journal = root["PersonalCareer"]!["Press"]!["Publication"]!.AsArray();
                mutate(root,journal);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((root,_) => root["FormatVersion"] = 55);
            Reject((root,_) => root["PersonalCareer"]!["Press"]!["Publication"] = null);
            Reject((_,rows) => rows[0]!["Quantity"] = 7);
            Reject((_,rows) => rows[0]!["Readers"] = 11);
            Reject((_,rows) => rows[0]!["Day"] = "2026-07-01");
            Reject((_,rows) => rows[0]!["Fixture"]!["Value"] = Guid.Empty);
            Reject((_,rows) => rows[1]!["Stock"] = 40);
            Reject((_,rows) => rows[1]!["Revenue"] = 9999m);
            Reject((_,rows) => rows[1]!["Action"] = 99);
            Reject((_,rows) => rows.RemoveAt(1));
            Reject((root,_) => root["Transactions"]!.AsArray().Last()!["Amount"] = 500m);
            Reject((root,_) => root["Transactions"]!.AsArray().Add(root["Transactions"]!.AsArray().Last()!.DeepClone()));
            Reject((root,_) => root["History"]!.AsArray().Last()!["RestrictedTo"] = null);
        });
    }

    [Fact]
    public void IndependentPressDisruptedMaterialsDelayDeliveryAndOrdersRespectTimeAndHouseholdFunds()
    {
        var (world,sim,game) = IndependentPressStart();
        var offer = sim.QuotePublication(game.Id,8,3);
        sim.SetPersonalMode(false);
        var crisis = sim.FollowRegionalCrisis(world.SelectedOrganizationId!.Value);
        sim.AdvanceTo(crisis.StartsOn);
        sim.SetPersonalMode(true);
        var revised = sim.QuotePublication(game.Id,8,3);
        Assert.True(revised.Cost > offer.Cost);
        Assert.Equal(3,revised.Delivery!.Value.DayNumber-world.CurrentDate.DayNumber);
        Assert.True(revised.Low < offer.Low);
        var order = sim.OrderPublication(game.Id,8,3);
        Assert.Equal(revised.Cost,order.Expense);
        sim.AdvanceTo(order.Due!.Value.AddDays(10));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            Assert.Equal(world.Career!.Press!.Publication,store.Load(path).Career!.Press!.Publication);
        });
        var (busy,writer,stamp) = IndependentPressStart();
        writer.DoPersonalActivity(PersonalActionKind.Study);
        writer.DoPersonalActivity(PersonalActionKind.Volunteer);
        writer.DoPersonalActivity(PersonalActionKind.Family);
        Assert.Equal(PrintBlock.Time,writer.QuotePublication(stamp.Id,8,3).Block);
        Assert.Throws<InvalidOperationException>(() => writer.OrderPublication(stamp.Id,8,3));
        Assert.Null(busy.Career!.Press!.Publication);
        Console.WriteLine($"PRINT_CRISIS normal={offer.Cost} disrupted={revised.Cost} lead=3 estimates={offer.Low}-{offer.High}/{revised.Low}-{revised.High}");
    }

    [Fact]
    public void IndependentPressLocalSupplierChoiceChangesTimingDemandAndExposureToDisruption()
    {
        var (world,sim,game) = IndependentPressStart();
        PrintEstimate Offer(PrintSupplier printer, int copies) => sim.QuotePublication(game.Id,copies,3,printer);
        var usual = Offer(PrintSupplier.CopyShop,8);
        var nextDay = Offer(PrintSupplier.Express,8);
        var pooled = Offer(PrintSupplier.Cooperative,40);
        Assert.Equal(15.6m,usual.Cost);
        Assert.Equal(18.3m,nextDay.Cost);
        Assert.Equal(32m,pooled.Cost);
        Assert.Equal(world.CurrentDate.AddDays(1),nextDay.Delivery);
        Assert.Equal(world.CurrentDate.AddDays(5),pooled.Delivery);
        Assert.True(Offer(PrintSupplier.Cooperative,8).Cost > usual.Cost);
        Assert.True(Offer(PrintSupplier.CopyShop,40).Cost > pooled.Cost);
        Assert.True(Offer(PrintSupplier.Express,20).High > Offer(PrintSupplier.Cooperative,20).High);
        Assert.Equal(PrintBlock.Capacity,Offer(PrintSupplier.Express,40).Block);
        Assert.Throws<InvalidOperationException>(() => sim.OrderPublication(game.Id,40,3,PrintSupplier.Express));
        Assert.Throws<ArgumentOutOfRangeException>(() => Offer((PrintSupplier)73,8));
        Assert.Null(world.Career!.Press!.Publication);
        sim.SetPersonalMode(false);
        var crisis = sim.FollowRegionalCrisis(world.SelectedOrganizationId!.Value);
        sim.AdvanceTo(crisis.StartsOn);
        sim.SetPersonalMode(true);
        var delayed = Offer(PrintSupplier.Cooperative,40);
        Assert.Equal(41.87m,delayed.Cost);
        Assert.Equal(world.CurrentDate.AddDays(8),delayed.Delivery);
        Assert.Equal(world.CurrentDate.AddDays(2),Offer(PrintSupplier.Express,8).Delivery);
        Assert.Equal(delayed.Cost,sim.OrderPublication(game.Id,40,3,PrintSupplier.Cooperative).Expense);
        sim.AdvanceTo(delayed.Delivery!.Value);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            Assert.Equal(world.Career!.Press!.Publication,store.Load(path).Career!.Press!.Publication);
            var original = File.ReadAllText(path);
            Assert.Equal(66,JsonNode.Parse(original)!["FormatVersion"]!.GetValue<int>());
            void Reject(Action<JsonNode,JsonArray> mutate)
            {
                var root = JsonNode.Parse(original)!;
                var rows = root["PersonalCareer"]!["Press"]!["Publication"]!.AsArray();
                mutate(root,rows);
                File.WriteAllText(path,root.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((root,_) => root["FormatVersion"] = 62);
            Reject((_,rows) => rows[0]!["Contract"] = null);
            Reject((_,rows) => rows[0]!["Contract"]!["Supplier"] = 0);
            Reject((_,rows) => rows[0]!["Contract"]!["Supplier"] = 99);
            Reject((_,rows) => rows[0]!["Contract"]!["PriorDelivery"] = rows[1]!["Id"]!.DeepClone());
            Reject((_,rows) => rows[0]!["Contract"]!["Discount"] = 2m);
            Reject((_,rows) => rows[1]!["Contract"] = rows[0]!["Contract"]!.DeepClone());
        });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void IndependentPressRushPremiumOnlyBeatsTheShopWhenTimingMatters(int wait)
    {
        decimal Profit(PrintSupplier printer)
        {
            var (world,sim,game) = IndependentPressStart();
            if (wait != 0) sim.AdvanceTo(world.CurrentDate.AddDays(wait));
            var order = sim.OrderPublication(game.Id,20,3,printer);
            sim.AdvanceTo(order.Due!.Value.AddDays(IndependentPublication.StallDays));
            return sim.ManagePublication(PrintAction.Close).Transfer - order.Expense;
        }
        var shop = Profit(PrintSupplier.CopyShop);
        var rush = Profit(PrintSupplier.Express);
        Console.WriteLine($"PRINT_TIMING wait={wait} standard={shop} rush={rush}");
        Assert.True(wait == 0 ? shop > rush : rush > shop);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IndependentPressOnlyDeliveredRunsEarnARepeatDiscountAtThatPrinter(bool cancelled)
    {
        var (world,sim,game) = IndependentPressStart();
        var order = sim.OrderPublication(game.Id,8,3,PrintSupplier.Cooperative);
        if (cancelled) sim.ManagePublication(PrintAction.Close);
        var next = sim.UpcomingPersonalFixtures().First();
        var offer = sim.PersonalTripOffers(next.Id).First(o => o.UnavailableReason == null);
        sim.BookPersonalTrip(next.Id,offer.Travel);
        sim.AdvanceTo(next.Date.AddDays(1));
        sim.DraftDispatch(next.Id,PressDesk.InTheEnd,"An away report from the second match.");
        sim.PublishDispatch(next.Id);
        sim.ShareDispatch(next.Id);
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        var express = sim.QuotePublication(next.Id,8,3,PrintSupplier.Express);
        Assert.Null(express.Contract!.PriorDelivery);
        var pooled = sim.QuotePublication(next.Id,8,3,PrintSupplier.Cooperative);
        Assert.Equal(cancelled ? 0m : 2m,pooled.Contract!.Discount);
        var delivery = world.Career!.Press!.Publication!.SingleOrDefault(e => e.Action == PrintAction.OpeningSale);
        Assert.Equal(!cancelled,delivery != null);
        Assert.Equal(delivery?.Id,pooled.Contract.PriorDelivery);
        var second = sim.OrderPublication(next.Id,8,3,PrintSupplier.Cooperative);
        Assert.Equal(pooled.Contract,second.Contract);
        Assert.Equal(order.Expense - pooled.Contract.Discount - (cancelled ? 0 : 4),second.Expense);
        if (delivery != null) Assert.Contains(delivery.Id.Value,world.History.Single(e => e.Id == second.Id).RelatedEntityIds);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            Assert.Equal(world.Career!.Press!.Publication,store.Load(path).Career!.Press!.Publication);
        });
    }

    [Theory]
    [InlineData(2026, 8, 3, PrintSupplier.Express)]
    [InlineData(99, 8, 3, PrintSupplier.Express)]
    [InlineData(2026, 20, 2, PrintSupplier.Cooperative)]
    [InlineData(99, 20, 2, PrintSupplier.Cooperative)]
    [InlineData(2026, 40, 4, PrintSupplier.Cooperative)]
    [InlineData(99, 40, 4, PrintSupplier.Cooperative)]
    [InlineData(2026, 8, 3)]
    [InlineData(2026, 20, 2)]
    [InlineData(2026, 40, 4)]
    [InlineData(99, 8, 3)]
    [InlineData(99, 20, 2)]
    [InlineData(99, 40, 4)]
    [InlineData(2026, 8, 3, PrintSupplier.CopyShop, PrintTrade.Handbill, TradePremises.Home)]
    [InlineData(2026, 8, 3, PrintSupplier.CopyShop, PrintTrade.Sticker, TradePremises.Station)]
    [InlineData(2026, 8, 3, PrintSupplier.CopyShop, PrintTrade.Souvenir, TradePremises.Home)]
    [InlineData(99, 8, 3, PrintSupplier.CopyShop, PrintTrade.Sticker, TradePremises.Home)]
    [InlineData(99, 20, 4, PrintSupplier.CopyShop, PrintTrade.Sticker, TradePremises.Home)]
    [InlineData(99, 8, 3, PrintSupplier.CopyShop, PrintTrade.Souvenir, TradePremises.Station)]
    public void IndependentPressFiveSeasonEconomicsFollowOnlyAttendedAndPublishedMatches(int seed, int run, int price,
        PrintSupplier supplier = PrintSupplier.CopyShop, PrintTrade? line = null, TradePremises site = TradePremises.Home)
    {
        var world = CampaignFactory.CreateNewCampaign(seed);
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        sim.ChangePersonalEmployment(PersonalEmployment.FullTime);
        var trade = line.HasValue ? new TradePlan(line.Value,site) : null;
        var end = world.CurrentDate.AddYears(5);
        var filed = 0;
        var cashShortfalls = 0;
        var carried = 0;
        while (world.CurrentDate < end)
        {
            if (world.Career!.Health < 78 && sim.PersonalActivityUnavailableReason(PersonalActionKind.Rest) == null)
                sim.DoPersonalActivity(PersonalActionKind.Rest);
            var next = sim.UpcomingPersonalFixtures().FirstOrDefault(f => f.Date < end.AddDays(-12));
            if (next == null || next.Date.DayNumber - world.CurrentDate.DayNumber > 7)
            {
                sim.AdvanceTo(end.DayNumber - world.CurrentDate.DayNumber > 7 ? world.CurrentDate.AddDays(7) : end);
                continue;
            }
            var offer = sim.PersonalTripOffers(next.Id).FirstOrDefault(o => o.UnavailableReason == null);
            if (offer != null) sim.BookPersonalTrip(next.Id,offer.Travel);
            sim.AdvanceTo(next.Date.AddDays(1));
            if (sim.PreviewDispatch(next.Id,PressDesk.InTheEnd).Block != null
                || sim.PersonalFreeHours(world.CurrentDate) < 3) continue;
            sim.DraftDispatch(next.Id,PressDesk.InTheEnd,$"Public report {++filed}");
            sim.PublishDispatch(next.Id);
            sim.ShareDispatch(next.Id);
            sim.AdvanceTo(world.CurrentDate.AddDays(1));
            var quote = sim.QuotePublication(next.Id,run,price,supplier,trade:trade);
            if (quote.Block == PrintBlock.Funds)
            {
                cashShortfalls++;
                Assert.Throws<InvalidOperationException>(() => sim.OrderPublication(next.Id,run,price,supplier,trade:trade));
            }
            if (quote.Block != null) continue;
            if (quote.Required < quote.Cost) carried++;
            sim.OrderPublication(next.Id,run,price,supplier,trade:trade);
        }
        var entries = world.Career!.Press!.Publication!;
        var costs = entries.Sum(e => e.Expense);
        var sales = entries.Sum(e => e.Revenue);
        var stock = entries.Sum(e => e.Sold + e.Discarded);
        var orders = entries.Where(e => e.Action == PrintAction.Order).ToArray();
        Assert.True(orders.Length >= 4);
        Assert.Equal(orders.Length,orders.Select(e => e.Fixture).Distinct().Count());
        Assert.True(orders.Length <= filed);
        Assert.Equal(orders.Length * run,stock);
        Assert.All(orders.Zip(orders.Skip(1)),pair => Assert.True(pair.Second.Day.DayNumber - pair.First.Day.DayNumber >= 14));
        sim.ManagePublication(PrintAction.Close);
        Assert.Equal(sales-costs,entries.Sum(e => e.Transfer));
        Assert.Equal(0m,entries[^1].Till);
        var wages = world.Transactions.Where(t => t.Category=="Personal: Weekly pay").Sum(t => t.Amount);
        Assert.True(sales-costs < wages/4);
        Assert.Contains(orders,s => s.RecentSales > 0);
        if (trade == null || run > 8) Assert.Contains(entries,s => s.Discarded > 0);
        if (trade != null)
        {
            Assert.True(orders[0].Trade!.Equipment > 0);
            Assert.All(orders.Skip(1),order => Assert.Equal(0m,order.Trade!.Equipment));
            Assert.All(orders,order =>
            {
                Assert.Equal(trade,order.Trade!.Plan);
                Assert.Equal(site==TradePremises.Station,order.Trade!.Rent>0);
            });
            Assert.All(entries,entry=>Assert.InRange(entry.Reputation,0,4));
            if (run==20) Assert.True(costs > sales);
        }
        if (run == 8 && supplier == PrintSupplier.CopyShop) Assert.True(sales > costs && carried > 0);
        var repeat = orders.Count(o => o.Contract?.PriorDelivery != null);
        if (supplier != PrintSupplier.CopyShop)
        {
            Assert.True(repeat > 0);
            var prior = entries.Where(e => e.Action == PrintAction.OpeningSale).ToList();
            foreach (var order in orders)
            {
                var last = prior.LastOrDefault(e => e.Day < order.Day);
                var eligible = last != null && order.Day.DayNumber - last.Day.DayNumber <= 90;
                Assert.Equal(eligible ? last!.Id : (EventId?)null,order.Contract!.PriorDelivery);
                Assert.Equal(eligible ? supplier == PrintSupplier.Express ? 1m : 2m : 0m,order.Contract.Discount);
            }
            Assert.True(repeat < orders.Length - 1);
        }
        Console.WriteLine($"PRINT_5Y supplier={supplier} repeat={repeat} seed={seed} qty={run} price={price} paid={filed} orders={orders.Length} shortfalls={cashShortfalls} reinvested={carried} cost={costs} revenue={sales} net={sales-costs} sales={entries.Sum(e => e.Sold)} recycled={entries.Sum(e => e.Discarded)} wages={wages} line={line} site={site}");
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,false,true);
            var loaded = store.Load(path);
            Assert.Equal(entries,loaded.Career!.Press!.Publication);
            Assert.Equal(world.PersonalBalance(Nikita),loaded.PersonalBalance(Nikita));
            var yearbook=SupporterYearbook.ForCareer(loaded,Nikita);
            Assert.Equal(entries.Sum(e=>e.Sold),yearbook.Years.Sum(year=>yearbook.IndependentSales(year)?.Copies??0));
            foreach (var year in yearbook.Years)
            {
                var report=yearbook.IndependentSales(year);
                var receipts=entries.Where(r=>r.Day.Year==year && r.Sold>0).ToArray();
                if (receipts.Length==0)
                {
                    Assert.Null(report);
                    continue;
                }
                var totals=receipts.GroupBy(r=>r.Fixture).ToDictionary(b=>b.Key,b=>b.Sum(r=>r.Sold));
                Assert.Equal(totals.Count,report!.Issues);
                Assert.Equal(totals.Values.Max(),report.Best);
                Assert.Equal(report.Best,totals[report.Fixture]);
                Assert.Equal(totals.Values.Count(n=>n==report.Best),report.Tied);
                Assert.Equal(0,report.JointCopies);
                Assert.Equal(receipts.Last(r=>r.Fixture==report.Fixture).Id,report.Receipt);
                Assert.Equal(receipts.Sum(r=>r.Sold),report.Copies);
            }
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StandPress_priority_is_earned_only_after_collection_and_does_not_change_the_bill(bool cancel)
    {
        var (world,sim,game) = IndependentPressStart();
        var job = sim.OrderPublication(game.Id,8,3,PrintSupplier.StandPress);
        if (cancel) sim.ManagePublication(PrintAction.Close);
        sim.AdvanceTo(new DateOnly(2026,7,17));
        var entries = world.Career!.Press!.Publication!;
        var book = StandPrinter.Book(world,world.Career,entries,world.CurrentDate);
        Assert.Equal(!cancel,book.Reserve);
        Assert.Equal(!cancel,book.Open);
        Assert.Equal(entries.SingleOrDefault(e => e.Action == PrintAction.OpeningSale)?.Id,book.Referral);
        Assert.Equal(job.Contract!.Shop!.Closing,book.Cash);
        sim.AdvanceTo(new DateOnly(2026,8,1));
        var next = StandPrinter.Book(world,world.Career,entries,world.CurrentDate);
        Assert.True(next.MatchJobs > 0);
        Assert.Equal(job.Contract.Shop.Closing+next.MatchIncome-next.Upkeep,next.Cash);
        Assert.Equal(1,next.Orders);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var active = store.Load(path);
            Assert.Equal(next,StandPrinter.Book(active,active.Career!,active.Career!.Press!.Publication!,active.CurrentDate));
        });
    }

    [Fact]
    public void StandPress_programme_income_can_reopen_a_suspended_workshop_without_player_orders()
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = CampaignSimulator.ForLivePilot(world);
        sim.BeginPersonalCareer(Nikita);
        var started = world.CurrentDate;
        var reduced = false;
        int stops = 0, restarts = 0;
        var active = true;
        var calendar = new List<string>();
        for (int month = 1; month <= 60; ++month)
        {
            sim.AdvanceTo(started.AddMonths(month));
            var shop = StandPrinter.Book(world,world.Career!,[],world.CurrentDate);
            Assert.Equal(0,shop.Orders);
            Assert.Equal(12m+shop.MatchIncome-shop.Upkeep,shop.Cash);
            Assert.True(shop.Cash >= 0);
            Assert.Equal(world.Fixtures.Count(f => f.HomeClubId == DepotPlacement.Club &&
                f.Date < world.CurrentDate && f.Date >= started && f.Result != null),shop.MatchJobs);
            if (shop.Capacity is > 0 and < 40) reduced = true;
            if (active && shop.Capacity == 0) ++stops;
            if (!active && shop.Capacity > 0) ++restarts;
            active = shop.Capacity > 0;
            if (!active) Assert.False(shop.Open);
            Assert.Equal(stops,shop.Suspensions);
            calendar.Add(shop.Capacity.ToString());
        }
        Console.WriteLine($"PRESS_ROOM_5Y stops={stops} restarts={restarts} capacity={string.Join(",",calendar)}");
        Assert.True(reduced && stops >= 1 && restarts >= 1);
        // Keep it usable for most of each season and avoid permanent solvency.
        Assert.InRange(calendar.Count(capacity => capacity != "0"),30,57);
        Assert.Null(world.Career!.Press?.Publication);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var copy = store.Load(path);
            Assert.Equal(StandPrinter.Book(world,world.Career!,[],world.CurrentDate),
                StandPrinter.Book(copy,copy.Career!,[],copy.CurrentDate));
        });
    }

    [Theory]
    [InlineData(8,3)]
    [InlineData(40,4)]
    public void StandPress_one_paid_run_replays_materials_receipts_and_delivery_without_wire(int copies,int days)
    {
        var (world,sim,game) = IndependentPressStart();
        Assert.Equal(new DateOnly(2026,7,11),world.CurrentDate);
        Assert.Null(world.Wire);
        var cash = world.PersonalBalance(Mikhail);
        var group = world.SelectedOrganizationId!.Value;
        var treasury = world.Organizations[group].Cash;
        var count = world.Transactions.Count;
        var quote = sim.QuotePublication(game.Id,copies,3,PrintSupplier.StandPress);
        Assert.Null(quote.Block);
        var shop = Assert.IsType<StandPressState>(quote.Shop);
        Assert.True(shop.Open);
        Assert.Equal(0,shop.Orders);
        Assert.Equal(40,shop.Capacity);
        Assert.Equal(12m,shop.Cash);
        Assert.Equal(2m+.65m*copies,quote.Printer);
        Assert.Equal(world.CurrentDate.AddDays(days),quote.Delivery);
        Assert.Equal(cash,world.PersonalBalance(Mikhail));
        Assert.Equal(count,world.Transactions.Count);
        var order = sim.OrderPublication(game.Id,copies,3,PrintSupplier.StandPress);
        Assert.Equal(quote.Cost,order.Expense);
        Assert.Equal(quote.Delivery,order.Due);
        Assert.Equal(PrintSupplier.StandPress,order.Contract!.Supplier);
        var slip = Assert.IsType<StandPressSlip>(order.Contract.Shop);
        Assert.Equal(shop.Cash,slip.Opening);
        Assert.True(slip.Materials > 0);
        Assert.Equal(quote.Printer,slip.Received);
        Assert.Equal(slip.Opening+slip.Received-slip.Materials,slip.Closing);
        Assert.Null(slip.Referral);
        Assert.Throws<InvalidOperationException>(() => sim.OrderPublication(game.Id,copies,3,PrintSupplier.StandPress));
        Assert.Equal(cash-quote.Required,world.PersonalBalance(Mikhail));
        Assert.Equal(treasury,world.Organizations[group].Cash);
        Assert.Equal(count+1,world.Transactions.Count);
        var debit = world.Transactions.Last();
        Assert.Equal(-quote.Required,debit.Amount);
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path,compress:false);
            var original = File.ReadAllText(path);
            Assert.Equal(182,JsonNode.Parse(original)!["FormatVersion"]!.GetValue<int>());
            var loaded = store.Load(path);
            var play = new CampaignSimulator(loaded);
            var journal = loaded.Career!.Press!.Publication!;
            Assert.Equal(order,Assert.Single(journal));
            var due = order.Due!.Value;
            play.AdvanceTo(due.AddDays(-1));
            Assert.Single(journal);
            play.AdvanceTo(due);
            Assert.Equal(2,journal.Count);
            Assert.Equal(PrintAction.OpeningSale,journal[1].Action);
            Assert.Equal(copies,journal[1].Sold+journal[1].Stock);
            store.Save(loaded,path);
            var sold = store.Load(path);
            Assert.Equal(journal,sold.Career!.Press!.Publication!);
            Assert.Equal(debit,Assert.Single(sold.Transactions.Where(t => t.Category==debit.Category)));
            Assert.Null(sold.Wire);
            void Reject(Action<JsonNode,JsonNode> change)
            {
                var j = JsonNode.Parse(original)!;
                var contract = j["PersonalCareer"]!["Press"]!["Publication"]![0]!["Contract"]!;
                change(j,contract["Shop"]!);
                File.WriteAllText(path,j.ToJsonString());
                Assert.Throws<InvalidDataException>(() => store.Load(path));
            }
            Reject((j,_) => j["FormatVersion"]=181);
            Reject((_,s) => s["Opening"]=slip.Opening+1m);
            Reject((_,s) => s["Materials"]=slip.Materials-1m);
            Reject((_,s) => s["Received"]=slip.Received+1m);
            Reject((_,s) => s["Closing"]=slip.Closing+1m);
            Reject((_,s) => { s["Opening"]=slip.Opening+1m; s["Closing"]=slip.Closing+1m; });
        });
    }

    [Fact]
    public void StandPress_closed_Sunday_offers_Wednesday_without_booking_or_charging()
    {
        var (world,sim,game) = IndependentPressStart();
        sim.AdvanceTo(new DateOnly(2026,7,12));
        var before = (world.PersonalBalance(Mikhail),world.Transactions.Count,sim.PersonalFreeHours(world.CurrentDate));
        var offer = sim.QuotePublication(game.Id,8,3,PrintSupplier.StandPress);
        Assert.Equal(PrintBlock.ShopClosed,offer.Block);
        Assert.False(offer.Shop!.Open);
        Assert.Equal(new DateOnly(2026,7,15),offer.Shop.NextDay);
        Assert.Throws<InvalidOperationException>(() => sim.OrderPublication(game.Id,8,3,PrintSupplier.StandPress));
        Assert.Equal(before,(world.PersonalBalance(Mikhail),world.Transactions.Count,sim.PersonalFreeHours(world.CurrentDate)));
        Assert.Null(world.Career!.Press!.Publication);
        sim.AdvanceTo(offer.Shop.NextDay!.Value);
        Assert.Null(world.Career.Press.Publication);
        Assert.Null(sim.QuotePublication(game.Id,8,3,PrintSupplier.StandPress).Block);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StandPress_Friday_priority_requires_real_print_table_evidence(bool attended)
    {
        var world = CampaignFactory.CreateNewCampaign();
        var sim = new CampaignSimulator(world);
        sim.BeginPersonalCareer(Nikita);
        var owner = world.SelectedOrganizationId!.Value;
        var table = sim.CityCalendar(owner).First();
        Assert.Equal(CityActivity.PrintTable,table.Activity);
        var visit = attended ? sim.AttendCitySession(table) : null;
        sim.AdvanceTo(world.CurrentDate.AddDays(1));
        var game = sim.UpcomingPersonalFixtures().First();
        sim.BookPersonalTrip(game.Id,PersonalTravel.HomeTicket);
        sim.AdvanceTo(game.Date.AddDays(1));
        sim.DraftDispatch(game.Id,PressDesk.InTheEnd,"An early song in the end.");
        sim.PublishDispatch(game.Id);
        sim.ShareDispatch(game.Id);
        sim.AdvanceTo(new DateOnly(2026,7,17));
        WithSave(path =>
        {
            var store = new JsonCampaignStore();
            store.Save(world,path);
            var saved = store.Load(path);
            var writer = new CampaignSimulator(saved);
            var quote = writer.QuotePublication(game.Id,8,3,PrintSupplier.StandPress);
            var cash = saved.PersonalBalance(Nikita);
            if (visit == null)
            {
                Assert.NotNull(quote.Block);
                Assert.Throws<InvalidOperationException>(() => writer.OrderPublication(game.Id,8,3,PrintSupplier.StandPress));
                Assert.Equal(cash,saved.PersonalBalance(Nikita));
                return;
            }
            Assert.Null(quote.Block);
            var order = writer.OrderPublication(game.Id,8,3,PrintSupplier.StandPress);
            Assert.Equal(visit.Receipt,order.Contract!.Shop!.Referral);
            Assert.Equal(cash-quote.Required,saved.PersonalBalance(Nikita));
            store.Save(saved,path,compress:false);
            Assert.Equal(order,Assert.Single(store.Load(path).Career!.Press!.Publication!));
            var json = JsonNode.Parse(File.ReadAllText(path))!;
            json["PersonalCareer"]!["Press"]!["Publication"]![0]!["Contract"]!["Shop"]!["Referral"]!["Value"]=visit.Meeting.Value;
            File.WriteAllText(path,json.ToJsonString());
            Assert.Throws<InvalidDataException>(() => store.Load(path));
        });
    }
}
