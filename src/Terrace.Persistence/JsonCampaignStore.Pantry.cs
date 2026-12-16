using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadPantry(CampaignSnapshot snapshot, WorldState world)
    {
        var papers=world.History.Where(h=>h.Type is DepotPantry.Booked or DepotPantry.Delivered).ToArray();
        var charges=world.Transactions.Where(t=>t.Category==DepotPantry.Account).ToArray();
        if (snapshot.Pantry is not { } order)
        {
            if (snapshot.FormatVersion==PantryVersion || papers.Length>0 || charges.Length>0)
                throw new InvalidDataException("A depot pantry order is missing.");
            return;
        }
        var index=IndexFor(world);
        if (snapshot.FormatVersion<PantryVersion || order.Ordered>world.CurrentDate ||
            world.EconomicCrises.FirstOrDefault(c=>c.Id==order.Crisis) is not { } crisis ||
            !DepotPantry.Window(crisis,order.Ordered) || crisis.OrganizerId!=order.Organizer ||
            world.Organizations[order.Organizer].ClubId!=DepotPlacement.Club ||
            order.Monday!=PersonalCareer.NextPayDay(order.Ordered) ||
            charges is not [var charge] || order.Payment==Guid.Empty || charge.Id!=order.Payment ||
            index.Transactions[charge.Id].Count()!=1 || charge.Source!=order.Organizer.Value.ToString() ||
            charge.Destination!=DepotPantry.Pantry || charge.Amount!=-DepotPantry.Cost || charge.Date!=order.Ordered)
            throw new InvalidDataException("The depot order lacks its timely charge or real funding dispute.");

        var fund=world.RestrictedFunds.FirstOrDefault(f=>f.Id==order.Fund);
        if (fund is not {Source:FundSource.Fundraising,PurposeId:DepotPantry.Purpose} ||
            fund.HolderId!=order.Organizer || fund.CreatedOn>order.Ordered ||
            world.RestrictedFunds.SelectMany(f=>f.Movements).Count(m=>m.TransactionId==order.Payment)!=1 ||
            fund.Redesignations.Count!=0 || world.ExpensePayments.Any(e=>e.TransactionId==order.Payment) ||
            world.CommunityEvents.Any(e=>e.TransactionId==order.Payment))
            throw new InvalidDataException("Pantry orders need an exclusive restricted community receipt.");
        decimal held=0;
        var found=false;
        var unique=new HashSet<Guid>();
        var last=fund.CreatedOn;
        foreach (var m in fund.Movements)
        {
            if (m.On<last || m.On>world.CurrentDate || !unique.Add(m.TransactionId))
                throw new InvalidDataException("A community fund movement is duplicated or out of order.");
            if (m.Kind==FundMovementKind.Credit)
            {
                if (m.FundingPurposeId!=DepotPantry.Purpose ||
                    !index.Transactions[m.TransactionId].Any(t=>t.Category=="Restricted fundraising") ||
                    !index.History[m.HistoryId].Any(h=>h.Date==m.On && h.Type=="FundraiserHeld" &&
                        h.RelatedEntityIds.Contains(fund.Id.Value)))
                    throw new InvalidDataException("Missing community gifts.");
                held+=m.Amount;
            }
            else held-=m.Amount;
            if (held<0) throw new InvalidDataException("Restricted community funds cannot be overdrawn.");
            if (m.TransactionId==charge.Id)
                found=m.Kind==FundMovementKind.PurposeSpend && m.Amount==DepotPantry.Cost &&
                    m.Description==DepotPantry.Account && m.On==order.Ordered && m.HistoryId==order.Order && m.ExpenseId==null;
            last=m.On;
        }
        if (!found || held!=fund.Balance || held==0 && fund.ClosedOn!=last || held>0 && fund.ClosedOn!=null)
            throw new InvalidDataException("Inconsistent pantry balance.");

        bool Matches(HistoricalEvent h,EventId id,string type,DateOnly date,string caption,Guid[] refs)=>
            h.Id==id && id.Value!=Guid.Empty && index.History[id].Count()==1 && h.Date==date && h.Type==type &&
            h.Description==caption && h.RestrictedTo is {Count:1} owners && owners.Contains(order.Organizer) &&
            h.Provenance==DataProvenance.Simulated && h.RelatedEntityIds.SequenceEqual(refs);
        var due=world.CurrentDate>=order.Monday;
        if (papers.Length!=(due ? 2 : 1) || due!=order.Delivery.HasValue ||
            !Matches(papers[0],order.Order,DepotPantry.Booked,order.Ordered,order.OrderText(),order.Sources(crisis)) ||
            order.Delivery is { } slip && !Matches(papers[1],slip,DepotPantry.Delivered,order.Monday,order.SlipText(),
                [order.Organizer.Value,order.Crisis.Value,order.Order.Value,order.Payment]))
            throw new InvalidDataException("Check the order, delivery date and audience of the pantry receipts.");
        world.Pantry=order;
    }
}
