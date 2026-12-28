using static Terrace.Core.AssociationMinute;
using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private bool ClassicAssembly(Organization group, int completed) => _contextualEvents && _recurringPilotSeasons
        && !PilotPyramid.IsEnrolled(_world) && _world.Seasons.Count(s => s.IsComplete
            && s.CompetitionId == PilotLeagueCalendar.CompetitionId && s.Participants.Contains(group.ClubId)) >= completed;

    // These two authored handovers use the two-tier calendar. Count the
    // club's completed seasons across promotions, even if its owner has
    // changed desks. Unrelated or older two-division games keep their rules.
    public bool StoryDuesReview(OrganizationId id) =>
        _contextualEvents && _recurringPilotSeasons && _world.Opening is { } story &&
        story.Kind is OpeningKind.Drummers or OpeningKind.Tidegate && story.Group==id &&
        !_world.IsDissolved(id) && _world.Seasons.Where(s=>s.CompletedOn!=null &&
            (s.CompetitionId==PilotLeagueCalendar.CompetitionId || s.CompetitionId==PilotPyramid.SecondCompetitionId) &&
            s.Participants.Contains(story.Club)).Select(s=>s.CompletedOn!.Value.Year).Distinct().Take(3).Count()==3;

    // A rolling operating year, plus unpaid obligations and the next card run.
    // Paid bookings are samples for next year's cost, never open invoices.
    // No restricted transfer, refund, rent payment or one-off gift is a run rate.
    public (decimal Floor, decimal PauseAt, decimal Bills, decimal AnnualWork) DuesPlan(OrganizationId id, DateOnly day)
    {
        var group = GetOrganization(id);
        var due = _world.MonthlyDues(group, day);
        var next = new DateOnly(day.Year, PilotLeagueCalendar.WindowMonth, 1);
        if (next < day) next = next.AddYears(1);
        // The pyramid pays each month, including months without a call.
        // Classic groups buy cards once. Use next year's calendar and current
        // roster instead of extrapolating one expensive month.
        var running = StoryDuesReview(id)
            ? Enumerable.Range(0,12).Sum(i=>MonthlyOperatingCost(id,day.AddMonths(i)))
            : MonthlyOperatingCost(id,next);
        var bills = running + _world.RelationshipFacts
            .Where(f => f.Kind == RelationshipFactKind.Obligation && f.IsOpen && f.From == id
                && f.To != null && f.DueOn <= day.AddYears(1)).Sum(f => f.Amount);
        var owner = id.Value.ToString();
        var since = day.AddYears(-1);
        var earmarked = _world.RestrictedFunds.Where(f => f.HolderId == id)
            .SelectMany(f => f.Movements).Select(m => m.TransactionId).ToHashSet();
        var spent = -_world.Transactions.Where(t => t.Date >= since && t.Date < day && t.Source == owner
            && t.Amount < 0 && !earmarked.Contains(t.Id)
            && t.Category is "Community event" or "Fanzine printing" or "Anniversary print")
            .Sum(t => t.Amount);
        // Reimbursements reduce the sample for their invoice, not for the day cash was released.
        var grants = _world.RestrictedFunds.Where(f => f.HolderId == id).SelectMany(f => f.Movements)
            .Where(m => m.Kind == FundMovementKind.Released && m.On < day
                && m.ExpenseId?.StartsWith(MatchGrant.Prefix,StringComparison.Ordinal)==true)
            .ToDictionary(m => m.ExpenseId!, m => m.Amount);
        spent += _world.MatchdayPlans.Where(p => p.OrganizationId == id && p.Cancellation == null
            && p.Outcome is { } o && o.ResolvedOn >= since && o.ResolvedOn < day && !earmarked.Contains(p.TransactionId))
            .Sum(p => p.Cost - (grants.Count==0 ? 0m : grants.GetValueOrDefault(MatchGrant.Prefix+p.Id.Value.ToString("N"))));
        if (HarbourDuesReview(id,day))
            spent-=_world.Transactions.Where(t=>t.Date>=since && t.Date<day && t.Source==owner &&
                t.Amount<0 && t.Category==ArchiveCustody.Expense && !earmarked.Contains(t.Id)).Sum(t=>t.Amount);
        var floor = bills + Math.Max(12 * due, spent);
        return (floor, floor + 6 * due, bills, spent);
    }

    // Selected regional managers can also hold back a call. Count the club's
    // completed seasons across promotions. Remote finances and pyramid running
    // costs retain their own rules, as do the other classic assembly gates.
    public bool RegionalDuesReview(OrganizationId id)
    {
        // The review belongs to the association, independent of which desk is open.
        // A paying member can still owe dues when a different club is selected.
        if (!_contextualEvents || !_recurringPilotSeasons || _world.IsDissolved(id)) return false;
        var group = GetOrganization(id);
        if (_world.SelectedOrganizationId != id && !(_world.Career is { } member
            && WorldState.OwesDues(group.Members.GetValueOrDefault(member.CharacterId)))) return false;
        // The club's completed seasons count across both divisions of a linked
        // calendar. Neither the other country nor a split pool adds another year.
        var club = group.ClubId;
        return _world.Seasons.Where(s => s.IsComplete && s.Participants.Contains(club)
                && s.CompetitionId!=PilotLeagueCalendar.CompetitionId && s.CompetitionId!=PilotPyramid.SecondCompetitionId
                && IsLiveCompetition(s.CompetitionId))
            .Select(s => s.CompletedOn!.Value.Year).Distinct().Take(3).Count() == 3;
    }

    // Northport has an interrupted cup, not an annual three-season league.
    // Review both books independently even if the player is away. An inactive
    // branch sends no remittance. A paid tenancy still requires monthly calls.
    public bool HarbourDuesReview(OrganizationId id,DateOnly day) =>
        _contextualEvents && _recurringPilotSeasons && day.Year>=2028 &&
        _world.Interruption is { } notice && day>=notice.On.AddMonths(18) &&
        !_world.IsDissolved(id) && (id==HarbourLease.Assembly ||
            _world.RegionalBranches.Any(b=>b.BranchOrganizationId==id && b.SiteId==MillhavenLetter.Site && b.FoundedOn<=day));

    private static decimal RemittanceFrom(RegionalBranch link,decimal dues) =>
        decimal.Round(dues*BranchPolicy.RemittancePercent(link.Autonomy)/100m,2);

    public decimal ScheduledRemittance(OrganizationId id,decimal income)
    {
        if (income<=0 || AffiliatedLink(id) is not { } link) return 0m;
        return RemittanceFrom(link,income);
    }

    public bool DuesCovered(OrganizationId id, DateOnly day)
    {
        var group = GetOrganization(id);
        var due = _world.MonthlyDues(group, day);
        if (due <= 0 || group.Cash < 12 * due || _world.HeadquartersTenancyOn(id, day) != null) return false;
        if (!HarbourDuesReview(id,day) && ((!ClassicAssembly(group,3) && !RegionalDuesReview(id) && !StoryDuesReview(id)) ||
            _world.RegionalBranches.Any(b=>b.IsAffiliated && (b.ParentId==id || b.BranchOrganizationId==id)))) return false;
        var plan = DuesPlan(id, day);
        return group.Cash >= (PreviousCall(id)?.Type == DuesBreak ? plan.Floor : plan.PauseAt);
    }

    private HistoricalEvent? PreviousCall(OrganizationId group) =>
        _world.History.LastOrDefault(h => h.Type is DuesBreak or DuesReturn or "MembershipIncome"
            && h.RelatedEntityIds.FirstOrDefault() == group.Value);

    private bool PauseCollection(Organization group, DateOnly day)
    {
        if (!_contextualEvents || !_recurringPilotSeasons || day.Year < 2028) return false;
        // The last collection is also a boundary for old saves. Only changes
        // of policy belong in the minutes, not one notification per month.
        var paused = DuesCovered(group.Id, day);
        var previous = PreviousCall(group.Id);
        if (paused != (previous?.Type == DuesBreak))
            AddRestrictedHistory(paused ? DuesBreak : DuesReturn, paused
                ? $"{group.Name} suspended dues. Ordinary cash covers at least 18 monthly contributions."
                : $"{group.Name} resumed collecting dues after reviewing reserves and obligations.", [group.Id], group.Id.Value);
        return paused;
    }

    private static bool IsPressureRecord(HistoricalEvent h) =>
        h.Type is RoomWarning or RoomWalkout or RoomVacancy or RoomRecovery or OrganizationLifecycle.RevivedHistoryType;

    public HistoricalEvent? LatestRoomReview(OrganizationId group) =>
        _world.History.LastOrDefault(h => IsPressureRecord(h) && h.RelatedEntityIds.FirstOrDefault() == group.Value);

    private bool HasGroupWork(Organization group, DateOnly since) =>
        _world.MatchdayPlans.Any(p => p.OrganizationId == group.Id && p.Cancellation == null
            && p.Outcome is { Attendance: > 0 } visit && visit.ResolvedOn > since)
        || _world.CommunityEvents.Any(e => e.OrganizationId == group.Id && e.EventDate > since
            && e.Outcome?.Result == CommunityEventResult.Completed)
        || _world.Choreographies.Any(c => c.Involves(group.Id) && c.Outcome is { Participants: > 0 } done && done.ResolvedOn > since)
        || _world.FanzineIssues.Any(i => i.OrganizationId == group.Id && i.PublishedOn > since);

    private void ReviewRoomLoss(Organization group, LeagueSeason season)
    {
        if (!_contextualEvents || _world.IsDissolved(group.Id) || season.CompetitionId != PilotLeagueCalendar.CompetitionId
            || _world.Career is { } career && group.Members.ContainsKey(career.CharacterId)) return;
        var day = _world.CurrentDate;
        var loss = _world.HeadquartersDecisions.LastOrDefault(d => d.OrganizationId == group.Id
            && d.Kind == HeadquartersDecisionKind.RoomLostForArrears && d.EffectiveOn <= day);
        if (loss == null) return;
        var last = LatestRoomReview(group.Id);
        if (last?.Date == day || last?.Type == RoomVacancy && group.LeaderId == null) return;
        var underReview = last?.Type is RoomWarning or RoomWalkout or RoomVacancy;
        var since = underReview ? last!.Date : day.AddYears(-1);
        if (HasGroupWork(group, since))
        {
            if (underReview)
            {
                AddRestrictedHistory(RoomRecovery, $"{group.Name} resumed collective work before its next assembly.",
                    [group.Id], group.Id.Value, season.Id.Value, last!.Id.Value);
                if (group.LeaderId != null) _world.Organizations[group.Id] = group with
                    { LeadershipConfidence = Math.Min(100, group.LeadershipConfidence + 10) };
            }
            return;
        }
        // One lost room alone cannot empty the association. Further losses
        // require fresh evidence. Leaving rented premises voluntarily is safe.
        if (loss.EffectiveOn <= since || last != null && loss.EffectiveOn <= last.Date
            || OpenDispute(group.Id) != null || LeadershipQuestionPending(group.Id)
            || _world.MembershipCandidacies.Any(b => b.OrganizationId == group.Id && b.IsOpen)) return;
        var roster = MatchdayRoster(group);
        if (roster.Count == 0) return;
        if (!underReview)
        {
            RecordInternal(group, RoomWarning, $"{group.Name} lost its room and completed no collective activity. "
                + "A further eviction without shared work risks a walkout.", null, group.Id.Value, season.Id.Value, loss.HistoryId.Value);
            if (group.LeaderId != null) _world.Organizations[group.Id] = group with
                { LeadershipConfidence = Math.Max(0, group.LeadershipConfidence - 15) };
            return;
        }
        var leader = group.LeaderId;
        // Prioritize an unsupported younger cohort over an incumbent's
        // established allies. Never remove the player or appoint a successor.
        var member = roster.Where(id => id != leader)
            .OrderBy(id => leader is { } chair ? TieOf(id, chair)?.Trust ?? 0 : 0)
            .ThenByDescending(id => GetCharacter(id).BirthDate).ThenBy(id => id.Value).FirstOrDefault();
        var lastOfficer = member == default;
        if (lastOfficer)
        {
            if (leader == null || EventSuccessors(group, leader).Count > 0) return;
            member = leader.Value;
        }
        var reason = lastOfficer ? RoomVacancy : RoomWalkout;
        var record = RecordInternal(group, reason, lastOfficer
            ? $"{Name(member)} stood down after another eviction. Nobody remained to take the office."
            : $"{Name(member)} left the committee after a further eviction without shared work.",
            null, group.Id.Value, season.Id.Value, loss.HistoryId.Value, member.Value, last!.Id.Value);
        if (!lastOfficer && leader is { } incumbent) ShiftPersonalTie(member, incumbent, -8, -3, knownIfNew: true);
        ChangeMembershipStatus(group.Id, member, lastOfficer ? MembershipStatus.InactiveMember : MembershipStatus.FormerMember);
        foreach (var other in _world.OrganizationRelationships.Where(e => e.To == group.Id && e.Trust > 0).ToArray())
        {
            var witness = GetOrganization(other.From);
            if (!_world.IsDissolved(witness.Id) && witness.ClubId == group.ClubId)
                ShiftOrganizationRelationship(witness, group, 0, 0, -3, record.Id);
        }
    }
}
