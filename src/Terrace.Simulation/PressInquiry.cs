using Terrace.Core;

namespace Terrace.Simulation;

// The cut-off belongs to the paper selected by the reader. A licence decision,
// a stadium order and its implementation each require a different public record.
public sealed record PressInquiry(ClubTransitionId Policy, ClubId Club, string IncomingOwner,
    DateOnly AsOf, EventId Announcement, DateOnly AnnouncedOn, DateOnly Due,
    EventId? Transfer, EventId? Consultation, EventId? Ruling, DateOnly? Adopted,
    AccessRuling? Change, AccessScope? Terms, DateOnly? Effective, EventId? Enacted,
    EventId? Clearance, DateOnly? Cleared)
{
    public EventId Lead => Enacted ?? Ruling ?? Transfer ?? Consultation ?? Announcement;
}

public sealed partial class CampaignSimulator
{
    public PressInquiry? ReadPressInquiry(OrganizationId observer, WireIssue issue)
    {
        if (issue == null || issue.Scope is not (WireScope.National or WireScope.Club)
            || _world.Wire is not { } wire || !wire.Issues.Contains(issue) ||
            issue.Published > _world.CurrentDate || PublishedNewsItem(observer,issue.Source) == null)
            return null;
        var cutoff = issue.Published;
        var policy = _world.ClubTransitions.SingleOrDefault(p => p.Regional == null && p.AnnouncedOn < cutoff &&
            p.CountryId == PilotWorldGeography.DomesticCountry &&
            (issue.Scope == WireScope.National || p.ClubId == DepotPlacement.Club));
        if (policy == null) return null;
        bool Public(EventId? id, DateOnly day, string type, params Guid[] links)
        {
            if (id is not { } receipt || day >= cutoff ||
                PublishedNewsItem(observer,receipt) is not { } page || page.Type != type || page.Date != day)
                return false;
            var evidence = _world.History.Where(h => h.Id == receipt).Take(2).ToArray();
            return evidence is [var item] && item.RelatedEntityIds.SequenceEqual(links);
        }
        var key = policy.Id.Value;
        if (!Public(policy.AnnouncementId,policy.AnnouncedOn,"ClubTransferAnnounced",key,policy.ClubId.Value))
            return null;
        bool moved = Public(policy.TransferId,policy.TransferOn,"ClubOwnershipChanged",key,policy.ClubId.Value);
        var hearing = policy.AccessReviews?.LastOrDefault(q => q.OpenedOn < cutoff);
        if (hearing != null && !Public(hearing.Record,hearing.OpenedOn,AccessInquiry.Opened,
                _world.ConsultationSources(policy,hearing.OpenedOn))) hearing = null;
        var order = hearing?.Decision;
        if (order != null && !Public(order.Record,order.AdoptedOn,AccessInquiry.Adopted,order.Sources(policy,hearing!)))
            order = null;
        bool enforced = order != null && Public(order.Implemented,order.EffectiveOn,AccessInquiry.Applied,
            key,policy.CountryId.Value,order.Record.Value);
        var licence = policy.Federation;
        bool cleared = moved && licence != null && Public(licence.ClearanceId,licence.DecisionOn,
            "FederationClearanceGranted",key,policy.CountryId.Value);
        return new PressInquiry(policy.Id,policy.ClubId,policy.IncomingOwner,cutoff.AddDays(-1),
            policy.AnnouncementId,policy.AnnouncedOn,policy.TransferOn,moved ? policy.TransferId : null,
            hearing?.Record,order?.Record,order?.AdoptedOn,order?.Ruling,order?.After,order?.EffectiveOn,
            enforced ? order!.Implemented : null,cleared ? licence!.ClearanceId : null,cleared ? licence!.DecisionOn : null);
    }
}
