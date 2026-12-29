using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>
/// Where an exhibition contact stands. <see cref="AwaitingReply"/> lasts until the reply date; <see cref="NoReply"/> means that
/// date passed without an invitation. <see cref="Invited"/> is an undecided invitation, <see cref="Declined"/> a declined one,
/// <see cref="Agreed"/> a funded evening that has not been held yet, and <see cref="Held"/> or <see cref="Missed"/> its outcome.
/// </summary>
public enum MuseumContactStatus { AwaitingReply, NoReply, Invited, Declined, Agreed, Held, Missed }

/// <summary>
/// A documented contact that a closed exhibition led to, as either party may see it. <see cref="Id"/> is the contact record,
/// <see cref="ContactId"/> the supporter of <see cref="PartnerId"/> who was written to, and <see cref="ProgramId"/> the attended
/// exchange that the two groups actually shared. Nothing here is stored: it is read from history, the decision queue and the
/// community calendar.
/// </summary>
public sealed record MuseumExhibitionContact(
    EventId Id,
    DateOnly On,
    OrganizationId OwnerId,
    OrganizationId PartnerId,
    EventId ExhibitionId,
    CharacterId ContactId,
    InternationalProgramId ProgramId,
    MuseumContactStatus Status)
{
    /// <summary>The single day on which the partner answers, if it answers at all.</summary>
    public DateOnly ReplyDueOn { get; init; }
    /// <summary>The invitation in the owner's decision queue, once one was sent.</summary>
    public TriggeredEventId? InvitationId { get; init; }
    /// <summary>The community event the owner funded by accepting.</summary>
    public CommunityEventId? CommunityEventId { get; init; }
    /// <summary>The record of how the shared evening went.</summary>
    public EventId? OutcomeHistoryId { get; init; }
}

/// <summary>
/// Fictional, reversible pilot values for what a closed exhibition can lead to. Placeholders for playtesting, not researched
/// figures. The evening itself is an ordinary community event, so its lead time, staffing and price come from
/// <see cref="CommunityEventCatalog"/> and are not repeated here.
/// </summary>
public static class MuseumCollaborationPolicy
{
    /// <summary>An exhibition must have stayed open at least this long for its closing to be written about.</summary>
    public const int MinimumExhibitionDays = 7;
    /// <summary>The partner answers on exactly this many days after the contact, or not at all.</summary>
    public const int ReplyDays = 14;
    /// <summary>The partner invites only if its own recorded trust in the exhibiting group is at least this.</summary>
    public const int InvitationTrust = 5;
    public const CommunityEventKind EveningKind = CommunityEventKind.Culture;
    public const CommunityEventScale EveningScale = CommunityEventScale.Local;
    /// <summary>A held evening: how the inviting group comes to regard the host, and how the host regards the inviting group.</summary>
    public static readonly (int Trust, int Affinity, int Reliability) HeldPartnerShift = (4, 3, 4);
    public static readonly (int Trust, int Affinity, int Reliability) HeldOwnerShift = (3, 3, 2);
    /// <summary>An agreed evening that was understaffed: the inviting group's reliability assessment of the host.</summary>
    public const int MissedReliabilityShift = -4;

    public const string Title = "An invitation to a shared story evening";
    public const string Acceptance = "The host accepted the invitation";
    public static readonly EventDefinitionId Invitation = new("museum-collaboration");
    public const string Decline = "decline-collaboration";
    public const string FundFromCash = "fund-collaboration";
    public const string FundFromCommunityFund = "fund-collaboration-from-fund";

