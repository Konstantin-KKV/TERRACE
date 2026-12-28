using Terrace.Core;

namespace Terrace.Simulation;

public enum ClosingAccount { Deposit, Production, Consignment, Section, Pledges }
public readonly record struct ClosingItem(ClosingAccount Account,DateOnly Due,EventId Document);

public sealed partial class CampaignSimulator
{
    private Organization OperatingOrganization(OrganizationId id)
    {
        var organization = GetOrganization(id);
        if (_world.IsDissolved(id)) throw new InvalidOperationException($"{organization.Name} has dissolved.");
        return organization;
    }

    private void AdvanceOrganizationContinuity(DateOnly date)
    {
        if (!_autonomousSuccession || date.Day != 1) return;
        foreach (var group in _world.Organizations.Values.OrderBy(item => item.Id.Value).ToList())
        {
            if (_world.Career is { } career && group.Members.ContainsKey(career.CharacterId))
                continue;
            if (_world.IsDissolved(group.Id))
            {
                if (group.Id != _world.SelectedOrganizationId && RevivalAssembly(group) is { } meeting) RestoreAssociation(group, meeting);
                continue;
            }
            // A selected association may reach notice through the documented loss
            // of its last officer. Its owner still decides whether to reconvene.
            if (!CanSimulateMembershipFor(group) && !(group.Id == _world.SelectedOrganizationId
                && (group.LeaderId == null && LatestRoomReview(group.Id)?.Type == AssociationMinute.RoomVacancy
                    || _world.LatestLifecycleRecord(group.Id)?.Type == OrganizationLifecycle.DeclineRecordedHistoryType))) continue;
            var stage = _world.LatestLifecycleRecord(group.Id);
            var declining = stage?.Type == OrganizationLifecycle.DeclineRecordedHistoryType;
            var inactive = group.Members.Count > 0 && group.LeaderId is null && group.Members.Values.All(status =>
                status is MembershipStatus.InactiveMember or MembershipStatus.FormerMember or MembershipStatus.ExpelledMember);
            if (!inactive)
            {
                if (declining)
                    AddRestrictedHistory(OrganizationLifecycle.DeclineLiftedHistoryType,
                        $"Members resumed work at {group.Name} before the closure vote.", new[] { group.Id }, group.Id.Value, stage!.Id.Value);
                continue;
            }
            if (!declining)
                AddRestrictedHistory(OrganizationLifecycle.DeclineRecordedHistoryType,
                    $"{group.Name} has no active members or officeholder. Its register remains open for {OrganizationLifecycle.DissolutionNoticeDays} days.",
                    new[] { group.Id }, group.Id.Value);
            else if (date.DayNumber - stage!.Date.DayNumber >= OrganizationLifecycle.DissolutionNoticeDays && !HasOutstandingGroupBusiness(group))
                AddHistory(date, OrganizationLifecycle.DissolvedHistoryType,
                    $"{group.Name} closed following a sustained absence of members. Its accounts and archive remain with the association.",
                    group.Id.Value, stage.Id.Value);
        }
    }

    // A delivered copy belongs to the archive and can stay there indefinitely.
    // A printer, shop or signed project still owes a delivery, a refund or a report.
    // Derive the hold from the original contract so a reload cannot restart the term.
    public IEnumerable<ClosingItem> PendingHandover(OrganizationId id)
    {
        foreach(var job in _world.GoodsRuns)
        {
            if(job.Owner!=id) continue;
            if(job.Awaiting) yield return new(ClosingAccount.Deposit,job.Deposit!.Due,job.Receipt);
            else if(job.Open) yield return new(ClosingAccount.Production,job.Ready,job.Receipt);
            if(job.Stall is {} stall && job.Returned==null)
                yield return new(ClosingAccount.Consignment,stall.Due,stall.Approval);
        }
        foreach(var print in _world.SectionPrints)
            if(print.Owner==id && print.Result==null)
                yield return new(ClosingAccount.Section,print.Day,print.OrderId());
        foreach(var call in _world.FoodCalls)
            if(call.Owner==id && call.Answer==null)
                yield return new(ClosingAccount.Pledges,call.Due,call.Record);
    }

