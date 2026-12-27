using Terrace.Core;

namespace Terrace.Simulation;

public sealed record InterviewOffer(StandInterview Entry,PersonalMemory Memory,EventId? LastContact);
public sealed record InterviewPage(StandInterview Entry,PersonalMemory Memory,EventId Paper);

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<InterviewPage> StandAccounts(OrganizationId owner,EventId fact)
    {
        if(!IsPlayerControlled(owner)) return [];
        var pages=new List<InterviewPage>();
        foreach(var paper in _world.History.Where(h=>h.Type==StandInterview.FiledKind &&
            h.RestrictedTo?.Contains(owner)==true && h.RelatedEntityIds.ElementAt(1)==fact.Value))
        {
            if(StandInterview.Decode(paper) is { } entry)
                pages.Add(new(entry,_world.Memories.First(m=>m.Id==entry.Memory),paper.Id));
        }
        return pages;
    }

    /// <summary>The interview is offered by the witness. Known, firsthand
    /// memories only. An inactive former volunteer needs recorded retirement.
    /// No use of private career notes, unnamed ballots or another group's file.</summary>
    public IReadOnlyList<InterviewOffer> StandInterviewOffers(OrganizationId owner,EventId fact)
    {
        var today=_world.CurrentDate;
        if(!IsPlayerControlled(owner) || GetOrganization(owner) is not { LeaderId:{ } editor } group ||
            group.Cash<StandInterview.Cost || !IsEligibleLeader(group,editor) ||
            _world.MatchdayPlans.FirstOrDefault(p=>p.OrganizationId==owner && p.Outcome?.HistoryId==fact)
                is not { Outcome:{ } outcome } plan || today.DayNumber-outcome.ResolvedOn.DayNumber<StandInterview.Gap ||
            _world.History.FirstOrDefault(e=>e.Id==fact) is not { Type:"MatchdayOutcome" } result ||
            !IsHistoryVisibleTo(result,owner)) return [];

        var sheets=StandAccounts(owner,fact);
        var prior=sheets.LastOrDefault();
        if(prior?.Entry.Filed==today) return [];
        var contacted=_world.History.Where(h=>h.Type==StandInterview.FiledKind && h.RestrictedTo?.Contains(owner)==true)
            .GroupBy(e=>e.RelatedEntityIds.ElementAt(3)).ToDictionary(g=>g.Key,g=>g.Last());
        var offers=new List<InterviewOffer>();
        foreach(var memory in _world.Memories.Where(m=>m.HistoricalEventId==fact && m.Date==result.Date && m.IsKnown))
        {
            var speaker=memory.CharacterId;
            if(!outcome.Attendees.Contains(speaker) && !outcome.LeftBehind.Contains(speaker) ||
                sheets.Any(s=>s.Entry.Speaker==speaker) ||
                !_world.Characters.TryGetValue(speaker,out var person) ||
                person.Provenance is not (DataProvenance.Fictional or DataProvenance.Simulated) ||
                !group.Members.TryGetValue(speaker,out var status)) continue;
            var last=contacted.GetValueOrDefault(speaker.Value);
            if(last!=null && today.DayNumber-last.Date.DayNumber<StandInterview.Gap) continue;
            var retired=_world.History.LastOrDefault(h=>h.Type==SeasonOffice.Retired && h.RestrictedTo?.Contains(owner)==true &&
                h.RelatedEntityIds.ElementAt(1)==speaker.Value);
            if(status is MembershipStatus.InactiveMember ? retired==null :
                status is not (MembershipStatus.RegularMember or MembershipStatus.ActiveMember or
                    MembershipStatus.Organizer or MembershipStatus.Veteran)) continue;
            if(_world.Relationships.Any(r=>r.From==speaker && r.To==editor && r.Trust<0)) continue;
            foreach(var focus in Enum.GetValues<ReadingFocus>().Where(r=>StandInterview.Possible(r,plan)))
                offers.Add(new(new(owner,fact,memory.Id,speaker,editor,today,focus,retired?.Id,prior?.Paper),memory,last?.Id));
        }
        return offers;
    }

    public HistoricalEvent FileStandInterview(InterviewOffer offer,bool privateUse)
    {
        ArgumentNullException.ThrowIfNull(offer);
        var entry=offer.Entry;
        if(!privateUse || !StandInterviewOffers(entry.Group,entry.Fact).Contains(offer))
            throw new InvalidOperationException("Review this offer for private group use.");
        var paper=entry.Paper(offer.Memory);
        var group=GetOrganization(entry.Group);
        _world.Organizations[group.Id]=group with { Cash=group.Cash-StandInterview.Cost };
        _world.Transactions.Add(entry.Charge(offer.Memory));
        _world.History.Add(paper);
        return paper;
    }
}
