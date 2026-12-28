using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateCrossings(WorldState w,int version)
    {
        const string service="Personal: "+WharfCrossing.Service;
        var journeys=w.Career?.Trips.Where(t=>t.Crossing!=null).ToArray() ?? [];
        var count=w.History.Count(e=>e.Type==WharfCrossing.Issued);
        var charges=w.Transactions.Where(t=>t.Category==service).Select(t=>t.Id).ToHashSet();
        if (journeys.Length!=count || version==CrossingVersion && count==0 || count>0 && version<CrossingVersion)
            throw new InvalidDataException("A new ground route needs its original receipt.");
        if(count>0)
        {
            var index=IndexFor(w);
            var (at,check)=MatchRecordOrder(w,journeys);
            var actor=w.Career!.CharacterId;
            var notice=w.OldEnd ?? throw new InvalidDataException("No change of ground.");
            int posted=w.History.FindIndex(h=>h.Id==notice.Notice);
            foreach(var trip in journeys)
            {
                var route=trip.Crossing!;
                var match=w.Fixtures.Single(f=>f.Id==trip.FixtureId);
                if (trip.Venue!=MatchdayVenue.Home || trip.Travel!=PersonalTravel.HomeTicket ||
                    trip.OtherSide!=null || trip.Shift!=null || route.Notice!=notice.Notice ||
                    trip.BookedOn<notice.Filed || trip.Hours!=route.Hours() || !WharfCrossing.Applies(w,match) ||
                    posted<0 || posted>=at(trip.BookedId) || check(route.Evidence(actor,trip))!=at(trip.BookedId)+1)
                    throw new InvalidDataException("The terminal, hours or move notice changed.");
                if(route.Payment is {} pay && (!charges.Remove(pay) || pay==trip.TransactionId ||
                    index.Transactions[pay] is not [var debit] || debit!=new FinancialTransaction(pay,trip.BookedOn,
                        -WharfCrossing.Fare,actor.Value.ToString(),WharfCrossing.Service,service)))
                    throw new InvalidDataException("Invalid shuttle debit.");
            }
        }
        if(charges.Count>0) throw new InvalidDataException("Unclaimed shuttle charge.");
    }
}
