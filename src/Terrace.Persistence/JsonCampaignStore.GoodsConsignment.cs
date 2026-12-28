using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateVolunteerCopies(int version,WorldState world)
    {
        var papers=world.History.Count(e=>e.Type==GoodsThanks.Evidence);
        var gifts=world.GoodsRuns.Where(r=>r.Thanks!=null).ToArray();
        if (gifts.Length==0 && papers==0 && version!=GoodsThanksVersion) return;
        if (version<GoodsThanksVersion || gifts.Length==0 || gifts.Length!=papers)
            throw new InvalidDataException("A volunteer copy has lost its receipt.");
        var used=new HashSet<CommunityEventId>();
        var index=IndexFor(world);
        var positions=world.History.Select((h,i)=>(h,i))
            .Where(x=>x.h.Type is GoodsThanks.Evidence or GoodsConsignment.Closed or "CommunityEventResolved")
            .Where(x=>index.History[x.h.Id].Count()==1).ToDictionary(x=>x.h.Id,x=>x.i);
        foreach (var run in gifts)
        {
            var gift=run.Thanks!;
            if (run.Reservation!=null || run.Sale!=null || !run.PrivateUse || run.Stall==null ||
                run.Returned is not {Sold:>0} paid || paid.On>gift.On || run.Lots[0].Items[0]!=gift.Item ||
                !used.Add(gift.Drive) || gift.On>world.CurrentDate ||
                world.CommunityEvents.Find(e=>e.Id==gift.Drive) is not
                    {Kind:CommunityEventKind.Charity,Outcome.Result:CommunityEventResult.Completed} drive ||
                drive.OrganizationId!=run.Owner || gift.On.DayNumber-drive.EventDate.DayNumber is <0 or >GoodsThanks.Window ||
                !drive.Outcome.Participants.Contains(gift.Recipient) ||
                index.History[gift.Record] is not [{ RestrictedTo.Count:1,Type:GoodsThanks.Evidence } note] ||
                note.Date!=gift.On || !note.RestrictedTo.Contains(run.Owner) ||
                !positions.TryGetValue(run.Stall.Receipt,out var closed) ||
                !positions.TryGetValue(drive.Outcome.HistoryId,out var held) || positions[gift.Record]<=Math.Max(closed,held) ||
                note.Description!=gift.Text(run) || !note.RelatedEntityIds.SequenceEqual(gift.Sources(run,drive)))
                throw new InvalidDataException("A workshop gift needs a settled shop, an unsold copy and a real participant.");
        }
    }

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
