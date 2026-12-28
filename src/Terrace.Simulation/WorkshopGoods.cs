using Terrace.Core;

namespace Terrace.Simulation;

public enum GoodsLimit { None, Account, Proof, Quantity, Signature, Busy, Funds, Bench, Tribute, Edition }
public sealed record GoodsOffer(OrganizationId Owner, GoodsProof Proof, int Quantity, GoodsLimit Limit, DateOnly OrderedOn,
    GoodsRate? Rate = null, decimal CashAfter = 0, Guid? PreviousOrder = null, GoodsBench? Bench = null, GoodsDeposit? Deposit = null, GoodsTribute? Tribute = null, bool Limited=false);
public sealed record CounterOffer(Guid Run, CharacterId Buyer, Guid Item, decimal Price, DateOnly On, decimal CashAfter);

public sealed partial class CampaignSimulator
{
    public GoodsTribute? TributeFor(OrganizationId owner, GoodsProof proof) =>
        IsPlayerControlled(owner) ? GoodsTribute.Resolve(_world,owner,proof,_world.CurrentDate) : null;

    public GoodsOffer QuoteGoods(OrganizationId owner, GoodsProof proof, int quantity, bool finish=false, bool deposit=false, bool tribute=false, bool limited=false)
    {
        GoodsOffer Block(GoodsLimit limit) => new(owner, proof, quantity, limit, _world.CurrentDate);
        if (!IsPlayerControlled(owner)) return Block(GoodsLimit.Account);
        if (!GoodsProof.FitsRun(proof.Kind,quantity) || deposit && quantity<3) return Block(GoodsLimit.Quantity);
        var group = GetOrganization(owner);
        if (!_world.ValidGoodsSubject(owner, proof, _world.CurrentDate) ||
            !_world.StandDesigns.Any(d => d.OwnerId == owner && d.Id == proof.Design &&
                d.Revisions.Any(r => r.Number == proof.Revision && r.SavedOn <= _world.CurrentDate)))
            return Block(GoodsLimit.Proof);
        if (!group.Members.TryGetValue(proof.Maker, out var signer) || !WorldState.IsCurrentMember(signer))
            return Block(GoodsLimit.Signature);
        if (_world.GoodsRuns.Any(r=>r.Owner==owner && r.Proof.SameEdition(proof) && (limited || r.Limited)))
            return Block(GoodsLimit.Edition);
        var previous = _world.GoodsRuns.LastOrDefault(r => r.Owner == owner);
        var show = tribute ? TributeFor(owner,proof) : null;
        if (tribute && show == null) return Block(GoodsLimit.Tribute);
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
        if (_world.CurrentDate.DayNumber+rate.Days(quantity)+(deposit ? GoodsDeposit.Days : 0)>DateOnly.MaxValue.DayNumber)
            return Block(GoodsLimit.Quantity);
        var hold=deposit ? new GoodsDeposit(_world.CurrentDate.AddDays(GoodsDeposit.Days)) : null;
        var left = group.Cash - rate.Total(deposit ? 1 : quantity);
        var limit = previous?.Open == true ? GoodsLimit.Busy : left < 0 ? GoodsLimit.Funds : GoodsLimit.None;
        return new(owner, proof, quantity, limit, _world.CurrentDate, rate, left, previous?.Id,bench,hold,show,limited);
    }