    /// <summary>
    /// Raised only by an exchange partner's reply to an exhibition contact. Declining is the first choice, so an organization
    /// that is not player-controlled declines. The two funding choices carry no generic effects: accepting books an ordinary
    /// community event, and its availability and receipt come from that booking.
    /// </summary>
    public static EventDefinition InvitationDefinition()
    {
        var evening = CommunityEventCatalog.Find(EveningKind);
        var cost = EveningScale == CommunityEventScale.Open ? evening.Cost * 1.5m : evening.Cost;
        return new EventDefinition(Invitation, Title, EventTriggerKind.CooperationRequest,
            EventEligibilityKind.OrganizationMembers,
            new[]
            {
                new EventChoice(Decline, "Decline with thanks", Array.Empty<EventEffect>()),
                new EventChoice(FundFromCash, $"Schedule the evening from ordinary cash ({cost:0} units)", Array.Empty<EventEffect>()),
                new EventChoice(FundFromCommunityFund, $"Schedule the evening from the restricted community fund ({cost:0} units)",
                    Array.Empty<EventEffect>())
            },
            Repeatable: true);
    }
}

/// <summary>
/// An attended international exchange can lead to joint community work after an exhibition:
/// <list type="number">
/// <item>Contact. An exhibition that stayed open at least <see cref="MuseumCollaborationPolicy.MinimumExhibitionDays"/> days and
/// showed a souvenir from a completed community event is written about, on closing, to a supporter of a group the owner shared an
/// attended exchange with. Each exchange can ground one contact. No exchange, no contact.</item>
/// <item>Invitation. <see cref="MuseumCollaborationPolicy.ReplyDays"/> days later that group answers once, if the supporter is
/// still with it, it trusts the owner and no grievance is open between them. The answer is an invitation in the owner's ordinary
/// decision queue.</item>
/// <item>Choice. The owner declines, or funds a shared story evening through the ordinary community event booking, from cash or
/// from a restricted community fund.</item>
/// <item>Outcome. The ordinary community event resolver decides whether the evening is staffed. The result is recorded for both
/// groups and moves how they regard each other.</item>
/// </list>
/// The contact, invitation, agreement and outcome records name [owner, partner, ...] and are restricted to those two groups.
/// They state no amounts. A group's own booking receipt stays internal to it.
/// </summary>
public sealed partial class CampaignSimulator
{
    /// <summary>[owner, partner, exhibition opening record, contact supporter, exchange program, exchange outcome record, souvenir].</summary>
    public const string MuseumExhibitionContactHistoryType = "MuseumExhibitionContact";
    /// <summary>[owner, partner, contact record, contact supporter].</summary>
    public const string MuseumCollaborationInvitedHistoryType = "MuseumCollaborationInvited";
    /// <summary>[owner, partner, contact record, invitation decision, community event].</summary>
    public const string MuseumCollaborationAgreedHistoryType = "MuseumCollaborationAgreed";
    /// <summary>[owner, partner, contact record, community event, community event outcome record].</summary>
    public const string MuseumCollaborationHeldHistoryType = "MuseumCollaborationHeld";
    /// <summary>Same shape as <see cref="MuseumCollaborationHeldHistoryType"/>, for an evening that was understaffed.</summary>
    public const string MuseumCollaborationMissedHistoryType = "MuseumCollaborationMissed";

    private const string MuseumCorrespondenceBasis = "Our records";

    /// <summary>
    /// The exhibition contacts the observer is party to, as the exhibiting group or as the group written to, oldest first. Other
    /// organizations get an empty list. Changes nothing and draws no identifiers.
    /// </summary>
    public IReadOnlyList<MuseumExhibitionContact> MuseumExhibitionContactsOf(OrganizationId observer)
    {
        GetOrganization(observer);
        var letters = MuseumLetters();
        return letters
            .Where(letter => letter.Is(MuseumExhibitionContactHistoryType) && (letter.Owner == observer || letter.Partner == observer))
            .Select(letter => ToMuseumContact(letter, letters))
            .ToList();
    }


    /// <summary>One correspondence record with its two parties and its related identifiers in recorded order.</summary>
    private sealed record MuseumLetter(HistoricalEvent Record, OrganizationId Owner, OrganizationId Partner, IReadOnlyList<Guid> Ids)
    {
        public bool Is(string type) => Record.Type == type;
        /// <summary>The contact record this letter belongs to: itself for a contact, otherwise the third related identifier.</summary>
        public Guid ContactRecordId => Is(MuseumExhibitionContactHistoryType) ? Record.Id.Value : Ids[2];
    }

