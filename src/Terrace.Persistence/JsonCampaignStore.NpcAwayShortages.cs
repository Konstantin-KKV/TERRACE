using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    // The live season review reads these private records to decide who can
    // leave. A left-behind list alone is not evidence of a shortage: it can
    // also include a boycott or an entry restriction. Never create missing
    // records on import or replace the named subset with the whole list.
    private static void ValidateNpcAwayShortages(WorldState world)
    {
        const string shortage = "NpcAwaySeatShortage";
        const string departure = "NpcAwayMemberLeft";
        const string given = "NpcAwaySeatGiven";
        const string kept = "NpcAwaySeatKept";
        if (!world.History.Any(h => h.Type is shortage or departure or given or kept or PeerTravel.Evidence)) return;
        var index = IndexFor(world);
        var seasons = world.Seasons.ToDictionary(s => s.Id.Value);
        var plans = world.MatchdayPlans.Where(p => p.Outcome is not null).ToLookup(p => p.Outcome!.HistoryId.Value);
        var paidJourneys = world.MatchdayPlans.Where(p => p.Outcome != null && p.Venue == MatchdayVenue.Away
            && p.Cancellation == null && p.Cost > 0).ToLookup(p => p.OrganizationId, p => p.Outcome!);
        var reported = new HashSet<Guid>();
        var departures = new HashSet<(OrganizationId, Guid)>();
        var initiatives = new HashSet<(OrganizationId, Guid)>();
        var exits = new Dictionary<Guid, (OrganizationId Group, DateOnly Day)>();
        var incidents = new Dictionary<Guid, (OrganizationId Group, Guid Season, DateOnly Day, HashSet<Guid> Excluded, MatchdayOutcome Trip)>();
        for (int i = 0; i < world.History.Count; i++)
        {
            var record = world.History[i];
            if (record.Type is not (shortage or departure or given or kept or PeerTravel.Evidence)) continue;
            if (record.Id.Value == Guid.Empty || index.History[record.Id].Count != 1
                || record.Date > world.CurrentDate || record.RestrictedTo is not { Count: 1 }
                || record.RelatedEntityIds is not { Count: >= 4 })
                throw new InvalidDataException("A private away seat record has invalid history or visibility.");
            var ids = record.RelatedEntityIds.ToArray();
            var group = new OrganizationId(ids[0]);
            if (!record.RestrictedTo.Contains(group) || !world.Organizations.ContainsKey(group))
                throw new InvalidDataException("A private away seat record has the wrong organization.");

            if (record.Type == PeerTravel.Evidence)
            {
                // Both earlier vehicles carried the person now waiting, while the
                // new passenger had no intervening paid journey. Roles can change
                // later. Check only what the three actual allocations witnessed.
                if (ids.Length != 6 || record.Id != PeerTravel.Identity(ids) || ids[2] == ids[3]
                    || i == 0 || !incidents.TryGetValue(world.History[i - 1].Id.Value, out var today)
                    || today.Group != group || today.Day != record.Date || today.Trip.HistoryId.Value != ids[1]
                    || !today.Excluded.Contains(ids[3]) || !today.Trip.Attendees.Contains(new CharacterId(ids[2]))
                    || !incidents.TryGetValue(ids[4], out var latest) || !incidents.TryGetValue(ids[5], out var past)
                    || latest.Group != group || past.Group != group || latest.Day >= today.Day
                    || past.Day >= latest.Day || today.Day.DayNumber - past.Day.DayNumber > 366
                    || !past.Excluded.Contains(ids[2]) || !latest.Excluded.Contains(ids[2])
                    || !past.Trip.Attendees.Contains(new CharacterId(ids[3]))
                    || !latest.Trip.Attendees.Contains(new CharacterId(ids[3]))
                    || paidJourneys[group].Any(t => t.ResolvedOn > past.Day && t.ResolvedOn < today.Day
                        && t.Attendees.Contains(new CharacterId(ids[2]))))
                    throw new InvalidDataException("A peer allocation disagrees with the three private vehicle lists.");
                continue;
            }

            if (record.Type != departure)
            {
                if (!seasons.TryGetValue(ids[1], out var season)
                    || plans[ids[2]].ToArray() is not [var plan] || plan.OrganizationId != group
                    || plan.Venue != MatchdayVenue.Away || plan.Cancellation is not null
                    || plan.Outcome is not { } result || result.ResolvedOn != record.Date
                    || plan.Capacity is not > 0 || result.Attendance != plan.Capacity
                    || !season.FixtureIds.Contains(plan.FixtureId)
                    || index.Fixtures[plan.FixtureId] is not [{ Kind: FootballFixtureKind.Club, Result: not null } fixture]
                    || fixture.Date != record.Date || plan.ConfirmedOn >= fixture.Date
                    || index.History[result.HistoryId] is not [{ Type: "MatchdayOutcome" } outcome]
                    || outcome.Date != record.Date || outcome.RelatedEntityIds is not { } related
                    || !related.Contains(plan.Id.Value) || !related.Contains(plan.FixtureId.Value) || !related.Contains(group.Value)
                    || index.Transactions[plan.TransactionId] is not [{ Category: AwayTravelLedgerCategory } payment]
                    || payment.Source != group.Value.ToString() || payment.Amount != -plan.Cost
                    || plan.Cost <= 0 || payment.Date != plan.ConfirmedOn)
                    throw new InvalidDataException("An away seat shortage lacks a matching full, paid trip.");

                if (record.Type is given or kept)
                {
                    // A later promotion or departure must not invalidate an
                    // honest offer. Verify the receipts and actual passengers.
                    if (ids.Length != (record.Type == given ? 8 : 9) || !initiatives.Add((group, ids[1]))
                        || ids[3] == ids[4] || !world.Characters.ContainsKey(new CharacterId(ids[3]))
                        || !world.Characters.ContainsKey(new CharacterId(ids[4]))
                        || !exits.TryGetValue(ids[5], out var exit) || exit.Group != group || exit.Day.Year <= record.Date.Year - 5
                        || !incidents.TryGetValue(ids[6], out var recent) || !incidents.TryGetValue(ids[7], out var earlier)
                        || recent.Group != group || earlier.Group != group || recent.Season == earlier.Season
                        || recent.Day <= exit.Day || recent.Day.Year >= record.Date.Year
                        || earlier.Day >= recent.Day || earlier.Day.Year <= record.Date.Year - 5
                        || !recent.Excluded.Contains(ids[4]) || !earlier.Excluded.Contains(ids[4])
                        || !recent.Trip.Attendees.Concat(earlier.Trip.Attendees).Contains(new CharacterId(ids[3]))
                        || i == 0 || world.History[i - 1].Id != result.HistoryId
                            && !(world.History[i - 1] is { Type: shortage } current && current.RelatedEntityIds.ElementAt(2) == ids[2]))
                        throw new InvalidDataException("An away seat decision lacks its prior departure, shortages or returning witness.");
                    var organizer = new CharacterId(ids[3]);
                    var member = new CharacterId(ids[4]);
                    if (record.Type == given
                        ? !result.Attendees.Contains(member) || result.LeftBehind.Contains(member)
                            || result.Attendees.Contains(organizer) || result.LeftBehind.Contains(organizer)
                        : !result.Attendees.Contains(organizer) || !result.LeftBehind.Contains(member)
                            || !incidents.TryGetValue(ids[8], out var own) || own.Group != group || own.Day >= record.Date
                            || own.Day.Year <= record.Date.Year - 5 || !own.Excluded.Contains(ids[3])
                            || !incidents.TryGetValue(world.History[i - 1].Id.Value, out var denied) || !denied.Excluded.Contains(ids[4]))
                        throw new InvalidDataException("An away seat decision disagrees with the trip or the organizer's own exclusion.");
                    continue;
                }

                var excluded = ids.Skip(3).ToHashSet();
                if (!reported.Add(ids[2]) || excluded.Count != ids.Length - 3 || excluded.Any(id => !world.Characters.ContainsKey(new CharacterId(id)))
                    || !excluded.IsSubsetOf(result.LeftBehind.Select(id => id.Value))
                    || excluded.Overlaps(result.Attendees.Select(id => id.Value)))
                    throw new InvalidDataException("An away seat shortage names invalid or attending members.");
                incidents.Add(record.Id.Value, (group, ids[1], record.Date, excluded, result));
                continue;
            }

            // An exit cites one prior shortage per season, including the
            // season just closed. Later changes of membership remain valid.
            if (ids.Length < 6 || !seasons.TryGetValue(ids[2], out var closed) || closed.CompletedOn != record.Date
                || !departures.Add((group, ids[2])) || i + 1 >= world.History.Count
                || world.History[i + 1] is not { Type: "MembershipChanged" } change || change.Date != record.Date
                || change.RelatedEntityIds is null || !change.RelatedEntityIds.SequenceEqual([ids[1], ids[0]]))
                throw new InvalidDataException("An away seat departure lacks a matching season or membership change.");
            var missed = new HashSet<Guid>();
            foreach (var incidentId in ids.Skip(3))
                if (!incidents.TryGetValue(incidentId, out var incident) || incident.Group != group
                    || incident.Day > record.Date || incident.Day.Year <= record.Date.Year - 5
                    || !incident.Excluded.Contains(ids[1]) || !missed.Add(incident.Season))
                    throw new InvalidDataException("An away seat departure cites invalid or repeated shortages.");
            if (!missed.Contains(ids[2]))
                throw new InvalidDataException("An away seat departure lacks a shortage in the current season.");
            exits.Add(record.Id.Value, (group, record.Date));
        }
    }
}
