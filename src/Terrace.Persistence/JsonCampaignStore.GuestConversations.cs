using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static void ValidateGuestConversations(WorldState world)
    {
        var notices = world.History.Count(h => h.Type == GuestConversation.Evidence);
        var meetings = (world.Career?.Commitments ?? []).Where(c => c.Kind == CareerCommitmentKind.MeetSupporter && c.Subject != null).ToList();
        if (meetings.Count != notices) throw new InvalidDataException("A private guest conversation is missing.");
        if (notices == 0) return;
        var career = world.Career!;
        var index = IndexFor(world);
        var visits = world.PassportStamps.ToLookup(s => (s.FixtureId.Value, s.CharacterId));
        var previous = new Dictionary<CharacterId, DateOnly>();
        foreach (var meeting in meetings)
        {
            if (meeting.Counterpart is not { } guest || meeting.Subject is not { } game || meeting.OrganizationId is not { } group
                || meeting.Hours != GuestConversation.Hours || !world.GuestSectors.ContainsKey(new FixtureId(game))
                || visits[(game, career.CharacterId)].SingleOrDefault() is not { Venue: MatchdayVenue.Away } actor
                || visits[(game, guest)].SingleOrDefault() is not { Venue: MatchdayVenue.Away } witness
                || actor.Date != witness.Date || actor.Date < career.StartedOn || witness.OrganizationId != group
                || meeting.On.DayNumber - actor.Date.DayNumber is < 1 or > GuestConversation.Days
                || index.History[meeting.RecordId] is not [{ RestrictedTo.Count: 0 } note]
                || note.RelatedEntityIds.Count is not (6 or 7))
                throw new InvalidDataException("Missing shared visit, witness or private time.");
            var proof = new GuestConversation(actor, witness);
            if (previous.TryGetValue(guest, out var prior))
            {
                var source = new EventId(note.RelatedEntityIds.Last());
                if (prior >= actor.Date || note.RelatedEntityIds.Count != 7 ||
                    (career.Duties?.Any(d => d.Kind == CareerDutyKind.ArrangeTravel && d.Record == source
                        && d.Group == group && d.Subject == witness.PlanId?.Value && d.Day > prior && d.Day < actor.Date) != true
                    && career.Keepsakes?.Any(k => k.HistoryId == source && k.FixtureId.Value == game && k.FiledOn <= meeting.On) != true))
                    throw new InvalidDataException("Missing later journey, shared duty or album source.");
                proof = proof with { Source = source };
            }
            if (!note.RelatedEntityIds.SequenceEqual(proof.References()) || proof.Receipt(meeting.On) != meeting.RecordId)
                throw new InvalidDataException("Changed private meeting receipt.");
            previous[guest] = meeting.On;
        }
    }
}
