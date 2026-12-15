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
        _world.History.FindLast(h => SeasonOffice.IsReview(h.Type) && h.RelatedEntityIds.First() == group.Value
            && h.RelatedEntityIds.ElementAt(1) == person.Value);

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
        var missed = _world.History.Where(h => h.Type == SeasonOffice.Short && h.RelatedEntityIds.First() == group.Id.Value
            && h.Date.Year == day.Year).SelectMany(h => h.RelatedEntityIds.Skip(2)).ToHashSet();
        var roster = MatchdayRoster(group).ToHashSet();
        var known = _world.History.Where(h => SeasonOffice.IsReview(h.Type) && h.RelatedEntityIds.First() == group.Id.Value)
            .ToLookup(h => new CharacterId(h.RelatedEntityIds.ElementAt(1)));
        var collective = plans.Count(p => p.Outcome!.Attendance >= 2);
        var chair = group.LeaderId;
        var protectedMembers = _world.MembershipCandidacies.Where(b => b.OrganizationId == group.Id && b.IsOpen
            && b.Recommendation != null).Select(b => b.Recommendation!.RecommenderId).ToHashSet();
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
                if (collective >= 2 && (ally || away.Length >= 2 && (missed.Count == 0 || _world.History.Any(h =>
                    h.Type == SeasonOffice.Delivered && h.RelatedEntityIds.First() == group.Id.Value
                    && away.Any(p => p.Outcome!.HistoryId.Value == h.RelatedEntityIds.ElementAt(2))))))
                {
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
            if (missed.Contains(member.Value) && !away.Any(p => p.Outcome!.Attendees.Contains(member)))
            {
                var cause = _world.History.FindLast(h => h.Type == SeasonOffice.Short && h.Date.Year == day.Year
                    && h.RelatedEntityIds.First() == group.Id.Value && h.RelatedEntityIds.Skip(2).Contains(member.Value))!;
                if (prior?.Type == SeasonOffice.Dispute && prior.Date.Year == day.Year - 1)
                {
                    ChangeMembershipStatus(group.Id, member, MembershipStatus.InactiveMember);
                    roster.Remove(member);
                    Minute(SeasonOffice.Leave, member, "took a break after missing every away trip in two successive seasons.", prior.Id);
                }
                else
                {
                    Minute(SeasonOffice.Dispute, member, "asked for help after a season without an away place.", cause.Id);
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
