using Terrace.Core;

namespace Terrace.Simulation;

public enum GoodsLimit { None, Account, Proof, Quantity, Signature, Busy, Funds, Bench }
public sealed record GoodsOffer(OrganizationId Owner, GoodsProof Proof, int Quantity, GoodsLimit Limit, DateOnly OrderedOn,
    GoodsRate? Rate = null, decimal CashAfter = 0, Guid? PreviousOrder = null, GoodsBench? Bench = null);
public sealed record CounterOffer(Guid Run, CharacterId Buyer, Guid Item, decimal Price, DateOnly On, decimal CashAfter);

public sealed partial class CampaignSimulator
{
    public GoodsOffer QuoteGoods(OrganizationId owner, GoodsProof proof, int quantity, bool finish=false)
    {
        GoodsOffer Block(GoodsLimit limit) => new(owner, proof, quantity, limit, _world.CurrentDate);
        if (!IsPlayerControlled(owner)) return Block(GoodsLimit.Account);
        if (quantity is not (1 or 3 or 6 or 12)) return Block(GoodsLimit.Quantity);
        var group = GetOrganization(owner);
        if (!_world.ValidGoodsSubject(owner, proof, _world.CurrentDate) ||
            !_world.StandDesigns.Any(d => d.OwnerId == owner && d.Id == proof.Design &&
                d.Revisions.Any(r => r.Number == proof.Revision && r.SavedOn <= _world.CurrentDate)))
            return Block(GoodsLimit.Proof);
        if (!group.Members.TryGetValue(proof.Maker, out var signer) || !WorldState.IsCurrentMember(signer))
            return Block(GoodsLimit.Signature);
        var previous = _world.GoodsRuns.LastOrDefault(r => r.Owner == owner);
        var rate = GoodsRate.Pilot(proof);
        GoodsBench? bench=null;
        if (finish)
        {
            if (_world.HeadquartersTenancyOn(owner,_world.CurrentDate) is not { } lease)
                return Block(GoodsLimit.Bench);
            bench=new(lease.Id,_world.HeadquartersImprovementInForceOn(owner,_world.CurrentDate)?.Id);
            var sorted=bench.Apply(rate);
            if (sorted.Days(quantity)>=rate.Days(quantity)) return Block(GoodsLimit.Bench);
            rate=sorted;
        }
        var left = group.Cash - rate.Total(quantity);
        var limit = previous?.Open == true ? GoodsLimit.Busy : left < 0 ? GoodsLimit.Funds : GoodsLimit.None;
        return new(owner, proof, quantity, limit, _world.CurrentDate, rate, left, previous?.Id,bench);
    }

    public GoodsRun CommissionGoods(GoodsOffer reviewed, bool privateUseConfirmed, EventId? template = null)
    {
        if (!privateUseConfirmed || reviewed.Limit != GoodsLimit.None ||
            reviewed != QuoteGoods(reviewed.Owner, reviewed.Proof, reviewed.Quantity,reviewed.Bench!=null))
            throw new InvalidOperationException("Review the current proof, budget and private-use permission first.");
        if (template is { } ticket &&
            (_world.WorkshopProjects.SingleOrDefault(e => e.Ticket == ticket) is not { } draft ||
             draft.Owner != reviewed.Owner || draft.Quantity != reviewed.Quantity || draft.Proof != reviewed.Proof ||
             _world.FiledProject(draft.Project) || _world.LatestTemplate(draft.Project) != draft))
            throw new InvalidOperationException("The selected print edition has changed.");
        var proof = reviewed.Proof;
        var source = GetRevision(GetStandDesign(proof.Design), proof.Revision);
        var group = GetOrganization(reviewed.Owner);
        var job = new GoodsRun(_world.NextDeterministicGuid(), group.Id, proof, reviewed.Quantity, reviewed.Rate!,
            _world.CurrentDate, true, _world.NextDeterministicGuid(), default, Array.Empty<GoodsDelivery>()) { Template = template, Bench=reviewed.Bench };
        _world.Organizations[group.Id] = group with { Cash = reviewed.CashAfter };
        _world.Transactions.Add(new(job.Debit, job.OrderedOn, -job.NetCost, group.Id.Value.ToString(),
            job.Voucher, GoodsRun.Cost));
        var entry = RecordInternal(group, GoodsRun.Paid,
            $"Local print run · {proof.Caption} · r{proof.Revision} × {job.Quantity}.", null, job.OrderLinks(source));
        job = job with { Receipt = entry.Id };
        _world.GoodsRuns.Add(job);
        return job;
    }

