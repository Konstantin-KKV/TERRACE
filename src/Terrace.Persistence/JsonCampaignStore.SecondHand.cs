using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateResales(WorldState world,int version)
    {
        var cash=world.Transactions.Where(t=>t.Category=="Personal: "+ShirtTransfer.Income).ToArray();
        var notes=world.History.Where(h=>h.Type==ShirtTransfer.Evidence).ToArray();
        if (world.Career is not {ShirtTransfers:{ } list} career)
        {
            if (version is ResaleVersion or ShirtSupplyVersion || cash.Length+notes.Length!=0)
                throw new InvalidDataException("A second-hand payment needs a title transfer.");
            return;
        }
        if (version<ResaleVersion || list.Count==0 || list.Count!=notes.Length || list.Count!=cash.Length ||
            career.ShirtSlips==null)
            throw new InvalidDataException("Missing shirt sale evidence.");
        var records=world.History.Select((h,i)=>(h.Id,i)).ToLookup(t=>t.Id,t=>t.i);
        var debits=world.Transactions.Select((t,i)=>(t.Id,i)).ToLookup(t=>t.Id,t=>t.i);
        var tickets=career.TicketStubs(world).ToDictionary(t=>t.Id);
        var sold=new HashSet<Guid>();
        var title=career.ShirtSlips.Where(s=>s.Action==ShirtAction.Purchase).ToDictionary(s=>s.Record);
        var checks=career.ShirtSlips.Where(s=>s.Action==ShirtAction.Trace).ToDictionary(s=>s.Record);
        bool indexed=false;
        for (int i=0;i<list.Count;++i)
        {
            var sale=list[i];
            var note=notes[i];
            if (sale==null || !sold.Add(sale.Serial) || sale.On>world.CurrentDate || i>0 && sale.On<=list[i-1].On ||
                !TurnstileBook.Trading(sale.On) || !title.TryGetValue(sale.Purchase,out var purchase) ||
                !checks.TryGetValue(sale.Search,out var check) || check.Document==null ||
                purchase.Piece!=check.Piece || purchase.Piece.Serial!=sale.Serial || purchase.On>=sale.On || check.On>sale.On ||
                sale.Receipt!=note.Id || note.Date!=sale.On || note.Provenance!=DataProvenance.Simulated ||
                note.RestrictedTo is not {Count:0} || note.Description!=sale.Text() ||
                !note.RelatedEntityIds.SequenceEqual(sale.References(career.CharacterId)) ||
                records[note.Id].Count()!=1 || records[purchase.Record].Single()>=records[note.Id].Single() ||
                records[check.Record].Single()>=records[note.Id].Single())
                throw new InvalidDataException("Invalid title chain or non-private shirt sale.");
            var ticket=tickets[purchase.Ticket];
            var last=career.Charity?.Auctions.FindLast(a=>a.Stub.Id==ticket.Id && a.Ends()<=sale.On)?.Result;
            var book=TurnstileBook.At(world,career,sale.On,list.Take(i));
            // Older full-price receipts can precede the first indexed intake.
            // Recompute only from earlier records. A later sale cannot reprice this one.
            var report = career.KitProof(sale.Serial);
            if (report != null && records[report.Record].Single() >= records[note.Id].Single())
                throw new InvalidDataException("A club report cannot reprice an earlier sale.");
            var price=ShirtTransfer.Price(purchase.Piece,sale.On,check.Document,ticket,last,report);
            if (sale.Comparison!=null || indexed)
            {
                var shelf=ShirtShelf.At(purchase.Piece,sale.On,list.Take(i),title);
                if (version<ShirtSupplyVersion || sale.Comparison!=shelf.Reference)
                    throw new InvalidDataException("A comparable shirt needs its earlier dealer receipt.");
                price=shelf.Offer(price);
                indexed=true;
            }
            if (last?.Record!=sale.Auction || sale.Paid<=0 || sale.Paid>book.Cash || book.Cash!=sale.TillBefore ||
                sale.Paid!=price ||
                sale.Credit==Guid.Empty || debits[sale.Credit].Count()!=1 ||
                debits[check.Debit].Single()>=debits[sale.Credit].Single() ||
                debits[purchase.Debit].Single()>=debits[sale.Credit].Single() ||
                cash[i]!=new FinancialTransaction(sale.Credit,sale.On,sale.Paid,"Personal income",
                    career.CharacterId.Value.ToString(),"Personal: "+ShirtTransfer.Income))
                throw new InvalidDataException("Second-hand price, till or personal credit does not match.");
        }
        if (version==ShirtSupplyVersion && !indexed)
            throw new InvalidDataException("This format requires a comparable garment.");
    }
}