    private sealed record MuseumEveningPlan(CommunityEventPreview? Preview, CommunityFundingOption? Payment, string? Reason);

    // History is append-only, so the correspondence is read once and then only from the records added since. The list is derived
    // from history alone and is rebuilt by any new simulator; it is never saved.
    private readonly List<MuseumLetter> _museumLetters = new();
    private int _museumLettersRead;

    private IReadOnlyList<MuseumLetter> MuseumLetters()
    {
        var history = _world.History;
        if (_museumLettersRead > history.Count)
        {
            _museumLetters.Clear();
            _museumLettersRead = 0;
        }
        for (; _museumLettersRead < history.Count; _museumLettersRead++)
        {
            if (ReadMuseumLetter(history[_museumLettersRead]) is { } letter)
                _museumLetters.Add(letter);
        }
        // A copy, so that a caller may write new records while it walks the list.
        return _museumLetters.ToArray();
    }

    /// <summary>Reads a correspondence record. Any other type, a wrong shape, or parties that do not match the record's audience give null.</summary>
    private static MuseumLetter? ReadMuseumLetter(HistoricalEvent record)
    {
        var length = record.Type switch
        {
            MuseumExhibitionContactHistoryType => 7,
            MuseumCollaborationInvitedHistoryType => 4,
            MuseumCollaborationAgreedHistoryType or MuseumCollaborationHeldHistoryType or MuseumCollaborationMissedHistoryType => 5,
            _ => 0
        };
        if (length == 0 || record.RelatedEntityIds.Count != length || record.RestrictedTo is not { Count: 2 } parties) return null;
        var ids = record.RelatedEntityIds.ToArray();
        var owner = new OrganizationId(ids[0]);
        var partner = new OrganizationId(ids[1]);
        return owner != partner && parties.Contains(owner) && parties.Contains(partner)
            ? new MuseumLetter(record, owner, partner, ids)
            : null;
    }

    /// <summary>The other organization of an exchange the given organization took part in, as organizer or as named partner.</summary>
    private static OrganizationId? ExchangeCounterpartOf(InternationalProgram program, OrganizationId organizationId)
    {
        if (program.PartnerId is not { } partner) return null;
        if (program.OrganizerId == organizationId) return partner;
        if (partner == organizationId) return program.OrganizerId;
        return null;
    }

