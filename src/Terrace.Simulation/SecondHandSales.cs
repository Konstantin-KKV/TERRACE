using Terrace.Core;

namespace Terrace.Simulation;

public enum ResaleBlock { Sold, Unchecked, Contradicted, SameDay, Local, NoHour, Booked, Closed, Short, Stocked }
public sealed record ResaleOffer(ShirtInspection Item,TurnstileBook Book,int Price,ResaleBlock? Reason);

public sealed partial class CampaignSimulator
{
    public ResaleOffer? ShirtOffer(Guid ticket,ShirtClaim claim)
    {
        var career=ActiveCareer();
        var item=InspectShirt(ticket,claim);
        if (item.Purchase==null) return null;
        var day=item.On;
        var account=TurnstileBook.At(_world,career,day,career.ShirtTransfers??[]);
        var normal=item.Trace?.Document is { } source ?
            ShirtTransfer.Price(item.Piece,day,source,item.Ticket,item.Market,item.Kit) : 0;
        var price=item.Shelf.Offer(normal);
        ResaleBlock? block=item.Transfer!=null ? ResaleBlock.Sold :
            item.Trace==null ? ResaleBlock.Unchecked :
            item.Finding==ShirtFinding.Contradicted ? ResaleBlock.Contradicted :
            item.Purchase.On>=day ? ResaleBlock.SameDay :
            item.Counter!=null || career.IsRetired ? ResaleBlock.Local :
            item.Shelf.Recent>=2 ? ResaleBlock.Stocked :
            account.Reserved ? ResaleBlock.Booked :
            !TurnstileBook.Trading(day) ? ResaleBlock.Closed :
            item.Hours<1 ? ResaleBlock.NoHour :
            account.Cash<price ? ResaleBlock.Short : null;
        return new(item,account,price,block);
    }

    public ShirtTransfer SellShirt(ResaleOffer offer)
    {
        var career=ActiveCareer();
        var item=offer.Item;
        if (offer.Reason!=null || offer.Price<=0 || ShirtOffer(item.Ticket.Id,item.Piece.Claim)!=offer)
            throw new InvalidOperationException("Recheck ownership, opening hours and the buying fund.");
        var credit=PersonalPayment(career.CharacterId,offer.Price,ShirtTransfer.Income);
        var sale=new ShirtTransfer(item.Piece.Serial,item.Purchase!.Record,item.Trace!.Record,item.On,offer.Price,
            offer.Book.Cash,item.Market?.Record,credit,default) { Comparison=item.Shelf.Reference };
        var receipt=AddPersonalHistory(ShirtTransfer.Evidence,sale.Text(),sale.References(career.CharacterId));
        sale=sale with {Receipt=receipt.Id};
        (career.ShirtTransfers??=[]).Add(sale);
        return sale;
    }
}
