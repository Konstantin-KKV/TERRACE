using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // Matchday, gathering and fanzine loaders run first. Resolve each annual receipt
    // against those objects, not a calendar counter or text in the archive.
    private static void ValidateGroupService(WorldState world,int version)
    {
        var index = IndexFor(world);
        var generations = world.History.Where(h => h.Type == MatchChronicle.Link).ToList();
        if (generations.Count > 0 ? version < MatchChronicleFormatVersion : version == MatchChronicleFormatVersion)
            throw new InvalidDataException("A mixed match record needs a compatible format and witness sheet.");
        var offers = world.TriggeredEvents.Where(e => e.DefinitionId == GroupService.Key).ToList();
        var proofs = world.History.Where(h => h.Type is GroupService.Source or GroupService.Paid or GroupService.Taught).ToList();
        var charges = world.Transactions.Where(t => t.Category == GroupService.Expense).ToList();
        foreach (var d in world.EventDefinitions.Values.Where(d => d.Id == GroupService.Key || d.Trigger == EventTriggerKind.GroupService))
            if (!GroupService.Matches(d) || offers.Count == 0) throw new InvalidDataException("Invalid service milestone terms.");

        var awarded = new HashSet<(OrganizationId,int)>();
        var lessons = new HashSet<(CharacterId,CharacterSkill)>();
        foreach (var e in offers)
        {
            var owner = e.OrganizationId;
            var id = e.Id.Value;
            bool IsPrivate(HistoricalEvent h) => h.RestrictedTo is { Count: 1 } && h.RestrictedTo.Contains(owner)
                && index.History[h.Id].Count == 1;
            var source = proofs.Find(h => h.Id == e.TriggeringHistoryId && h.Type == GroupService.Source);
            if (source == null || !IsPrivate(source) || source.Date != e.TriggeredOn || e.TriggeredOn > world.CurrentDate
                || e.TriggeredOn.DayNumber > DateOnly.MaxValue.DayNumber - GroupService.Window
                || !world.Organizations.TryGetValue(owner,out var group) || e.CounterpartOrganizationId != null
                || id == Guid.Empty || world.TriggeredEvents.Count(i => i.Id == e.Id) != 1
                || !world.EventDefinitions.TryGetValue(e.DefinitionId,out var definition)
                || e.EligibleCharacters.Count > 1 || e.EligibleCharacters.Any(c => !world.Characters.TryGetValue(c,out var person)
                    || person.Age(e.TriggeredOn) is < 18 or > 35 || person.ClubAffinity != group.ClubId || person.SteppedBackOn < e.TriggeredOn)
                || GroupService.ForOffer(world,e) is not { } m || !awarded.Add((owner,m.Years))
                || !source.RelatedEntityIds.SequenceEqual([owner.Value,..m.Records.Select(r => r.Value),..e.EligibleCharacters.Select(c => c.Value)]))
                throw new InvalidDataException("Unproven or repeated service milestone.");
            proofs.Remove(source);
            if (m.Chronicle is { } book)
            {
                var link = generations.Find(h => h.RelatedEntityIds.ElementAtOrDefault(1) == source.Id.Value);
                if (link == null || !IsPrivate(link) || link.Date != source.Date || link.Description != MatchChronicle.Caption ||
                    link.Provenance != DataProvenance.Simulated || link.Id.Value == Guid.Empty ||
                    e.EligibleCharacters.Any(person => person != book.Newcomer) ||
                    !link.RelatedEntityIds.SequenceEqual(book.References(owner,source.Id)))
                    throw new InvalidDataException("Attendance does not support this intergenerational match record.");
                generations.Remove(link);
            }
            if (m.Kind is ServiceKind.Home or ServiceKind.Away or ServiceKind.MatchArchive)
                foreach (var receipt in m.Records)
                {
                    var plan = index.Visit(receipt.Value);
                    if (plan == null || !PaidVisit(index,plan,owner,receipt.Value))
                        throw new InvalidDataException("Missing confirmed service visit.");
                }

            var votes = IndexFor(world).Minutes(id);
            Guid[] links = [id,owner.Value,source.Id.Value];
            var option = definition.Choices.FirstOrDefault(c => c.Id == e.SelectedChoiceId);
            var age = (e.ResolvedOn ?? world.CurrentDate).DayNumber - e.TriggeredOn.DayNumber;
            if (votes.Length != (e.ResolvedOn == null ? 1 : 2) || votes[0].Type != "EventTriggered" || votes[0].Date != source.Date
                || votes.Any(h => !IsPrivate(h) || !h.RelatedEntityIds.SequenceEqual(links))
                || age < 0 || e.ResolvedOn > world.CurrentDate || (e.ResolvedOn == null
                    ? e.SelectedChoiceId != null || age >= GroupService.Window
                    : votes[1].Date != e.ResolvedOn || (e.SelectedChoiceId == null
                        ? age != GroupService.Window || votes[1].Type != "EventSuperseded"
                        : option == null || age >= GroupService.Window || votes[1].Type != "EventResolved"
                            || votes[1].Description != $"{definition.Title}: {option.Label}.")))
                throw new InvalidDataException("Invalid service decision or closing date.");
            if (e.SelectedChoiceId is null or GroupService.Decline) continue;
            var print = e.SelectedChoiceId == GroupService.Print;
            var receiptType = print ? GroupService.Paid : GroupService.Taught;
            var result = proofs.Find(h => h.Type == receiptType && h.RelatedEntityIds.FirstOrDefault() == id);
            if (result == null || !IsPrivate(result) || result.Date != e.ResolvedOn
                || result.RelatedEntityIds.Count != 4 || !result.RelatedEntityIds.Take(3).SequenceEqual(links))
                throw new InvalidDataException("Missing milestone receipt.");
            var effect = result.RelatedEntityIds.Last();
            if (print)
            {
                if (effect == Guid.Empty || index.Transactions[effect].Count != 1 || charges.RemoveAll(t =>
                    t.Id == effect && t.Amount == -GroupService.Cost && t.Date == e.ResolvedOn
                    && t.Source == owner.Value.ToString() && t.Destination == GroupService.Expense) != 1)
                    throw new InvalidDataException("Missing anniversary printing charge.");
            }
            else if (e.EligibleCharacters is not [var person] || effect != person.Value
                || world.Characters[person].Age(result.Date) > 35 || world.Characters[person].SteppedBackOn < result.Date
                || !world.Characters[person].Skills.Contains(m.Skill) || !lessons.Add((person,m.Skill)))
                throw new InvalidDataException("Invalid handover of service.");
            proofs.Remove(result);
        }
        if (generations.Count != 0 || charges.Count != 0 || proofs.Count != 0) throw new InvalidDataException("Orphaned service evidence.");
    }
}
