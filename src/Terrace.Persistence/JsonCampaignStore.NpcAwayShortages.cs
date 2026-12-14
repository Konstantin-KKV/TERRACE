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
        if (!world.History.Any(h => h.Type is shortage or departure)) return;
        var index = IndexFor(world);
        var seasons = world.Seasons.ToDictionary(s => s.Id.Value);
        var plans = world.MatchdayPlans.Where(p => p.Outcome is not null).ToLookup(p => p.Outcome!.HistoryId.Value);
        var reported = new HashSet<Guid>();
        var departures = new HashSet<(OrganizationId, Guid)>();
        var incidents = new Dictionary<Guid, (OrganizationId Group, Guid Season, DateOnly Day, HashSet<Guid> Excluded)>();
        for (int i = 0; i < world.History.Count; i++)
        {
            var record = world.History[i];
            if (record.Type is not (shortage or departure)) continue;
            if (record.Id.Value == Guid.Empty || index.History[record.Id].Count != 1
                || record.Date > world.CurrentDate || record.RestrictedTo is not { Count: 1 }
                || record.RelatedEntityIds is not { Count: >= 4 })
                throw new InvalidDataException("A private away seat record has invalid history or visibility.");
            var ids = record.RelatedEntityIds.ToArray();
            var group = new OrganizationId(ids[0]);
            if (!record.RestrictedTo.Contains(group) || !world.Organizations.ContainsKey(group))
                throw new InvalidDataException("A private away seat record has the wrong organization.");

            if (record.Type == shortage)
            {
                if (!seasons.TryGetValue(ids[1], out var season) || !reported.Add(ids[2])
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

                var excluded = ids.Skip(3).ToHashSet();
                if (excluded.Count != ids.Length - 3 || excluded.Any(id => !world.Characters.ContainsKey(new CharacterId(id)))
                    || !excluded.IsSubsetOf(result.LeftBehind.Select(id => id.Value))
                    || excluded.Overlaps(result.Attendees.Select(id => id.Value)))
                    throw new InvalidDataException("An away seat shortage names invalid or attending members.");
                incidents.Add(record.Id.Value, (group, ids[1], record.Date, excluded));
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
        }
    }
}
