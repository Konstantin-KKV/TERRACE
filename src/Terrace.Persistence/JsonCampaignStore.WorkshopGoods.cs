using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadGoodsRuns(CampaignSnapshot snapshot, WorldState world)
    {
        const string wallet = "Personal: " + GoodsRun.Wallet;
        var runs = snapshot.GoodsRuns ?? [];
        bool newStock=runs.Any(r=>r?.Proof?.RequiresNewStockFormat()==true) ||
            snapshot.WorkshopProjects?.Any(p=>p?.Proof?.RequiresNewStockFormat()==true)==true;
        if (newStock ? snapshot.FormatVersion<StockRangeVersion : snapshot.FormatVersion==StockRangeVersion)
            throw new InvalidDataException("Incorrect format for workshop shirts, stickers or pin badges.");
        bool posters=runs.Any(r=>r?.Proof?.Kind==GoodsKind.Poster);
        if (posters && snapshot.FormatVersion<PosterVersion || !posters && snapshot.FormatVersion==PosterVersion)
            throw new InvalidDataException("Incorrect format for the poster register.");
        bool tributes=runs.Any(r=>r?.Tribute!=null);
        if (tributes && snapshot.FormatVersion<GoodsTributeVersion || !tributes && snapshot.FormatVersion==GoodsTributeVersion)
            throw new InvalidDataException("Incorrect format for commemorative prints.");
        bool delayed=runs.Any(r=>r?.Delay!=null);
        if (delayed && snapshot.FormatVersion<GoodsDelayVersion || !delayed && snapshot.FormatVersion==GoodsDelayVersion)
            throw new InvalidDataException("Incorrect format for delayed workshop handovers.");
        bool holds=runs.Any(r=>r?.Deposit!=null);
        if (holds && snapshot.FormatVersion<GoodsDepositVersion || !holds && snapshot.FormatVersion==GoodsDepositVersion)
            throw new InvalidDataException("Incorrect format for held workshop orders.");
        bool prepared=runs.Any(r=>r?.Bench!=null);
        if (prepared && snapshot.FormatVersion<GoodsBenchVersion || !prepared && snapshot.FormatVersion==GoodsBenchVersion)
            throw new InvalidDataException("Incorrect format for room-assisted printing.");
        int payments = world.Transactions.Count(t => t.Category is GoodsRun.Cost or GoodsRun.Refund or GoodsRun.Income or wallet);
        int records = world.History.Count(h => h.Type is GoodsRun.Paid or GoodsRun.Final or GoodsRun.Delivered or GoodsRun.Cancelled or GoodsRun.Sold or GoodsRun.Deferred);
        if (runs.Count == 0)
        {
            if (payments != 0 || records != 0 || snapshot.FormatVersion == GoodsFormatVersion)
                throw new InvalidDataException("A workshop print order is missing.");
            return;
        }
        if (snapshot.FormatVersion < GoodsFormatVersion)
            throw new InvalidDataException("This campaign format cannot contain workshop products.");

        var index = IndexFor(world);
        var ids = new HashSet<Guid>();
        var recent = new Dictionary<OrganizationId, GoodsRun>();
        bool Unique(Guid id) => id != Guid.Empty && ids.Add(id);
        bool Item(Guid id) => Unique(id) && index.Transactions[id].Count == 0 && index.History[new EventId(id)].Count == 0;
        bool Debit(Guid id, DateOnly date, string kind, decimal amount, string from, string to)
        {
            payments--;
            return Unique(id) && index.Transactions[id] is { Count: 1 } transaction &&
                transaction[0] == new FinancialTransaction(id, date, amount, from, to, kind);
        }
        bool Entry(OrganizationId owner, EventId id, DateOnly date, string type, Guid[] links)
        {
            records--;
            return Unique(id.Value) && index.History[id] is { Count: 1 } entries &&
                entries[0] is { RestrictedTo: { Count: 1 } audience, RelatedEntityIds: { } refs } entry &&
                entry.Type == type && entry.Date == date && audience.Contains(owner) && refs.SequenceEqual(links);
        }

        // The key can be handed back after an order on the very same day.
        // Reconstruct access at the paid receipt, never from today's address.
        var positions=new Dictionary<EventId,int>();
        if (prepared || holds || delayed || tributes)
        {
            var keys=world.HeadquartersDecisions.Select(d=>d.HistoryId).ToHashSet();
            for (int i=0;i<world.History.Count;i++)
            {
                var e=world.History[i];
                if (tributes && e.Type is "StandDesignCreated" or "StandDesignRevised" or "FixtureResult" or "ChoreographyOutcome")
                    positions.TryAdd(e.Id,i);
                if (e.Type is GoodsRun.Paid or GoodsRun.Final or GoodsRun.Delivered or GoodsRun.Cancelled or GoodsRun.Sold or GoodsRun.Deferred or "BannerDisplayed" || keys.Contains(e.Id)) positions.TryAdd(e.Id,i);
            }
        }
        bool ValidRate(GoodsRun run)
        {
            var standard=GoodsRate.Pilot(run.Proof);
            if (run.Bench==null) return run.Rate==standard;
            if (!positions.TryGetValue(run.Receipt,out int at)) return false;
            var lease=world.HeadquartersDecisions.LastOrDefault(d=>d.OrganizationId==run.Owner &&
                d.EffectiveOn<=run.OrderedOn && positions.TryGetValue(d.HistoryId,out var pos) && pos<at);
            if (lease?.Kind!=HeadquartersDecisionKind.RentRoom) return false;
            var fit=world.HeadquartersImprovementOf(lease.Id);
            var bench=new GoodsBench(lease.Id,fit!=null && fit.ReadyOn<=run.OrderedOn ? fit.Id : null);
            return run.Bench==bench && run.Rate==bench.Apply(standard) &&
                run.Rate.Days(run.Quantity)<standard.Days(run.Quantity);
        }

        bool PrinterAvailable(GoodsRun run)
        {
            if (!recent.TryGetValue(run.Owner, out var previous)) return true;
            if (previous.Open) return false;
            var released = previous.Stop?.On ?? previous.Ready;
            if (run.OrderedOn != released) return run.OrderedOn > released;
            if (previous.Deposit == null && run.Deposit == null && previous.Delay == null && run.Delay == null) return true;

            // Same-day reuse starts after the return receipt or final delivery.
            // A later sale at the members' counter does not occupy the printer.
            var release = previous.Stop?.Record ?? previous.Lots[^1].Record;
            return positions.TryGetValue(release, out int end) &&
                positions.TryGetValue(run.Receipt, out int start) && end < start;
        }

        foreach (var run in runs)
        {
            if (run == null || !Item(run.Id) || !run.PrivateUse || run.Proof is not { } proof ||
                run.OrderedOn == default || run.OrderedOn > world.CurrentDate ||
                !GoodsProof.FitsRun(proof.Kind,run.Quantity) || run.Lots == null ||
                !world.ValidGoodsSubject(run.Owner, proof, run.OrderedOn) || !ValidRate(run) ||
                run.OrderedOn.DayNumber+run.Rate.Days(run.Quantity)+(run.Deposit!=null ? GoodsDeposit.Days : 0)>DateOnly.MaxValue.DayNumber ||
                !PrinterAvailable(run))
                throw new InvalidDataException("Invalid product, permission, capacity or overlapping workshop runs.");
            var revision = world.StandDesigns.FirstOrDefault(d => d.Id == proof.Design && d.OwnerId == run.Owner)?
                .Revisions.FirstOrDefault(r => r.Number == proof.Revision && r.SavedOn <= run.OrderedOn);
            var account = run.Owner.Value.ToString();
            if (revision == null ||
                !Debit(run.Debit, run.OrderedOn, GoodsRun.Cost, -run.Initial, account, run.Voucher) ||
                !Entry(run.Owner, run.Receipt, run.OrderedOn, GoodsRun.Paid, run.OrderLinks(revision)))
                throw new InvalidDataException("The product has lost its source artwork, order or payment.");
            if (run.Tribute is { } tribute &&
                (tribute != GoodsTribute.Resolve(world,run.Owner,proof,run.OrderedOn,
                    id => index.History[id] is [var h] ? h : null,
                    id => index.Transactions[id] is [var t] ? t : null) ||
                 !positions.TryGetValue(tribute.Edition,out var edition) ||
                 !positions.TryGetValue(tribute.Result,out var score) ||
                 !positions.TryGetValue(tribute.Display,out var lift) ||
                 !(edition < score && score < lift && lift < positions[run.Receipt])))
                throw new InvalidDataException("Missing original artwork, score or paid stand performance.");
            var last = run.Stop?.On ?? world.CurrentDate;
            bool ordered=run.Deposit!=null || run.Delay!=null || run.Tribute!=null;
            int previousRow=ordered ? positions[run.Receipt] : -1;
            bool Next(EventId receipt)
            {
                if (!ordered) return true;
                if (!positions.TryGetValue(receipt,out int at) || at<=previousRow) return false;
                previousRow=at;
                return true;
            }
            if (run.Deposit is { } hold)
            {
                if (run.Quantity<3 || hold.Due!=run.OrderedOn.AddDays(GoodsDeposit.Days))
                    throw new InvalidDataException("Invalid print hold or deadline.");
                if (hold.Paid is { } paid)
                {
                    if (paid.On<run.OrderedOn || paid.On>hold.Due || paid.On>last ||
                        paid.Amount!=run.Rate.Total(run.Quantity)-run.Initial ||
                        !Debit(paid.Debit,paid.On,GoodsRun.Cost,-paid.Amount,account,run.Voucher) ||
                        !Entry(run.Owner,paid.Record,paid.On,GoodsRun.Final,run.BalanceLinks(paid.Debit)) || !Next(paid.Record))
                        throw new InvalidDataException("Invalid workshop balance.");
                }
                else if (run.Lots.Count!=0 || last>hold.Due.AddDays(run.Stop==null ? 0 : 1))
                    throw new InvalidDataException("Unpaid work delivered or stale print hold.");
            }
            // An older campaign may already contain carrier appearances. Only a
            // recorded handover binds this order to an actual member of that crew.
            int workDays=last.DayNumber-run.Start.DayNumber;
            if (run.Delay is { } delay)
            {
                if (run.Deposit is { Paid:null } || run.Start.DayNumber+run.Rate.Days(run.Quantity)>=DateOnly.MaxValue.DayNumber ||
                    delay.On<=run.Start || delay.On>=run.Start.AddDays(run.Rate.Days(run.Quantity)) || delay.On>last ||
                    !Unique(delay.Duty.Value) || index.History[delay.Duty] is not { Count:1 } duty ||
                    duty[0].Type!="BannerDisplayed" || duty[0].Date!=delay.On ||
                    !world.Banners.Any(b=>b.OwnerId==run.Owner && b.Appearances.Any(a=>a.HistoryId==delay.Duty &&
                        a.Date==delay.On && a.Assigned?.Contains(proof.Maker)==true)))
                    throw new InvalidDataException("Invalid maker, duty or date for a postponed handover.");
                if (last>=delay.Skip) workDays--;
            }
            int expectedLots=run.Deposit is {Paid:null} ? 0 : Math.Min(workDays,run.Rate.Days(run.Quantity));
            if (last < run.OrderedOn || last > world.CurrentDate || run.Lots.Count != expectedLots)
                throw new InvalidDataException("Missing or premature product delivery.");
            int remaining = run.Quantity;
            for (int i = 0; i < run.Lots.Count; i++)
            {
                var lot = run.Lots[i];
                if (lot?.Items == null || lot.On != run.DeliveryOn(i + 1) || !Next(lot.Record) ||
                    lot.Items.Count != Math.Min(remaining, run.Rate.DailyCapacity) || !lot.Items.All(Item) ||
                    !Entry(run.Owner, lot.Record, lot.On, GoodsRun.Delivered, run.DeliveryLinks(lot.Items, lot.On)))
                    throw new InvalidDataException("Invalid delivery date, serial number or ownership.");
                if (run.Delay is { } pause && pause.On==lot.On &&
                    (!Next(pause.Duty) || !Entry(run.Owner, pause.Record, pause.On, GoodsRun.Deferred,
                        run.DelayLinks(lot.Record, pause.Duty)) || !Next(pause.Record)))
                    throw new InvalidDataException("The postponed handover must follow its lot and carrier duty.");
                remaining -= lot.Items.Count;
            }
            if (run.Stop is { } stop && (remaining == 0 || !Next(stop.Record) ||
                stop.Returned != (run.Deposit is {Paid:null} ? 1 : remaining)*run.Rate.Unit ||
                !Debit(stop.Credit, stop.On, GoodsRun.Refund, stop.Returned, run.Voucher, account) ||
                !Entry(run.Owner, stop.Record, stop.On, GoodsRun.Cancelled, run.RefundLinks(stop.Credit))))
                throw new InvalidDataException("Invalid return for unfinished items.");
            if (run.Sale is { } sale && (world.Career is not { } career || sale.Buyer != career.CharacterId ||
                run.Lots.Count == 0 || sale.Item != run.Lots[0].Items[0] ||
                ordered && (!positions.TryGetValue(sale.Record,out int saleAt) || saleAt<=positions[run.Lots[0].Record]) || sale.On < run.Lots[0].On ||
                sale.On < career.StartedOn || sale.On > world.CurrentDate || sale.Price != run.Rate.Unit ||
                (run.Reservation is {Refund:null} reserve
                    ? sale.PersonalDebit!=reserve.Debit || sale.On!=run.Lots[0].On
                    : !Debit(sale.PersonalDebit,sale.On,wallet,-sale.Price,sale.Buyer.Value.ToString(),GoodsRun.Wallet)) ||
                !Debit(sale.GroupCredit, sale.On, GoodsRun.Income, sale.Price, run.Voucher, account) ||
                !Entry(run.Owner, sale.Record, sale.On, GoodsRun.Sold, run.SaleLinks(sale))))
                throw new InvalidDataException("Invalid owner transfer, personal debit or group receipt.");
            recent[run.Owner] = run;
            world.GoodsRuns.Add(run);
        }
        if (payments != 0 || records != 0) throw new InvalidDataException("Orphaned workshop records.");
    }
}
