using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateStandReturns(WorldState world)
    {
        var index = IndexFor(world);
        var offers = world.TriggeredEvents.Where(e => StandReturn.Applies(e.DefinitionId)).ToList();
        var proofs = world.History.Where(h => h.Type is StandReturn.Source or StandReturn.Closer
            or StandReturn.Trained or StandReturn.Missed).ToList();
        foreach (var d in world.EventDefinitions.Values.Where(d => d.Trigger == EventTriggerKind.StandReturn || StandReturn.Applies(d.Id)))
            if (!StandReturn.Matches(d) || offers.All(e => e.DefinitionId != d.Id))
                throw new InvalidDataException("Invalid return invitation terms.");

        var latest = new Dictionary<OrganizationId,int>();
        var lessons = new HashSet<(CharacterId, CharacterSkill)>();
        foreach (var e in offers.OrderBy(e => e.TriggeredOn))
        {
            var owner = e.OrganizationId;
            var pair = e.EligibleCharacters;
            bool Private(HistoricalEvent h) => h.RestrictedTo is { Count: 1 } && h.RestrictedTo.Contains(owner)
                && index.History[h.Id].Count == 1;
            MatchdayPlan Visit(Guid id)
            {
                var visit = world.MatchdayPlans.Find(p => p.Outcome?.HistoryId.Value == id);
                if (visit == null || !PaidVisit(index,visit,owner,id) || !pair.All(visit.Outcome!.Attendees.Contains)
                    || index.Fixtures[visit.FixtureId] is not [{ Kind: FootballFixtureKind.Club }])
                    throw new InvalidDataException("Both witnesses must attend the same paid club fixture.");
                return visit;
            }

            var source = proofs.Find(h => h.Id == e.TriggeringHistoryId && h.Type == StandReturn.Source);
            if (source == null || !Private(source) || source.Date != e.TriggeredOn || e.TriggeredOn > world.CurrentDate
                || e.TriggeredOn.DayNumber > DateOnly.MaxValue.DayNumber - StandReturn.Window - StandReturn.PracticeDays
                || e.CounterpartOrganizationId != null || e.Id.Value == Guid.Empty || world.TriggeredEvents.Count(i => i.Id == e.Id) != 1
                || !world.EventDefinitions.TryGetValue(e.DefinitionId,out var definition)
                || pair.Count != 2 || pair[0] == pair[1] || !pair.All(world.Characters.ContainsKey)
                || source.RelatedEntityIds.ToArray() is not [var group,var original,var first,var second,var regular,var learner]
                || owner.Value != group || regular != pair[0].Value || learner != pair[1].Value
                || latest.TryGetValue(owner,out var year) && e.TriggeredOn.Year - year < StandReturn.SeasonGap)
                throw new InvalidDataException("Invalid or repeated supporter return.");
            proofs.Remove(source);
            latest[owner] = e.TriggeredOn.Year;
            var prior = world.TriggeredEvents.Find(t => t.Id.Value == original);
            var opening = Visit(first);
            var current = Visit(second);
            if (prior == null || prior.DefinitionId.Value != "fixture-reflection" || prior.OrganizationId != owner
                || prior.ResolvedOn is not { } resolved || resolved >= e.TriggeredOn || resolved < prior.TriggeredOn
                || !pair.SequenceEqual(prior.EligibleCharacters) || prior.SelectedChoiceId is not ("share-support" or "keep-distance")
                || e.TriggeredOn.Year - prior.TriggeredOn.Year is not (1 or 2)
                || opening.Outcome!.ResolvedOn != prior.TriggeredOn || current.Outcome!.ResolvedOn != e.TriggeredOn
                || StandReturn.ClubResult(index.Fixtures[opening.FixtureId][0],opening.Venue)
                    == StandReturn.ClubResult(index.Fixtures[current.FixtureId][0],current.Venue)
                || opening.Venue == current.Venue || index.History[opening.Outcome.HistoryId][0].RelatedEntityIds.Last() != prior.TriggeringHistoryId.Value
                || (prior.SelectedChoiceId == "keep-distance" ? StandReturn.Repair :
                    current.Venue == MatchdayVenue.Away ? StandReturn.Trip : StandReturn.Home) != e.DefinitionId)
                throw new InvalidDataException("A return needs an earlier decision and two opposite-venue visits.");

            var votes = world.History.Where(h => h.Type is "EventTriggered" or "EventResolved" or "EventSuperseded"
                && h.RelatedEntityIds.FirstOrDefault() == e.Id.Value).ToArray();
            var option = definition.Choices.FirstOrDefault(c => c.Id == e.SelectedChoiceId);
            var age = (e.ResolvedOn ?? world.CurrentDate).DayNumber - e.TriggeredOn.DayNumber;
            if (votes.Length != (e.ResolvedOn == null ? 1 : 2) || votes[0].Type != "EventTriggered" || votes[0].Date != source.Date
                || votes.Any(h => !Private(h) || !h.RelatedEntityIds.SequenceEqual([e.Id.Value,group,source.Id.Value]))
                || age < 0 || e.ResolvedOn > world.CurrentDate || (e.ResolvedOn == null
                    ? e.SelectedChoiceId != null || age >= StandReturn.Window
                    : votes[1].Date != e.ResolvedOn || (e.SelectedChoiceId == null
                        ? age != StandReturn.Window || votes[1].Type != "EventSuperseded"
                        : option == null || age >= StandReturn.Window || votes[1].Type != "EventResolved"
                            || votes[1].Description != $"{definition.Title}: {option.Label}.")))
                throw new InvalidDataException("Invalid return decision or closing date.");
            if (StandReturn.Due(e) is not { } due || due > world.CurrentDate) continue;
            var result = proofs.Find(h => h.Type != StandReturn.Source && h.RelatedEntityIds.FirstOrDefault() == e.Id.Value);
            if (result == null || !Private(result) || result.Date != due
                || !result.RelatedEntityIds.Take(5).SequenceEqual([e.Id.Value,group,source.Id.Value,regular,learner])
                || result.RelatedEntityIds.Count != (result.Type == StandReturn.Trained ? 6 : 5))
                throw new InvalidDataException("Missing or mistimed return outcome.");
            proofs.Remove(result);
            if (result.Type == StandReturn.Missed) continue;
            if (StandReturn.Skill(e.SelectedChoiceId) is { } skill)
            {
                var third = Visit(result.RelatedEntityIds.Last());
                if (result.Type != StandReturn.Trained || third.Venue != current.Venue || third.Outcome!.ResolvedOn <= e.ResolvedOn
                    || third.Outcome.ResolvedOn > due || !world.Characters[pair[1]].Skills.Contains(skill) || !lessons.Add((pair[1],skill)))
                    throw new InvalidDataException("Invalid return practice or missing skill.");
            }
            else if (result.Type != StandReturn.Closer) throw new InvalidDataException("Unexpected return skill.");
        }
        if (proofs.Count != 0) throw new InvalidDataException("Unexpected return receipt.");
    }
}
