using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadGoodsRuns(CampaignSnapshot snapshot, WorldState world)
    {
        const string wallet = "Personal: " + GoodsRun.Wallet;
        var runs = snapshot.GoodsRuns ?? [];
        bool prepared=runs.Any(r=>r?.Bench!=null);
        if (prepared && snapshot.FormatVersion<GoodsBenchVersion || !prepared && snapshot.FormatVersion==GoodsBenchVersion)
            throw new InvalidDataException("Incorrect format for room-assisted printing.");
        int payments = world.Transactions.Count(t => t.Category is GoodsRun.Cost or GoodsRun.Refund or GoodsRun.Income or wallet);
        int records = world.History.Count(h => h.Type is GoodsRun.Paid or GoodsRun.Delivered or GoodsRun.Cancelled or GoodsRun.Sold);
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
        if (prepared)
        {
            var keys=world.HeadquartersDecisions.Select(d=>d.HistoryId).ToHashSet();
            for (int i=0;i<world.History.Count;i++)
            {
                var e=world.History[i];
                if (e.Type==GoodsRun.Paid || keys.Contains(e.Id)) positions.TryAdd(e.Id,i);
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

        foreach (var run in runs)
        {
            if (run == null || !Item(run.Id) || !run.PrivateUse || run.Proof is not { } proof ||
                run.OrderedOn == default || run.OrderedOn > world.CurrentDate ||
                run.Quantity is not (1 or 3 or 6 or 12) || run.Lots == null ||
                !world.ValidGoodsSubject(run.Owner, proof, run.OrderedOn) || !ValidRate(run) ||
                run.OrderedOn.DayNumber + run.Rate.Days(run.Quantity) > DateOnly.MaxValue.DayNumber ||
                recent.TryGetValue(run.Owner, out var previous) && (previous.Open ||
                    run.OrderedOn < (previous.Stop?.On ?? previous.Ready)))
                throw new InvalidDataException("Invalid product, permission, capacity or overlapping workshop runs.");
            var revision = world.StandDesigns.FirstOrDefault(d => d.Id == proof.Design && d.OwnerId == run.Owner)?
                .Revisions.FirstOrDefault(r => r.Number == proof.Revision && r.SavedOn <= run.OrderedOn);
            var account = run.Owner.Value.ToString();
            if (revision == null ||
                !Debit(run.Debit, run.OrderedOn, GoodsRun.Cost, -run.Rate.Total(run.Quantity), account, run.Voucher) ||
                !Entry(run.Owner, run.Receipt, run.OrderedOn, GoodsRun.Paid, run.OrderLinks(revision)))
                throw new InvalidDataException("The product has lost its source artwork, order or payment.");
            var last = run.Stop?.On ?? world.CurrentDate;
            if (last < run.OrderedOn || last > world.CurrentDate ||
                run.Lots.Count != Math.Min(last.DayNumber - run.OrderedOn.DayNumber, run.Rate.Days(run.Quantity)))
                throw new InvalidDataException("Missing or premature product delivery.");
            int remaining = run.Quantity;
            for (int i = 0; i < run.Lots.Count; i++)
            {
                var lot = run.Lots[i];
                if (lot?.Items == null || lot.On != run.OrderedOn.AddDays(i + 1) ||
                    lot.Items.Count != Math.Min(remaining, run.Rate.DailyCapacity) || !lot.Items.All(Item) ||
                    !Entry(run.Owner, lot.Record, lot.On, GoodsRun.Delivered, run.DeliveryLinks(lot.Items)))
                    throw new InvalidDataException("Invalid delivery date, serial number or ownership.");
                remaining -= lot.Items.Count;
            }
            if (run.Stop is { } stop && (remaining == 0 || stop.Returned != remaining * run.Rate.Unit ||
                !Debit(stop.Credit, stop.On, GoodsRun.Refund, stop.Returned, run.Voucher, account) ||
                !Entry(run.Owner, stop.Record, stop.On, GoodsRun.Cancelled, run.RefundLinks(stop.Credit))))
                throw new InvalidDataException("Invalid return for unfinished items.");
            if (run.Sale is { } sale && (world.Career is not { } career || sale.Buyer != career.CharacterId ||
                run.Lots.Count == 0 || sale.Item != run.Lots[0].Items[0] || sale.On < run.Lots[0].On ||
                sale.On < career.StartedOn || sale.On > world.CurrentDate || sale.Price != run.Rate.Unit ||
                !Debit(sale.PersonalDebit, sale.On, wallet, -sale.Price, sale.Buyer.Value.ToString(), GoodsRun.Wallet) ||
                !Debit(sale.GroupCredit, sale.On, GoodsRun.Income, sale.Price, run.Voucher, account) ||
                !Entry(run.Owner, sale.Record, sale.On, GoodsRun.Sold, run.SaleLinks(sale))))
                throw new InvalidDataException("Invalid owner transfer, personal debit or group receipt.");
            recent[run.Owner] = run;
            world.GoodsRuns.Add(run);
        }
        if (payments != 0 || records != 0) throw new InvalidDataException("Orphaned workshop records.");
    }
}
