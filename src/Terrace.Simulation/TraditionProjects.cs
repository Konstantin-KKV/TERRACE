using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>The council sees only its own volunteers, published local prices and deadline.</summary>
public sealed record ProjectProposal(DateOnly Delivery, CharacterId? Host, int Expected, string? Reason);

public sealed partial class CampaignSimulator
{
    private readonly bool _contextualEvents;

    private static void ValidateProjectPrices()
    {
        foreach (var choice in TraditionProject.Current.Choices)
        {
            if (choice.Kind is not { } kind) continue;
            var template = CommunityEventCatalog.Find(kind);
            if (template.Cost != choice.Cost || template.Participants != choice.People
                || template.LeadDays > TraditionProject.Current.DeliveryDays
                || TraditionProject.Current.DeliveryDays > CommunityEventCatalog.MaximumPlanningDays)
                throw new InvalidDataException("A tradition project no longer matches its booking terms.");
        }
    }

    // Only for the live pilot. Leave the first month and older unresolved questions intact.
    // Later, a change in participants warrants a fresh meeting. Otherwise discuss dues
    // quarterly and reflect at most once per 42 days, only where a bond can change.
    private CharacterId[] RoutineMeeting(Organization group, EventDefinition definition, HistoricalEvent source,
        CharacterId[] people)
    {
        var kind = definition.Id;
        if (!_contextualEvents || (kind != DuesReviewDefinition && kind != FixtureReflectionDefinition)) return people;
        if (_world.History.Count == 0 || _world.CurrentDate.DayNumber - _world.History[0].Date.DayNumber < 31) return people;
        if (people.Length < 2) return [];
        var last = _world.TriggeredEvents.FindLast(e => e.OrganizationId == group.Id && e.DefinitionId == kind);
        if (last?.ResolvedOn is not { } answered) return people;
        if (last.EligibleCharacters.SequenceEqual(people)
            && _world.CurrentDate.DayNumber - answered.DayNumber < (kind == DuesReviewDefinition ? 90 : 42)) return [];

        // Both directions are possible. At saturation the default discussion
        // changes neither. Authored effects, including negative ones, stay live.
        if (definition.Choices.SelectMany(c => c.Effects).Any(e =>
            e.Kind != EventEffectKind.RelationshipChange || e.TrustDelta < 0 || e.AffinityDelta < 0)) return people;
        bool Close(CharacterId from, CharacterId to) => _world.Relationships.Any(r =>
            r.From == from && r.To == to && r.IsKnown && r.Trust >= 100 && r.Affinity >= 100);
        if (!Close(people[0], people[1]) || !Close(people[1], people[0])) return people;

        // A first conversation for another visitor must be grounded in the
        // paid attendance record. Keep the retiring pair out of further loops.
        if (kind != FixtureReflectionDefinition || people.Length < 3 || source.Type != "FixtureResult") return [];
        var fixture = new FixtureId(source.RelatedEntityIds.First());
        var plan = MatchdayPlanFor(group.Id, fixture);
        if (plan is not { Cost: > 0, Outcome: { } visit } || visit.ResolvedOn != source.Date) return [];
        var present = visit.Attendees.ToHashSet();
        var witness = people.Take(2).FirstOrDefault(present.Contains);
        if (witness == default) return [];
        var heard = _world.TriggeredEvents.Where(e => e.OrganizationId == group.Id && e.DefinitionId == kind)
            .SelectMany(e => e.EligibleCharacters.Take(2)).ToHashSet();
        foreach (var member in people.Skip(2))
            if (present.Contains(member) && !heard.Contains(member)
                && !(Close(witness, member) && Close(member, witness))) return [witness, member];
        return [];
    }

    private void OfferTraditionProject(CommunityEvent gathering, EventId source)
    {
        var group = GetOrganization(gathering.OrganizationId);
        if (!_contextualEvents || _world.IsDissolved(group.Id) || gathering.Outcome is not { } outcome
            || _world.CurrentDate.DayNumber > DateOnly.MaxValue.DayNumber - TraditionProject.Current.DecisionDays
                - TraditionProject.Current.DeliveryDays
            || _world.TriggeredEvents.Any(e => e.DefinitionId == TraditionProject.Key && e.OrganizationId == group.Id)) return;
        var rule = TraditionProject.Current;
        var attendees = outcome.Participants;
        // Only a supporter present at this gathering may volunteer. Do not book the
        // human character's labour as an NPC or assign a role through an absent name.
        var hosts = attendees.Where(id => id != _world.Career?.CharacterId && GetCharacter(id).SteppedBackOn is null &&
                rule.Choices.Any(c => c.Kind is { } kind && attendees.Count >= c.People
                    && GetCharacter(id).Skills.Contains(CommunityEventCatalog.Find(kind).Skill)))
            .OrderBy(id => id.Value).ToArray();
        if (hosts.Length == 0) return;
        AddDefinition(rule.Definition());
        var invitation = new TriggeredEvent(new TriggeredEventId(_world.NextDeterministicGuid()), TraditionProject.Key,
            group.Id, _world.CurrentDate, source, hosts, null, null);
        _world.TriggeredEvents.Add(invitation);
        AddRestrictedHistory("EventTriggered", $"{rule.En} was triggered for {group.Name}.",
            [group.Id], invitation.Id.Value, group.Id.Value, source.Value);
    }

