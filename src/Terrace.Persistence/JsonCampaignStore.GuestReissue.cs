using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateGuestReissues(WorldState w,GuestSector sector,Fixture game,
        Dictionary<Guid,int> paid,Dictionary<Guid,int> returns,Dictionary<EventId,int> notes)
    {
        foreach(var order in sector.Orders)
        {
            if(order.Change is not { } change) continue;
            if(order.Group is not { } group || LeagueCalendar.IsTurnaFinal(game) ||
               IndexFor(w).Bookings[(group,game.Id)] is not [{OptionId:"away-charter",Capacity:>0} plan] ||
               change.Filed<order.PaidOn || change.Filed>w.CurrentDate || change.Filed>order.ReturnedOn ||
               game.Date.DayNumber-change.Filed.DayNumber<2 || change.Quota<2 ||
               change.Roster==null || change.Roster.Length>order.Requested || change.Quota>=change.Roster.Length ||
               change.Roster.Distinct().Count()!=change.Roster.Length ||
               change.Roster.Any(c=>!w.Characters.ContainsKey(c)) ||
               !change.Roster.Skip(change.Quota).Contains(change.Recipient) ||
               w.Characters[change.Previous()].Age(game.Date)<18 || w.Characters[change.Recipient].Age(game.Date)<18)
                throw new InvalidDataException("Invalid guest manifest.");
            var proof=change.Evidence(sector,order);
            if(!notes.Remove(proof.Id,out int at) || at<=paid[order.Payment] ||
               at>=returns.GetValueOrDefault(order.Payment,int.MaxValue))
                throw new InvalidDataException("The name change does not follow a live payment.");
            var note=w.History[at];
            if(note.Date!=change.Filed || note.Provenance!=DataProvenance.Simulated ||
               note.RestrictedTo is not {Count:1} scope || !scope.Contains(group) ||
               !note.RelatedEntityIds.SequenceEqual(proof.RelatedEntityIds))
                throw new InvalidDataException("Altered guest manifest evidence.");
            var early=sector with {Orders=[]};
            foreach(var ticket in sector.Orders)
            {
                bool before=paid[ticket.Payment]<at;
                bool released=returns.GetValueOrDefault(ticket.Payment,int.MaxValue)<at;
                if((before ? ticket.PaidOn>change.Filed : ticket.PaidOn<change.Filed) ||
                   (released ? ticket.ReturnedOn>change.Filed : ticket.ReturnedOn<change.Filed))
                    throw new InvalidDataException("Guest orders overlap the dated name change.");
                if(before) early.Orders.Add(released ? ticket : ticket with {ReturnedOn=null});
            }
            if(early.Availability(change.Filed,group).Allocated!=change.Quota || plan.Capacity<=change.Quota)
                throw new InvalidDataException("The gate was not limiting this paid charter.");
        }
    }
}