    /// <summary>
    /// Step 1. Called once, by the closing command, after the closing record. Writes nothing unless all of this holds:
    /// the exhibition stayed open at least <see cref="MuseumCollaborationPolicy.MinimumExhibitionDays"/> days; it showed a
    /// souvenir the owner still holds (souvenirs come only from completed community events); the owner shared an exchange that
    /// supporters actually attended with a group that still exists and has someone on its roster; and that exchange has not
    /// grounded an earlier contact of this owner. The most recent such exchange is used. The contact is the partner's leader, or
    /// failing that its first roster member. The record tells the partner how many objects were shown and names the souvenir; the
    /// exhibition's own records stay internal. No money moves and no relationship changes.
    /// </summary>
    private void RecordExhibitionContact(Organization owner, MuseumExhibition exhibition)
    {
        var days = _world.CurrentDate.DayNumber - exhibition.OpenedOn.DayNumber;
        if (days < MuseumCollaborationPolicy.MinimumExhibitionDays) return;
        var souvenir = exhibition.ArtifactIds
            .Select(id => _world.Collectibles.FirstOrDefault(item => item.Id.Value == id && item.OwnerId == owner.Id))
            .FirstOrDefault(item => item is not null);
        if (souvenir is null) return;
        // The history is read only once an attended exchange exists.
        if (!_world.InternationalPrograms.Any(program => program.Outcome is { Participants.Count: > 0 }
                && ExchangeCounterpartOf(program, owner.Id) is not null))
            return;

        var used = MuseumLetters()
            .Where(letter => letter.Is(MuseumExhibitionContactHistoryType) && letter.Owner == owner.Id)
            .Select(letter => letter.Ids[4])
            .ToHashSet();
        var exchange = _world.InternationalPrograms
            .Where(program => program.Outcome is { Participants.Count: > 0 } && !used.Contains(program.Id.Value)
                && ExchangeCounterpartOf(program, owner.Id) is { } other && _world.Organizations.TryGetValue(other, out var group)
                && MatchdayPlanFor(owner.Id, program.FixtureId)?.Outcome is { Attendees.Count: > 0 }
                && MatchdayPlanFor(other, program.FixtureId)?.Outcome is { } visit
                && visit.Attendees.Any(id => group.Members.TryGetValue(id, out var status) && WorldState.IsCurrentMember(status)))
            .OrderByDescending(program => program.Outcome!.On)
            .ThenBy(program => program.Id.Value)
            .FirstOrDefault();
        if (exchange?.Outcome is not { } attended || ExchangeCounterpartOf(exchange, owner.Id) is not { } partnerId) return;
        var partner = GetOrganization(partnerId);
        var attendedMembers = MatchdayPlanFor(partnerId, exchange.FixtureId)!.Outcome!.Attendees;
        var roster = MatchdayRoster(partner).Where(attendedMembers.Contains).ToList();
        var fixture = _world.Fixtures.FirstOrDefault(item => item.Id == exchange.FixtureId);
        if (roster.Count == 0 || fixture is null) return;
        var contact = roster[0];

        var shown = exhibition.ArtifactIds.Count == 1 ? "one object" : $"{exhibition.ArtifactIds.Count} objects";
        var record = AddRestrictedHistory(MuseumExhibitionContactHistoryType,
            $"{owner.Name} closed a museum exhibition of {shown} after {days} days and wrote about it to {Name(contact)} of {partner.Name}, "
            + $"its exchange partner at {FixtureLabel(fixture)} on {attended.On:yyyy-MM-dd}. "
            + $"The note described {souvenir.Name}, kept from the group's own community work.",
            new[] { owner.Id, partner.Id },
            owner.Id.Value, partner.Id.Value, exhibition.Id.Value, contact.Value, exchange.Id.Value, attended.HistoryId.Value, souvenir.Id.Value);
        AddMemories(CurrentMembers(owner).Append(contact), record, "The exchange partner was written to about the museum exhibition.", 2, true);
    }

    /// <summary>
    /// Steps 2 and 4, once a day after the day's community events are resolved. Returns before reading any history while no
    /// attended exchange exists, so campaigns without one are untouched and draw nothing.
    /// <list type="bullet">
    /// <item>A contact is answered only on the day exactly <see cref="MuseumCollaborationPolicy.ReplyDays"/> after it, and only if
    /// no invitation already refers to it. A reply that is not sent that day is never sent.</item>
    /// <item>An agreed evening whose community event has an outcome gets one outcome record, however often the day is processed
    /// and whenever the campaign was saved in between.</item>
    /// </list>
    /// </summary>
    private void AdvanceMuseumCorrespondence(DateOnly date)
    {
        if (!_world.InternationalPrograms.Any(program => program.PartnerId is not null && program.Outcome is { Participants.Count: > 0 }))
            return;
        var letters = MuseumLetters();
        if (letters.Count == 0) return;

        foreach (var contact in letters.Where(letter => letter.Is(MuseumExhibitionContactHistoryType)
                     && date.DayNumber - letter.Record.Date.DayNumber == MuseumCollaborationPolicy.ReplyDays))
        {
            var contactId = contact.Record.Id.Value;
            if (letters.Any(letter => letter.Is(MuseumCollaborationInvitedHistoryType) && letter.ContactRecordId == contactId)) continue;
            InviteToMuseumCollaboration(contact);
        }

        foreach (var agreed in letters.Where(letter => letter.Is(MuseumCollaborationAgreedHistoryType)))
        {
            if (letters.Any(letter => letter.Record.Type is MuseumCollaborationHeldHistoryType or MuseumCollaborationMissedHistoryType
                    && letter.ContactRecordId == agreed.ContactRecordId))
                continue;
            var evening = _world.CommunityEvents.FirstOrDefault(item => item.Id.Value == agreed.Ids[4]);
            if (evening?.Outcome is not { } outcome) continue;
            RecordMuseumCollaborationOutcome(agreed, letters, evening, outcome);
        }
    }