    // Only unfinished orders are scheduled when an advance starts. Clock advances,
    // interrupted play and resumes all create exactly one lot per working date.
    private void DeliverGoods(List<int> queue, DateOnly on)
    {
        for (int i = 0; i < queue.Count;)
        {
            int index = queue[i];
            var job = _world.GoodsRuns[index];
            int quantity = Math.Min(job.Rate.DailyCapacity, job.Quantity - job.Received);
            var items = Array.AsReadOnly(Enumerable.Range(0, quantity).Select(_ => _world.NextDeterministicGuid()).ToArray());
            var record = AddRestrictedHistory(GoodsRun.Delivered, $"Delivered · {job.Proof.Caption} × {quantity}.",
                [job.Owner], job.DeliveryLinks(items));
            var lot = new GoodsDelivery(on, items, record.Id);
            var next = job with { Lots = Array.AsReadOnly(job.Lots.Append(lot).ToArray()) };
            _world.GoodsRuns[index] = next;
            if (next.Open) i++;
            else queue.RemoveAt(i);
        }
    }

    public GoodsRun StopGoods(Guid id, decimal reviewedReturn)
    {
        int index = _world.GoodsRuns.FindIndex(r => r.Id == id);
        if (index < 0 || _world.GoodsRuns[index] is not { Open: true } job ||
            !IsPlayerControlled(job.Owner) || job.Returnable != reviewedReturn)
            throw new InvalidOperationException("Check the outstanding work and refund before stopping the run.");
        var group = GetOrganization(job.Owner);
        var credit = _world.NextDeterministicGuid();
        _world.Organizations[group.Id] = group with { Cash = group.Cash + reviewedReturn };
        _world.Transactions.Add(new(credit, _world.CurrentDate, reviewedReturn, job.Voucher,
            group.Id.Value.ToString(), GoodsRun.Refund));
        var record = RecordInternal(group, GoodsRun.Cancelled,
            $"Print run stopped · {job.Proof.Caption} · {job.Received}/{job.Quantity} retained.",
            null, job.RefundLinks(credit));
        var stopped = job with { Stop = new(_world.CurrentDate, reviewedReturn, credit, record.Id) };
        _world.GoodsRuns[index] = stopped;
        return stopped;
    }

    public bool CanSeeCounter(GoodsRun job) => _world.Career is { IsPersonalMode: true } career &&
        (job.Sale?.Buyer == career.CharacterId || job.Stock > 0 && !_world.IsDissolved(job.Owner) &&
        GetOrganization(job.Owner).Members.TryGetValue(career.CharacterId, out var role) && WorldState.IsCurrentMember(role));

    public CounterOffer? QuoteCounter(Guid run)
    {
        if (_world.GoodsRuns.FirstOrDefault(r => r.Id == run) is not { Sale: null } job || !CanSeeCounter(job))
            return null;
        var buyer = ActiveCareer().CharacterId;
        return new(job.Id, buyer, job.Lots[0].Items[0], job.Rate.Unit, _world.CurrentDate,
            _world.PersonalBalance(buyer) - job.Rate.Unit);
    }

    // Separate signed ledger entries. PersonalBalance sums both directions of a
    // supporter's account, so neither transfer leg can name both accounts.
    public GoodsSale BuyCounterCopy(CounterOffer reviewed)
    {
        if (reviewed.CashAfter < 0 || reviewed != QuoteCounter(reviewed.Run))
            throw new InvalidOperationException("No valid private offer for this supporter.");
        int index = _world.GoodsRuns.FindIndex(r => r.Id == reviewed.Run);
        var job = _world.GoodsRuns[index];
        var group = GetOrganization(job.Owner);
        var debit = PersonalPayment(reviewed.Buyer, -reviewed.Price, GoodsRun.Wallet);
        var credit = _world.NextDeterministicGuid();
        var sale = new GoodsSale(_world.CurrentDate, reviewed.Buyer, reviewed.Item, reviewed.Price, debit, credit, default);
        _world.Organizations[group.Id] = group with { Cash = group.Cash + reviewed.Price };
        _world.Transactions.Add(new(credit, _world.CurrentDate, reviewed.Price, job.Voucher, group.Id.Value.ToString(), GoodsRun.Income));
        var record = AddRestrictedHistory(GoodsRun.Sold, $"One physical copy collected · {job.Proof.Caption}.",
            [group.Id], job.SaleLinks(sale));
        sale = sale with { Record = record.Id };
        _world.GoodsRuns[index] = job with { Sale = sale };
        return sale;
    }
}
