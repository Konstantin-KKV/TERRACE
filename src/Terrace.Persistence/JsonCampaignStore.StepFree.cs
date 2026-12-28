using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateStepFree(WorldState w,int version)
    {
        var queue=w.Career?.Trips.Where(t=>t.StepFree!=null).ToArray() ?? [];
        int records=w.History.Count(e=>e.Type==StepFreeRequest.Asked);
        if(records==0 && queue.Length==0 && version!=WharfQueueVersion) return;
        if(version<WharfQueueVersion || queue is not [var ticket] || records!=1 || ticket.Cost!=0 ||
            ticket.ClubCard==null || w.OldEnd is not {Hearing:{Verdict:WharfPlan.Gallery} layout} site ||
            ticket.FixtureId!=layout.Match || w.Career!.HomeBooks?.Any(b=>b.Pass is {} pass &&
                pass.Payment==ticket.TransactionId && pass.Places.Any(p=>p.Game==layout.Match && p.Ground==GroundTransfer.Bank))!=true)
            throw new InvalidDataException("A waiting request needs the transferred season ticket.");
        var wait=ticket.StepFree!;
        var (at,check)=MatchRecordOrder(w,queue);
        var actor=w.Career.CharacterId;
        int pos=check(wait.Evidence(actor,ticket));
        var order=w.MatchdayPlans.FirstOrDefault(p=>p.FixtureId==layout.Match &&
            p.Place is {Section:HomeSection.Level} slot &&
            slot.Evidence(layout.Match,p.ConfirmationHistoryId,p.OrganizationId).Id==wait.Held);
        if(order?.Place is not {} held || at(wait.Held)>=pos || at(ticket.BookedId)>=pos ||
            wait.Hearing!=layout.Paper(site.First.Group).Id || wait.Filed<held.Filed || wait.Filed<ticket.BookedOn ||
            wait.Deadline!=layout.Opens.AddDays(-1) || wait.Filed>wait.Deadline || wait.Filed>w.CurrentDate)
            throw new InvalidDataException("The level-access block was not held when the request was made.");
        int end=ticket.OutcomeId is {} outcome ? at(outcome) : int.MaxValue;
        if(ticket.Pledge is {Alone:false} reply) end=Math.Min(end,at(reply.Evidence(actor,ticket).Id));
        int issued=ticket.Place is {} seat ? at(seat.Evidence(layout.Match,ticket.BookedId,null).Id) : int.MaxValue;
        if(pos>=Math.Min(issued,end)) throw new InvalidDataException("An earlier choice had closed the request.");
        if(held.Released is not {} date) return;
        int release=at(held.Evidence(layout.Match,order.ConfirmationHistoryId,order.OrganizationId,true).Id);
        if(release<=pos || date<wait.Filed || release<Math.Min(issued,end) &&
            (issued!=release+1 || ticket.Place is not {Section:HomeSection.Level} given ||
                given.Filed!=date || given.Number!=held.Number))
            throw new InvalidDataException("The priority handover changed.");
    }
}
