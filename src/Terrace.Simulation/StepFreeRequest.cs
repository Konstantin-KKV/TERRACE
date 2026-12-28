using Terrace.Core;

namespace Terrace.Simulation;

public sealed record StepFreeOffer(PersonalTripId Ticket,StepFreeRequest Request);

public sealed partial class CampaignSimulator
{
    // One transferred pass, one waiting request. Only the original holder
    // sees the offer. An alternative seat or a refund ends the priority.
    public StepFreeOffer? WaitForLevel(FixtureId match)
    {
        if(_world.Career is not {IsPersonalMode:true} career ||
           _world.OldEnd is not {Hearing:{Verdict:WharfPlan.Gallery} layout} site || layout.Match!=match ||
           layout.Opens<=_world.CurrentDate || HomePlaces(match) is not {CanApply:true} ||
           career.Trips.Find(t=>t.FixtureId==match) is not {ClubCard:not null,Cost:0,StepFree:null,Place:null} ticket ||
           career.HomeBooks?.Any(b=>b.Pass is {} pass && pass.Payment==ticket.TransactionId &&
               pass.Places.Any(p=>p.Game==match && p.Ground==GroundTransfer.Bank))!=true) return null;
        var order=PlansForMatch(match).SingleOrDefault(p=>p.Place is {Section:HomeSection.Level,Released:null});
        if(order?.Place is not {} held) return null;
        return new(ticket.Id,new(layout.Paper(site.First.Group).Id,
            held.Evidence(match,order.ConfirmationHistoryId,order.OrganizationId).Id,_world.CurrentDate,layout.Opens.AddDays(-1)));
    }

    public void JoinStepFreeList(FixtureId id,StepFreeOffer offer)
    {
        if(offer==null || WaitForLevel(id)!=offer) throw new InvalidOperationException("Recheck this home ticket and current allocation.");
        var career=ActiveCareer();
        int slot=career.Trips.FindIndex(t=>t.Id==offer.Ticket);
        var ticket=career.Trips[slot];
        career.Trips[slot]=ticket with {StepFree=offer.Request};
        _world.History.Add(offer.Request.Evidence(career.CharacterId,ticket));
    }

    private void TransferReleasedPlace(ExchangeOption terms,SectionSwap released)
    {
        if(_world.Career is not {} career || terms.Section!=HomeSection.Level ||
            terms.Group==null || !terms.Return) return;
        int n=career.Trips.FindIndex(t=>t.FixtureId==terms.Match && t.StepFree!=null);
        if(n<0 || career.Trips[n] is not {Result:null,Place:null,StepFree:{} wait} ticket ||
            ticket.Pledge?.Alone==false || terms.On>wait.Deadline ||
            wait.Held!=released.Evidence(terms.Match,terms.Booking,terms.Group).Id) return;
        var place=new SectionSwap(terms.Venue,terms.Section,terms.Number,terms.On);
        career.Trips[n]=ticket with {Place=place};
        _world.History.Add(place.Evidence(terms.Match,ticket.BookedId,null));
    }
}
