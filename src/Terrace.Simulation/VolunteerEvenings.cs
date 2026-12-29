using Terrace.Core;

namespace Terrace.Simulation;

public sealed record VolunteerOffer(OrganizationId Group, CharacterId Member, CharacterId Sponsor,
    CandidacyId Admission, EventId Minute, DateOnly Date, decimal Cost, decimal Cash);

public sealed partial class CampaignSimulator
{
    // Being admitted, or helping to pay for a room, never signs the attendance roll.
    // The magazine's original signatures and any restricted decision stay in force.
    private bool CanAskVolunteer(Organization g, MembershipCandidacy bid)
    {
        if (_world.Compact(g.Id) is not { Restricted:false, Source:not null } ruling || !ruling.Permits()
            || bid.OrganizationId != g.Id || !bid.NominatedByNpc || bid.AdmittedBy != AdmissionRoute.Recommendation
            || bid.ResolvedOn is not { } joined || joined <= ruling.On || joined >= _world.CurrentDate
            || bid.Recommendation?.RecommenderId is not { } sponsor || g.LeaderId != sponsor
            || GetCharacter(sponsor).Age(_world.CurrentDate) < RetirementCrisisAge || sponsor == _world.Career?.CharacterId
            || bid.CharacterId == _world.Career?.CharacterId || _world.IsDissolved(g.Id)
            || OpenDispute(g.Id) != null || LeadershipQuestionPending(g.Id)) return false;
        var member = bid.CharacterId;
        if (g.Members.GetValueOrDefault(member) != MembershipStatus.RegularMember
            || _world.TakesGroupPlace(g.Id, member) || !_world.TakesGroupPlace(g.Id, sponsor)
            || GetCharacter(member).Age(_world.CurrentDate) < 18 || !IntroducedBySponsor(g, sponsor, member)) return false;
        bool Willing(CharacterId a, CharacterId b) => _world.Relationships.Any(t => t.From == a && t.To == b &&
            t.IsKnown && t.Trust >= GovernancePolicy.RecommendationTrust);
        return Willing(member, sponsor) && Willing(sponsor, member);
    }

    private bool AvailableForEvening(OrganizationId group, CharacterId person, DateOnly day) =>
        !_world.OutOfStandDuty(group, person, day) && FreeToTakeOffice(person, day);

    public VolunteerOffer? PreviewVolunteerEvening(OrganizationId owner)
    {
        if (_world.Compact(owner) is not { Restricted:false, Source:not null } minute || !minute.Permits()
            || _world.IsDissolved(owner) || _world.CommunityEvents.Any(m => m.OrganizationId == owner && m.Outcome == null))
            return null;
        var group = GetOrganization(owner);
        if (group.LeadershipConfidence < 40) return null;
        var bid = _world.MembershipCandidacies.FirstOrDefault(b => b.OrganizationId == owner
            && !_world.VolunteerEvenings.Any(e => e.Admission == b.Id) && CanAskVolunteer(group, b));
        if (bid == null) return null;
        var sponsor = bid.Recommendation!.RecommenderId;
        var terms = CommunityEventCatalog.Find(CommunityEventKind.Culture);
        for (int lead = terms.LeadDays; lead <= CommunityEventCatalog.MaximumPlanningDays &&
                 _world.CurrentDate.DayNumber <= DateOnly.MaxValue.DayNumber - lead; lead++)
        {
            var when = _world.CurrentDate.AddDays(lead);
            if (CommunityCalendarReason(group, terms.Kind, when, terms.LeadDays) != null ||
                !AvailableForEvening(owner, sponsor, when) || !AvailableForEvening(owner, bid.CharacterId, when)) continue;
            var (people, _) = CommunityVenueRoster(group, terms.Kind, when, CommunityEventScale.Local,
                _world.CurrentDate, out _);
            if (!people.Contains(sponsor) || !people.Contains(bid.CharacterId)) continue;
            var cost = CommunityTerms(terms, CommunityEventScale.Local, owner, when).Cost;
            if (group.Cash - cost < 60) continue;
            return new(owner, bid.CharacterId, sponsor, bid.Id, minute.Evidence().Id, when, cost, group.Cash);
        }
        return null;
    }

    public VolunteerEvening InviteVolunteer(VolunteerOffer offer)
    {
        if (offer is null || !IsPlayerControlled(offer.Group) || PreviewVolunteerEvening(offer.Group) != offer)
            throw new InvalidOperationException("Recheck the volunteer, room and ordinary cash.");
        return BookVolunteerEvening(offer);
    }

    private VolunteerEvening BookVolunteerEvening(VolunteerOffer offer)
    {
        var group = GetOrganization(offer.Group);
        var funds = new CommunityFundingOption(null, "Ordinary cash", null);
        var draft = CommunityPreviewFor(group, CommunityEventCatalog.Find(CommunityEventKind.Culture),
            CommunityEventScale.Local, offer.Date, [funds]);
        var paid = WriteCommunityEvent(group, CommunityEventScale.Local, draft, funds, null);
        var paper = new VolunteerEvening(offer.Group, offer.Member, offer.Sponsor, offer.Admission,
            offer.Minute, paid.Id, default, null);
        var entry = RecordInternal(GetOrganization(offer.Group), VolunteerEvening.Invited,
            $"{Name(offer.Member)} will meet {Name(offer.Sponsor)} to discuss joining the stand.",
            null, paper.References(paid));
        paper = paper with { Invitation = entry.Id };
        _world.VolunteerEvenings.Add(paper);
        return paper;
    }

    private void AnswerVolunteer(CommunityEvent meeting)
    {
        var index = _world.VolunteerEvenings.FindIndex(e => e.Meeting == meeting.Id && e.Reply == null);
        if (index < 0) return;
        var paper = _world.VolunteerEvenings[index];
        var group = GetOrganization(paper.Group);
        var pair = meeting.Outcome!.Participants;
        var yes = meeting.Outcome.Result == CommunityEventResult.Completed &&
            pair.Contains(paper.Member) && pair.Contains(paper.Sponsor) &&
            AvailableForEvening(paper.Group, paper.Member, meeting.EventDate) &&
            AvailableForEvening(paper.Group, paper.Sponsor, meeting.EventDate) &&
            _world.MembershipCandidacies.Any(b => b.Id == paper.Admission && CanAskVolunteer(group, b));
        var entry = RecordInternal(group, yes ? VolunteerEvening.Signed : VolunteerEvening.Absent,
            yes ? $"{Name(paper.Member)} volunteered for group matches." :
                  $"The meeting ended without adding {Name(paper.Member)} to the stand.", null, paper.Decision(meeting));
        _world.VolunteerEvenings[index] = paper with { Reply = new(meeting.EventDate, yes, entry.Id) };
    }
}
