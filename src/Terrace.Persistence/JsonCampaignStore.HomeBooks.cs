using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Called after calendars, transfers and economic rates are restored.
    // The order of receipts disambiguates a single, card and upgrade on one day.
    private static void ValidateHomeBooks(WorldState w,int version)
    {
        bool issued=w.Career?.HomeBooks is {Count:>0};
        var notes=new Dictionary<EventId,int>();
        var charges=new HashSet<Guid>();
        for(int i=0;i<w.History.Count;i++)
            if(w.History[i].Type is HomeBook.Joined or HomeBook.Upgraded &&
               !notes.TryAdd(w.History[i].Id,i))
                throw new InvalidDataException("Repeated club card receipt.");
        foreach(var payment in w.Transactions)
            if(payment.Category is "Personal: "+HomeBook.CardPayment or "Personal: "+HomeBook.PassPayment &&
               !charges.Add(payment.Id))
                throw new InvalidDataException("Repeated club card debit.");
        if(!issued)
        {
            if(version==HomeBookVersion || notes.Count>0 || charges.Count>0 || w.Career?.HomeBooks!=null ||
               w.Career?.Trips.Exists(t=>t.ClubCard!=null)==true)
                throw new InvalidDataException("Missing club card.");
            return;
        }
        var rules=w.CircuitOrigin is { } origin ? CircuitRegister.For(origin.Key).Schedule : null;
        if(version<HomeBookVersion || w.Career is not { HomeBooks:{ } books } c ||
           rules==null && (version<HomeAccessVersion || !GroundTransfer.Pilot(w)))
            throw new InvalidDataException("Missing home league for these cards.");
        var index=IndexFor(w);
        var seasons=w.Seasons.ToLookup(s=>s.Id);
        var keys=new HashSet<(ClubId,SeasonId)>();
        var selected=c.Trips.Where(t=>t.Travel==PersonalTravel.HomeTicket).ToDictionary(t=>t.FixtureId);
        var bookEntries=selected.Values.Select(t=>t.BookedId).ToHashSet();
        var order=new Dictionary<EventId,int>();
        for(int i=0;i<w.History.Count;i++)
            if(bookEntries.Contains(w.History[i].Id) && !order.TryAdd(w.History[i].Id,i))
                throw new InvalidDataException("Duplicate home reservation.");
        var links=new Dictionary<FixtureId,(HomeBook Book,EventId Receipt,bool Prepaid)>();
        int last=-1;
        foreach(var book in books)
        {
            if(book==null || book.Holder!=c.CharacterId || book.Membership==null || !keys.Add((book.Club,book.Season)) ||
               seasons[book.Season].ToArray() is not [{ } season] || !HomeBook.Includes(w,rules,season))
                throw new InvalidDataException("Unknown or repeated season card.");
            int Check(SeasonPurchase sale,bool upgrade,int prior)
            {
                if(sale.On<c.StartedOn || sale.On>w.CurrentDate || sale.On<book.Membership.On ||
                   sale.Places==null || sale.Places.Length<(upgrade ? HomeBook.Required(rules) : 1) ||
                   !charges.Remove(sale.Payment) || index.Transactions[sale.Payment] is not [{ } charge] ||
                   sale.Cost!=HomeBook.Price(w,book.Club,sale.On,upgrade,sale.Places.Length) ||
                   charge.Amount!=-sale.Cost || charge.Date!=sale.On || charge.Source!=book.Holder.Value.ToString() ||
                   charge.Destination!=(upgrade ? HomeBook.PassPayment : HomeBook.CardPayment) ||
                   charge.Category!="Personal: "+charge.Destination)
                    throw new InvalidDataException("Wrong season terms or debit.");
                var proof=book.Evidence(upgrade);
                if(!notes.Remove(proof.Id,out int position) || position<=prior ||
                   index.History[proof.Id] is not [{ RestrictedTo.Count:0 } mark] || mark.Date!=sale.On ||
                   mark.Type!=proof.Type || mark.Provenance!=DataProvenance.Simulated ||
                   !mark.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds) ||
                   w.ClubAtEntry(c,sale.On,mark.Id)!=book.Club)
                    throw new InvalidDataException("Lost ownership of the season card.");
                bool PaidBefore(HomePlace p) => selected.TryGetValue(p.Game,out var trip) && order[trip.BookedId]<position;
                var dates=HomeBook.Calendar(w,rules,season,book.Club,sale.On,id=>index.Fixtures[id].Single(),position)
                    .Where(p=>!PaidBefore(p)).ToArray();
                if(!dates.SequenceEqual(sale.Places))
                    throw new InvalidDataException("Home places do not match the published dates.");
                foreach(var place in dates) links[place.Game]=(book,proof.Id,upgrade);
                return position;
            }
            last=Check(book.Membership,false,last);
            if(book.Pass is { } pass) Check(pass,true,last);
        }
        if(notes.Count>0 || charges.Count>0) throw new InvalidDataException("Unclaimed season entry.");
        foreach(var trip in c.Trips)
        {
            if(!links.TryGetValue(trip.FixtureId,out var offer))
            {
                if(trip.ClubCard!=null) throw new InvalidDataException("Card does not cover this match.");
                continue;
            }
            var purchase=offer.Prepaid ? offer.Book.Pass! : offer.Book.Membership;
            if(trip.ClubCard!=offer.Receipt || trip.Travel!=PersonalTravel.HomeTicket || trip.Hours!=(trip.Crossing?.Hours() ?? 3) ||
               trip.OtherSide!=null || trip.Shift!=null || trip.BookedOn<purchase.On ||
               index.History[trip.BookedId] is not [{RestrictedTo.Count:0} ticket] ||
               !ticket.RelatedEntityIds.SequenceEqual(new[]{trip.Id.Value,c.CharacterId.Value,trip.FixtureId.Value,
                    trip.TransactionId,offer.Receipt.Value}) ||
               (offer.Prepaid ? trip.Cost!=0 || trip.TransactionId!=purchase.Payment :
                    trip.Cost!=w.EconomyAt(offer.Book.Club,trip.BookedOn).Quote(HomeBook.MemberPrice-w.HomeReduction(trip.FixtureId,trip.BookedOn,member:true),false) ||
                    index.Transactions[trip.TransactionId] is not [{Category:"Personal: Home ticket"}]))
                throw new InvalidDataException("Invalid home book redemption.");
        }
    }
}