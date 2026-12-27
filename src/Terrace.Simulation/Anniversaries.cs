using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public IEnumerable<AnniversaryEntry> Anniversaries(OrganizationId id)
    {
        if(FoundingDay.For(_world,id) is not { } origin) yield break;
        var receipts=_world.History.Where(h=>AnniversaryOffer.Tagged(h) && h.RelatedEntityIds.ElementAt(1)==id.Value)
            .ToDictionary(h=>h.Id);
        if(receipts.Count==0) yield break;
        foreach(var item in _world.CommunityEvents.Where(s=>s.OrganizationId==id))
            if(receipts.TryGetValue(item.SchedulingHistoryId,out var bill) && origin.Next(item.ScheduledOn) is { } birthday)
                yield return new(item,new(bill.RelatedEntityIds.ElementAt(5)),birthday);
    }

    public IReadOnlyList<AnniversaryOffer> AnniversaryOptions(OrganizationId id)
    {
        var today=_world.CurrentDate;
        if(!IsPlayerControlled(id) || FoundingDay.For(_world,id) is not { } origin ||
            origin.Next(today) is not { } birthday || birthday.DayNumber-today.DayNumber is < -5 or > 30 ||
            !_world.Organizations.TryGetValue(id,out var group) || group.LeaderId is not { } organizer ||
            !IsEligibleLeader(group,organizer) || Anniversaries(id).Any(p=>p.Birthday==birthday)) return [];

        var offers=new List<AnniversaryOffer>();
        foreach(var kind in new[]{CommunityEventKind.Culture, CommunityEventKind.Charity})
        {
            for(int offset=0;offset<=7 && birthday.DayNumber+offset<=DateOnly.MaxValue.DayNumber;offset++)
            {
                var day=birthday.AddDays(offset);
                if(!origin.CanPlan(today,day)) continue;
                var preview=PreviewCommunityEvent(id,kind,CommunityEventScale.Local,day);
                if(preview.Funding[0].UnavailableReason!=null || preview.ExpectedParticipants<preview.Required) continue;
                var roster=CommunityVenueRoster(group,kind,day,CommunityEventScale.Local,today,out _).Roster;
                offers.Add(new(origin,today,day,organizer,kind,preview.Venue,preview.Cost,preview.Required,
                    preview.ExpectedParticipants,AnniversaryOffer.Roster(roster)));
                break;
            }
        }
        return offers;
    }

    public CommunityEvent BookAnniversary(AnniversaryOffer offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        var id=offer.Origin.Group;
        if(!AnniversaryOptions(id).Contains(offer))
            throw new InvalidOperationException("The anniversary date, volunteers or budget have changed.");
        return ReserveAnniversary(offer,null);
    }

    private CommunityEvent ReserveAnniversary(AnniversaryOffer offer,AnniversaryEdition? edition)
    {
        var id=offer.Origin.Group;
        var preview=PreviewCommunityEvent(id,offer.Kind,CommunityEventScale.Local,offer.Date);
        var links=offer.References();
        if(edition!=null) links=[..links,..edition.Links(links[^1])];
        var birthday=offer.Origin.Next(offer.AsOf)!.Value;
        return WriteCommunityEvent(GetOrganization(id),CommunityEventScale.Local,preview,preview.Funding[0],null,
            links,$"Year {birthday.Year-offer.Origin.Founded.Year} since foundation. Organized by {Name(offer.Organizer)}.");
    }
}
