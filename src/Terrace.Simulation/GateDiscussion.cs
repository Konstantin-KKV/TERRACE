using Terrace.Core;

namespace Terrace.Simulation;

public sealed record GateAudience(OrganizationId Owner, EventId Ruling, DateOnly Issued, DateOnly Effective,
    int Witnesses, int Readers, int Contacts, int Unreached, int LaterIntake,
    HistoricalEvent? Receipt, CommunityEvent? Meeting, EveningDraft? Offer);

public sealed partial class CampaignSimulator
{
    private HashSet<CharacterId> ArrivalsSince(ClubId club,DateOnly after,DateOnly before) =>
        EvidenceOf(SupporterIntake.HistoryType).Where(h=>h.Date>after && h.Date<before &&
            h.RelatedEntityIds.Contains(club.Value)).SelectMany(h=>TryReadArrival(h,out var who)
                ? new[]{who} : Array.Empty<CharacterId>()).ToHashSet();

    private HistoricalEvent? ReadingNotice(OrganizationId group,EventId ruling) =>
        _world.History.FindLast(h=>h.Type==GateDiscussion.Type &&
            h.RelatedEntityIds.First()==group.Value && h.RelatedEntityIds.ElementAt(1)==ruling.Value);

    // A public article can be read by anyone. This estimates actual contact
    // inside the selected group without naming voters or disclosing beliefs.
    public GateAudience? GateReaders(OrganizationId owner)
    {
        if(!IsPlayerControlled(owner) || DomesticInstitutionOf(owner)?.AccessReviews?.LastOrDefault()?.Decision is not {} ruling ||
            !GateDiscussion.Opening(ruling) || _world.CurrentDate<ruling.AdoptedOn ||
            _world.CurrentDate.DayNumber-ruling.EffectiveOn.DayNumber>42) return null;
        var group=GetOrganization(owner);
        if(ReopeningWindow(group,ruling.EffectiveOn) is not {} period) return null;
        var now=_world.CurrentDate;
        var people=MatchdayRoster(group).Where(p=>_world.TakesGroupPlace(owner,p)).ToHashSet();
        var newcomers=ArrivalsSince(group.ClubId,period.Protests.Values.Max(),now);
        newcomers.IntersectWith(people);
        var receipt=ReadingNotice(owner,ruling.Record);
        var meeting=receipt==null ? null : _world.CommunityEvents.Single(e=>e.Id.Value==receipt.RelatedEntityIds.ElementAt(2));
        var direct=period.Votes.SelectMany(v=>v.Result!.Participation).ToHashSet();
        direct.UnionWith(_world.MatchdayPlans.Where(p=>p.OrganizationId==owner && period.Protests.ContainsKey(p.FixtureId) &&
            p.Outcome!=null).SelectMany(p=>p.Outcome!.Attendees));
        if(meeting?.Outcome is {Result:CommunityEventResult.Completed} room) direct.UnionWith(room.Participants);
        direct.IntersectWith(people);
        var press=people.Where(p=>!direct.Contains(p) && (group.LeaderId==p ||
            _world.FanzineIssues.Any(i=>i.EditorId==p && i.OrganizationId==owner))).ToHashSet();
        var informed=direct.Concat(press).ToHashSet();
        var contacts=_world.Relationships.Where(r=>r.IsKnown && r.Trust>0 && people.Contains(r.From) &&
            !informed.Contains(r.From) && informed.Contains(r.To)).Select(r=>r.From).Distinct().Count();
        EveningDraft? offer=null;
        if(receipt==null && now<ruling.EffectiveOn && newcomers.Count>0 && NextStoryEvening(owner) is {} draft &&
            draft.Preview.Date<ruling.EffectiveOn)
        {
            var invited=CommunityVenueRoster(group,CommunityEventKind.Culture,draft.Preview.Date,
                draft.Scale,now,out _).Roster;
            // Somebody on each side must be willing to convene the meeting.
            // Later changes to trust must not rewrite actual attendance.
            var hosts=invited.Where(newcomers.Contains).ToArray();
            if(hosts.Length>0 && invited.Any(p=>p!=_world.Career?.CharacterId &&
                ReturnStatus(group,p,period,ruling.EffectiveOn,invited) is {Waiting:true,CanMeet:true} &&
                hosts.Any(host=>host!=p && !_world.Relationships.Any(t=>t.Trust<0 &&
                    (t.From==host && t.To==p || t.From==p && t.To==host)))))
                offer=draft;
        }
        return new(owner,ruling.Record,ruling.AdoptedOn,ruling.EffectiveOn,direct.Count,press.Count,contacts,
            people.Count-informed.Count-contacts,newcomers.Count,receipt,meeting,offer);
    }

    public CommunityEvent ReadGateRuling(GateAudience quote)
    {
        var current=GateReaders(quote.Owner);
        if(current?.Offer is not {} draft || quote.Offer is not {} previous || current.Ruling!=quote.Ruling ||
           draft.Preview.Date!=previous.Preview.Date || draft.Preview.Cost!=previous.Preview.Cost ||
           draft.Funding.FundId!=previous.Funding.FundId || draft.Scale!=previous.Scale)
            throw new InvalidOperationException("The joint reading is no longer available.");
        var ruling=DomesticInstitutionOf(quote.Owner)!.AccessReviews!.Last().Decision!;
        var booking=ScheduleCommunityEvent(quote.Owner,CommunityEventKind.Culture,draft.Scale,draft.Preview.Date,draft.Funding.FundId);
        AddRestrictedHistory(GateDiscussion.Type,GateDiscussion.Caption,[quote.Owner],GateDiscussion.Sources(booking,ruling));
        return booking;
    }
}
