using Terrace.Core;

namespace Terrace.Simulation;

public sealed record OralOffer(CityInvitation Work,OralEdition Edition,CharacterId? Partner,decimal Fee,bool Affordable);

public sealed partial class CampaignSimulator
{
    public OralOffer? InterviewOffer(OralEdition edition)
    {
        if(_world.Career is not {IsPersonalMode:true} career || !Enum.IsDefined(edition) ||
            CurrentCityInvitation() is not {Visit.Activity:CityActivity.PrintTable} shift) return null;
        var visit=shift.Visit;
        if(NeighbourhoodVoices.Subject(_world,visit.Group)==null || NeighbourhoodVoices.Public(_world,visit.Host)?.Memory==null ||
            career.OralHistory?.Any(p=>p.Group==visit.Group && p.Day.Year==visit.On.Year)==true) return null;
        CharacterId? partner=null;
        if(OralLeaf.Local(edition) && NeighbourhoodVoices.Subject(_world,visit.Group)?.LocalEdition!=edition) return null;
        if(edition!=OralEdition.Notebook)
        {
            partner=NeighbourhoodVoices.Second(_world,visit);
            if(partner is not { } speaker) return null;
            if(edition is OralEdition.Parallel or OralEdition.CoEdited)
            {
                bool Knows(string lang) => career.Identity?.Languages.Contains(lang,StringComparer.OrdinalIgnoreCase)==true;
                if(NeighbourhoodVoices.Pair(_world,visit.Host,speaker) is { } pair)
                {
                    if(!Knows(pair.EditorText) || edition==OralEdition.Parallel && !Knows(pair.ReaderText)) return null;
                }
                else if(edition==OralEdition.CoEdited ||
                    NeighbourhoodVoices.JointLanguage(_world,visit.Host,speaker) is not { } shared || !Knows(shared)) return null;
                if(edition==OralEdition.Parallel && PersonalFreeHours(visit.On)<shift.Hours+OralLeaf.CopyHours) return null;
            }
        }
        var cost=OralLeaf.Charge(edition);
        return new(shift,edition,partner,cost,_world.PersonalBalance(career.CharacterId)>=cost+shift.Cost);
    }

    public OralLeaf RecordInterview(OralOffer expected)
    {
        if(expected==null || !expected.Affordable || expected.Work.Blocked!=null || InterviewOffer(expected.Edition)!=expected)
            throw new InvalidOperationException("Recheck this visit, both participants, free time and the cost.");
        var person=ActiveCareer();
        var visit=expected.Work.Visit;
        // The regular shift accounts for its own labour. Only the parallel
        // edition also occupies an hour in the editor’s personal calendar.
        var reply=AnswerCityInvitation(expected.Work,true);
        Guid? charge=null;
        if(expected.Partner is { } partner)
        {
            charge=PersonalPayment(person.CharacterId,-expected.Fee,OralLeaf.PaymentLabel(expected.Edition));
            ShiftPersonalTie(partner,person.CharacterId,2,1,true);
        }
        else ShiftPersonalTie(visit.Host,person.CharacterId,2,1,true);
        var leaf=new OralLeaf(visit.On,visit.Group,person.CharacterId,visit.Host,visit.Receipt,reply.Id,
            expected.Edition,expected.Partner,charge);
        (person.OralHistory??=[]).Add(leaf);
        _world.History.Add(leaf.Entry());
        return leaf;
    }

    private (int Amount,OralEdition? Edition) InterviewContribution(OrganizationId group,CommunityEventKind kind,
        DateOnly day,IReadOnlyList<CharacterId> roster)
    {
        if(kind==CommunityEventKind.Tournament || _world.Career?.OralHistory is not { } leaves) return default;
        int total=0;
        OralEdition? edition=null;
        foreach(var leaf in leaves)
        {
            var amount=leaf.Contribution(_world,kind,day,group,roster);
            if(amount==0) continue;
            total+=amount;
            edition=leaf.Edition;
        }
        return (total,edition);
    }
}
