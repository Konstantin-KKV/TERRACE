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
        // A recommendation can be made on the eve, then reviewed when that division opens.
        if (!InOpeningWindow(date) && !CountryOpening(date) && (date == DateOnly.MaxValue
            || !InOpeningWindow(date.AddDays(1)) && !CountryOpening(date.AddDays(1)))) return;

        if (_advancing!=null && _advancing.On(date).Count==0 &&
            (date==DateOnly.MaxValue || _advancing.On(date.AddDays(1)).Count==0)) return;
        var active = SupportedIntakeSeasons()
            .Where(entry => entry.Opening == date || entry.Opening.AddDays(-1) == date)
            .ToList();
        if (active.Count == 0) return;
        var eligibleClubs = active.SelectMany(entry => entry.Season.Participants).ToHashSet();
        var eveClubs = active.Where(entry => entry.Opening.AddDays(-1) == date)
            .SelectMany(entry => entry.Season.Participants).ToHashSet();

        var recruiters = _world.Organizations.Values
            .Where(organization => eligibleClubs.Contains(organization.ClubId)
                && (CanSimulateMembershipFor(organization) || PersonalGroupRetirement(organization)))
            .OrderBy(organization => organization.Id.Value)
            .Select(organization => organization.Id)
            .ToList();
        var postponed = new HashSet<CharacterId>();
        var replies = CompareInvitations(recruiters, eveClubs, date, postponed);
        foreach (var organizationId in recruiters)
        {
            var organization = GetOrganization(organizationId);
            var retirement = PersonalGroupRetirement(organization);
            if (OwnRecommendedBid(organization) is { } own)
            {
                if (retirement && (own.Recommendation?.RecommenderId != organization.LeaderId
                    || own.CharacterId == _world.Career?.CharacterId || !IntroducedByLeader(organization, own.CharacterId)
                    || EventSuccessors(organization, organization.LeaderId).Count > 0)) continue;
                if (own.NominatedOn < date && AdmissionUnavailableReason(organizationId, own.CharacterId, allowed: true) is null)
                    AdmitCandidate(organizationId, own.CharacterId, allowed: true);
                continue; // its own bid is completed before any further nomination
            }

            if (!eveClubs.Contains(organization.ClubId) || !CanInviteToday(organization,date,retirement)) continue;
            if (replies.TryGetValue(organizationId, out var reply))
            {
                if (reply.Pick is not { } selected)
                {
                    if (reply.Offers[0].Group == organizationId) FileReply(reply,date);
                    continue;
                }
                if (selected.Group != organizationId) continue;
                NominateCandidate(organizationId, selected.Candidate, nominatedByNpc:true);
                SeekRecommendation(organizationId, selected.Candidate, selected.Sponsor, allowed:true);
                FileReply(reply,date);
                continue;
            }
            if (ChooseAutonomousNomination(organization, retirement, postponed) is not { } choice) continue;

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

    private (CharacterId Candidate, CharacterId Recommender)? ChooseAutonomousNomination(Organization organization, bool retirement, HashSet<CharacterId> postponed)
    {
        var playerCharacter = _world.Career?.CharacterId;
        var recommenders = EligibleRecommenders(organization).Where(id => id != playerCharacter && !SponsorHasWork(id)
            && (!retirement || id == organization.LeaderId)).ToList();
        if (recommenders.Count == 0) return null;

        // A nomination needs an actual recommendation. Visit the edges once instead
        // of crossing the entire historical population with every current sponsor.
        var voters = recommenders.ToHashSet();
        var liveTies = new Dictionary<(CharacterId From, CharacterId To),Relationship>();
        var possible = new HashSet<CharacterId>();
        foreach (var edge in _world.Relationships)
            if (voters.Contains(edge.From) && liveTies.TryAdd((edge.From,edge.To),edge)
                && edge.IsKnown && edge.Trust >= GovernancePolicy.RecommendationTrust)
                possible.Add(edge.To);
        if (!retirement)
            foreach (var file in _world.SupporterBackgrounds)
                if (file.Ties.Any(t=>voters.Contains(t.From) && t.To==file.CharacterId &&
                    t.IsKnown && t.Trust>=GovernancePolicy.RecommendationTrust))
                    possible.Add(file.CharacterId);

        // Respect a deferral for the following recruitment window. A pair
        // of equal offers should not keep everyone else waiting every summer.
        if (!retirement) possible.ExceptWith(postponed);
        if (!retirement && possible.Count != 0)
            foreach (var paper in _world.History.Where(h => h.Type == ClubInvitations.Wait &&
                h.Date.Year >= _world.CurrentDate.Year - 1 && h.RestrictedTo?.Contains(organization.Id) == true))
                possible.Remove(new CharacterId(paper.RelatedEntityIds.First()));

        var options = new List<(CharacterId Candidate, CharacterId Recommender, bool Live, int Trust)>();
        foreach (var candidate in possible)
        {
            if (candidate == playerCharacter || !_world.Characters.TryGetValue(candidate,out var prospect) ||
                _world.Organizations.Values.Any(o=>o.Members.ContainsKey(candidate)) ||
                RecruitmentBlockedReason(organization, prospect) is not null) continue;
            var background = _world.SupporterBackgrounds.FirstOrDefault(item => item.CharacterId == prospect.Id);
            foreach (var recommenderId in recommenders)
            {
                if (recommenderId == prospect.Id) continue;
                // Even a weakened or forgotten live relationship replaces the initial background.
                if (liveTies.TryGetValue((recommenderId,prospect.Id),out var live))
                {
                    if (live.IsKnown && live.Trust >= GovernancePolicy.RecommendationTrust
                        && (!retirement || IntroducedByLeader(organization, prospect.Id)))
                        options.Add((prospect.Id, recommenderId, true, live.Trust));
                    continue;
                }
                if (!retirement && background?.Ties.FirstOrDefault(tie => tie.From == recommenderId && tie.To == prospect.Id) is { IsKnown: true } authored
                    && authored.Trust >= GovernancePolicy.RecommendationTrust)
                    options.Add((prospect.Id, recommenderId, false, authored.Trust));
            }
        }

        if (options.Count == 0) return null;
        var direction = retirement || options.Count == 1 ? 0 : StandDirection(organization.Id);
        var best = options
            .OrderByDescending(option => option.Live)
            .ThenByDescending(option => NominationPriority(direction, option.Candidate, option.Trust))
            .ThenByDescending(option => option.Trust)
            .ThenBy(option => option.Candidate.Value)
            .ThenBy(option => option.Recommender.Value)
            .First();
        return (best.Candidate, best.Recommender);
    }
}
