using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    // One callback for the whole group per three seasons. The club must actually
    // have paid for both visits. Never reuse an earlier conversation as fuel.
    private void OfferStandReturns(Fixture fixture)
    {
        var day = fixture.Date;
        if (!_contextualEvents || fixture.Kind != FootballFixtureKind.Club ||
            day.DayNumber > DateOnly.MaxValue.DayNumber - StandReturn.Window - StandReturn.PracticeDays) return;
        foreach (var plan in _world.MatchdayPlans.Where(p => p.FixtureId == fixture.Id && p.Cost > 0
                     && p.Cancellation == null && p.Outcome is { Attendance: >= 2 }).OrderBy(p => p.OrganizationId.Value))
        {
            var group = GetOrganization(plan.OrganizationId);
            if (_world.IsDissolved(group.Id)) continue;
            var latest = _world.TriggeredEvents.FindLast(e => e.OrganizationId == group.Id && StandReturn.Applies(e.DefinitionId));
            if (latest != null && day.Year - latest.TriggeredOn.Year < StandReturn.SeasonGap) continue;
            var roster = MatchdayRoster(group).ToHashSet();
            foreach (var prior in _world.TriggeredEvents.AsEnumerable().Reverse().Where(e => e.OrganizationId == group.Id
                         && e.DefinitionId == FixtureReflectionDefinition && e.ResolvedOn < day
                         && e.SelectedChoiceId is "share-support" or "keep-distance"
                         && day.Year - e.TriggeredOn.Year is 1 or 2 && e.EligibleCharacters.Count == 2))
            {
                var pair = prior.EligibleCharacters;
                if (pair[0] == pair[1] || !pair.All(id => plan.Outcome!.Attendees.Contains(id) && roster.Contains(id)
                    && GetCharacter(id).SteppedBackOn == null && id != _world.Career?.CharacterId)) continue;
                var source = _world.History.FindLast(h => h.Id == prior.TriggeringHistoryId);
                if (source is not { Type: "FixtureResult" } || source.Date != prior.TriggeredOn) continue;
                var first = MatchdayPlanFor(group.Id, new FixtureId(source.RelatedEntityIds.First()));
                if (first is not { Cost: > 0, Cancellation: null, Outcome: { } visit } || first.Venue == plan.Venue
                    || !pair.All(visit.Attendees.Contains)) continue;
                var previous = GetFixture(first.FixtureId);
                if (previous.Kind != FootballFixtureKind.Club || StandReturn.ClubResult(previous,first.Venue)
                    == StandReturn.ClubResult(fixture,plan.Venue)) continue;
                var id = prior.SelectedChoiceId == "keep-distance" ? StandReturn.Repair :
                    plan.Venue == MatchdayVenue.Away ? StandReturn.Trip : StandReturn.Home;
                var definition = StandReturn.Definition(id);
                AddDefinition(definition);
                var proof = AddRestrictedHistory(StandReturn.Source,
                    $"{Name(pair[0])} and {Name(pair[1])} met again after their match on {visit.ResolvedOn:yyyy-MM-dd}.",
                    [group.Id],group.Id.Value,prior.Id.Value,visit.HistoryId.Value,plan.Outcome!.HistoryId.Value,pair[0].Value,pair[1].Value);
                var item = new TriggeredEvent(new(_world.NextDeterministicGuid()),id,group.Id,day,proof.Id,pair,null,null);
                _world.TriggeredEvents.Add(item);
                AddRestrictedHistory("EventTriggered",$"{definition.Title} was triggered for {group.Name}.",
                    [group.Id],item.Id.Value,group.Id.Value,proof.Id.Value);
                break;
            }
        }
    }

    private bool StandExpired(TriggeredEvent e) => StandReturn.Applies(e.DefinitionId)
        && _world.CurrentDate.DayNumber - e.TriggeredOn.DayNumber >= StandReturn.Window;

    private bool StandPairAvailable(TriggeredEvent e)
    {
        var roster = MatchdayRoster(GetOrganization(e.OrganizationId));
        return !_world.IsDissolved(e.OrganizationId) && e.EligibleCharacters.All(id =>
            roster.Contains(id) && GetCharacter(id).SteppedBackOn == null && id != _world.Career?.CharacterId);
    }

    private string? StandProblem(TriggeredEvent e, string option)
    {
        if (option == StandReturn.Leave) return null;
        if (!StandPairAvailable(e)) return "The pair is no longer available.";
        if (StandReturn.Skill(option) is not { } skill) return null;
        if (GetCharacter(e.EligibleCharacters[1]).Skills.Contains(skill)) return "The learner already has this skill.";
        return FuturePractice(e) ? null : "No matching fixture in the next six weeks.";
    }

    private bool FuturePractice(TriggeredEvent e)
    {
        var group = GetOrganization(e.OrganizationId);
        return _world.Fixtures.Any(f => f.Kind == FootballFixtureKind.Club && f.Date > _world.CurrentDate
            && f.Date.DayNumber - _world.CurrentDate.DayNumber <= StandReturn.PracticeDays
            && (e.DefinitionId == StandReturn.Trip ? f.AwayClubId : f.HomeClubId) == group.ClubId
            && CancelledMatchdayPlanFor(group.Id,f.Id) == null);
    }

    private EventChoice NpcStandChoice(TriggeredEvent e, List<EventChoice> choices)
    {
        var a = e.EligibleCharacters[0];
        var b = e.EligibleCharacters[1];
        var trust = Math.Min(RoutineTie(a,b)?.Trust ?? 0, RoutineTie(b,a)?.Trust ?? 0);
        var group = GetOrganization(e.OrganizationId);
        var leave = choices.Single(c => c.Id == StandReturn.Leave);
        if (trust < -30 || !StandPairAvailable(e)) return leave;
        if (e.DefinitionId == StandReturn.Repair) return choices.Find(c => c.Id == StandReturn.Reconcile) ?? leave;
        // After a defeat the group keeps the pair together rather than
        // asking a newcomer to run the next trip or produce a programme.
        var cause = _world.History.FindLast(h => h.Id == e.TriggeringHistoryId)!;
        var visit = _world.MatchdayPlans.Find(p => p.Outcome?.HistoryId.Value == cause.RelatedEntityIds.ElementAt(3))!;
        if (trust >= 0 && StandReturn.ClubResult(GetFixture(visit.FixtureId),visit.Venue) >= 0 && group.Cash >= _world.MonthlyDues(group,_world.CurrentDate))
        {
            var practice = choices.Find(c => StandReturn.Skill(c.Id) != null);
            if (practice != null) return practice;
        }
        return choices.Find(c => c.Id == StandReturn.Partners) ?? leave;
    }

    private void SettleStandReturns(DateOnly day)
    {
        if (!_world.EventDefinitions.ContainsKey(StandReturn.Home) && !_world.EventDefinitions.ContainsKey(StandReturn.Trip)
            && !_world.EventDefinitions.ContainsKey(StandReturn.Repair)) return;
        foreach (var e in _world.TriggeredEvents.Where(e => e.ResolvedOn is { } resolved &&
                     day.DayNumber - resolved.DayNumber is StandReturn.ConversationDays or StandReturn.PracticeDays
                     && StandReturn.Due(e) == day))
        {
            var a = e.EligibleCharacters[0];
            var b = e.EligibleCharacters[1];
            Guid[] links = [e.Id.Value,e.OrganizationId.Value,e.TriggeringHistoryId.Value,a.Value,b.Value];
            var success = StandPairAvailable(e);
            var pair = $"{Name(a)} and {Name(b)}";
            string? detail = null;
            var type = StandReturn.Missed;
            if (success && StandReturn.Skill(e.SelectedChoiceId) is { } skill)
            {
                var study = _world.MatchdayPlans.FirstOrDefault(p => p.OrganizationId == e.OrganizationId
                    && p.Venue == (skill == CharacterSkill.Logistics ? MatchdayVenue.Away : MatchdayVenue.Home)
                    && p.Cost > 0 && p.Cancellation == null && p.Outcome is { } actual && actual.ResolvedOn > e.ResolvedOn
                    && actual.ResolvedOn <= day && actual.Attendees.Contains(a) && actual.Attendees.Contains(b)
                    && _world.Fixtures.Any(f => f.Id == p.FixtureId && f.Kind == FootballFixtureKind.Club));
                if (study != null && GetCharacter(b).Skills.Add(skill))
                {
                    type = StandReturn.Trained;
                    links = [.. links,study.Outcome!.HistoryId.Value];
                    detail = $"{Name(b)} learnt {(skill == CharacterSkill.Logistics ? "logistics" : "cultural work")} working with {Name(a)} at the match on {study.Outcome.ResolvedOn:yyyy-MM-dd}.";
                }
            }
            else if (success)
            {
                var repair = e.SelectedChoiceId == StandReturn.Reconcile;
                ShiftPersonalTie(a,b,repair ? 5 : 3,repair ? 1 : 3,true);
                ShiftPersonalTie(b,a,repair ? 5 : 3,repair ? 1 : 3,true);
                type = StandReturn.Closer;
                detail = repair ? $"{pair} resumed talking after keeping their distance." : $"{pair} agreed to work together again.";
            }
            var record = AddRestrictedHistory(type,detail ?? $"{pair} could not complete the shared assignment.",
                [e.OrganizationId], links);
            AddMemories(e.EligibleCharacters,record,record.Description,type == StandReturn.Missed ? 1 : 4,true);
        }
    }
}
