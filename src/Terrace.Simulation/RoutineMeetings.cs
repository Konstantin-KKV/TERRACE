using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private bool LiveRoutine(EventDefinitionId kind) => _contextualEvents &&
        (kind == DuesReviewDefinition || kind == FixtureReflectionDefinition) &&
        _world.History.FirstOrDefault(h => h.Type != LocalCharter.HistoryType) is { } start &&
        _world.CurrentDate.DayNumber - start.Date.DayNumber >= 31;

    private Relationship? RoutineTie(CharacterId from, CharacterId to) =>
        _world.Relationships.Find(r => r.From == from && r.To == to && r.IsKnown);

    // Non-pilot simulations, authored dilemmas and the introductory month keep their original rules.
    private CharacterId[] RoutineMeeting(Organization group, EventDefinition definition, HistoricalEvent source,
        CharacterId[] people)
    {
        var kind = definition.Id;
        if (!LiveRoutine(kind)) return people;
        if (people.Length < 2) return [];
        var last = _world.TriggeredEvents.FindLast(e => e.OrganizationId == group.Id && e.DefinitionId == kind);
        var dues = kind == DuesReviewDefinition;
        bool TooSoon(CharacterId[] pair) => last?.ResolvedOn is { } answered &&
            last.EligibleCharacters.SequenceEqual(pair) &&
            _world.CurrentDate.DayNumber - answered.DayNumber < (dues ? 90 : 42);
        if (definition.Choices.SelectMany(c => c.Effects).Any(e =>
            e.Kind != EventEffectKind.RelationshipChange || e.TrustDelta < 0 || e.AffinityDelta < 0))
            return TooSoon(people) ? [] : people;

        bool Close(CharacterId from, CharacterId to) =>
            RoutineTie(from, to) is { Trust: >= 100, Affinity: >= 100 };
        bool Settled(CharacterId a, CharacterId b) => Close(a,b) && Close(b,a);

        if (dues)
        {
            if (TooSoon(people) || Settled(people[0],people[1])) return [];
            if (last == null || !last.EligibleCharacters.SequenceEqual(people)) return people;
            // Publish the first quarterly review. Reopen settled accounts only if the
            // actual payment changed (e.g. a waiver or revised rates) or debate opened.
            var prior = _world.TriggeredEvents.FindLast(e => e.OrganizationId == group.Id &&
                e.DefinitionId == kind && e.TriggeredOn < last.TriggeredOn);
            // One introductory follow-up per group, not another quarterly
            // meeting every time one member's name changes on the list.
            if (prior == null) return people;
            var account = group.Id.Value.ToString();
            decimal? Receipt(DateOnly date) => _world.Transactions.FindLast(t => t.Date == date &&
                t.Category == "Membership dues" && t.Destination == account)?.Amount;
            if (Receipt(source.Date) != Receipt(last.TriggeredOn)) return people;
            if (OpenDispute(group.Id) is { } dispute && dispute.RaisedOn > last.TriggeredOn) return people;
            return [];
        }

        // Match reflections belong to witnesses. After the opening month bring in
        // a supporter who has not previously had a voice, alongside a returning witness.
        if (source.Type != "FixtureResult") return [];
        var fixture = new FixtureId(source.RelatedEntityIds.First());
        var plan = MatchdayPlanFor(group.Id, fixture);
        if (plan is not { Cost: > 0, Outcome: { } visit } || visit.ResolvedOn != source.Date) return [];
        var present = visit.Attendees.ToHashSet();
        var witnesses = people.Where(present.Contains).ToArray();
        if (witnesses.Length < 2) return [];
        var heard = _world.TriggeredEvents.Where(e => e.OrganizationId == group.Id && e.DefinitionId == kind)
            .SelectMany(e => e.EligibleCharacters.Take(2)).ToHashSet();
        foreach (var newcomer in witnesses.Where(id => !heard.Contains(id)))
            foreach (var witness in witnesses.OrderByDescending(heard.Contains))
                if (witness != newcomer && !Settled(witness,newcomer)) return [witness,newcomer];
        return [];
    }

    private EventChoice NpcRoutineChoice(TriggeredEvent item, IReadOnlyList<EventChoice> choices)
    {
        if (!LiveRoutine(item.DefinitionId) || item.EligibleCharacters.Count < 2) return choices[0];
        var a = item.EligibleCharacters[0];
        var b = item.EligibleCharacters[1];
        // An unresolved personal rift makes a joint statement unlikely. A
        // disputed budget stays on the record until the assembly has ruled.
        var dues = item.DefinitionId == DuesReviewDefinition;
        if (RoutineTie(a,b)?.Trust < 0 || RoutineTie(b,a)?.Trust < 0 ||
            (dues && OpenDispute(item.OrganizationId) != null))
            return choices.FirstOrDefault(c => c.Id == (dues ? "record-only" : "keep-distance")
                && c.Effects.Count == 0) ?? choices[0];
        return choices[0];
    }

    private bool RoutineReverse(TriggeredEvent item, EventEffect effect)
    {
        var reverse = item.Id.Value.ToByteArray()[0] % 2 == 1;
        if (!LiveRoutine(item.DefinitionId) || effect.TrustDelta < 0 || effect.AffinityDelta < 0)
            return reverse;
        var a = item.EligibleCharacters[reverse ? 1 : 0];
        var b = item.EligibleCharacters[reverse ? 0 : 1];
        return RoutineTie(a,b) is { Trust: >= 100, Affinity: >= 100 } ? !reverse : reverse;
    }
}
