using Terrace.Core;

namespace Terrace.Simulation;

public enum PetitionBlock { Service, Meetings, Date, Time, Funds }
public sealed record BranchMeeting(OrganizationId Parent,string Site,DateOnly Day,CharacterId Applicant,
    EventId? Service,int Residents,int Expected,int Required,decimal Savings,PetitionBlock? Block);

public sealed partial class CampaignSimulator
{
    // Only the local member can petition. A private application is not the
    // ability to nominate an NPC, direct a council, spend its cash or change modes.
    public BranchMeeting? LocalBranchMeeting(OrganizationId parentId)
    {
        var c=ActiveCareer();
        var me=c.CharacterId;
        var parent=GetOrganization(parentId);
        var day=_world.CurrentDate;
        if(!c.IsPersonalMode || !IsEligibleLeader(parent,me) || parent.LeaderId==me ||
            _world.IsDissolved(parentId) || _world.Characters[me].ClubAffinity!=parent.ClubId) return null;
        var locality=LocalityOf(GetCharacter(me));
        var site=BranchPolicy.PilotSites.SingleOrDefault(s=>s.Locality==locality);
        if(site==null || SiteUnavailableReason(parent,site,true)!=null) return null;
        var service=c.Commitments.LastOrDefault(a=>a.Kind==CareerCommitmentKind.HelpGroup &&
            a.OrganizationId==parentId && a.On<day && day.DayNumber-a.On.DayNumber<=BranchPetition.ServiceDays);
        var neighbours=LocalSupporters(parent,site);
        if(!neighbours.Contains(me)) return null;
        int expected=neighbours.Count(id=>WillFound(id,me,knownOnly:true));
        var cash=_world.PersonalBalance(me);
        PetitionBlock? block=service==null ? PetitionBlock.Service :
            neighbours.Count<BranchPolicy.MinimumFounders ? PetitionBlock.Meetings :
            c.Commitments.Any(a=>a.Kind==CareerCommitmentKind.FoundBranch && a.On==day) ? PetitionBlock.Date :
            PersonalFreeHours(day)<BranchPetition.Hours || ItineraryAt(c,day)!=null ? PetitionBlock.Time :
            cash<BranchPetition.Cost ? PetitionBlock.Funds : null;
        return new(parentId,site.Id,day,me,service?.RecordId,neighbours.Count,expected,BranchPolicy.MinimumFounders,cash,block);
    }

    public CareerCommitment PetitionForBranch(BranchMeeting offer,BranchAutonomy terms)
    {
        if(offer==null || offer.Block!=null || offer.Service is not { } service ||
            LocalBranchMeeting(offer.Parent)!=offer || FoundingBlock(offer.Parent,offer.Site,offer.Applicant,terms,true)!=null)
            throw new InvalidOperationException("Recheck the local member, support and cost of calling a meeting.");
        var c=ActiveCareer();
        var founded=ResolveFounding(offer.Parent,offer.Site,offer.Applicant,terms);
        var branch=founded?_world.RegionalBranches[^1]:null;
        var result=branch?.FoundingHistoryId ?? _world.BranchFoundingAttempts[^1].HistoryId;
        var fee=PersonalPayment(offer.Applicant,-BranchPetition.Cost,BranchPetition.Fee);
        var filing=new BranchPetition(offer.Site,terms,service,fee,branch?.BranchOrganizationId);
        var proof=filing.Entry(c,offer.Parent,offer.Day,result.Value);
        var meeting=new CareerCommitment(CareerCommitmentKind.FoundBranch,offer.Day,BranchPetition.Hours,proof.Id,
            offer.Parent,Subject:result.Value){Petition=filing};
        _world.History.Add(proof);
        c.Commitments.Add(meeting);
        return meeting;
    }
}
