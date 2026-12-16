using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateTicketGifts(WorldState world, int version)
    {
        var receipts = world.History.Count(e => e.Type is TicketGift.Given or MuseumTicket.Received);
        if (world.Career is not { TicketGifts: { } gifts } career)
        {
            if (version == TicketGiftFormatVersion || receipts != 0)
                throw new InvalidDataException("A ticket gift has no transfer record.");
            if (world.Career is { } holder && world.History.Any(e => e.Type == "MuseumExhibitionOpened"))
            {
                var onDisplay = world.History.Where(e => e.Type == "MuseumExhibitionOpened")
                    .SelectMany(e => e.RelatedEntityIds.Skip(1)).ToHashSet();
                if (holder.TicketStubs(world).Any(t => onDisplay.Contains(t.Id)))
                    throw new InvalidDataException("A private ticket was exhibited without a gift.");
            }
            return;
        }
        if (version < TicketGiftFormatVersion || gifts.Count == 0 || receipts != 2 * gifts.Count)
            throw new InvalidDataException("Incompatible ticket gift format or missing receipts.");

        var person = world.Characters[career.CharacterId];
        var index = IndexFor(world);
        var tickets = career.TicketStubs(world).ToDictionary(t => t.Id);
        var received = new Dictionary<Guid,TicketGift>();
        var objects = world.Banners.Select(b => b.Id.Value).Concat(world.Collectibles.Select(s => s.Id.Value)).ToHashSet();
        var cursor = -1;
        DateOnly? previous = null;
        foreach (var gift in gifts)
        {
            if (gift?.Stub is not { } stub || !tickets.TryGetValue(stub.Id,out var original) || original != stub ||
                !received.TryAdd(stub.Id,gift) || objects.Contains(stub.Id) ||
                gift.On < previous || gift.On < stub.Acquired || gift.On > world.CurrentDate ||
                person.Age(gift.On) < 18 || !TicketGift.Joined(gift.Standing) ||
                !world.Organizations.TryGetValue(gift.Group,out var owner) || owner.ClubId != person.ClubAffinity ||
                index.History[gift.Accession] is not [{ RestrictedTo.Count: 1, Type: MuseumTicket.Received } entry] ||
                index.History[gift.Receipt] is not [{ RestrictedTo.Count: 0, Type: TicketGift.Given } receipt] ||
                !entry.RestrictedTo.Contains(gift.Group) || entry.Date != gift.On || receipt.Date != gift.On ||
                entry.Description != gift.Exhibit().Receipt() || receipt.Description != gift.PrivateText() ||
                !entry.RelatedEntityIds.SequenceEqual(gift.Exhibit().References()) ||
                !receipt.RelatedEntityIds.SequenceEqual(gift.PrivateLinks()))
                throw new InvalidDataException("Invalid ticket evidence, owner or accession privacy.");

            // The receipt is appended immediately after intake. Check order even on a day when
            // the match, close of an earlier auction and museum activity share a calendar date.
            int filed = world.History.IndexOf(entry);
            if (filed <= cursor || filed+1 >= world.History.Count || world.History[filed+1].Id != gift.Receipt ||
                world.History.FindIndex(h => h.Id == stub.Stamp) is var stamp && (stamp < 0 || stamp >= filed) ||
                world.History.Take(filed).LastOrDefault(h => OrganizationLifecycle.IsStageRecord(h.Type) &&
                    h.RelatedEntityIds.FirstOrDefault() == gift.Group.Value)?.Type == OrganizationLifecycle.DissolvedHistoryType ||
                career.Charity?.Auctions.Any(a => a.Stub.Id == stub.Id && (a.Result == null || a.Result.Buyer != null ||
                    a.Ends() > gift.On || world.History.FindIndex(e => e.Id == a.Result.Record) >= filed)) == true)
                throw new InvalidDataException("A ticket donation conflicts with ownership or the timeline.");
            cursor = filed + 1;
            previous = gift.On;
        }

        // Existing exhibition history remains the only source of display state. A donated
        // physical object cannot be on two walls at once, even in a hand-edited save.
        var admitted = new HashSet<Guid>();
        var showing = new Dictionary<Guid,HistoricalEvent>();
        foreach (var h in world.History)
        {
            if (h.Type == MuseumTicket.Received) admitted.Add(h.RelatedEntityIds.ElementAt(1));
            if (h.Type == "MuseumExhibitionOpened")
            {
                foreach (var id in h.RelatedEntityIds.Skip(1).Where(tickets.ContainsKey))
                {
                    if (!admitted.Contains(id) || !received.TryGetValue(id,out var gift) || h.Date < gift.On ||
                        h.Date > world.CurrentDate || h.RestrictedTo is not { Count: 1 } ||
                        !h.RestrictedTo.Contains(gift.Group) || h.RelatedEntityIds.First() != gift.Group.Value ||
                        !showing.TryAdd(id,h))
                        throw new InvalidDataException("A museum exhibited a ticket it did not hold.");
                }
            }
            else if (h.Type == "MuseumExhibitionClosed" && h.RelatedEntityIds.Count == 2)
            {
                foreach (var pair in showing.Where(p => p.Value.Id.Value == h.RelatedEntityIds.Last()).ToArray())
                {
                    var owner = received[pair.Key].Group;
                    if (h.Date < pair.Value.Date || h.Date > world.CurrentDate || h.RestrictedTo is not { Count: 1 } ||
                        !h.RestrictedTo.Contains(owner) || h.RelatedEntityIds.First() != owner.Value)
                        throw new InvalidDataException("A ticket exhibit closed outside its own register.");
                    showing.Remove(pair.Key);
                }
            }
        }
    }
}