    /// <summary>
    /// Step 2. The partner invites the exhibiting group only on what is actually recorded: the supporter who was written to is
    /// still a current member of the partner, the partner's own trust in the exhibiting group is at least
    /// <see cref="MuseumCollaborationPolicy.InvitationTrust"/> (an attended exchange earns that; later dealings can lose it), no
    /// grievance is open between the two groups, and the exhibiting group has a member to put the question to. Otherwise nothing
    /// is recorded and no identifier is drawn. The invitation definition joins the campaign only when the first invitation is
    /// sent, so campaigns without one keep their event definitions as they were.
    /// </summary>
    private void InviteToMuseumCollaboration(MuseumLetter contact)
    {
        if (!_world.Organizations.TryGetValue(contact.Owner, out var owner)
            || !_world.Organizations.TryGetValue(contact.Partner, out var partner))
            return;
        var contactId = new CharacterId(contact.Ids[3]);
        if (!partner.Members.TryGetValue(contactId, out var status) || !WorldState.IsCurrentMember(status)) return;
        if ((OrganizationRelationshipBetween(partner.Id, owner.Id)?.Trust ?? 0) < MuseumCollaborationPolicy.InvitationTrust) return;
        if (_world.RelationshipFacts.Any(fact => fact.Kind == RelationshipFactKind.Grievance && fact.IsOpen
                && ((fact.From == owner.Id && fact.To == partner.Id) || (fact.From == partner.Id && fact.To == owner.Id))))
            return;
        var eligible = EligibleCharacters(owner, EventEligibilityKind.OrganizationMembers);
        if (eligible.Length == 0) return;

        AddDefinition(MuseumCollaborationPolicy.InvitationDefinition());
        var definition = _world.EventDefinitions[MuseumCollaborationPolicy.Invitation];
        var evening = CommunityEventCatalog.Find(MuseumCollaborationPolicy.EveningKind);
        var invitation = AddRestrictedHistory(MuseumCollaborationInvitedHistoryType,
            $"{Name(contactId)} of {partner.Name} wrote back to {owner.Name} about its museum exhibition and invited the group to hold "
            + $"a shared {evening.Name.ToLowerInvariant()}, at which stories sent by {partner.Name} would be read alongside its own.",
            new[] { owner.Id, partner.Id },
            owner.Id.Value, partner.Id.Value, contact.Record.Id.Value, contactId.Value);
        var instance = new TriggeredEvent(new TriggeredEventId(_world.NextDeterministicGuid()), definition.Id, owner.Id, _world.CurrentDate,
            invitation.Id, eligible, null, null)
        {
            CounterpartOrganizationId = partner.Id
        };
        _world.TriggeredEvents.Add(instance);
        AddHistory(_world.CurrentDate, "EventTriggered", $"{definition.Title} was triggered for {owner.Name}.",
            instance.Id.Value, owner.Id.Value, invitation.Id.Value);
    }

