using Terrace.Core;

namespace Terrace.Simulation;

public sealed record TrialClaim(CharacterId Member, EventId First, EventId Second, EventId? Returned);
public sealed record TrialDuty(SeasonId Season, TrialClaim[] Claims)
{
    public int Waiting => Claims.Count(c => c.Returned == null);

    // Keep evidence in the same private admission minute. This is the list
    // as it stood at the vote, independent of later transfers and retirement.
    internal Guid[] Proof(MatchdayPlan home) =>
        [home.FixtureId.Value, home.Outcome!.HistoryId.Value, Season.Value,
            .. Claims.SelectMany(c => new[] { c.Member.Value, c.First.Value, c.Second.Value, c.Returned!.Value.Value })];
}

public sealed partial class CampaignSimulator
{
    // The opening season has no prior travel register. Keep the introductory
    // trial, personal apprenticeships and the pyramid's separate hosting rule.
    public TrialDuty? HostingDuty(MembershipCandidacy bid)
    {
        if (!bid.IsOpen || bid.Article?.Rule == PolicyPosition.Against || bid.NominatedByNpc || _world.Career != null) return null;
        var group = GetOrganization(bid.OrganizationId);
        if (!ManagementSeason(group) || PilotPyramid.IsEnrolled(_world) || HandoverBid(bid)) return null;
        var prior = _world.Seasons.Where(s => s.CompetitionId == PilotLeagueCalendar.CompetitionId &&
                s.CompletedOn <= bid.NominatedOn && s.Participants.Contains(group.ClubId))
            .MaxBy(s => s.CompletedOn);
        if (prior?.CompletedOn is not { } end) return null;

        var paid = _world.MatchdayPlans.Where(p => p.OrganizationId == group.Id && p.Cost > 0 &&
            p.Venue == MatchdayVenue.Away && p.Cancellation == null && p.Outcome != null).ToArray();
        var trips = paid.Where(p => prior.FixtureIds.Contains(p.FixtureId))
            .Select(p => p.Outcome!.HistoryId.Value).ToHashSet();
        var shortages = _world.History.Where(h => h.Type == SeasonOffice.Short && h.Date <= end &&
            h.RelatedEntityIds.First() == group.Id.Value && trips.Contains(h.RelatedEntityIds.ElementAt(1))).ToList();
        if (shortages.Count < 2) return new(prior.Id, []);

        var members = MatchdayRoster(group).ToHashSet();
        var returns = paid.Where(p => p.Outcome!.ResolvedOn > end)
            .OrderBy(p => p.Outcome!.ResolvedOn).ThenBy(p => p.FixtureId.Value)
            .SelectMany(p => p.Outcome!.Attendees.Select(a => (Person:a, p.Outcome.HistoryId)))
            .ToLookup(m => m.Person, m => (EventId?)m.HistoryId);
        var claims = shortages.SelectMany(h => h.RelatedEntityIds.Skip(2).Select(a => (Person:new CharacterId(a), h.Id)))
            .Where(item => members.Contains(item.Person)).GroupBy(item => item.Person, item => item.Id)
            .Where(g => g.Count() >= 2).OrderBy(g => g.Key.Value)
            .Select(g => new TrialClaim(g.Key, g.First(), g.ElementAt(1), returns[g.Key].FirstOrDefault())).ToArray();
        return new(prior.Id, claims);
    }
}
