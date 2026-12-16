using Terrace.Core;

namespace Terrace.Simulation;

public enum GuestTopic { Introduction, TravelDuty, Album }

public sealed record GuestInvitation(GuestConversation Visit, GuestTopic Topic, string? Block)
{
    public const string Expired = "Wait for another shared trip.";
    public const string Later = "They are occupied today.";
    public const string Declined = "They prefer not to meet.";
    public const string Local = "You are in different towns.";
    public const string Familiar = "They would like another shared visit first.";
    public const string Previous = "You already talked about this match.";
    public const string Notes = "They will compare notes after you file a keepsake from this match.";
}

public sealed partial class CampaignSimulator
{
    // One look at recent actual admissions for the whole panel. Private purchases and unconfirmed
    // names never enter this index. A preview consumes no ids and grants no knowledge of hidden ties.
    private Dictionary<CharacterId, GuestInvitation> GuestInvitations(PersonalCareer career, Organization group)
    {
        var offers = new Dictionary<CharacterId, GuestInvitation>();
        if (_world.GuestSectors.Count == 0) return offers;
        var actor = career.CharacterId;
        var today = _world.CurrentDate;
        var visits = _world.PassportStamps.Where(s => s.CharacterId == actor && s.Date >= career.StartedOn &&
            s.Venue == MatchdayVenue.Away && _world.GuestSectors.ContainsKey(s.FixtureId)).ToDictionary(s => s.FixtureId);
        if (visits.Count == 0) return offers;
        var busy = _world.PassportStamps.Where(s => s.Date == today).Select(s => s.CharacterId).ToHashSet();
        foreach (var e in _world.CommunityEvents)
            if (e.Outcome is { Result: CommunityEventResult.Completed } held && held.Date == today)
                busy.UnionWith(held.Participants);
        var contacts = _world.PassportStamps.Where(s => s.OrganizationId == group.Id && s.CharacterId != actor &&
            s.Venue == MatchdayVenue.Away && visits.ContainsKey(s.FixtureId)).GroupBy(s => s.CharacterId);
        foreach (var history in contacts)
        {
            var guest = history.Key;
            var stamp = history.MaxBy(s => s.Date)!;
            var previous = career.Commitments.FindLast(c => c.Kind == CareerCommitmentKind.MeetSupporter &&
                c.Counterpart == guest && c.Subject != null);
            var outward = TieOf(actor, guest);
            var inward = TieOf(guest, actor);
            // Earlier ordinary acquaintances keep their established interaction.
            if (previous == null && outward is { Known: true } && inward is { Known: true }) continue;
            var person = GetCharacter(guest);
            var encounter = new GuestConversation(visits[stamp.FixtureId], stamp);
            var topic = GuestTopic.Introduction;
            string? reason = null;
            if (today.DayNumber - stamp.Date.DayNumber > GuestConversation.Days) reason = GuestInvitation.Expired;
            else if (previous != null && previous.On >= stamp.Date) reason = GuestInvitation.Previous;
            else if (person.SteppedBackOn != null || outward is { Trust: < 0 } || inward is { Trust: < 0 })
                reason = GuestInvitation.Declined;
            else if (LocalityOf(person) != LocalityOf(GetCharacter(actor))) reason = GuestInvitation.Local;
            else if (busy.Contains(actor) || busy.Contains(guest)) reason = GuestInvitation.Later;
            else if (previous == null)
            {
                // Organizers and community volunteers introduce visitors. Other regulars approach
                // people they recognize from a second trip, not everyone who buys the same ticket.
                if (group.LeaderId != guest && !person.Skills.Contains(CharacterSkill.CommunityWork) &&
                    !history.Skip(1).Any()) reason = GuestInvitation.Familiar;
            }
            else if (career.Duties?.FirstOrDefault(d => d.Kind == CareerDutyKind.ArrangeTravel && d.Group == group.Id &&
                d.Subject == stamp.PlanId?.Value && d.Day > previous.On && d.Day < stamp.Date) is { } duty)
            {
                encounter = encounter with { Source = duty.Record };
                topic = GuestTopic.TravelDuty;
            }
            else if (career.Keepsakes?.Where(k => k.FixtureId == stamp.FixtureId && k.FiledOn <= today)
                .OrderByDescending(k => InterestedIn(person, k.Kind)).FirstOrDefault() is { } note)
            {
                encounter = encounter with { Source = note.HistoryId };
                topic = GuestTopic.Album;
            }
            else reason = GuestInvitation.Notes;
            offers.Add(guest, new GuestInvitation(encounter, topic, reason));
        }
        return offers;
    }

    private static bool InterestedIn(Character person, PassportKeepsakeKind kind) =>
        person.Skills.Contains(kind is PassportKeepsakeKind.TravelNotes or PassportKeepsakeKind.TicketCollection
            ? CharacterSkill.Logistics : CharacterSkill.CulturalWork);

    private string AcceptGuestInvitation(PersonalCareer career, GuestInvitation invitation)
    {
        if (invitation.Block is { } reason) throw new InvalidOperationException(reason);
        var visit = invitation.Visit;
        var actor = career.CharacterId;
        var guest = visit.Theirs.CharacterId;
        var today = _world.CurrentDate;
        var id = visit.Receipt(today);
        var group = visit.Theirs.OrganizationId!.Value;
        // A first meeting changes familiarity alone. Later recognition depends on service the
        // witness actually used or an album entry of specific interest to that person.
        int trust = 0, affinity = 0;
        var account = $"Met {Name(guest)} after the visit to {visit.Mine.Ground}.";
        if (invitation.Topic == GuestTopic.TravelDuty)
        {
            var trip = _world.MatchdayPlans.Single(p => p.Id == visit.Theirs.PlanId).Outcome!;
            if (trip.LeftBehind.Count == 0) trust = Math.Min(3, trip.Attendance);
            account = $"Reviewed the journey to {visit.Mine.Ground} with {Name(guest)}, who took that transport.";
        }
        else if (invitation.Topic == GuestTopic.Album)
        {
            var item = career.Keepsakes!.Single(k => k.HistoryId == visit.Source);
            if (InterestedIn(GetCharacter(guest), item.Kind)) affinity = 2;
            account = $"Compared memories of {visit.Mine.Ground} with {Name(guest)}.";
        }

        void Recognize(CharacterId from, CharacterId to, int trustChange, int affinityChange)
        {
            var index = _world.Relationships.FindIndex(r => r.From == from && r.To == to);
            if (index >= 0)
                _world.Relationships[index] = _world.Relationships[index].WithDelta(trustChange, affinityChange);
            else
            {
                var old = _world.SupporterBackgrounds.SelectMany(b => b.Ties).FirstOrDefault(t => t.From == from && t.To == to);
                _world.Relationships.Add(new Relationship(from, to, old?.Trust ?? 0, old?.Affinity ?? 0, true)
                    .WithDelta(trustChange, affinityChange));
            }
        }
        Recognize(actor, guest, 0, 0);
        Recognize(guest, actor, trust, affinity);
        _world.History.Add(new HistoricalEvent(id, today, GuestConversation.Evidence, account, visit.References())
            { RestrictedTo = [], Provenance = DataProvenance.Simulated });
        career.Commitments.Add(new(CareerCommitmentKind.MeetSupporter, today, GuestConversation.Hours, id, group,
            guest, visit.Mine.FixtureId.Value));
        return account;
    }
}
