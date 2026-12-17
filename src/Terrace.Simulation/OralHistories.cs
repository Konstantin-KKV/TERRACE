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
        if(OralLeaf.ForDerby(edition) &&
            (OralLeaf.NextDerby(_world,visit.Group,visit.On) is not { } target ||
             career.OralHistory?.Any(p=>p.Derby==target.Id && (p.Group==visit.Group || edition==OralEdition.BenchInvitation))==true)) return null;
        if(edition!=OralEdition.Notebook)
        {
            partner=NeighbourhoodVoices.Second(_world,visit);
            if(partner is not { } speaker) return null;
            if(edition==OralEdition.BenchInvitation && !OralLeaf.BenchPair(_world,visit.Group,visit.Host,speaker)) return null;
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
            expected.Edition,expected.Partner,charge)
        {
            Derby=OralLeaf.ForDerby(expected.Edition) ? OralLeaf.NextDerby(_world,visit.Group,visit.On)?.Id : null
        };
        (person.OralHistory??=[]).Add(leaf);
        _world.History.Add(leaf.Entry());
        return leaf;
    }

    private void SignDerbyCaptions(Fixture game)
    {
        if(_world.Career?.OralHistory is not { } leaves) return;
        foreach(var page in leaves.Where(p=>p.Derby==game.Id))
        {
            if(page.BenchReport(_world) is { } gathering)
            {
                _world.History.Add(gathering.Receipt);
                if(gathering.Met)
                {
                    ShiftPersonalTie(gathering.Iara,gathering.Gil,OralLeaf.BenchTrust,1,true);
                    ShiftPersonalTie(gathering.Gil,gathering.Iara,OralLeaf.BenchTrust,1,true);
                }
                continue;
            }
            if(page.DerbyReport(_world) is not { } proof) continue;
            _world.History.Add(proof.Receipt);
            foreach(var signer in proof.Signed) ShiftPersonalTie(signer,page.Editor,2,1,true);
        }
    }

    private (int Amount,OralEdition? Edition) InterviewContribution(OrganizationId group,CommunityEventKind kind,
        DateOnly day,IReadOnlyList<CharacterId> roster)
    {
        if(_world.Career?.OralHistory is not { } leaves) return default;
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
