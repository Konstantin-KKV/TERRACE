using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    private static CommunityEventSnapshot ToCommunitySnapshot(CommunityEvent item) => new(item.Id.Value, item.OrganizationId.Value,
        item.Kind, item.Scale, item.Name, item.Locality, item.Venue, item.ScheduledOn, item.EventDate, item.RequiredParticipants,
        item.Cost, item.FundId?.Value, item.TransactionId, item.SchedulingHistoryId.Value,
        item.Outcome is { } outcome ? new CommunityOutcomeSnapshot(outcome.Date, outcome.Result, outcome.Participants.Select(id => id.Value).ToList(),
            outcome.Impact, outcome.TournamentPlace, outcome.HistoryId.Value, outcome.CollectibleId?.Value, outcome.TraditionHistoryId?.Value)
            { Lineage = outcome.Lineage } : null) { Team=item.Team };

    private static void LoadCommunityState(CampaignSnapshot snapshot, WorldState world)
    {
        if (snapshot.FormatVersion < 11 && (snapshot.CommunityEvents is { Count: > 0 } || snapshot.Collectibles is { Count: > 0 }
                || snapshot.PlayerTierEntries is { Count: > 0 }))
            throw new InvalidDataException($"Format version {snapshot.FormatVersion} cannot contain community events, collectibles, or player tier lists.");
        // A meeting can pay for only one original and the original must point back to that meeting.
        // Consume every claim exactly once. Keep the saved list order for subsequent ranking and display.
        var events = new Dictionary<Guid, CommunityEvent>();
        var charges = new HashSet<Guid>();
        var dates = new HashSet<(Guid Group, DateOnly Day)>();
        var earned = new HashSet<Guid>();
        foreach (var item in snapshot.CommunityEvents ?? [])
        {
            var meeting = FromCommunitySnapshot(item, world);
            if (!events.TryAdd(item.Id, meeting) || !charges.Add(item.TransactionId)
                || !dates.Add((item.OrganizationId, item.EventDate))
                || (meeting.Outcome?.CollectibleId is { } original && !earned.Add(original.Value)))
                throw new InvalidDataException($"Community event {item.Id} repeats a meeting, payment, group date or collectible.");
            world.CommunityEvents.Add(meeting);
        }
        foreach (var saved in snapshot.Collectibles ?? [])
        {
            var owner = new OrganizationId(saved.OwnerId);
            if (!events.TryGetValue(saved.SourceEventId, out var source) || source.OrganizationId != owner
                || source.Outcome?.CollectibleId?.Value != saved.Id || !earned.Remove(saved.Id)
                || source.EventDate != saved.AcquiredOn || string.IsNullOrWhiteSpace(saved.Name)
                || !IndexFor(world).History[new EventId(saved.HistoryId)].Any(item => item.Type == "CommunityCollectibleAcquired"))
                throw new InvalidDataException($"Collectible {saved.Id} lacks its earned event or acquisition record.");
            world.Collectibles.Add(new SupporterCollectible(new CollectibleId(saved.Id), owner, source.Id, saved.AcquiredOn,
                saved.Name, saved.Description, new EventId(saved.HistoryId)) { Provenance = saved.Provenance });
        }
        ValidateStoryLineage(world);
        if (earned.Count > 0)
            throw new InvalidDataException("A completed community event is missing its collectible.");

        foreach (var tier in snapshot.PlayerTierEntries ?? [])
        {
            var owner = new OrganizationId(tier.OwnerId);
            if (!world.Organizations.ContainsKey(owner) || !Enum.IsDefined(tier.Kind) || !Enum.IsDefined(tier.Tier)
                || !KnownRankingTarget(world, owner, tier.Kind, tier.TargetId, tier.LastChangedOn)
                || world.PlayerTierEntries.Any(item => item.OwnerId == owner && item.Kind == tier.Kind && item.TargetId == tier.TargetId))
                throw new InvalidDataException("A player tier list has an unknown or duplicate entry.");
            world.PlayerTierEntries.Add(new PlayerTierEntry(owner, tier.Kind, tier.TargetId, tier.Tier, tier.LastChangedOn));
        }
    }

    private static void ValidateStoryLineage(WorldState world)
    {
        var index = IndexFor(world);
        foreach (var group in world.CommunityEvents.Where(e=>e.Outcome!=null).GroupBy(e=>e.OrganizationId))
        {
            CommunityEvent? last = null;
            bool founded = false;
            foreach (var e in group.OrderBy(e=>e.EventDate))
            {
                var outcome = e.Outcome!;
                bool held = e.Kind==CommunityEventKind.Culture && outcome.Result==CommunityEventResult.Completed;
                // Old editions predate the optional link. Their participant lists and
                // impact remain intact. New editions cross-reference their predecessor.
                var record = index.History[outcome.HistoryId];
                if (outcome.Lineage is { } link)
                {
                    if (!held || !founded || last==null || record is not [var report] ||
                        report.Date!=e.EventDate || report.Type!="CommunityEventResolved" ||
                        !report.RelatedEntityIds.SequenceEqual([e.Id.Value,e.OrganizationId.Value,link.Previous.Value]) ||
                        StoryLineage.From(world,last,e.EventDate,outcome.Participants)!=link ||
                        outcome.Impact<outcome.Participants.Count+link.Stories)
                        throw new InvalidDataException("A story evening lost a witness, handover or prior programme.");
                }
                else if (record.Any(h=>h.Type=="CommunityEventResolved" && h.RelatedEntityIds.Count>2))
                    throw new InvalidDataException("A story report lost the link to its previous edition.");
                if (!held) continue;
                founded |= outcome.TraditionHistoryId.HasValue;
                last=e;
            }
        }
    }

    private static CommunityEvent FromCommunitySnapshot(CommunityEventSnapshot saved, WorldState world)
    {
        var organization = new OrganizationId(saved.OrganizationId);
        if (!world.Organizations.ContainsKey(organization) || !Enum.IsDefined(saved.Kind) || !Enum.IsDefined(saved.Scale)
            || string.IsNullOrWhiteSpace(saved.Name) || string.IsNullOrWhiteSpace(saved.Locality) || string.IsNullOrWhiteSpace(saved.Venue)
            || saved.ScheduledOn >= saved.EventDate || saved.RequiredParticipants < 1 || saved.Cost <= 0
            || !IndexFor(world).Transactions[saved.TransactionId].Any(item => item.Source == saved.OrganizationId.ToString()
                && item.Amount == -saved.Cost && item.Date == saved.ScheduledOn)
            || !IndexFor(world).History[new EventId(saved.SchedulingHistoryId)].Any(item => item.Type == "CommunityEventScheduled"))
            throw new InvalidDataException($"Community event {saved.Id} has inconsistent scheduling or payment data.");
        RestrictedFundId? fundId = saved.FundId is { } fund ? new RestrictedFundId(fund) : null;
        if (fundId is { } paidFrom && !world.RestrictedFunds.Any(item => item.Id == paidFrom && item.HolderId == organization
                && item.Movements.Any(movement => movement.TransactionId == saved.TransactionId
                    && movement.Kind == FundMovementKind.PurposeSpend && movement.Amount == saved.Cost)))
            throw new InvalidDataException($"Community event {saved.Id} lacks its restricted-fund payment.");
        if ((saved.EventDate <= world.CurrentDate) != (saved.Outcome is not null))
            throw new InvalidDataException($"Community event {saved.Id} has an outcome inconsistent with the campaign date.");

        CommunityEventOutcome? outcome = null;
        if (saved.Outcome is { } result)
        {
            var participants = result.Participants?.Select(id => new CharacterId(id)).ToList();
            var completed = result.Result == CommunityEventResult.Completed;
            if (participants is null || participants.Any(id => !world.Characters.ContainsKey(id)) || participants.Distinct().Count() != participants.Count
                || !Enum.IsDefined(result.Result) || completed != (participants.Count >= saved.RequiredParticipants)
                || completed != (result.CollectibleId is not null) || result.Date != saved.EventDate || (completed ? result.Impact <= 0 : result.Impact != 0)
                || (completed && saved.Kind == CommunityEventKind.Tournament) != (result.TournamentPlace is >= 1 and <= 4)
                || !IndexFor(world).History[new EventId(result.HistoryId)].Any(item => item.Type == "CommunityEventResolved")
                || (result.TraditionHistoryId is { } tradition && (!completed || saved.Kind != CommunityEventKind.Culture
                    || !IndexFor(world).History[new EventId(tradition)].Any(item => item.Type == "CommunityTraditionEstablished"))))
                throw new InvalidDataException($"Community event {saved.Id} has inconsistent participants or results.");
            outcome = new CommunityEventOutcome(result.Date, result.Result, participants, result.Impact, result.TournamentPlace,
                new EventId(result.HistoryId), result.CollectibleId is { } collectible ? new CollectibleId(collectible) : null,
                result.TraditionHistoryId is { } history ? new EventId(history) : null)
                { Lineage = result.Lineage };
        }

        return new CommunityEvent(new CommunityEventId(saved.Id), organization, saved.Kind, saved.Scale, saved.Name, saved.Locality,
            saved.Venue, saved.ScheduledOn, saved.EventDate, saved.RequiredParticipants, saved.Cost, fundId, saved.TransactionId,
            new EventId(saved.SchedulingHistoryId)) { Outcome = outcome, Team=saved.Team };
    }

    private static bool KnownRankingTarget(WorldState world, OrganizationId owner, PlayerRankingKind kind, string target, DateOnly on)
    {
        if (on > world.CurrentDate || string.IsNullOrWhiteSpace(target)) return false;
        var parts = target.Split(':');
        if (parts.Length < 2 || !Guid.TryParse(parts[1], out var id)) return false;
        if (kind == PlayerRankingKind.FootballSeasons)
            return parts.Length == 3 && parts[0] == "season" && Guid.TryParse(parts[2], out var club)
                && world.Seasons.Any(season => season.Id.Value == id && season.Participants.Any(item => item.Value == club)
                    && season.FixtureIds.Any(fixture => IndexFor(world).Fixtures[fixture].Any(match =>
                        match.Result != null && match.Date <= on && (match.HomeClubId.Value == club || match.AwayClubId.Value == club))));
        if (parts.Length != 2) return false;
        return parts[0] switch
        {
            "event" => world.CommunityEvents.Any(item => item.Id.Value == id && item.OrganizationId == owner
                && item.Outcome?.Result == CommunityEventResult.Completed && item.Outcome.Date <= on),
            "banner" => world.Banners.Any(item => item.Id.Value == id && item.OwnerId == owner && item.Appearances.Any(a => a.Date <= on)),
            "display" => world.Choreographies.Any(item => item.Id.Value == id && item.Involves(owner) && item.Outcome?.Quality is not null && item.Outcome.ResolvedOn <= on),
            _ => false
        };
    }

    private sealed record CommunityEventSnapshot(Guid Id, Guid OrganizationId, CommunityEventKind Kind, CommunityEventScale Scale,
        string Name, string Locality, string Venue, DateOnly ScheduledOn, DateOnly EventDate, int RequiredParticipants,
        decimal Cost, Guid? FundId, Guid TransactionId, Guid SchedulingHistoryId, CommunityOutcomeSnapshot? Outcome)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public EventTeam? Team { get; init; }
    }
    private sealed record CommunityOutcomeSnapshot(DateOnly Date, CommunityEventResult Result, List<Guid> Participants, int Impact,
        int? TournamentPlace, Guid HistoryId, Guid? CollectibleId, Guid? TraditionHistoryId)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public StoryLineage? Lineage { get; init; }
    }
    private sealed record CollectibleSnapshot(Guid Id, Guid OwnerId, Guid SourceEventId, DateOnly AcquiredOn,
        string Name, string Description, Guid HistoryId, DataProvenance Provenance);
    private sealed record PlayerTierSnapshot(Guid OwnerId, PlayerRankingKind Kind, string TargetId, PlayerTier Tier, DateOnly LastChangedOn);
}
