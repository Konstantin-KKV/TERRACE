using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void LoadGuestMotion(WorldState w,GuestSector pool,Fixture fixture,GuestPetition motion,
        Dictionary<Guid,int> issues,Dictionary<Guid,int> returns,HashSet<Guid> charges,Dictionary<EventId,int> minutes)
    {
        if(motion.Filed>w.CurrentDate || fixture.Date.DayNumber-motion.Filed.DayNumber<2 ||
           LeagueCalendar.IsTurnaFinal(fixture) || motion.Requested is not (1 or 2) ||
           !Enum.IsDefined(motion.Governance) || !w.Organizations.ContainsKey(motion.Owner) ||
           motion.Ballot is not { Count:>0 } votes || votes.Count>w.Characters.Count ||
           votes.Any(v=>v==null || !w.Characters.ContainsKey(v.Person) || v.Weight is <1 or >10000 ||
               motion.Governance!=GovernanceKind.SingleLeader && v.Weight!=1) ||
           votes.Select(v=>v.Person).Distinct().Count()!=votes.Count)
            throw new InvalidDataException("Invalid guest ballot.");
        int required=motion.Governance switch
        {
            GovernanceKind.Democratic=>votes.Count/2+1,
            GovernanceKind.CollectiveCouncil=>(votes.Count*2+2)/3,
            _=>(votes.Sum(v=>v.Weight)+1)/2
        };
        bool due=motion.Mandate && w.CurrentDate>=motion.Due;
        if(motion.Required!=required || motion.Payment.HasValue!=motion.Mandate || (motion.Answer!=null)!=due)
            throw new InvalidDataException("Guest ballot, debit and dates disagree.");
        if(motion.Payment is { } fee && (!charges.Remove(fee) ||
           IndexFor(w).Transactions[fee] is not [{ } paid] || paid.Source!=motion.Owner.Value.ToString() ||
           paid.Destination!="Stadium and competition offices" || paid.Amount!=-GuestPetition.Fee(motion.Requested) ||
           paid.Date!=motion.Filed))
            throw new InvalidDataException("Missing guest application fee.");

        int Proof(bool reply)
        {
            var expected=motion.Evidence(pool,fixture,reply);
            if(!minutes.Remove(expected.Id,out int position) ||
                IndexFor(w).History[expected.Id] is not [{ } actual] || actual.Date!=expected.Date ||
                actual.RestrictedTo is not {Count:1} scope || !scope.Contains(motion.Owner) ||
                actual.Type!=expected.Type || actual.Provenance!=DataProvenance.Simulated ||
                actual.Description!=expected.Description || !actual.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                throw new InvalidDataException("Guest decision lost its signed record.");
            return position;
        }

        GuestSector Queue(int position,bool morning)
        {
            var asOf=pool with {Orders=[],Petition=null};
            foreach(var order in pool.Orders)
            {
                var before=issues[order.Payment]<position;
                bool returned=returns.TryGetValue(order.Payment,out var cancellation) && cancellation<position;
                // The response runs first in the morning. An order or return made
                // after the letter cannot change the prior day's active queue.
                if(morning && (before!=(order.PaidOn<=motion.Filed) || returned!=(order.ReturnedOn<=motion.Filed)) ||
                   !morning && (before && order.PaidOn>motion.Filed || returned && order.ReturnedOn>motion.Filed ||
                       !before && order.PaidOn<motion.Filed || !returned && order.ReturnedOn<motion.Filed))
                    throw new InvalidDataException("Invalid guest order chronology.");
                if(before) asOf.Orders.Add(returned ? order : order with {ReturnedOn=null});
            }
            return asOf;
        }

        var minute=Proof(false);
        var original=Queue(minute,false);
        if(!original.Orders.Any(o=>o.Group==motion.Owner && o.Payment==motion.Order && o.ReturnedOn==null) ||
           motion.Waiting<motion.Requested || original.Availability(motion.Filed,motion.Owner).Waiting!=motion.Waiting)
            throw new InvalidDataException("The delegation had no paid queue.");
        if(!motion.Mandate) return;
        if(!due)
        {
            w.PendingGuestPetitions.Add(pool.Match);
            return;
        }
        int letter=Proof(true);
        if(letter<=minute || motion.Decide(Queue(letter,true),fixture)!=motion.Answer)
            throw new InvalidDataException("Invalid home club allocation.");
    }
}