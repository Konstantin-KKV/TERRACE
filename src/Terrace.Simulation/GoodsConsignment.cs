using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    // One shelf per group. No overlapping mandates or sales on already sold stock.
    public GoodsConsignment? QuoteStall(Guid run,StallPrice band,int quantity,bool promote=false)
    {
        if (_world.GoodsRuns.FirstOrDefault(r=>r.Id==run) is not { Stall:null } job ||
            !IsPlayerControlled(job.Owner) || _world.GoodsRuns.Any(r=>r.Owner==job.Owner && r.Stall!=null &&
                (r.Returned==null || r.Returned.On>=_world.CurrentDate))) return null;
        return GoodsConsignment.Terms(_world,job,_world.CurrentDate,band,quantity,promote);
    }

    public void ConsignGoods(GoodsConsignment reviewed)
    {
        if (reviewed!=QuoteStall(reviewed.Run,reviewed.Band,reviewed.Quantity,reviewed.Listing!=null))
            throw new InvalidOperationException("Review the current shop agreement first.");
        int index=_world.GoodsRuns.FindIndex(r=>r.Id==reviewed.Run);
        var job=_world.GoodsRuns[index] with { Stall=reviewed };
        var group=GetOrganization(job.Owner);
        if (group.Cash<reviewed.Fee) throw new InvalidOperationException("Insufficient funds for the shelf.");
        _world.Organizations[group.Id]=group with { Cash=group.Cash-reviewed.Fee };
        _world.Transactions.Add(reviewed.Payments(job).Single());
        _world.History.Add(reviewed.Evidence(job,false));
        _world.GoodsRuns[index]=job;
    }

    public ShopMarkdown? QuoteShopCut(Guid run) =>
        _world.GoodsRuns.FirstOrDefault(r=>r.Id==run) is
            { Stall:{ } shelf, Markdown:null, Returned:null } job && IsPlayerControlled(job.Owner)
                ? shelf.OfferCut(_world.CurrentDate) : null;

    public void LowerShopPrice(ShopMarkdown reviewed)
    {
        if (QuoteShopCut(reviewed.Run)!=reviewed)
            throw new InvalidOperationException("The window for this price has closed.");
        int index=_world.GoodsRuns.FindIndex(r=>r.Id==reviewed.Run);
        var next=_world.GoodsRuns[index] with {Markdown=reviewed};
        _world.History.Add(reviewed.Evidence(next));
        _world.GoodsRuns[index]=next;
    }

    public void RecallGoods(GoodsConsignment signed)
    {
        if (!_world.GoodsRuns.Any(r=>r.Stall==signed && r.Returned==null && IsPlayerControlled(r.Owner)) ||
            signed.Due<=_world.CurrentDate) throw new InvalidOperationException("No active shop mandate.");
        CloseShopWindow(signed.Run);
    }

    private void CloseShopWindow(Guid run)
    {
        int index=_world.GoodsRuns.FindIndex(r=>r.Id==run);
        var job=_world.GoodsRuns[index];
        if (job.Stall is not { } signed || job.Returned!=null) return;
        var end=signed.Settle(_world,job,_world.CurrentDate);
        var completed=job with { Returned=end };
        if (end.Sold>0)
        {
            var group=GetOrganization(job.Owner);
            _world.Organizations[group.Id]=group with {Cash=group.Cash+end.Net};
            _world.Transactions.AddRange(signed.Payments(completed).Skip(1));
        }
        _world.History.Add(signed.Evidence(completed,true));
        _world.GoodsRuns[index]=completed;
    }
}