    /// <summary>
    /// Step 3, availability. Null for any other event and for declining, which is always possible. A funding choice is available
    /// when the deciding organization is player-controlled, the inviting group and the invitation's contact are still on record,
    /// the ordinary community calendar has a free date for the evening, and the chosen source can pay for it.
    /// </summary>
    private string? MuseumCollaborationChoiceReason(TriggeredEvent triggered, EventChoice choice) =>
        triggered.DefinitionId != MuseumCollaborationPolicy.Invitation || choice.Id == MuseumCollaborationPolicy.Decline
            ? null
            : PlanMuseumEvening(triggered, choice).Reason;

    /// <summary>
    /// The booking a funding choice would make, or the reason it cannot be made. The evening is the catalogue's own event at its
    /// own price on the first date the ordinary calendar rules allow. Ordinary cash and restricted community funds are judged by
    /// the ordinary booking preview; among several funds the first that can pay is used. Draws no identifier.
    /// </summary>
    private MuseumEveningPlan PlanMuseumEvening(TriggeredEvent triggered, EventChoice choice)
    {
        static MuseumEveningPlan Unavailable(string reason) => new(null, null, reason);

        var owner = GetOrganization(triggered.OrganizationId);
        if (!IsPlayerControlled(owner.Id)) return Unavailable(OnlySelected);
        if (triggered.CounterpartOrganizationId is not { } partnerId || !_world.Organizations.ContainsKey(partnerId))
            return Unavailable("The inviting organization is no longer on record.");
        if (!MuseumLetters().Any(letter => letter.Is(MuseumCollaborationInvitedHistoryType)
                && letter.Record.Id == triggered.TriggeringHistoryId && letter.Owner == owner.Id && letter.Partner == partnerId))
            return Unavailable("This invitation has no documented exhibition contact.");

        var template = CommunityEventCatalog.Find(MuseumCollaborationPolicy.EveningKind);
        var leadDays = CommunityLeadDays(owner.Id,template.Kind,MuseumCollaborationPolicy.EveningScale);
        if (_world.CurrentDate.DayNumber > DateOnly.MaxValue.DayNumber - CommunityEventCatalog.MaximumPlanningDays
            || FirstCommunityEventDate(owner, template.Kind, leadDays) is not { } date)
            return Unavailable($"{owner.Name} has no free date for a {template.Name.ToLowerInvariant()} in the next "
                + $"{CommunityEventCatalog.MaximumPlanningDays} days, or one is already pending.");

        var preview = PreviewCommunityEvent(owner.Id, template.Kind, MuseumCollaborationPolicy.EveningScale, date);
        CommunityFundingOption? payment;
        if (choice.Id == MuseumCollaborationPolicy.FundFromCommunityFund)
        {
            var funds = preview.Funding.Where(option => option.FundId is not null).ToList();
            if (funds.Count == 0) return Unavailable($"{owner.Name} holds no open restricted fund for community events.");
            payment = funds.FirstOrDefault(option => option.UnavailableReason is null) ?? funds[0];
        }
        else
            payment = preview.Funding.FirstOrDefault(option => option.FundId is null);
        if (payment is null) return Unavailable("Ordinary cash is not available for this event.");
        return new MuseumEveningPlan(preview, payment, payment.UnavailableReason);
    }

