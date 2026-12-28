using Terrace.Core;

namespace Terrace.Simulation;

public sealed record HomeContact(DateOnly Visit, DateOnly AskBy, bool Spoke);

public enum StandForm { Members, Council, Leader, Branch, Independent, Registered, Overseas, Closed }

/// <summary>Public facts only. Do not copy private balances, individual beliefs or unpublished offers.</summary>
public sealed record StandIntroduction(StandForm Form, DateOnly? Founded, DateOnly? Charter,
    DateOnly? Independent, OrganizationId? Parent, StandPosition? Activity, string? Principle,
    int Home, int Away, int Completed, CommunityEventKind? Latest, DateOnly? LatestOn,
    AdmissionArticle? Entry);

public sealed partial class CampaignSimulator
{
    public StandIntroduction IntroduceStand(OrganizationId id)
    {
        var group = GetOrganization(id);
        var origin = FoundingDay.For(_world, id);
        var branch = _world.RegionalBranches.FirstOrDefault(b => b.BranchOrganizationId == id);
        var activity = _world.ActivityAtStand(id);
        var charter = _world.Compact(id) != null ? StandCompact.Charters[id].Since : (DateOnly?)null;
        var kind = _world.IsDissolved(id) ? StandForm.Closed
            : branch?.Split != null ? StandForm.Independent
            : activity?.Position == StandPosition.DiasporaBased ? StandForm.Overseas
            : branch != null ? StandForm.Branch
            : origin != null && _world.LocalCharterOf(id) == null ? StandForm.Registered
            : group.Governance switch
            {
                GovernanceKind.SingleLeader => StandForm.Leader,
                GovernanceKind.CollectiveCouncil => StandForm.Council,
                _ => StandForm.Members
            };
        bool Recent(DateOnly date) => _world.CurrentDate.DayNumber - date.DayNumber is >= 0 and < 365;
        var outings = _world.MatchdayPlans.Where(p => p.OrganizationId == id && p.Cancellation == null &&
            p.Outcome is { Attendees.Count: > 0 } visit && Recent(visit.ResolvedOn)).ToArray();
        var work = _world.CommunityEvents.Where(e => e.OrganizationId == id && Recent(e.EventDate) &&
            e.Outcome is { Result: CommunityEventResult.Completed, Participants.Count: > 0 }).ToArray();
        var last = work.MaxBy(e => e.EventDate);
        var principles = group.Principles.FirstOrDefault(t => !GovernancePolicy.PilotPolicies
            .Any(p => p.ForPrinciple == t || p.AgainstPrinciple == t));
        return new(kind, origin?.Founded, charter, branch?.Split?.On, branch?.ParentId,
            activity?.Position, principles, outings.Count(p => p.Venue == MatchdayVenue.Home),
            outings.Count(p => p.Venue == MatchdayVenue.Away), work.Length, last?.Kind, last?.EventDate,
            kind == StandForm.Closed ? null : AdmissionAt(id));
    }

    /// <summary>Only a shared admission is visible here. Neither a private trust score nor a promised vote.</summary>
    public IReadOnlyDictionary<CharacterId, HomeContact> HomeWitnesses(OrganizationId group)
    {
        var people = new Dictionary<CharacterId, HomeContact>();
        if (_world.Career is not { IsPersonalMode: true } career || _world.IsDissolved(group)) return people;
        var organization = GetOrganization(group);
        var bid = OpenCandidacy(group, career.CharacterId);
        if (!SameCareerClub(career, organization) || bid?.Recommendation != null ||
            (bid == null ? AdmissionAt(group) : bid.Article)?.Rule != PolicyPosition.Against ||
            (bid == null ? NominationUnavailableReason(group, career.CharacterId) != null : !bid.AppliedInPerson(career)))
            return people;
        // The council settles after advancing the calendar. No new request is possible on decision day.
        var lastRequest = bid == null ? DateOnly.MaxValue.DayNumber :
            bid.NominatedOn.DayNumber + CareerReviewDeadline - 1;
        var eligible = EligibleRecommenders(organization).ToHashSet();
        var days = _world.PassportStamps.Where(s => s.CharacterId == career.CharacterId &&
            s.PersonalTripId != null && s.Venue == MatchdayVenue.Home && s.Date >= career.StartedOn &&
            _world.CurrentDate.DayNumber - s.Date.DayNumber is >= 1 and <= HomeReference.Days)
            .Select(s => (s.FixtureId, s.Date)).ToHashSet();
        if (days.Count == 0) return people;
        foreach (var host in _world.PassportStamps)
            if (host.OrganizationId == group && host.PlanId != null && host.Venue == MatchdayVenue.Home &&
                days.Contains((host.FixtureId, host.Date)) && eligible.Contains(host.CharacterId) &&
                bid?.Refusals.Any(r => r.MemberId == host.CharacterId) != true &&
                (!people.TryGetValue(host.CharacterId, out var previous) || host.Date > previous.Visit))
            {
                var until = DateOnly.FromDayNumber(Math.Min(lastRequest, host.Date.DayNumber + HomeReference.Days));
                var met = career.Commitments.Exists(c => c.Kind == CareerCommitmentKind.MeetSupporter &&
                    c.OrganizationId == group && c.Counterpart == host.CharacterId && c.On > host.Date && c.Subject == null);
                if (until >= _world.CurrentDate) people[host.CharacterId] = new(host.Date, until, met);
            }
        return people;
    }
}