    private bool HasOutstandingGroupBusiness(Organization group)
    {
        var id = group.Id;
        return PendingHandover(id).Any() || _world.HeadquartersTenancyOn(id, _world.CurrentDate) is not null
            || _world.RegionalBranches.Any(link => link.IsAffiliated && (link.BranchOrganizationId == id || link.ParentId == id))
            || _world.RestrictedFunds.Any(fund => fund.IsOpen && fund.Balance > 0 && (fund.HolderId == id || fund.GrantorId == id))
            || _world.RelationshipFacts.Any(fact => fact.IsOpen && fact.Kind == RelationshipFactKind.Obligation && (fact.From == id || fact.To == id))
            || _world.MatchdayPlans.Any(plan => plan.OrganizationId == id && plan.Outcome is null && plan.Cancellation is null)
            || _world.Choreographies.Any(display => display.Involves(id) && display.Outcome is null && display.Cancellation is null)
            || _world.CommunityEvents.Any(item => item.OrganizationId == id && item.Outcome is null)
            || _world.InternationalPrograms.Any(item => item.Outcome is null && (item.OrganizerId == id || item.PartnerId == id))
            || _world.TriggeredEvents.Any(item => item.OrganizationId == id && item.ResolvedOn is null)
            || _world.LeadershipDecisions.Any(item => item.OrganizationId == id && item.IsOpen)
            || _world.MembershipCandidacies.Any(item => item.OrganizationId == id && item.IsOpen)
            || _world.PolicyDisputes.Any(item => item.OrganizationId == id && item.IsOpen);
    }

    private sealed record RevivalMeeting(IReadOnlyList<CharacterId> Members, EventId Dissolution, EventId Occasion);

    private bool CanReturnToGroup(Organization group, CharacterId id) =>
        _world.Characters.TryGetValue(id, out var supporter) && _world.PrimaryClub(id) == group.ClubId && supporter.SteppedBackOn is null
        && supporter.Age(_world.CurrentDate) >= 18 && _world.Career?.CharacterId != id
        && group.Members.GetValueOrDefault(id) != MembershipStatus.ExpelledMember
        && !_world.Organizations.Values.Any(other => other.Id != group.Id && other.Members.TryGetValue(id, out var status)
            && WorldState.IsCurrentMember(status));

    private RevivalMeeting? RevivalAssembly(Organization group)
    {
        var closure = _world.LatestLifecycleRecord(group.Id);
        if (closure?.Type != OrganizationLifecycle.DissolvedHistoryType) return null;
        var localWork = _world.History.LastOrDefault(record => record.Date > closure.Date
            && record.Type == SupporterIntake.HistoryType && record.RelatedEntityIds.Contains(group.ClubId.Value));
        if (localWork is null) return null;
        // An intake is an occasion to reconvene. The association still needs a former member and two people
        // with recorded, positive ties to that person. Nobody is moved out of another current membership.
        var candidates = _world.Characters.Values.Where(person => CanReturnToGroup(group, person.Id)).OrderBy(person => person.Id.Value).ToList();
        foreach (var convener in candidates.Where(person => group.Members.ContainsKey(person.Id)))
        {
            var members = candidates.Where(person => person.Id != convener.Id
                    && TieOf(person.Id, convener.Id) is { Known: true, Trust: >= OrganizationLifecycle.RevivalTieTrust })
                .Take(OrganizationLifecycle.RevivalCoreSize - 1).Select(person => person.Id).Prepend(convener.Id).ToArray();
            if (members.Length == OrganizationLifecycle.RevivalCoreSize)
                return new RevivalMeeting(members, closure.Id, localWork.Id);
        }
        return null;
    }

    public bool CanReviveSelectedOrganization(OrganizationId id) => _world.SelectedOrganizationId == id
        && _world.Career?.IsPersonalMode != true && RevivalAssembly(GetOrganization(id)) is not null;

    public void ReviveSelectedOrganization(OrganizationId id)
    {
        if (_world.SelectedOrganizationId != id || _world.Career?.IsPersonalMode == true
            || RevivalAssembly(GetOrganization(id)) is not { } meeting)
            throw new InvalidOperationException("The selected association has no willing assembly to reconvene it.");
        RestoreAssociation(GetOrganization(id), meeting);
    }

    private void RestoreAssociation(Organization group, RevivalMeeting meeting)
    {
        var convener = meeting.Members[0];
        foreach (var id in meeting.Members)
            group.Members[id] = id == convener ? MembershipStatus.Organizer : MembershipStatus.RegularMember;
        _world.Organizations[group.Id] = group with { LeaderId = convener, LeadershipConfidence = OrganizationLifecycle.RevivalLeaderConfidence };
        var evidence = new[] { group.Id.Value, meeting.Dissolution.Value, meeting.Occasion.Value }.Concat(meeting.Members.Select(id => id.Value)).ToArray();
        var record = AddHistory(_world.CurrentDate, OrganizationLifecycle.RevivedHistoryType,
            $"{GetCharacter(convener).Name} reconvened {group.Name} with {meeting.Members.Count} supporters after a new local intake. The group kept its archive and treasury.",
            evidence);
        AddMemories(meeting.Members, record, $"Helped reconvene {group.Name}.", 4, true);
    }
}