    /// <summary>
    /// Step 3, acceptance. Called by the event resolver after its own resolution record, and only reached when
    /// <see cref="MuseumCollaborationChoiceReason"/> allowed the choice before anything was changed. Books the evening through the
    /// single writer of community events, so the payment, the fund movement and the internal receipt are the ordinary ones; the
    /// receipt also names the contact record and the decision. Then tells both groups that the evening is agreed, without amounts.
    /// Declining does nothing here: the resolution record is the whole of it.
    /// </summary>
    private void ApplyMuseumCollaborationChoice(TriggeredEvent triggered, EventChoice choice)
    {
        if (triggered.DefinitionId != MuseumCollaborationPolicy.Invitation || choice.Id == MuseumCollaborationPolicy.Decline) return;
        var plan = PlanMuseumEvening(triggered, choice);
        if (plan.Reason is not null || plan.Preview is null || plan.Payment is null) return;
        var invitation = MuseumLetters().First(letter => letter.Is(MuseumCollaborationInvitedHistoryType)
            && letter.Record.Id == triggered.TriggeringHistoryId);
        var owner = GetOrganization(triggered.OrganizationId);
        var partner = GetOrganization(invitation.Partner);

        var evening = WriteCommunityEvent(owner, MuseumCollaborationPolicy.EveningScale, plan.Preview, plan.Payment, plan.Payment.FundId,
            [invitation.ContactRecordId, triggered.Id.Value]);
        AddRestrictedHistory(MuseumCollaborationAgreedHistoryType,
            $"{owner.Name} accepted the invitation from {partner.Name} and scheduled a shared {evening.Name.ToLowerInvariant()} for "
            + $"{evening.EventDate:yyyy-MM-dd} at {evening.Venue}, where stories sent by {Name(new CharacterId(invitation.Ids[3]))} "
            + "will be read alongside its own.",
            new[] { owner.Id, partner.Id },
            owner.Id.Value, partner.Id.Value, invitation.ContactRecordId, triggered.Id.Value, evening.Id.Value);
    }

    /// <summary>
    /// Step 4. The ordinary resolver has already decided whether the evening was staffed. A held evening raises how each group
    /// regards the other; an understaffed one lowers only the inviting group's reliability assessment of the host, which did not
    /// deliver what it agreed. The money was spent either way and is not returned.
    /// </summary>
    private void RecordMuseumCollaborationOutcome(MuseumLetter agreed, IReadOnlyList<MuseumLetter> letters, CommunityEvent evening,
        CommunityEventOutcome outcome)
    {
        if (!_world.Organizations.TryGetValue(agreed.Owner, out var owner)
            || !_world.Organizations.TryGetValue(agreed.Partner, out var partner))
            return;
        var held = outcome.Result == CommunityEventResult.Completed;
        var contact = letters.FirstOrDefault(letter => letter.Is(MuseumExhibitionContactHistoryType)
            && letter.Record.Id.Value == agreed.ContactRecordId);
        var sender = contact is null ? partner.Name : $"{Name(new CharacterId(contact.Ids[3]))} of {partner.Name}";
        var text = held
            ? $"{owner.Name} held {evening.Name} at {evening.Venue} with {outcome.Participants.Count} participants and read the stories "
              + $"sent by {sender} alongside its own."
            : $"{evening.Name} at {evening.Venue} was understaffed, so {owner.Name} could not hold the reading it had agreed with {partner.Name}.";
        var record = AddRestrictedHistory(held ? MuseumCollaborationHeldHistoryType : MuseumCollaborationMissedHistoryType, text,
            new[] { owner.Id, partner.Id },
            owner.Id.Value, partner.Id.Value, agreed.ContactRecordId, evening.Id.Value, outcome.HistoryId.Value);
        AddMemories(outcome.Participants, record, text, 3, true);
        if (held)
        {
            var (partnerTrust, partnerAffinity, partnerReliability) = MuseumCollaborationPolicy.HeldPartnerShift;
            var (ownerTrust, ownerAffinity, ownerReliability) = MuseumCollaborationPolicy.HeldOwnerShift;
            ShiftOrganizationRelationship(partner, owner, partnerTrust, partnerAffinity, partnerReliability, record.Id);
            ShiftOrganizationRelationship(owner, partner, ownerTrust, ownerAffinity, ownerReliability, record.Id);
        }
        else
            ShiftOrganizationRelationship(partner, owner, 0, 0, MuseumCollaborationPolicy.MissedReliabilityShift, record.Id);
    }

