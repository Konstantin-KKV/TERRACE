using Terrace.Core;

namespace Terrace.Simulation;

public sealed record ReturnOffer(OrganizationId Group, DateOnly Day, ReturnPartner Partner, int SoloCost);

public sealed partial class CampaignSimulator
{
    private int WorkshopCost() => CareerPractice().HasWorkshopRoutine ? 2 : 4;

    // The first shift after returning can be shared with a former learner. A
    // normal return, or a voluntary break without teaching, still works alone.
    public ReturnOffer? SharedReturn(OrganizationId group)
    {
        var c=ActiveCareer();
        var day=_world.CurrentDate;
        var back=c.Commitments.FindLastIndex(a=>a.Kind==CareerCommitmentKind.ReturnToActivity);
        if(back<0 || c.IsRetired || c.Commitments[back].OrganizationId!=group ||
            day.DayNumber-c.Commitments[back].On.DayNumber>=ReturnPartner.Window ||
            c.Commitments.Skip(back+1).Any(a=>a.Kind==CareerCommitmentKind.HelpGroup)) return null;
        var org=GetOrganization(group);
        var me=c.CharacterId;
        if(CareerChoiceBlockedReason(c,CareerCommitmentKind.HelpGroup,org,null,null)!=null ||
           ItineraryAt(c,day)!=null || LocalityOf(GetCharacter(me))!=LocalityOf(org)) return null;
        for(int i=back-1;i>=0;i--)
        {
            var a=c.Commitments[i];
            if(a.Kind==CareerCommitmentKind.Retire) break;
            if(a.Kind!=CareerCommitmentKind.Mentor || a.OrganizationId!=group || a.Subject==null ||
               a.Counterpart is not { } pupil || a.On>=day) continue;
            var person=GetCharacter(pupil);
            if(!VotingMembers(org).Contains(pupil) || person.SteppedBackOn!=null ||
                LocalityOf(person)!=LocalityOf(org) || TieOf(pupil,me) is not {Known:true,Trust:>0} ||
                TieOf(me,pupil) is {Trust:<0} || ContactAfterBreach(pupil) is {Stance:not ContactStance.Reconnected} ||
                ResidentBusy(pupil,day) || _world.SectionDuty(pupil,day) || _world.CourtDuty(pupil,day) ||
                c.Commitments.Any(m=>m.On==day && m.Counterpart==pupil) ||
                c.WitnessPages?.Any(w=>w.Reader==pupil && w.Day==day)==true ||
                c.ContactRepairs?.Any(r=>r.Reader==pupil && r.Day==day)==true ||
                _world.PassportStamps.Any(s=>s.CharacterId==pupil && s.Date==day) ||
                _world.CommunityEvents.Any(e=>e.EventDate==day && e.Outcome?.Participants.Contains(pupil)==true)) continue;
            int cost=WorkshopCost();
            return new(group,day,new(a.RecordId,c.Commitments[back].RecordId,pupil,cost/2),cost);
        }
        return null;
    }

    public CareerCommitment WorkWithPupil(ReturnOffer offer)
    {
        if(offer==null || SharedReturn(offer.Group)!=offer)
            throw new InvalidOperationException("Recheck the first shift and the learner's availability.");
        var c=ActiveCareer();
        var summary=HelpCareerOrganization(c,GetOrganization(offer.Group),offer.Partner.Cost);
        RecordCareerCommitment(c,CareerCommitmentKind.HelpGroup,summary,offer.Group);
        var work=c.Commitments[^1] with { Partner=offer.Partner };
        c.Commitments[^1]=work;
        _world.History.Add(offer.Partner.Entry(c,work));
        UpdateRecognition(c);
        return work;
    }
}
