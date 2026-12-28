using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadFoodCalls(CampaignSnapshot snapshot,WorldState world)
    {
        int papers=world.History.Count(h=>h.Type is FoodCall.Opened or FoodCall.Closed);
        if(snapshot.FoodCalls==null && snapshot.FormatVersion!=FoodCallVersion && papers==0) return;
        if(snapshot.FormatVersion<FoodCallVersion || snapshot.FoodCalls is not {Count:>0} calls)
            throw new InvalidDataException("A food drive pledge register is missing.");
        var index=IndexFor(world);
        var used=new HashSet<EventId>();
        var credits=new HashSet<Guid>();
        var bookings=new HashSet<CommunityEventId>();
        var previous=new Dictionary<OrganizationId,DateOnly>();
        DateOnly last=default;
        foreach(var c in calls)
        {
            if(c==null || !world.Organizations.ContainsKey(c.Owner) || !Enum.IsDefined(c.Scale) ||
                c.Asked<last || c.Asked>world.CurrentDate ||
                previous.TryGetValue(c.Owner,out var when) && c.Asked.DayNumber-when.DayNumber<FoodCall.Wait ||
                c.Drive.DayNumber-c.Asked.DayNumber<(c.Scale==CommunityEventScale.Open ? 6 : 4) ||
                c.Drive.DayNumber-c.Asked.DayNumber>30 || c.Prior<0 || c.Prior>=FoodCall.Cost(c.Scale) ||
                c.Prior%FoodCall.Gift!=0 || c.AllowSmaller && (c.Scale!=CommunityEventScale.Open ||
                    c.Prior>=FoodCall.Cost(CommunityEventScale.Local)) ||
                c.Signers is not {Length:>0} || c.Signers.Length>c.Needed ||
                !c.Signers.SequenceEqual(c.Signers.Distinct().OrderBy(id=>id.Value)) ||
                c.Signers.Any(id=>!world.Characters.TryGetValue(id,out var p) || p.Age(c.Asked)<18))
                throw new InvalidDataException("Invalid drive date, target or pledged contributions.");
            bool Proof(EventId id,DateOnly date,string type,string text,Guid[] links) =>
                used.Add(id) && index.History[id] is [{RestrictedTo.Count:1} paper] &&
                paper.RestrictedTo.Contains(c.Owner) && paper.Date==date && paper.Type==type &&
                paper.Description==text && paper.RelatedEntityIds.SequenceEqual(links);
            if(!Proof(c.Record,c.Asked,FoodCall.Opened,c.Request(),c.Sources()))
                throw new InvalidDataException("The signed food drive request has changed.");
            previous[c.Owner]=last=c.Asked;
            if(c.Answer is not {} a)
            {
                if(c.Due<=world.CurrentDate) throw new InvalidDataException("Unresolved pledge after its deadline.");
                continue;
            }
            if(!Enum.IsDefined(a.Decision) || a.Confirmed==null ||
                !c.Signers.Where(a.Confirmed.Contains).SequenceEqual(a.Confirmed) ||
                a.On>world.CurrentDate || a.On!=(a.Decision==DriveDecision.Cancelled ? c.Asked : c.Due) ||
                a.Decision==DriveDecision.Cancelled && a.Confirmed.Length!=0 ||
                a.Decision is not (DriveDecision.Cancelled or DriveDecision.Unavailable) && c.Decide(a.Confirmed.Length)!=a.Decision ||
                !Proof(a.Record,a.On,FoodCall.Closed,c.Verdict(),c.Evidence()))
                throw new InvalidDataException("The food drive decision differs from the signed terms.");
            if(a.Scale is not {} scale)
            {
                if(a.Booking!=null || a.Donation!=null) throw new InvalidDataException("Unfunded call has receipts.");
                continue;
            }
            if(a.Donation is not {} donation || !credits.Add(donation) || a.Booking is not {} key || !bookings.Add(key) ||
                world.CommunityEvents.SingleOrDefault(e=>e.Id==key) is not {} drive ||
                drive.OrganizationId!=c.Owner || drive.Kind!=CommunityEventKind.Charity || drive.Scale!=scale ||
                drive.ScheduledOn!=a.On || drive.EventDate!=c.Drive || drive.Cost!=c.Prior+c.Received ||
                world.RestrictedFunds.SingleOrDefault(f=>f.Id==drive.FundId) is not {} fund ||
                fund.PurposeId!=DepotPantry.Appeal || fund.HolderId!=c.Owner || fund.ClosedOn!=a.On ||
                fund.Movements.Count<2 || fund.Movements[^2] is not {Kind:FundMovementKind.Credit} credit ||
                credit.TransactionId!=donation || credit.Amount!=c.Received || credit.On!=a.On ||
                fund.Movements[^1].TransactionId!=drive.TransactionId || fund.Movements[^1].Amount!=drive.Cost)
                throw new InvalidDataException("The named contributions must match a single restricted booking.");
        }
        if(papers!=used.Count) throw new InvalidDataException("Unattached food call.");
        world.FoodCalls.AddRange(calls);
    }
}