    private MuseumExhibitionContact ToMuseumContact(MuseumLetter contact, IReadOnlyList<MuseumLetter> letters)
    {
        var id = contact.Record.Id.Value;
        var invited = letters.FirstOrDefault(letter => letter.Is(MuseumCollaborationInvitedHistoryType) && letter.ContactRecordId == id);
        var agreed = letters.FirstOrDefault(letter => letter.Is(MuseumCollaborationAgreedHistoryType) && letter.ContactRecordId == id);
        var outcome = letters.FirstOrDefault(letter => letter.ContactRecordId == id
            && letter.Record.Type is MuseumCollaborationHeldHistoryType or MuseumCollaborationMissedHistoryType);
        var decision = MuseumInvitationDecision(invited);
        var replyDue = contact.Record.Date.AddDays(MuseumCollaborationPolicy.ReplyDays);

        MuseumContactStatus status;
        if (outcome is not null)
            status = outcome.Is(MuseumCollaborationHeldHistoryType) ? MuseumContactStatus.Held : MuseumContactStatus.Missed;
        else if (agreed is not null)
            status = MuseumContactStatus.Agreed;
        else if (decision?.ResolvedOn is not null)
            status = decision.SelectedChoiceId == MuseumCollaborationPolicy.Decline ? MuseumContactStatus.Declined : MuseumContactStatus.Agreed;
        else if (invited is not null)
            status = MuseumContactStatus.Invited;
        else
            status = _world.CurrentDate < replyDue ? MuseumContactStatus.AwaitingReply : MuseumContactStatus.NoReply;

        return new MuseumExhibitionContact(contact.Record.Id, contact.Record.Date, contact.Owner, contact.Partner,
            new EventId(contact.Ids[2]), new CharacterId(contact.Ids[3]), new InternationalProgramId(contact.Ids[4]), status)
        {
            ReplyDueOn = replyDue,
            InvitationId = decision?.Id,
            CommunityEventId = agreed is null ? null : new CommunityEventId(agreed.Ids[4]),
            OutcomeHistoryId = outcome?.Record.Id
        };
    }

    /// <summary>The decision an invitation record put in the exhibiting group's queue, if it is still on record.</summary>
    private TriggeredEvent? MuseumInvitationDecision(MuseumLetter? invited) =>
        invited is null
            ? null
            : _world.TriggeredEvents.FirstOrDefault(item => item.DefinitionId == MuseumCollaborationPolicy.Invitation
                && item.TriggeringHistoryId == invited.Record.Id);

    /// <summary>
    /// The correspondence between two organizations as lines for the observer's own records in the Relationship Iceberg, in
    /// recorded order, with the number of contacts it documents. Both organizations are parties to every line, so each line is
    /// one the observer can already read in its archive; a declined invitation is added from the decision both groups were told
    /// of. Empty for any pair without a contact. Changes nothing and draws no identifiers.
    /// </summary>
    private (IReadOnlyList<IcebergEntry> Entries, int Contacts) MuseumCorrespondenceBetween(OrganizationId observerId, OrganizationId subjectId)
    {
        var letters = MuseumLetters()
            .Where(letter => (letter.Owner == observerId && letter.Partner == subjectId)
                || (letter.Owner == subjectId && letter.Partner == observerId))
            .ToList();
        if (letters.Count == 0) return (Array.Empty<IcebergEntry>(), 0);

        var entries = new List<IcebergEntry>();
        foreach (var letter in letters)
        {
            var entry=new IcebergEntry(letter.Record.Description,MuseumCorrespondenceBasis,letter.Record.Date)
                {Record=letter.Record.Id};
            entries.Add(IndexLetter(letter,letters) is {} mail
                ? entry with {WordingKey="exhibition-mail",WordingValues=[mail]} : entry);
            if (DeclineRecord(letter) is {} answer)
                entries.Add(new IcebergEntry($"{OrganizationNameOf(letter.Owner)} declined the invitation with thanks.",
                    MuseumCorrespondenceBasis,answer.Date)
                    {Record=answer.Id,WordingKey="exhibition-declined",WordingValues=[OrganizationNameOf(letter.Owner)]});
        }
        return (entries, letters.Count(letter => letter.Is(MuseumExhibitionContactHistoryType)));
    }
}
