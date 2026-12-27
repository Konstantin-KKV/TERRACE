using Terrace.Core;

namespace Terrace.Simulation;

public sealed record OpeningShiftOffer(OrganizationId Group,DateOnly Day,CharacterId Peer,
    int SoloCost,CareerChoice? Conversation,OpeningPartner? Partner);

public sealed partial class CampaignSimulator
{
    // One ordinary meeting on an earlier day can ease a first shift. A choice
    // of role alone never grants a contact, work credit or a group mandate.
    public OpeningShiftOffer? FirstStandShift(OrganizationId group)
    {
        var c=ActiveCareer();
        var day=_world.CurrentDate;
        if(c.StartAs is not {} start || !start.IsStandOpening() || start.Group!=group ||
           !c.IsPersonalMode || day.DayNumber-c.StartedOn.DayNumber>=OpeningPartner.Days ||
           c.Commitments.Any(a=>a.Kind==CareerCommitmentKind.HelpGroup ||
               a.OrganizationId==group && a.Kind is CareerCommitmentKind.Resign or CareerCommitmentKind.Retire) ||
           _world.IsDissolved(group) || HasSteppedBack(c)) return null;
        var org=GetOrganization(group);
        var members=VotingMembers(org);
        if(!members.Contains(c.CharacterId) || ItineraryAt(c,day)!=null) return null;
        var cost=WorkshopCost();
        OpeningShiftOffer? fallback=null;
        OpeningShiftOffer? waiting=null;
        foreach(var peer in members.Where(start.CanPair))
        {
            if(GetCharacter(peer).SteppedBackOn!=null || _world.ReadingJourney(peer,day) ||
                ContactAfterBreach(peer) is {Stance:not ContactStance.Reconnected}) continue;
            var meeting=c.Commitments.LastOrDefault(a=>a.Kind==CareerCommitmentKind.MeetSupporter &&
                a.OrganizationId==group && a.Counterpart==peer);
            if(meeting==null)
            {
                if(day.DayNumber-c.StartedOn.DayNumber>=OpeningPartner.Days-1) continue;
                var kind=CareerCommitmentKind.MeetSupporter;
                var reason=CareerChoiceBlockedReason(c,kind,org,peer,null);
                if(fallback==null || fallback.Conversation?.UnavailableReason!=null && reason==null)
                    fallback=new(group,day,peer,cost,new CareerChoice(Name(peer),reason,kind,peer),null);
                continue;
            }
            if(meeting.On>=day || LocalityOf(GetCharacter(peer))!=LocalityOf(org) ||
               LocalityOf(GetCharacter(c.CharacterId))!=LocalityOf(org) || ResidentBusy(peer,day) || _world.SectionDuty(peer,day) || _world.CourtDuty(peer,day) ||
               c.Commitments.Any(a=>a.On==day && a.Counterpart==peer) ||
               c.WitnessPages?.Any(w=>w.Reader==peer && w.Day==day)==true ||
               c.ContactRepairs?.Any(a=>a.Reader==peer && a.Day==day)==true ||
               _world.PassportStamps.Any(s=>s.CharacterId==peer && s.Date==day) ||
               _world.CommunityEvents.Any(e=>e.EventDate==day && e.Outcome?.Participants.Contains(peer)==true) ||
               TieOf(peer,c.CharacterId) is not { Known:true,Trust:>0 } ||
               TieOf(c.CharacterId,peer) is {Trust:<0} ||
               CareerChoiceBlockedReason(c,CareerCommitmentKind.HelpGroup,org,null,null)!=null)
            {
                waiting??=new(group,day,peer,cost,null,null);
                continue;
            }
            return new(group,day,peer,cost,null,new(meeting.RecordId,peer,cost/2));
        }
        return waiting ?? fallback;
    }

    public CareerCommitment WorkFirstShift(OpeningShiftOffer offer)
    {
        if(offer?.Partner is not {} partner || FirstStandShift(offer.Group)!=offer)
            throw new InvalidOperationException("Recheck this partner and the opening shift.");
        var c=ActiveCareer();
        var summary=HelpCareerOrganization(c,GetOrganization(offer.Group),partner.Cost);
        RecordCareerCommitment(c,CareerCommitmentKind.HelpGroup,summary,offer.Group);
        var work=c.Commitments[^1] with {OpeningPair=partner};
        c.Commitments[^1]=work;
        _world.History.Add(partner.Entry(c,work));
        UpdateRecognition(c);
        return work;
    }
}
