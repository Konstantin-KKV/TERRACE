using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    /// <summary>No organization recruits on its own before generated seasons opening in this year.</summary>
    public const int FirstAutonomousRecruitmentYear = 2027;

    /// <summary>
    /// NPC groups can nominate one qualified prospect on the eve of a generated season. On a later opening date or eve they
    /// evaluate their oldest pending recommendation using the ordinary admission rules. The saved nomination origin preserves
    /// which bids the NPC may act on after switching groups or reloading.
    /// </summary>
    private void AdvanceNpcRecruitment(DateOnly date)
    {
        if (!_autonomousRecruitment || date.Year < FirstAutonomousRecruitmentYear) return;
        // Eves and openings of generated seasons fall in the July window (the day before the window day up to the latest shift).
        if (date.Month != PilotLeagueCalendar.WindowMonth
            || date.Day < PilotLeagueCalendar.WindowDay - 1
            || date.Day > PilotLeagueCalendar.WindowDay + PilotLeagueCalendar.MaxShiftDays)
            return;

        var active = SupportedIntakeSeasons()
            .Where(entry => entry.Opening == date || entry.Opening.AddDays(-1) == date)
            .ToList();
        if (active.Count == 0) return;
        var eligibleClubs = active.SelectMany(entry => entry.Season.Participants).ToHashSet();
        var eveClubs = active.Where(entry => entry.Opening.AddDays(-1) == date)
            .SelectMany(entry => entry.Season.Participants).ToHashSet();

        var recruiters = _world.Organizations.Values
            .Where(organization => eligibleClubs.Contains(organization.ClubId) && CanSimulateMembershipFor(organization))
            .OrderBy(organization => organization.Id.Value)
            .Select(organization => organization.Id)
            .ToList();
        foreach (var organizationId in recruiters)
        {
            var organization = GetOrganization(organizationId);
            if (OwnRecommendedBid(organization) is { } own)
            {
                if (own.NominatedOn < date && AdmissionUnavailableReason(organizationId, own.CharacterId, allowed: true) is null)
                    AdmitCandidate(organizationId, own.CharacterId, allowed: true);
                continue; // its own bid is completed before any further nomination
            }

            if (!eveClubs.Contains(organization.ClubId)) continue;
            // One bid per organization per season eve, whoever placed it; also what makes a repeated call or reload harmless.
            if (_world.MembershipCandidacies.Any(item => item.OrganizationId == organizationId && item.NominatedOn == date)) continue;
            if (ChooseAutonomousNomination(organization) is not { } choice) continue;

            NominateCandidate(organizationId, choice.Candidate, nominatedByNpc: true);
            SeekRecommendation(organizationId, choice.Candidate, choice.Recommender, allowed: true);
        }
    }

    private bool CanSimulateMembershipFor(Organization organization)
    {
        if (organization.Id == _world.SelectedOrganizationId || _world.IsDissolved(organization.Id) || IsPlayerControlled(organization.Id)) return false;
        if (_world.Career is { } career && organization.Members.TryGetValue(career.CharacterId, out var status) && WorldState.IsCurrentMember(status))
            return false;
        return !_world.RegionalBranches.Any(branch => branch.IsAffiliated && branch.BranchOrganizationId == organization.Id
            && branch.ParentId == _world.SelectedOrganizationId);
    }

    private MembershipCandidacy? OwnRecommendedBid(Organization organization) =>
        _world.MembershipCandidacies
            .Where(item => item.IsOpen && item.OrganizationId == organization.Id
                && item.NominatedByNpc && item.Recommendation is not null
                && item.Waiver is null && item.Refusals.Count == 0
                && organization.Members.TryGetValue(item.CharacterId, out var status) && status == MembershipStatus.Candidate)
            .OrderBy(item => item.NominatedOn).ThenBy(item => item.Id.Value)
            .FirstOrDefault();

    private (CharacterId Candidate, CharacterId Recommender)? ChooseAutonomousNomination(Organization organization)
    {
        var playerCharacter = _world.Career?.CharacterId;
        var recommenders = EligibleRecommenders(organization).Where(id => id != playerCharacter).ToList();
        if (recommenders.Count == 0) return null;

        var options = new List<(CharacterId Candidate, CharacterId Recommender, bool Live, int Trust)>();
        foreach (var prospect in RecruitmentProspects(organization.Id))
        {
            if (prospect.Id == playerCharacter || RecruitmentBlockedReason(organization, prospect) is not null) continue;
            var background = _world.SupporterBackgrounds.FirstOrDefault(item => item.CharacterId == prospect.Id);
            foreach (var recommenderId in recommenders)
            {
                if (recommenderId == prospect.Id) continue;
                // The live tie is the one the recommendation will be judged on; an authored tie only enters the graph when absent.
                if (_world.Relationships.FirstOrDefault(edge => edge.From == recommenderId && edge.To == prospect.Id) is { } live)
                {
                    if (live.IsKnown && live.Trust >= GovernancePolicy.RecommendationTrust)
                        options.Add((prospect.Id, recommenderId, true, live.Trust));
                    continue;
                }

                if (background?.Ties.FirstOrDefault(tie => tie.From == recommenderId && tie.To == prospect.Id) is { IsKnown: true } authored
                    && authored.Trust >= GovernancePolicy.RecommendationTrust)
                    options.Add((prospect.Id, recommenderId, false, authored.Trust));
            }
        }

        if (options.Count == 0) return null;
        var best = options
            .OrderByDescending(option => option.Live)
            .ThenByDescending(option => option.Trust)
            .ThenBy(option => option.Candidate.Value)
            .ThenBy(option => option.Recommender.Value)
            .First();
        return (best.Candidate, best.Recommender);
    }
}