    public GoodsRun CommissionGoods(GoodsOffer reviewed, bool privateUseConfirmed, EventId? template = null)
    {
        if (!privateUseConfirmed || reviewed.Limit != GoodsLimit.None ||
            reviewed != QuoteGoods(reviewed.Owner, reviewed.Proof, reviewed.Quantity,reviewed.Bench!=null,reviewed.Deposit!=null,reviewed.Tribute!=null,reviewed.Limited))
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
            _world.CurrentDate, true, _world.NextDeterministicGuid(), default, Array.Empty<GoodsDelivery>()) { Template = template, Bench=reviewed.Bench, Deposit=reviewed.Deposit, Tribute=reviewed.Tribute, Limited=reviewed.Limited };
        _world.Organizations[group.Id] = group with { Cash = reviewed.CashAfter };
        _world.Transactions.Add(new(job.Debit, job.OrderedOn, -job.NetCost, group.Id.Value.ToString(),
            job.Voucher, GoodsRun.Cost));
        var entry = RecordInternal(group, GoodsRun.Paid,
            $"Local print run · {proof.Caption} · r{proof.Revision} × {job.Quantity}.", null, job.OrderLinks(source));
        job = job with { Receipt = entry.Id };
        _world.GoodsRuns.Add(job);
        return job;
    }

    public GoodsRun SettleGoods(Guid run,decimal reviewedAmount)
    {
        int index=_world.GoodsRuns.FindIndex(r=>r.Id==run);
        if (index<0 || _world.GoodsRuns[index] is not { Awaiting:true, Deposit:{ } hold } job ||
            !IsPlayerControlled(job.Owner) || _world.CurrentDate>hold.Due ||
            reviewedAmount!=job.Outstanding || reviewedAmount<=0 ||
            GetOrganization(job.Owner) is not { } group || group.Cash<reviewedAmount)
            throw new InvalidOperationException("Review the balance, owner and current payment deadline.");
        var debit=_world.NextDeterministicGuid();
        _world.Organizations[group.Id]=group with { Cash=group.Cash-reviewedAmount };
        _world.Transactions.Add(new(debit,_world.CurrentDate,-reviewedAmount,group.Id.Value.ToString(),
            job.Voucher,GoodsRun.Cost));
        var entry=RecordInternal(group,GoodsRun.Final,$"Balance paid · {job.Proof.Caption} × {job.Quantity}.",
            null,job.BalanceLinks(debit));
        var next=job with {Deposit=hold with {Paid=new(_world.CurrentDate,reviewedAmount,debit,entry.Id)}};
        _world.GoodsRuns[index]=next;
        return next;
    }

    /// <summary>At risk only. The actual lift is resolved after attendance, not when booking.</summary>
    public DateOnly? GoodsDutyRisk(OrganizationId owner, CharacterId maker, DateOnly start, DateOnly ready)
    {
        if (ready.DayNumber-start.DayNumber<2 || !IsPlayerControlled(owner)) return null;
        var games = _world.Banners.Where(b=>b.OwnerId==owner).SelectMany(b=>b.Bookings)
            .Select(b=>b.FixtureId).Distinct().Select(GetFixture)
            .Where(f=>f.Date>_world.CurrentDate && f.Date>start && f.Date<ready).OrderBy(f=>f.Date);
        foreach (var game in games)
            if (BannerAssignments(game.Id).Any(a=>a.Cloth.OwnerId==owner && a.Assigned.Contains(maker)))
                return game.Date.AddDays(1);
        return null;
    }

    // A real carrier misses tomorrow's handover, once per open run. The morning
    // delivery already exists. Never infer duty by scanning legacy match reports.
    private void DeferGoodsForBanner(OrganizationId owner, IReadOnlyList<CharacterId> carriers, EventId duty)
    {
        int index = _world.GoodsRuns.FindLastIndex(r => r.Owner == owner);
        if (index < 0 || _world.GoodsRuns[index] is not { Open: true, Awaiting: false, Delay: null } job ||
            !carriers.Contains(job.Proof.Maker) || job.Lots.Count == 0 || job.Lots[^1].On != _world.CurrentDate ||
            job.Ready == DateOnly.MaxValue) return;
        var entry = AddRestrictedHistory(GoodsRun.Deferred,
            $"The maker carried a banner · {job.Proof.Caption}. The next handover moves back one day.",
            [owner], job.DelayLinks(job.Lots[^1].Record, duty));
        _world.GoodsRuns[index] = job with { Delay = new(_world.CurrentDate, duty, entry.Id) };
    }

    // Only unfinished orders are scheduled when an advance starts. Clock advances,
    // interrupted play and resumes all create exactly one lot per working date.
    private void DeliverGoods(List<int> queue, DateOnly on)
    {
        for (int i = 0; i < queue.Count;)
        {
            int index = queue[i];
            var job = _world.GoodsRuns[index];
            if (job.Awaiting)
            {
                if (on<=job.Deposit!.Due) { i++; continue; }
                // No automatic debit. A hold expires on the morning after its last valid day.
                ReturnGoods(index,job,job.Returnable);
                queue.RemoveAt(i);
                continue;
            }
            if (job.Delay?.Skip == on) { i++; continue; }
            int quantity = Math.Min(job.Rate.DailyCapacity, job.Quantity - job.Received);
            var items = Array.AsReadOnly(Enumerable.Range(0, quantity).Select(_ => _world.NextDeterministicGuid()).ToArray());
            var record = AddRestrictedHistory(GoodsRun.Delivered, $"Delivered · {job.Proof.Caption} × {quantity}.",
                [job.Owner], job.DeliveryLinks(items, on));
            var lot = new GoodsDelivery(on, items, record.Id);
            var next = job with { Lots = Array.AsReadOnly(job.Lots.Append(lot).ToArray()) };
            _world.GoodsRuns[index] = next;
            if (job.Received==0 && job.Reservation is {Refund:null} paid)
                CollectCopy(index,next,paid.Buyer,items[0],paid.Price,paid.Debit);
            if (next.Open) i++;
            else queue.RemoveAt(i);
        }
    }

    public GoodsRun StopGoods(GoodsStopQuote reviewed)
    {
        ArgumentNullException.ThrowIfNull(reviewed);
        int index = _world.GoodsRuns.FindIndex(r => r.Id == reviewed.Run);
        if (index < 0 || _world.GoodsRuns[index] is not { Open: true } job ||
            !IsPlayerControlled(job.Owner) || job.StopQuote != reviewed)
            throw new InvalidOperationException("Review the current production stage and refund before stopping the run.");
        return ReturnGoods(index,job,reviewed.Refund);
    }

    private GoodsRun ReturnGoods(int index,GoodsRun job,decimal reviewedReturn)
    {
        var group = GetOrganization(job.Owner);
        var credit = _world.NextDeterministicGuid();
        _world.Organizations[group.Id] = group with { Cash = group.Cash + reviewedReturn };
        _world.Transactions.Add(new(credit, _world.CurrentDate, reviewedReturn, job.Voucher,
            group.Id.Value.ToString(), GoodsRun.Refund));
        var record = RecordInternal(group, GoodsRun.Cancelled,
            $"Print run stopped · {job.Proof.Caption} · {job.Received}/{job.Quantity} retained.",
            null, job.RefundLinks(credit));
        var stopped = job with { Stop = new(_world.CurrentDate, reviewedReturn, credit, record.Id) };
        if (stopped.Received==0 && stopped.Reservation is { Refund:null } paid)
            stopped=ReverseReservation(stopped,paid);
        _world.GoodsRuns[index] = stopped;
        return stopped;
    }

    public IReadOnlyList<GoodsRun> VolunteerCopies(CommunityEventId key)
    {
        if (_world.CommunityEvents.Find(e=>e.Id==key) is not
                {Kind:CommunityEventKind.Charity,Outcome.Result:CommunityEventResult.Completed} drive ||
            !IsPlayerControlled(drive.OrganizationId) || _world.IsDissolved(drive.OrganizationId) ||
            _world.CurrentDate.DayNumber-drive.EventDate.DayNumber is <0 or >GoodsThanks.Window ||
            _world.GoodsRuns.Exists(r=>r.Thanks?.Drive==key)) return [];
        return _world.GoodsRuns.Where(r=>r.Owner==drive.OrganizationId && r.PrivateUse && r.Thanks==null &&
            r.Stall!=null && r.Returned is {Sold:>0} && r.Sale==null && r.Reservation==null)
            .OrderByDescending(r=>r.Returned!.On).ToArray();
    }

    public GoodsThanks ThankVolunteer(CommunityEventId key, Guid run, Guid serial, CharacterId person)
    {
        var job=VolunteerCopies(key).FirstOrDefault(r=>r.Id==run);
        if (job==null || job.Lots[0].Items[0]!=serial)
            throw new InvalidOperationException("This copy is no longer available.");
        var drive=_world.CommunityEvents.Single(e=>e.Id==key);
        if (!drive.Outcome!.Participants.Contains(person))
            throw new InvalidOperationException("Choose a volunteer who attended the distribution.");
        var transfer=new GoodsThanks(key,person,serial,_world.CurrentDate,default);
        var record=RecordInternal(GetOrganization(job.Owner),GoodsThanks.Evidence,transfer.Text(job),null,transfer.Sources(job,drive));
        transfer=transfer with {Record=record.Id};
        _world.GoodsRuns[_world.GoodsRuns.IndexOf(job)]=job with {Thanks=transfer};
        return transfer;
    }

    public bool CanSeeCounter(GoodsRun job) => _world.Career is { IsPersonalMode: true } career &&
        (job.Transfer()?.Holder==career.CharacterId || job.Thanks==null && (job.Reservation?.Buyer==career.CharacterId ||
        (job.Stock>0 || job.Open && job.Received==0) && !_world.IsDissolved(job.Owner) &&
        GetOrganization(job.Owner).Members.TryGetValue(career.CharacterId, out var role) && WorldState.IsCurrentMember(role)));

    public CounterOffer? QuoteCounter(Guid run)
    {
        if (_world.GoodsRuns.FirstOrDefault(r => r.Id == run) is not { Sale:null,Thanks:null,Received:>0 } job ||
            _world.IsDissolved(job.Owner) || !CanSeeCounter(job) ||
            !GetOrganization(job.Owner).Members.TryGetValue(ActiveCareer().CharacterId,out var status) ||
            !WorldState.IsCurrentMember(status))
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
        var debit = PersonalPayment(reviewed.Buyer, -reviewed.Price, GoodsRun.Wallet);
        return CollectCopy(index,job,reviewed.Buyer,reviewed.Item,reviewed.Price,debit);
    }

    private GoodsSale CollectCopy(int index,GoodsRun job,CharacterId buyer,Guid item,decimal price,Guid debit)
    {
        var group=GetOrganization(job.Owner);
        var credit=_world.NextDeterministicGuid();
        var sale=new GoodsSale(_world.CurrentDate,buyer,item,price,debit,credit,default);
        _world.Organizations[group.Id]=group with { Cash=group.Cash+price };
        _world.Transactions.Add(new(credit,_world.CurrentDate,price,job.Voucher,group.Id.Value.ToString(),GoodsRun.Income));
        var record = AddRestrictedHistory(GoodsRun.Sold, $"One physical copy collected · {job.Proof.Caption}.",
            [group.Id], job.SaleLinks(sale));
        sale = sale with { Record = record.Id };
        _world.GoodsRuns[index] = job with { Sale = sale };
        return sale;
    }
}
