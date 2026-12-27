using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateMemberReservations(int version,WorldState world)
    {
        const string paid="Personal: "+MemberReservation.Charge, returned="Personal: "+MemberReservation.Return;
        var runs=world.GoodsRuns;
        bool sealedRun=runs.Exists(r=>r.Limited);
        bool hasOrders=runs.Exists(r=>r.Reservation!=null);
        if ((sealedRun || hasOrders) ? version<EditionTermsVersion : version==EditionTermsVersion)
            throw new InvalidDataException("Incorrect format for editions or reserved copies.");
        if (sealedRun && runs.Any(r=>r.Limited && runs.Any(x=>x.Id!=r.Id && x.Owner==r.Owner && x.Proof.SameEdition(r.Proof))))
            throw new InvalidDataException("A limited edition was printed twice.");
        int payments=world.Transactions.Count(t=>t.Category is paid or returned);
        int notes=world.History.Count(e=>e.Type is MemberReservation.Held or MemberReservation.Reversed);
        if (!hasOrders && payments==0 && notes==0) return;
        var index=world.History.Select((h,i)=>(h,i)).ToLookup(row=>row.h.Id);
        var ledger=world.Transactions.ToLookup(t=>t.Id);
        var used=new HashSet<Guid>();
        int Position(EventId id)=>index[id].Take(2).ToArray() is [var row] ? row.i : -1;
        int Check(EventId id,FinancialTransaction payment,string type,Guid[] links,int after)
        {
            if (id.Value==Guid.Empty || payment.Id==Guid.Empty || !used.Add(id.Value) || !used.Add(payment.Id) ||
                ledger[payment.Id].Take(2).ToArray() is not [var transfer] || transfer!=payment ||
                index[id].Take(2).ToArray() is not [var row] || row.i<=after ||
                row.h.Date!=payment.Date || row.h.Type!=type || row.h.RestrictedTo is not {Count:0} ||
                !row.h.RelatedEntityIds.SequenceEqual(links))
                throw new InvalidDataException("Member order receipt or payment changed.");
            payments--; notes--;
            return row.i;
        }
        foreach (var job in runs)
        {
            if (job.Reservation is not { } hold) continue;
            if (world.Career is not { } career || hold.Buyer!=career.CharacterId || hold.On<career.StartedOn ||
                hold.On<job.OrderedOn || hold.On>world.CurrentDate || hold.Price!=job.Rate.Unit ||
                job.Lots.Count>0 && hold.On>=job.Lots[0].On || job.Stop?.On<hold.On)
                throw new InvalidDataException("Invalid first-copy terms.");
            var account=hold.Buyer.Value.ToString();
            int pos=Check(hold.Record,new(hold.Debit,hold.On,-hold.Price,account,MemberReservation.Charge,paid),
                MemberReservation.Held,hold.Links(job),Math.Max(Position(job.Receipt),Position(career.StartedId)));
            if (job.Stop is { } stopped && Position(stopped.Record)<=pos)
                throw new InvalidDataException("Order placed after cancellation.");
            if (hold.Refund is { } refund)
            {
                if (refund.On<hold.On || refund.On>world.CurrentDate || refund.On>job.Stop?.On ||
                    job.Lots.Count>0 && refund.On>=job.Lots[0].On)
                    throw new InvalidDataException("A reserved unit was returned after delivery.");
                pos=Check(refund.Record,new(refund.Credit,refund.On,hold.Price,"Personal income",account,returned),
                    MemberReservation.Reversed,hold.ReturnLinks(job,refund.Credit),pos);
            }
            else if (job.Received==0 ? !job.Open : job.Sale==null || Position(job.Sale.Record)<=Position(job.Lots[0].Record))
                throw new InvalidDataException("Prepayment was neither honoured nor refunded.");
            if (job.Lots.Count>0 && Position(job.Lots[0].Record)<=pos)
                throw new InvalidDataException("Order of reservation and delivery changed.");
        }
        if (notes!=0 || payments!=0) throw new InvalidDataException("Unmatched member preorder.");
    }
}