    public ProjectProposal PreviewTraditionProject(TriggeredEventId id, string choiceId)
    {
        var item = _world.TriggeredEvents.Single(e => e.Id == id && e.DefinitionId == TraditionProject.Key);
        var choice = TraditionProject.Current.Choices.Single(c => c.Id == choiceId && c.Kind != null);
        return ProjectTerms(item,choice);
    }

    private ProjectProposal ProjectTerms(TriggeredEvent item, TraditionProject.Option choice)
    {
        var group = GetOrganization(item.OrganizationId);
        var date = _world.CurrentDate.AddDays(TraditionProject.Current.DeliveryDays);
        var template = CommunityEventCatalog.Find(choice.Kind!.Value);
        var roster = MatchdayRoster(group);
        var host = item.EligibleCharacters.FirstOrDefault(id => roster.Contains(id) && id != _world.Career?.CharacterId
            && GetCharacter(id).SteppedBackOn is null && GetCharacter(id).Skills.Contains(template.Skill));
        var reason = item.ResolvedOn is not null || ProjectExpired(item) || _world.IsDissolved(group.Id)
            ? "This offer is closed."
            : host == default ? "No qualified volunteer from that evening is available."
            : roster.Count < choice.People ? "Too few active members for this project."
            : group.Cash < choice.Cost ? "Not enough ordinary cash."
            : CommunityCalendarReason(group,template.Kind,date,template.LeadDays);
        return new(date, host == default ? null : host, roster.Count, reason);
    }

    private static TraditionProject.Option? ProjectOption(TriggeredEvent item, EventChoice choice) =>
        item.DefinitionId == TraditionProject.Key && choice.Id != TraditionProject.Reserve
            ? TraditionProject.Current.Choices.Single(c => c.Id == choice.Id) : null;

    private void BookTraditionProject(TriggeredEvent item, TraditionProject.Option choice)
    {
        var terms = ProjectTerms(item,choice);
        if (terms.Reason != null || terms.Host is not { } host) throw new InvalidOperationException(terms.Reason);
        var group = GetOrganization(item.OrganizationId);
        var template = CommunityEventCatalog.Find(choice.Kind!.Value);
        var payment = new CommunityFundingOption(null, "Ordinary cash", null);
        var preview = CommunityPreviewFor(group,template,CommunityEventScale.Local,terms.Delivery,[payment]);
        WriteCommunityEvent(group,CommunityEventScale.Local,preview,payment,null,
            [item.TriggeringHistoryId.Value,item.Id.Value,host.Value], $"{Name(host)} volunteered at the second story evening.");
    }

    private bool ProjectExpired(TriggeredEvent item) => item.DefinitionId == TraditionProject.Key
        && _world.CurrentDate.DayNumber - item.TriggeredOn.DayNumber >= TraditionProject.Current.DecisionDays;

    private void CloseProjectWindow(int index, TriggeredEvent item)
    {
        _world.TriggeredEvents[index] = item with { ResolvedOn = _world.CurrentDate };
        AddRestrictedHistory("EventSuperseded", $"{TraditionProject.Current.En}: {TraditionProject.Expiry}.",
            [item.OrganizationId], item.Id.Value, item.OrganizationId.Value, item.TriggeringHistoryId.Value);
    }

    private EventChoice NpcProjectChoice(TriggeredEvent item, IReadOnlyList<EventChoice> available)
    {
        var group = GetOrganization(item.OrganizationId);
        var hold = available.Single(c => c.Id == TraditionProject.Reserve);
        if (!CanSimulateMembershipFor(group) || OpenDispute(group.Id) != null || LeadershipQuestionPending(group.Id))
            return hold;
        var reserve = _world.MonthlyDues(group,_world.CurrentDate);
        var away = _world.Fixtures.Where(f => f.Date > _world.CurrentDate && f.Date.DayNumber - _world.CurrentDate.DayNumber <= 30
                && f.Kind == FootballFixtureKind.Club && f.AwayClubId == group.ClubId && MatchdayPlanFor(group.Id,f.Id) == null)
            .OrderBy(f => f.Date).ThenBy(f => f.Id.Value).FirstOrDefault();
        if (away != null)
            reserve += AvailableMatchdayOptions(group,away,MatchdayVenue.Away)
                .Select(o => QuoteMatchdayOption(group,o,away).Cost).DefaultIfEmpty().Min();

        // Prefer a new undertaking with more trained volunteers. Repetition and
        // an identical head count favour the activity that leaves more cash.
        return available.Where(c => c.Id != TraditionProject.Reserve)
            .Select(c => (Choice: c, Plan: ProjectOption(item,c)!))
            .Where(x => group.Cash - reserve >= x.Plan.Cost)
            .OrderBy(x => _world.CommunityEvents.Count(e => e.OrganizationId == group.Id && e.Kind == x.Plan.Kind
                && e.Outcome?.Result == CommunityEventResult.Completed))
            .ThenByDescending(x => item.EligibleCharacters.Count(id =>
                GetCharacter(id).Skills.Contains(CommunityEventCatalog.Find(x.Plan.Kind!.Value).Skill)))
            .ThenBy(x => x.Plan.Cost).Select(x => x.Choice).FirstOrDefault() ?? hold;
    }
}
