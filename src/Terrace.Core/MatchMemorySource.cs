using System.Security.Cryptography;
using System.Text.Json;

namespace Terrace.Core;

public enum MatchMemoryKind { Welcome, Interval, Display, Voices, ReturnVisit }

/// <summary>One witnessed moment on a stamped match day. A public performance
/// can be remembered without claiming the spectator was one of its performers.</summary>
public sealed record MatchMemorySource(MatchMemoryKind Kind, EventId Record, FixtureId Fixture,
    EventId Stamp, EventId Score)
{
    public const string Evidence = "MatchMemoryAttached";

    public static IReadOnlyList<MatchMemorySource> Available(WorldState w, CharacterId holder, FixtureId game) =>
        AvailableForPages(w, holder, new HashSet<FixtureId> { game });

    // The second admission on one through ticket is still the same trip.
    // Keep an earlier visit even when the traveller has since changed groups.
    public static IReadOnlyDictionary<FixtureId, PassportStamp> EarlierTrips(WorldState w, PersonalCareer career)
    {
        var visits = w.PassportStamps.Where(s => s.CharacterId == career.CharacterId &&
            s.Venue == MatchdayVenue.Away && s.Date >= career.StartedOn && s.Date <= w.CurrentDate)
            .OrderBy(s => s.Date).ThenBy(s => s.FixtureId.Value).ToArray();
        var result = new Dictionary<FixtureId, PassportStamp>();
        if (visits.Length < 2) return result;
        var through = new Dictionary<FixtureId,FixtureId>();
        PersonalTrip? first = null;
        foreach (var t in career.Trips)
        {
            if (t.Travel == PersonalTravel.AwayReturn && first is { Travel: PersonalTravel.AwayFirst } &&
                t.BookedOn == first.BookedOn && t.Result == PersonalTripResult.Attended &&
                first.Result == PersonalTripResult.Attended)
                through[t.FixtureId] = first.FixtureId;
            first = t;
        }
        var previous = new Dictionary<(ClubId, string, string),PassportStamp>();
        foreach (var stamp in visits)
        {
            var key = (stamp.HostClubId,stamp.City,stamp.Ground);
            if (previous.TryGetValue(key,out var prior) && prior.Date < stamp.Date)
            {
                if (through.TryGetValue(stamp.FixtureId,out var paired) && prior.FixtureId == paired)
                {
                    if (result.TryGetValue(paired,out var earlier)) result.Add(stamp.FixtureId,earlier);
                }
                else result.Add(stamp.FixtureId,prior);
            }
            previous[key] = stamp;
        }
        return result;
    }

    // Load validation can check an entire album in one pass over the history.
    // Do not filter old memories by the current UI mode or current memberships.
    public static IReadOnlyList<MatchMemorySource> AvailableForPages(WorldState w, CharacterId holder,
        IReadOnlySet<FixtureId> games)
    {
        if (games.Count == 0 || w.Career is not { } career || career.CharacterId != holder) return [];
        var stamps = w.PassportStamps.Where(s => games.Contains(s.FixtureId))
            .ToDictionary(s => (s.FixtureId, s.CharacterId));
        var matches = w.Fixtures.Where(f => games.Contains(f.Id) && f.Result != null &&
            f.Date >= career.StartedOn && f.Date <= w.CurrentDate &&
            stamps.TryGetValue((f.Id, holder), out var stamp) && stamp.Date == f.Date && stamp.HostClubId == f.HomeClubId)
            .ToArray();
        if (matches.Length == 0) return [];

        var earlier = matches.Any(f => stamps[(f.Id,holder)].Venue == MatchdayVenue.Away)
            ? EarlierTrips(w,career) : null;
        var days = matches.Select(f => f.Date).ToHashSet();
        var records = w.History.Where(h => days.Contains(h.Date) && h.Type is
            "FixtureResult" or "MatchdayOutcome" or "PersonalTripResolved" or "ChoreographyOutcome" or
            "ChantPerformance" or WelcomeShift.Settlement or IntervalMeeting.Settlement).ToArray();
        var facts = records.ToLookup(h => h.Id);
        var scores = records.Where(h => h.Type == "FixtureResult" && h.RestrictedTo == null)
            .ToLookup(h => h.RelatedEntityIds.FirstOrDefault());
        var trips = career.Trips.Where(t => games.Contains(t.FixtureId)).ToLookup(t => t.FixtureId);
        var displays = w.Choreographies.Where(c => games.Contains(c.FixtureId)).ToLookup(c => c.FixtureId);
        var chants = w.ChantPlans.Where(c => games.Contains(c.FixtureId)).ToLookup(c => c.FixtureId);
        var sources = new List<MatchMemorySource>();
        foreach (var game in matches)
        {
            var id = game.Id;
            var stamp = stamps[(id, holder)];
            if (scores[id.Value].ToArray() is not [var score] || score.Date != game.Date ||
                !score.RelatedEntityIds.SequenceEqual([id.Value, game.HomeClubId.Value, game.AwayClubId.Value]) ||
                facts[stamp.HistoryId].ToArray() is not [var entry] || entry.Date != game.Date) continue;

            var ticket = trips[id].FirstOrDefault();
            if (stamp.PersonalTripId is { } own)
            {
                if (ticket is not { Result: PersonalTripResult.Attended } || ticket.Id != own ||
                    ticket.OutcomeId != entry.Id || entry.Type != "PersonalTripResolved" ||
                    !entry.RelatedEntityIds.SequenceEqual([own.Value, id.Value, holder.Value])) continue;
            }
            else if (stamp.PlanId is not { } plan || stamp.OrganizationId is not { } group ||
                entry.Type != "MatchdayOutcome" ||
                !entry.RelatedEntityIds.SequenceEqual([plan.Value, group.Value, id.Value, score.Id.Value])) continue;

            if (earlier != null && earlier.TryGetValue(id,out var prior))
                sources.Add(new(MatchMemoryKind.ReturnVisit,prior.HistoryId,id,stamp.HistoryId,score.Id));

            void Private(MatchMemoryKind kind, HistoricalEvent expected)
            {
                if (facts[expected.Id].ToArray() is [{ RestrictedTo: { Count: 0 } } fact] &&
                    fact.Type == expected.Type && fact.Date == game.Date && fact.Description == expected.Description &&
                    fact.Provenance == expected.Provenance && fact.RelatedEntityIds.SequenceEqual(expected.RelatedEntityIds))
                    sources.Add(new(kind, fact.Id, id, stamp.HistoryId, score.Id));
            }

            if (ticket?.Welcome is { End.Result: WelcomeResult.Served } duty &&
                duty.MatchDay == game.Date && duty.End.Day == game.Date &&
                stamp.PersonalTripId == ticket.Id && duty.End.Source == stamp.HistoryId)
                Private(MatchMemoryKind.Welcome, duty.Evidence(holder, ticket, true));

            if (ticket?.Interval is { End.Result: IntervalResult.Met } talk && talk.MatchDay == game.Date &&
                talk.End.Day == game.Date && talk.End.Source == ticket.OutcomeId && talk.End.HolderStamp == stamp.HistoryId &&
                talk.Peer != holder && stamps.TryGetValue((id, talk.Peer), out var peer) &&
                peer.Date == game.Date && peer.PlanId == talk.Plan && peer.OrganizationId == talk.Group &&
                peer.Venue == stamp.Venue && talk.End.PeerStamp == peer.HistoryId)
                Private(MatchMemoryKind.Interval, talk.Evidence(holder, ticket, true));

            // Same public source rules as OfficialPressFile, additionally binding
            // each performance to this score rather than a matching calendar date.
            void Public(MatchMemoryKind kind, EventId source, string type, Guid action, OrganizationId organizer)
            {
                if (facts[source].ToArray() is [{ RestrictedTo: null } fact] && fact.Type == type &&
                    fact.Date == game.Date && fact.RelatedEntityIds.Take(4)
                        .SequenceEqual([action, organizer.Value, id.Value, score.Id.Value]))
                    sources.Add(new(kind, source, id, stamp.HistoryId, score.Id));
            }

            foreach (var c in displays[id])
                if (c.Cancellation == null && c.Outcome is { Participants: > 0,
                    Result: ChoreographyResult.Complete or ChoreographyResult.Partial } show && show.ResolvedOn == game.Date)
                    Public(MatchMemoryKind.Display, show.HistoryId, "ChoreographyOutcome", c.Id.Value, c.OrganizationId);
            foreach (var c in chants[id])
                if (c.Outcome is { Voices.Count: > 0, Performance: ChantPerformance.Coordinated or
                    ChantPerformance.Fragmented } song && song.PerformedOn == game.Date)
                    Public(MatchMemoryKind.Voices, song.HistoryId, "ChantPerformance", c.Id.Value, c.OrganizationId);
        }
        return sources;
    }

    public HistoricalEvent Filing(CharacterId owner, PassportKeepsake page)
    {
        Guid[] keys = [owner.Value, page.HistoryId.Value, Fixture.Value, Stamp.Value, Score.Value, Record.Value];
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new { Evidence, keys, Kind, page.FiledOn, Album = page.Kind, page.Caption });
        var id = new EventId(new Guid(SHA256.HashData(bytes).AsSpan(0, 16)));
        return new HistoricalEvent(id, page.FiledOn, Evidence, Kind.ToString(), keys) { RestrictedTo = [] };
    }
}
