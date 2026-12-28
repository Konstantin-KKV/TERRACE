using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Match both directions. A missing fund must not turn a restricted credit
    // into income, nor may a receipt be claimed against two different purses.
    private static void ValidateFoodAppeals(WorldState world,int version)
    {
        var gifts=world.Transactions.Where(t=>t.Category=="Restricted fundraising" && t.Source==DepotPantry.AppealSource)
            .Select(t=>t.Id).ToHashSet();
        var funds=world.RestrictedFunds.Where(f=>f.PurposeId==DepotPantry.Appeal).ToArray();
        if(funds.Length==0 && gifts.Count==0 && version!=FoodAppealVersion) return;
        if(version<FoodAppealVersion || funds.Length==0 || gifts.Count==0)
            throw new InvalidDataException("A food collection is missing.");

        var index=IndexFor(world);
        var charity=world.CommunityEvents.Where(e=>e.FundId!=null).ToLookup(e=>e.TransactionId);
        var seen=new HashSet<EventId>();
        foreach(var fund in funds)
        {
            if(fund.Source!=FundSource.Fundraising || fund.Movements.Count==0 ||
                fund.CreatedOn!=fund.Movements[0].On || fund.Movements[0].Kind!=FundMovementKind.Credit)
                throw new InvalidDataException("A food collection must start with a donation.");
            var last=fund.CreatedOn;
            decimal held=0;
            foreach(var m in fund.Movements)
            {
                if(m.On<last || m.On>world.CurrentDate || m.FundingPurposeId!=DepotPantry.Appeal ||
                    !seen.Add(m.HistoryId) || index.History[m.HistoryId].ToArray() is not [var record] ||
                    record.Date!=m.On || record.RestrictedTo is not {Count:1} owners || !owners.Contains(fund.HolderId) ||
                    index.Transactions[m.TransactionId].ToArray() is not [var payment])
                    throw new InvalidDataException("Food collection receipt is missing, out of order or reused.");
                if(m.Kind==FundMovementKind.Credit)
                {
                    if(!gifts.Remove(m.TransactionId) || record.Type!="FundraiserHeld" ||
                        !record.RelatedEntityIds.Contains(fund.Id.Value) || !record.RelatedEntityIds.Contains(fund.HolderId.Value))
                        throw new InvalidDataException("Invalid donor receipt.");
                    held+=m.Amount;
                }
                else
                {
                    if(m.Kind!=FundMovementKind.PurposeSpend || record.Type!="CommunityEventScheduled" ||
                        charity[m.TransactionId].ToArray() is not [var meeting] || meeting.FundId!=fund.Id ||
                        meeting.Kind!=CommunityEventKind.Charity || meeting.SchedulingHistoryId!=record.Id ||
                        meeting.OrganizationId!=fund.HolderId || payment.Category!="Community event" ||
                        payment.Destination!=meeting.Name || m.Description!=meeting.Name ||
                        !record.RelatedEntityIds.Contains(meeting.Id.Value) || !record.RelatedEntityIds.Contains(payment.Id))
                        throw new InvalidDataException("Only a food drive may draw on these donations.");
                    held-=m.Amount;
                }
                if(held<0 || held==0 && m!=fund.Movements[^1])
                    throw new InvalidDataException("A depleted food fund cannot be reused.");
                last=m.On;
            }
            if(fund.ClosedOn!=(held==0 ? last : (DateOnly?)null))
                throw new InvalidDataException("The food fund has the wrong closing date.");
        }
        if(gifts.Count!=0) throw new InvalidDataException("Unclaimed food donation.");
    }
}
