using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    // Do not enlist or retire the owner of a personal career. NPC councils have their
    // own sponsorship, exclusions and vacancy review. Run once on the final paid round.
    private bool ManagementSeason(Organization g) => _contextualEvents && _autonomousSeasonReview
        && _world.Career == null && IsPlayerControlled(g.Id);

    private bool HasIntake(Organization g) => g.Members.Count >= 4 &&
        _world.MembershipCandidacies.Any(b => b.OrganizationId == g.Id && b.Status == CandidacyStatus.Admitted);

    public HistoricalEvent? LatestService(OrganizationId group, CharacterId person) =>
        _advancing != null ? _advancing.LatestService(group, person) :
        _world.History.FindLast(h => SeasonOffice.IsReview(h.Type) && h.RelatedEntityIds.First() == group.Value
            && h.RelatedEntityIds.ElementAt(1) == person.Value);

    public readonly record struct TravelReview(int Visits, int Missed, int UnservedSeasons, EventId? LastShort)
    {
        public bool Recurring => Missed > Visits && UnservedSeasons >= RepeatedShortageSeasons;
    }

    /// <summary>Compare paid receipts for this member and competition. An empty
    /// vehicle place, an unbooked fixture or a ticket refusal has no staffing claim.</summary>
    public IReadOnlyDictionary<CharacterId, TravelReview> TravelReviews(OrganizationId owner, SeasonId selected)
    {
        var current = _world.Seasons.First(s => s.Id == selected);
        var result = new Dictionary<CharacterId, TravelReview>();
        if (current.CompletedOn is not { } date || !IsPlayerControlled(owner)) return result;
        var club = GetOrganization(owner).ClubId;
        var seasons = _world.Seasons.Where(s => s.CompetitionId == current.CompetitionId && s.CompletedOn <= date
                && s.CompletedOn?.Year > date.Year - SeatReviewYears && s.Participants.Contains(club))
            .OrderByDescending(s => s.CompletedOn).Take(SeatReviewYears).ToArray();
        var trips = _world.MatchdayPlans.Where(p => p.OrganizationId == owner && p.Cost > 0
                && p.Venue == MatchdayVenue.Away && p.Cancellation == null && p.Outcome != null)
            .ToLookup(p => p.FixtureId);
        var shortfalls = _world.History.Where(h => h.Type == SeasonOffice.Short && h.RelatedEntityIds.First() == owner.Value
                && h.Date <= date && h.Date.Year > date.Year - SeatReviewYears)
            .ToDictionary(h => h.RelatedEntityIds.ElementAt(1));
        // A resolved case is a fresh start. An old short list cannot reopen
        // the same complaint every time a later departure is short of hands.
        var resolved = _world.History.Where(h => h.Type is SeasonOffice.Repaired or SeasonOffice.Returned
                && h.RelatedEntityIds.First() == owner.Value && h.Date < date && h.Date.Year > date.Year - SeatReviewYears)
            .GroupBy(h => h.RelatedEntityIds.ElementAt(1)).ToDictionary(g => g.Key, g => g.Max(h => h.Date));
        foreach (var season in seasons)
        {
            var paid = season.FixtureIds.SelectMany(id => trips[id]).Select(p => p.Outcome!)
                .OrderBy(t => t.ResolvedOn).ToArray();
            var attended = paid.SelectMany(t => t.Attendees).ToLookup(id => id);
            var claims = paid.Where(t => shortfalls.ContainsKey(t.HistoryId.Value))
                .SelectMany(t => shortfalls[t.HistoryId.Value].RelatedEntityIds.Skip(2)
                    .Select(person => (Id: new CharacterId(person), Proof: shortfalls[t.HistoryId.Value].Id)))
                .ToLookup(item => item.Id);
            // Only a current paid shortage can start an issue. Older seasons
            // contribute at most one observation each to the same person's file.
            foreach (var person in claims.Select(g => g.Key))
            {
                if (season.Id != selected && (!result.ContainsKey(person)
                    || season.CompletedOn <= resolved.GetValueOrDefault(person.Value))) continue;
                var missed = claims[person].Count();
                var served = attended[person].Count();
                var row = season.Id == selected
                    ? new TravelReview(served, missed, 0, claims[person].Last().Proof) : result[person];
                result[person] = missed > served ? row with { UnservedSeasons = row.UnservedSeasons + 1 } : row;
            }
        }
        return result;
    }

    // One ordinary regular can rotate one repeat journey. A return needs
    // enough distinct turns to avoid a fresh deficit. Do not borrow places
    // from the working crew, protected applicants or anyone already missing out.
    private static int SharedTurns(Organization group, MatchdayPlan[] away,
        IReadOnlyDictionary<CharacterId, TravelReview> missed, HashSet<CharacterId> protectedMembers)
    {
        if (away.Length < 3 || missed.Values.Any(r => r.Missed > r.Visits)
            || away.Sum(p => p.Outcome!.LeftBehind.Count) != missed.Values.Sum(r => r.Missed)) return 0;
        var regulars = group.Members.Count(m => m.Value == MembershipStatus.RegularMember
            && m.Key != group.LeaderId && !protectedMembers.Contains(m.Key)
            && away.All(p => p.Outcome!.Attendees.Contains(m.Key)));
        return regulars / ((away.Length + 1) / 2);
    }

    private void ReviewVolunteers(Organization group, LeagueSeason season)
    {
        if (!ManagementSeason(group) || !HasIntake(group) || LeadershipQuestionPending(group.Id)
            || OpenDispute(group.Id) != null || _world.MatchdayPlans.Any(p => p.OrganizationId == group.Id
                && p.Outcome == null && p.Cancellation == null)
            || _world.Choreographies.Any(c => c.Involves(group.Id) && c.Outcome == null && c.Cancellation == null)) return;
        var day = _world.CurrentDate;
        var year = season.FixtureIds.ToHashSet();
        var plans = _world.MatchdayPlans.Where(p => p.OrganizationId == group.Id && p.Cost > 0
            && p.Outcome != null && year.Contains(p.FixtureId)).ToArray();
        if (plans.Length == 0) return;
        var work = plans.SelectMany(p => p.Outcome!.Attendees).ToLookup(id => id);
        var away = plans.Where(p => p.Venue == MatchdayVenue.Away).ToArray();
        var missed = TravelReviews(group.Id, season.Id);
        var roster = MatchdayRoster(group).ToHashSet();
        var known = _world.History.Where(h => SeasonOffice.IsReview(h.Type) && h.RelatedEntityIds.First() == group.Id.Value)
            .ToLookup(h => new CharacterId(h.RelatedEntityIds.ElementAt(1)));
        var collective = plans.Count(p => p.Outcome!.Attendance >= 2);
        var chair = group.LeaderId;
        var protectedMembers = _world.MembershipCandidacies.Where(b => b.OrganizationId == group.Id && b.IsOpen
            && b.Recommendation != null).Select(b => b.Recommendation!.RecommenderId).ToHashSet();
        var fullyCovered = away.Length >= 2 && away.All(p => p.Outcome!.LeftBehind.Count == 0);
        var shared = SharedTurns(group, away, missed, protectedMembers);
        var observed = new HashSet<CharacterId>();
        void Minute(string type, CharacterId who, string cause, EventId proof)
        {
            var record = AddRestrictedHistory(type, $"{Name(who)} {cause}", [group.Id],
                group.Id.Value, who.Value, season.Id.Value, proof.Value);
            AddMemories([who], record, record.Description, 3, true);
            observed.Add(who);
        }
        foreach (var (member, status) in group.Members.OrderBy(m => m.Key.Value).ToArray())
        {
            if (protectedMembers.Contains(member) || member == chair) continue;
            var person = GetCharacter(member);
            var prior = known[member].LastOrDefault();
            var attended = work[member].Count();
            var years = person.Age(day);
            // A missed assignment alone does not eject a supporter. Separate a
            // season without any trip from the following year's voluntary pause.
            if (status == MembershipStatus.InactiveMember && prior?.Type == SeasonOffice.Leave)
            {
                if (prior.Date.Year >= day.Year) continue;
                var ally = roster.Any(id => TieOf(member,id) is { Known:true, Trust:>=20 });
                // Two tiny sold-out charters can leave the entire waiting list
                // behind without a single paid shortage. Both receipts matter.
                if (collective >= 2 && (ally || fullyCovered || shared > 0))
                {
                    if (!ally && !fullyCovered) shared--;
                    ChangeMembershipStatus(group.Id, member, MembershipStatus.RegularMember);
                    roster.Add(member);
                    Minute(SeasonOffice.Returned, member, "returned after a season away when the group had help again.", prior.Id);
                }
                else if (day.Year - prior.Date.Year >= 2 && !ally)
                {
                    ChangeMembershipStatus(group.Id, member, MembershipStatus.FormerMember);
                    Minute(SeasonOffice.Resigned, member, "resigned after two seasons without a supported return.", prior.Id);
                }
                continue;
            }
            if (!roster.Contains(member)) continue;
            if (status == MembershipStatus.Veteran && years >= 75 && attended > 0 && roster.Count > 3)
            {
                ChangeMembershipStatus(group.Id, member, MembershipStatus.InactiveMember);
                roster.Remove(member);
                Minute(SeasonOffice.Retired, member, "retired from regular duties after a final home season. The register keeps their history.",
                    plans.First(p => p.Outcome!.Attendees.Contains(member)).Outcome!.HistoryId);
                continue;
            }
            if (years >= RetirementCrisisAge && attended >= 2 && person.SteppedBackOn == null
                && status is MembershipStatus.ActiveMember or MembershipStatus.Organizer or MembershipStatus.RegularMember)
            {
                _world.Characters[member] = person with { SteppedBackOn = day };
                ChangeMembershipStatus(group.Id, member, MembershipStatus.Veteran, retirement: true);
                Minute(SeasonOffice.Veteran, member, "handed over travel duties and stayed to mentor at home.",
                    plans.First(p => p.Outcome!.Attendees.Contains(member)).Outcome!.HistoryId);
                continue;
            }
            if (status != MembershipStatus.RegularMember || away.Length < 2) continue;
            var review = missed.GetValueOrDefault(member);
            var openRequest = prior?.Type == SeasonOffice.Dispute;
            if (review.LastShort is { } cause && (review.Visits == 0 || review.Recurring
                || openRequest && review.Missed > review.Visits))
            {
                if (prior?.Type == SeasonOffice.Dispute && prior.Date.Year == day.Year - 1)
                {
                    ChangeMembershipStatus(group.Id, member, MembershipStatus.InactiveMember);
                    roster.Remove(member);
                    Minute(SeasonOffice.Leave, member, "took a break after a second season with an unresolved request for paid away places.", prior.Id);
                }
                else
                {
                    Minute(SeasonOffice.Dispute, member, review.Visits == 0
                        ? "asked for help after a season without an away place."
                        : $"asked for help on the away list. Paid places missed · {review.Missed}. Journeys made · {review.Visits}.", cause);
                    if (chair is { } leader) ShiftPersonalTie(member,leader,-3,-1,true);
                }
            }
            else if (prior?.Type == SeasonOffice.Dispute && away.FirstOrDefault(p => p.Outcome!.Attendees.Contains(member)) is { } repaired)
            {
                Minute(SeasonOffice.Repaired, member, "travelled again after raising an allocation concern.", repaired.Outcome!.HistoryId);
                if (chair is { } leader) ShiftPersonalTie(member,leader,4,1,true);
            }
        }
        // A regular who actually worked both home and away with the incumbent
        // can cover their beat. One new volunteer per mentor, only where needed.
        if (chair is not { } supervisor || collective < 2 || roster.Count < 4) return;
        int slots = (roster.Count + 7) / 8;
        int serving = group.Members.Count(k => k.Key != supervisor &&
            k.Value is MembershipStatus.ActiveMember or MembershipStatus.Organizer);
        if (serving >= slots) return;
        var helper = group.Members.Where(k => k.Value == MembershipStatus.RegularMember && k.Key != supervisor
                && !observed.Contains(k.Key) && work[k.Key].Count() >= 3 && GetCharacter(k.Key).Age(day) < RetirementCrisisAge
                && GetCharacter(k.Key).SteppedBackOn == null && TieOf(k.Key,supervisor) is not { Trust: < 0 }
                && plans.Any(p => p.Venue == MatchdayVenue.Home && p.Outcome!.Attendees.Contains(k.Key))
                && away.Any(p => p.Outcome!.Attendees.Contains(k.Key) && p.Outcome.Attendees.Contains(supervisor)))
            .OrderByDescending(k => GetCharacter(k.Key).Skills.Contains(CharacterSkill.Logistics))
            .ThenByDescending(k => TieOf(k.Key,supervisor)?.Trust ?? 0).ThenBy(k => k.Key.Value).FirstOrDefault().Key;
        if (helper == default) return;
        ChangeMembershipStatus(group.Id, helper, MembershipStatus.ActiveMember);
        ShiftPersonalTie(supervisor, helper, 5, 3, true);
        Minute(SeasonOffice.Joined, helper, "volunteered for a matchday section after working home and away.",
            away.First(p => p.Outcome!.Attendees.Contains(helper) && p.Outcome.Attendees.Contains(supervisor)).Outcome!.HistoryId);
    }
}
