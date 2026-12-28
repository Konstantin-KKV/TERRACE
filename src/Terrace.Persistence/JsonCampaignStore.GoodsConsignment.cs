using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Run after regional crisis restoration so a historic rent uses its own date.
    private static void ValidateConsignments(int version,WorldState world)
    {
        if ((world.GoodsRuns.Exists(r=>r.Markdown!=null) ? version<ShopPriceVersion : version==ShopPriceVersion) ||
            world.GoodsRuns.Exists(r=>r.Markdown!=null && r.Stall==null))
            throw new InvalidDataException("Incorrect format for shelf price changes.");
        if (world.GoodsRuns.Exists(r=>r.Stall?.Listing!=null) ? version<ExchangeListingVersion : version==ExchangeListingVersion)
            throw new InvalidDataException("Incorrect format for the exchange listing.");
        var listed=world.GoodsRuns.Where(r=>r.Stall!=null).OrderBy(r=>r.Stall!.Signed).ToArray();
        if ((listed.Length>0 ? version<ConsignmentVersion : version==ConsignmentVersion) ||
            world.GoodsRuns.Exists(r=>r.Returned!=null && r.Stall==null))
            throw new InvalidDataException("Incorrect format for the local shop register.");
        bool ShopPayment(FinancialTransaction t) => t.Category is GoodsConsignment.Rent or
            GoodsConsignment.Income or GoodsConsignment.ArtistPay or GoodsConsignment.ShopPay;
        bool ShopNote(HistoricalEvent h) => h.Type is GoodsConsignment.Placed or GoodsConsignment.Closed or GoodsConsignment.Cut;
        int payments=world.Transactions.Count(ShopPayment);
        int notes=world.History.Count(ShopNote);
        if (listed.Length==0 && payments==0 && notes==0) return;
        var events=world.History.Select((h,i)=>(h,i)).ToLookup(pair=>pair.h.Id);
        var accounts=world.Transactions.ToLookup(t=>t.Id);
        var used=new HashSet<Guid>();
        var next=new Dictionary<OrganizationId,DateOnly>();
        int Position(EventId id) => events[id].Take(2).ToArray() is [var row] ? row.i : -1;
        int Verify(HistoricalEvent receipt,int after)
        {
            if (!used.Add(receipt.Id.Value) || events[receipt.Id].Take(2).ToArray() is not [var row] ||
                row.i<=after || row.h.Date!=receipt.Date || row.h.Type!=receipt.Type ||
                row.h.Provenance!=receipt.Provenance || row.h.Description!=receipt.Description ||
                row.h.RestrictedTo==null || !row.h.RestrictedTo.SequenceEqual(receipt.RestrictedTo!) ||
                !row.h.RelatedEntityIds.SequenceEqual(receipt.RelatedEntityIds))
                throw new InvalidDataException("Invalid shop receipt or record order.");
            notes--;
            return row.i;
        }
        foreach (var job in listed)
        {
            var sale=job.Stall!;
            if (sale.Signed>world.CurrentDate || sale.Signed<=next.GetValueOrDefault(job.Owner) ||
                sale!=GoodsConsignment.Terms(world,job,sale.Signed,sale.Band,sale.Quantity,sale.Listing!=null))
                throw new InvalidDataException("Invalid shop licence or overlapping consignment.");
            int approval=Verify(sale.Evidence(job,false),Position(job.Stop?.Record??job.Lots[^1].Record));
            if (job.Markdown is { } cut)
            {
                if (cut.On>world.CurrentDate || cut.On>job.Returned?.On || sale.OfferCut(cut.On)!=cut)
                    throw new InvalidDataException("Invalid price or date on local shop display.");
                approval=Verify(cut.Evidence(job),approval);
            }
            if (job.Returned is { } end)
            {
                if (end.On>world.CurrentDate || end.On<sale.Signed || end.On>sale.Due ||
                    end!=sale.Settle(world,job,end.On))
                    throw new InvalidDataException("Invalid settlement of stock or contributor share.");
                Verify(sale.Evidence(job,true),approval);
                next[job.Owner]=end.On;
            }
            else
            {
                if (world.CurrentDate>=sale.Due) throw new InvalidDataException("Shop result missing.");
                next[job.Owner]=sale.Due;
            }
            foreach (var expected in sale.Payments(job))
            {
                if (!used.Add(expected.Id) || accounts[expected.Id].Take(2).ToArray() is not [var row] || row!=expected)
                    throw new InvalidDataException("Misdirected or repeated shop payment.");
                payments--;
            }
        }
        if (payments!=0 || notes!=0) throw new InvalidDataException("Orphan shop record.");
    }
}
