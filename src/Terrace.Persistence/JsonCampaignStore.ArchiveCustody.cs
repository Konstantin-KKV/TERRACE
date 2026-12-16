using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateArchiveCustody(WorldState world)
    {
        var key = ArchiveCustody.Key;
        var offers = world.TriggeredEvents.Where(e => e.DefinitionId == key).ToArray();
        var receipts = world.History.Where(h => h.Type is ArchiveCustody.Found or ArchiveCustody.Paid
            or ArchiveCustody.Taught or ArchiveCustody.Lost).ToList();
        var charges = world.Transactions.Where(t => t.Category == ArchiveCustody.Expense).ToList();
        if (world.EventDefinitions.Any(p => p.Value.Trigger == EventTriggerKind.ArchiveCustody && p.Key != key))
            throw new InvalidDataException("Unknown archive custody terms.");
        if (world.EventDefinitions.TryGetValue(key,out var definition) ? !ArchiveCustody.Matches(definition) || offers.Length == 0
            : offers.Length != 0)
            throw new InvalidDataException("Missing or altered archive choice.");
        var owners = new HashSet<OrganizationId>();
        foreach (var e in offers)
        {
            var owner = e.OrganizationId;
            var id = e.Id.Value;
            var source = e.TriggeringHistoryId;
            var found = receipts.FirstOrDefault(h => h.Id == source && h.Type == ArchiveCustody.Found);
            bool Local(HistoricalEvent h) => h.RestrictedTo is { Count: 1 } && h.RestrictedTo.Contains(owner);
            if (!owners.Add(owner) || id == Guid.Empty || world.TriggeredEvents.Count(x => x.Id == e.Id) != 1
                || e.CounterpartOrganizationId != null || e.EligibleCharacters.Count != 2 || found == null
                || !Local(found) || found.Date != e.TriggeredOn || found.RelatedEntityIds.Count != 5
                || e.TriggeredOn.Year <= ArchiveCustody.Years || e.TriggeredOn > world.CurrentDate
                || e.TriggeredOn.DayNumber > DateOnly.MaxValue.DayNumber - ArchiveCustody.Delay - ArchiveCustody.Window)
                throw new InvalidDataException("Missing or repeated archive witness.");
            receipts.Remove(found);
            var pair = e.EligibleCharacters;
            var book = world.Collectibles.FirstOrDefault(c => c.Id.Value == found.RelatedEntityIds.ElementAt(1));
            var first = world.CommunityEvents.FirstOrDefault(m => m.Id == book?.SourceEventId);
            var meeting = world.CommunityEvents.FirstOrDefault(m => m.Id.Value == found.RelatedEntityIds.ElementAt(2));
            bool borrowed=book?.OwnerId!=owner && first!=null && world.CanBorrowProgramme(owner,first,found.Date) &&
                pair[0]==PrintResidency.Guest && pair[1]==MillhavenArchive.Applicant;
            if (book==null || book.OwnerId!=owner && !borrowed || book.AcquiredOn > found.Date.AddYears(-ArchiveCustody.Years)
                || first?.Kind != CommunityEventKind.Culture || first.Outcome?.CollectibleId != book.Id
                || !first.Outcome.Participants.Contains(pair[0]) || first.Outcome.Participants.Contains(pair[1])
                || meeting?.OrganizationId != owner || meeting.EventDate != found.Date || meeting.Kind != CommunityEventKind.Culture
                || meeting.Outcome is not { Result: CommunityEventResult.Completed } today
                || !pair.All(today.Participants.Contains) || !pair.All(world.Characters.ContainsKey)
                || world.Characters[pair[1]].Age(found.Date) < 18 || world.Characters[pair[0]].Age(world.Characters[pair[1]].BirthDate) < 16
                || !found.RelatedEntityIds.SequenceEqual([owner.Value,book.Id.Value,meeting.Id.Value,pair[0].Value,pair[1].Value]))
                throw new InvalidDataException("Custody needs the original programme, its witness and a new learner.");

            var records = IndexFor(world).Minutes(id);
            var option = definition!.Choices.FirstOrDefault(c => c.Id == e.SelectedChoiceId);
            var days = (e.ResolvedOn ?? world.CurrentDate).DayNumber - found.Date.DayNumber;
            if (records.Length != (e.ResolvedOn == null ? 1 : 2) || days < 0 || e.ResolvedOn > world.CurrentDate
                || records.Any(h => !Local(h) || !h.RelatedEntityIds.SequenceEqual([id,owner.Value,source.Value]))
                || records[0].Type != "EventTriggered" || records[0].Date != found.Date
                || (e.ResolvedOn == null ? e.SelectedChoiceId != null || days >= ArchiveCustody.Window
                    : records[1].Date != e.ResolvedOn || (e.SelectedChoiceId == null
                        ? days != ArchiveCustody.Window || records[1].Type != "EventSuperseded"
                        : option == null || days >= ArchiveCustody.Window || records[1].Type != "EventResolved"
                            || records[1].Description != $"{ArchiveCustody.Title}: {option.Label}.")))
                throw new InvalidDataException("Invalid archive decision.");
            if (e.ResolvedOn is not { } on || ArchiveCustody.Skill(e.SelectedChoiceId) is not { } skill) continue;
            if (e.SelectedChoiceId == ArchiveCustody.Copy)
            {
                var payment = receipts.FirstOrDefault(h => h.Type == ArchiveCustody.Paid && h.RelatedEntityIds.FirstOrDefault() == id);
                if (payment == null || !Local(payment) || payment.Date != on || payment.RelatedEntityIds.Count != 4
                    || !payment.RelatedEntityIds.Take(3).SequenceEqual([id,owner.Value,source.Value])
                    || charges.RemoveAll(t => t.Id == payment.RelatedEntityIds.ElementAt(3) && t.Amount == -ArchiveCustody.Cost
                        && t.Date == on && t.Source == owner.Value.ToString() && t.Destination == ArchiveCustody.Expense) != 1)
                    throw new InvalidDataException("Missing archive copy payment.");
                receipts.Remove(payment);
            }
            var due = on.AddDays(ArchiveCustody.Delay);
            if (due > world.CurrentDate) continue;
            var result = receipts.FirstOrDefault(h => h.Type is ArchiveCustody.Taught or ArchiveCustody.Lost
                && h.RelatedEntityIds.FirstOrDefault() == id);
            if (result == null || !Local(result) || result.Date != due
                || !result.RelatedEntityIds.SequenceEqual([id,owner.Value,source.Value,pair[0].Value,pair[1].Value])
                || result.Type == ArchiveCustody.Taught && !world.Characters[pair[1]].Skills.Contains(skill))
                throw new InvalidDataException("Missing or invalid archive lesson.");
            receipts.Remove(result);
        }
        if (receipts.Count != 0 || charges.Count != 0) throw new InvalidDataException("Orphaned archive custody records.");
    }
}
