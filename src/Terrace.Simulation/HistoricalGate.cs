using Terrace.Core;

namespace Terrace.Simulation;

public enum GuestBlock { Unknown, Date, AlreadyHeld, Location, Card, Hours, Conflict, Cash, Health }
public sealed record GuestOffer(GuestMatch Match,GuestBlock? Block);

public sealed partial class CampaignSimulator
{
    private bool MoscowDesk(PersonalCareer career)=>LocalityOf(GetCharacter(career.CharacterId))=="Moscow";

    public GuestBlock? GuestRegistrationBlock()
    {
        var career=ActiveCareer();
        if(career.GuestCard!=null) return GuestBlock.AlreadyHeld;
        if(!MoscowDesk(career)) return GuestBlock.Location;
        if(!GuestMatch.Edition.Any(e=>e.CanPlan(_world.CurrentDate) && e.Gate.Finding()==AdmissionFinding.Required))
            return GuestBlock.Date;
        return PersonalFreeHours(_world.CurrentDate)<GuestRegistration.Hours ? GuestBlock.Hours : null;
    }

    public void RegisterGuestCard()
    {
        if(GuestRegistrationBlock()!=null) throw new InvalidOperationException("Recheck the registration window.");
        var career=ActiveCareer();
        var note=AddPersonalHistory(GuestRegistration.Evidence,GuestRegistration.Caption,career.CharacterId.Value);
        career.GuestCard=new(_world.CurrentDate,note.Id);
    }

    public GuestOffer GuestJourney(int number)
    {
        var match=GuestMatch.Find(number) ?? throw new ArgumentOutOfRangeException(nameof(number));
        var career=ActiveCareer();
        var id=career.CharacterId;
        var day=match.Day;
        var decision=match.Gate.Finding();
        GuestBlock? block=career.GuestOn(day)!=null ? GuestBlock.AlreadyHeld :
            decision==AdmissionFinding.Unknown ? GuestBlock.Unknown :
            !match.CanPlan(_world.CurrentDate) ? GuestBlock.Date :
            !MoscowDesk(career) ? GuestBlock.Location :
            decision==AdmissionFinding.Required && career.GuestCard==null ? GuestBlock.Card :
            career.SocietyDay(day)!=null || career.AwayDays?.Any(d=>d.Day==day)==true ||
            career.Trips.Any(t=>!PersonalRefund.Closed(t) && GetFixture(t.FixtureId).Date==day) ||
            ItineraryAt(career,day)!=null || InTransit(career,day) || _world.CourtDuty(id,day) ||
            _world.SectionDuty(id,day) || _world.ReadingJourney(id,day) || ResidentBusy(id,day) ||
            _world.CommunityEvents.Any(e=>e.EventDate==day && _world.Organizations[e.OrganizationId].Members.TryGetValue(id,out var role)
                && WorldState.IsCurrentMember(role)) ? GuestBlock.Conflict :
            PersonalFreeHours(day)<GuestTicket.Hours ? GuestBlock.Hours :
            career.Health<15 ? GuestBlock.Health :
            _world.PersonalBalance(id)<match.Journey ? GuestBlock.Cash : null;
        return new(match,block);
    }

    public GuestTicket BookGuestJourney(int number)
    {
        var quote=GuestJourney(number);
        if(quote.Block!=null) throw new InvalidOperationException("Check the admission notice and personal calendar.");
        var career=ActiveCareer();
        var match=quote.Match;
        var payment=PersonalPayment(career.CharacterId,-match.Journey,GuestTicket.Charge);
        var ticket=new GuestTicket(number,_world.CurrentDate,payment,default,
            match.Gate.Finding()==AdmissionFinding.Required ? career.GuestCard!.Record : null);
        var report=AddPersonalHistory(GuestTicket.Ordered,match.Caption(),ticket.Sources(career.CharacterId,match));
        ticket=ticket with {Record=report.Id};
        (career.GuestTickets??=[]).Add(ticket);
        return ticket;
    }

    private void ResolveGuestJourney(DateOnly date)
    {
        if(_world.Career is not {GuestTickets:{ } trips} career || career.GuestOn(date) is not {Result:null} ticket) return;
        var match=GuestMatch.Find(ticket.Number)!;
        var who=career.CharacterId;
        var state=!MoscowDesk(career) ? GuestEntry.Away :
            career.Health<15 ? GuestEntry.Health :
            PersonalHoursBalance(date)<0 || _world.PassportStamps.Any(s=>s.CharacterId==who && s.Date==date) ||
            _world.CourtDuty(who,date) || _world.SectionDuty(who,date) || _world.ReadingJourney(who,date) ||
            ResidentBusy(who,date) ? GuestEntry.Busy : GuestEntry.Present;
        var record=AddPersonalHistory(GuestTicket.Resolved,match.Caption()+" · "+state,who.Value,match.Key,ticket.Record.Value);
        trips[trips.IndexOf(ticket)]=ticket with {Result=new(state,record.Id)};
        if(state!=GuestEntry.Present) return;
        career.Health=Math.Max(0,career.Health-GuestTicket.Hours);
        AddMemories([who],record,match.Caption(),2,true);
    }
}
