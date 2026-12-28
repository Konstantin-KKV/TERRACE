using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private bool CanEditMillhaven(OrganizationId group)
    {
        if (_world.ReadingDesk!=null || _world.ArchiveRequest?.Branch!=group || !IsPlayerControlled(group) ||
            _world.Characters.ContainsKey(MillhavenDesk.Artist) || _world.Characters.ContainsKey(MillhavenDesk.Steward) ||
            !_world.RegionalBranches.Any(b=>b.BranchOrganizationId==group && b.IsAffiliated) ||
            MillhavenDesk.Teaching(_world,group)==null) return false;
        return MillhavenDesk.Editors(MatchdayRoster(GetOrganization(group)));
    }

    public MillhavenDesk? MillhavenCopy(OrganizationId group,MillhavenColumn column)
    {
        if (!CanEditMillhaven(group)) return null;
        return _world.CommunityEvents.Where(e=>e.OrganizationId==group && e.Outcome!=null &&
                _world.CurrentDate.DayNumber-e.EventDate.DayNumber<=21)
            .OrderByDescending(e=>e.EventDate).ThenBy(e=>e.Id.Value)
            .Select(e=>MillhavenDesk.From(_world,group,e,column,_world.CurrentDate))
            .FirstOrDefault(d=>d!=null);
    }

    public CommunityEventPreview? EditorsNight(OrganizationId group)
    {
        if (!CanEditMillhaven(group)) return null;
        var studio=GetOrganization(group);
        var today=_world.CurrentDate;
        if (_world.CommunityEvents.Any(e=>e.OrganizationId==group && e.Kind==CommunityEventKind.Culture && e.Outcome==null))
            return null;
        for (int i=2;i<=CommunityEventCatalog.MaximumPlanningDays && today.DayNumber<=DateOnly.MaxValue.DayNumber-i;i++)
        {
            var day=today.AddDays(i);
            if (MillhavenDesk.Correspondent(MillhavenColumn.Illustrations).Age(day)>30) break;
            if (CommunityCalendarReason(studio,CommunityEventKind.Culture,day,2)!=null) continue;
            var (people,_)=CommunityVenueRoster(studio,CommunityEventKind.Culture,day,CommunityEventScale.Local,today,out _);
            if (MillhavenDesk.Editors(people))
                return PreviewCommunityEvent(group,CommunityEventKind.Culture,CommunityEventScale.Local,day);
        }
        return null;
    }

    public MillhavenDesk PrintMillhaven(MillhavenDesk offer)
    {
        if (offer==null || MillhavenCopy(offer.Branch,offer.Column)!=offer ||
            GetOrganization(offer.Branch) is not {} branch || branch.Cash<MillhavenDesk.Cost)
            throw new InvalidOperationException("Recheck the programme, editors and printing budget.");
        var person=MillhavenDesk.Correspondent(offer.Column);
        var evening=_world.CommunityEvents.Single(e=>e.Id==offer.Evening);
        if (branch.ClubId!=person.ClubAffinity || _world.Organizations.Values.Any(g=>g.Members.ContainsKey(person.Id)))
            throw new InvalidOperationException("The correspondent already has an application.");
        _world.Characters.Add(person.Id,person);
        _world.CharacterBeliefs.Add(MillhavenDesk.Position(person.Id));
        NominateCandidate(branch.Id,person.Id);
        var signed=offer with { Payment=_world.NextDeterministicGuid(),
            Nomination=OpenCandidacy(branch.Id,person.Id)!.NominationHistoryId };
        _world.Transactions.Add(signed.Charge());
        _world.Organizations[branch.Id]=GetOrganization(branch.Id) with {Cash=branch.Cash-MillhavenDesk.Cost};
        _world.History.Add(signed.Paper(evening));
        _world.History.Add(signed.Application());
        return _world.ReadingDesk=signed;
    }
}
