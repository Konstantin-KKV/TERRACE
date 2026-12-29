using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    public bool CanStartWire => PressWire.Available(_world);

    public void StartWire() => _world.OpenWire();

    public void OpenNewsrooms() =>
        (_world.Wire ?? throw new InvalidOperationException("Open the pilot press first.")).OpenNewsrooms(_world.CurrentDate);

    public void SetWireSubscription(WireScope scope, bool followed)
    {
        if (!Enum.IsDefined(scope)) throw new ArgumentOutOfRangeException(nameof(scope));
        var wire = _world.Wire ?? throw new InvalidOperationException("Open the pilot press first.");
        if (followed) wire.Muted.Remove(scope);
        else if (!wire.Muted.Contains(scope)) wire.Muted.Add(scope);
    }

    private bool PublicCandidate(HistoricalEvent item) => item.RestrictedTo is null &&
        item.Date <= _world.CurrentDate && PublicHistoryTypes.Contains(item.Type);

    // Check an issued sheet against the dated records, never against today's
    // league, administration or supporter roster. Only inspect candidates as
    // the reader reaches them (the paper is capped at forty items).
    private bool HasNewsSource(HistoricalEvent item)
    {
        var links = item.RelatedEntityIds;
        var key = links.FirstOrDefault();
        bool Matches(HistoricalEvent source) => source.Id == item.Id && source.Date == item.Date &&
            source.Description == item.Description && links.SequenceEqual(source.RelatedEntityIds);
        bool AtGround(Guid project, OrganizationId owner, FixtureId game) =>
            links.Count >= 4 && key == project && links.ElementAt(1) == owner.Value &&
            links.ElementAt(2) == game.Value &&
            _world.History.Find(e=>e.Id.Value==links.ElementAt(3)) is { Type:"FixtureResult" } score &&
            score.Date == item.Date && score.RestrictedTo == null && score.RelatedEntityIds.FirstOrDefault() == game.Value &&
            ConfirmedScore(score) != null;

        switch (item.Type)
        {
            case "FixtureResult":
                return ConfirmedScore(item) != null;
            case WorldState.SeasonCompletedHistoryType:
                return _world.Seasons.Any(s=>s.Id.Value==key && s.CompletedOn==item.Date &&
                    s.CompletionHistoryId==item.Id && links.Count>=2 && links.ElementAt(1)==s.CompetitionId.Value);
            case "CommunityEventResolved":
                return _world.CommunityEvents.Exists(e=>e.Id.Value==key && e.Outcome is {} result &&
                    result.HistoryId==item.Id && result.Date==item.Date && e.EventDate==item.Date &&
                    links.Count>=2 && links.ElementAt(1)==e.OrganizationId.Value);
            case "ChoreographyOutcome":
                return _world.Choreographies.Exists(c=>c.Outcome is {} show && show.HistoryId==item.Id &&
                    show.ResolvedOn==item.Date && AtGround(c.Id.Value,c.OrganizationId,c.FixtureId));
            case "ChantPerformance":
                return _world.ChantPlans.Exists(c=>c.Outcome is {} song && song.HistoryId==item.Id &&
                    song.PerformedOn==item.Date && AtGround(c.Id.Value,c.OrganizationId,c.FixtureId));
            case CoastAgreement.Source:
                return _world.CoastAgreements.Exists(x=>x.Record==item.Id && Matches(x.Paper()));
            case NationalInstitutionalProfile.Source:
                return _world.CivicLife.Exists(x=>x.Record==item.Id && Matches(x.Announcement()));
            case "ClubTransferAnnounced":
            case "ClubOwnershipChanged":
            case "FederationClearanceGranted":
            case AccessInquiry.Opened:
            case AccessInquiry.Adopted:
            case AccessInquiry.Applied:
                if (_world.ClubTransitions.FirstOrDefault(p=>p.Id.Value==key) is not {} policy) return false;
                return item.Type switch
                {
                    "ClubTransferAnnounced" => item.Id==policy.AnnouncementId && item.Date==policy.AnnouncedOn &&
                        (policy.Regional is {} file
                            ? links.SequenceEqual([key,policy.ClubId.Value,file.PreviousDrop.Value,file.LatestDrop.Value])
                            : policy.TrialSite is {} site ? links.SequenceEqual([key,policy.ClubId.Value,site.Value])
                            : links.SequenceEqual([key,policy.ClubId.Value])),
                    "ClubOwnershipChanged" => item.Id==policy.TransferId && item.Date==policy.TransferOn &&
                        links.SequenceEqual([key,policy.ClubId.Value]),
                    "FederationClearanceGranted" => policy.Federation is {} licence &&
                        item.Id==licence.ClearanceId && item.Date==licence.DecisionOn && links.SequenceEqual([key,policy.CountryId.Value]),
                    AccessInquiry.Opened => policy.AccessReviews?.Any(h=>item.Id==h.Record && item.Date==h.OpenedOn &&
                        links.SequenceEqual(_world.ConsultationSources(policy,h.OpenedOn))) == true,
                    AccessInquiry.Adopted => policy.AccessReviews?.Any(h=>h.Decision is {} rule &&
                        item.Id==rule.Record && item.Date==rule.AdoptedOn && links.SequenceEqual(rule.Sources(policy,h))) == true,
                    _ => policy.AccessReviews?.Any(h=>h.Decision is {} rule &&
                        item.Id==rule.Implemented && item.Date==rule.EffectiveOn &&
                        links.SequenceEqual([key,policy.CountryId.Value,rule.Record.Value])) == true
                };
            default:
                // The event itself is the original public record for ordinary notices.
                return true;
        }
    }

    private Fixture? ConfirmedScore(HistoricalEvent item)
    {
        var refs = item.RelatedEntityIds;
        if (refs.Count!=3) return null;
        var key = refs.First();
        var game = _world.Fixtures.Find(f=>f.Id.Value==key);
        if (game?.Result is not {} score || game.Date!=item.Date ||
            game.HomeClubId.Value!=refs.ElementAt(1) || game.AwayClubId.Value!=refs.ElementAt(2)) return null;
        var line = $"{ClubName(game.HomeClubId)} v {ClubName(game.AwayClubId)}: {score.HomeGoals}-{score.AwayGoals}";
        return item.Description==line ? game : null;
    }

    public Fixture? PublishedScore(OrganizationId observer, EventId id) =>
        _world.Organizations.ContainsKey(observer) &&
        _world.History.Find(h=>h.Id==id) is { Type:"FixtureResult" } record &&
        PublicCandidate(record) ? ConfirmedScore(record) : null;

    public LeagueSeason? PublishedScoreSeason(OrganizationId observer, EventId id)
    {
        if (PublishedScore(observer,id) is not {} game) return null;
        return _world.Seasons.FirstOrDefault(s=>s.FixtureIds.Contains(game.Id));
    }

    public VisibleHistoryEntry? PublishedNewsItem(OrganizationId observer, EventId id)
    {
        if (!_world.Organizations.ContainsKey(observer)) return null;
        var item = _world.History.FirstOrDefault(entry => entry.Id == id);
        return item is not null && PublicCandidate(item) && HasNewsSource(item)
            ? new VisibleHistoryEntry(item.Id, item.Date, item.Type, HistoryTextFor(item, observer)) : null;
    }

    /// <summary>Published items only. An explicit audience restriction always excludes a record from the paper.</summary>
    public IReadOnlyList<VisibleHistoryEntry> PublicNews(OrganizationId observer, int limit = 8)
    {
        if (!_world.Organizations.ContainsKey(observer)) throw new ArgumentException("Unknown observer.", nameof(observer));
        return _world.History.AsEnumerable().Reverse().Where(PublicCandidate)
            .OrderByDescending(item => item.Date)
            .Where(HasNewsSource)
            .Take(Math.Clamp(limit, 0, 40))
            .Select(item => new VisibleHistoryEntry(item.Id, item.Date, item.Type, HistoryTextFor(item, observer))).ToArray();
    }
}
