using Terrace.Core;

namespace Terrace.Simulation;

public enum DecisionTopic
{
    HomeBudget, GroupBudget, TravelResponse, PersonalTicket, GroupBooking, StandOrder,
    Recommendation, MembershipReview, Admission, Refusal, Debrief, Leadership, Council, Match, ArchiveLesson, StandPartners, Court, EmptyTravel, HomeAccess, TraineeReference, ReturnShift, CrewBooking, StandResponse
}

public enum DecisionPriority { Deadline, Result, Commitment, Opportunity }

/// <summary>On is the day to act or inspect. Due is the associated settlement or match date.</summary>
public sealed record DecisionEntry(DecisionTopic Topic, DecisionPriority Priority, DateOnly On,
    DateOnly? Due = null, FixtureId? Fixture = null, OrganizationId? Group = null,
    TriggeredEventId? Event = null, decimal Amount = 0)
{
    // Requoted on each read and checked again by the booking command.
    public PersonalTripOffer? Crossing { get; init; }
    public FixtureId? Connection { get; init; }
    public AwayStayOffer? Stay { get; init; }
    public HouseholdSlot? Home { get; init; }
    public decimal ThroughFare { get; init; }
    public decimal Recoverable { get; init; }
    public PersonalRefund.Change? Admission { get; init; }
    public CourtSession? Court { get; init; }
    public bool BelowCondition { get; init; }
    public LearnerInvitation? Learner { get; init; }
    public EventId? PersonalOutcome { get; init; }
    public CrewBooking? Crew { get; init; }
}

public sealed partial class CampaignSimulator
{
    public const int DecisionWindowDays = 28;

    /// <summary>One normal simulation run, capped at four weeks. A deadline still open
    /// today blocks automatic skipping. Explicit day, week and match steps remain available.</summary>
    public CampaignSimulationResult AdvanceToDecision(DateOnly? until = null)
    {
        var today = _world.CurrentDate;
        var limit = DecisionLimit();
        if (until < today || until > limit) throw new ArgumentOutOfRangeException(nameof(until));
        return AdvanceToCore(DecisionStop() == null ? until ?? limit : today, interruptible: true);
    }

    private DateOnly DecisionLimit() => DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber,
        _world.CurrentDate.DayNumber + DecisionWindowDays));

    public DecisionEntry? DecisionStop(bool afterAdvance = false) => JournalThrough(_world.CurrentDate)
        .FirstOrDefault(item => item.Priority == DecisionPriority.Deadline ||
            afterAdvance && item.Priority == DecisionPriority.Result);

    public IReadOnlyList<DecisionEntry> DecisionJournal() => JournalThrough(DecisionLimit()).ToArray();

    /// <summary>Known decision windows crossed by an explicit step. Landing on
    /// the last actionable day still leaves the decision open. A forecast does
    /// not run the clock or try to predict new events beyond the live journal.</summary>
    public IReadOnlyList<DecisionEntry> DeadlinesBefore(DateOnly destination)
    {
        if (destination <= _world.CurrentDate) return [];
        var limit = DecisionLimit();
        return JournalThrough(destination > limit ? limit : destination)
            .Where(item => item.Priority == DecisionPriority.Deadline && item.On < destination)
            .ToArray();
    }

    private IEnumerable<DecisionEntry> JournalThrough(DateOnly end)
    {
        var today = _world.CurrentDate;
        var items = _world.Career is { IsPersonalMode: true } career ? PersonalJournal(career, today, end)
            : _world.SelectedOrganizationId is { } id && IsPlayerControlled(id)
                ? GroupJournal(GetOrganization(id), today, end) : [];
        return items.Where(item => item.On >= today && item.On <= end)
            .OrderBy(item => item.On).ThenBy(item => item.Priority).ThenBy(item => item.Topic)
            .ThenBy(item => item.Fixture?.Value).ThenBy(item => item.Group?.Value).ThenBy(item => item.Event?.Value);
    }

    public DecisionEntry? CourtDeadline()
    {
        if (_world.Career is not {IsPersonalMode:true} career ||
            career.Sport?.LastOrDefault() is not {Result:null} sport ||
            sport.Day.DayNumber-_world.CurrentDate.DayNumber!=1) return null;
        var fee=sport.Slot().Fee(sport.Rate);
        var shortfall=Math.Max(0,fee-_world.PersonalBalance(career.CharacterId));
        bool below=career.Health<CourtSlot.MinimumCondition;
        return shortfall>0 || below
            ? new(DecisionTopic.Court,DecisionPriority.Deadline,_world.CurrentDate,sport.Day,Amount:shortfall)
                {Court=sport,BelowCondition=below}
            : null;
    }

    private IEnumerable<DecisionEntry> PersonalJournal(PersonalCareer career, DateOnly today, DateOnly end)
    {
        // Voluntary contacts must never interrupt a time jump. Only compute
        // them for a displayed plan, with today's time and willingness.
        if (end > today)
        {
            foreach (var invitation in LearnerDates(career, today)) yield return invitation;
            foreach (var hearing in StandQuestions().Where(question => question.Filed == null))
                yield return new(DecisionTopic.StandResponse, DecisionPriority.Opportunity, today,
                    hearing.Closes, Group: hearing.Group);
        }

        // Sports settle before Monday pay. An ordinary booking is a plan.
        // On the last day to withdraw only stop for an observed shortfall.
        // Do not assume pay, future weather or undisclosed roster changes.
        if (career.Sport?.LastOrDefault() is { } sport)
        {
            var fee=sport.Slot().Fee(sport.Rate);
            if (sport.Result==null && sport.Day>today)
            {
                if (CourtDeadline() is { } warning) yield return warning;
                if (sport.Day<=end)
                    yield return new(DecisionTopic.Court,DecisionPriority.Commitment,sport.Day,sport.Day,Amount:fee)
                        {Court=sport};
            }
            else if (sport.ClosedOn==today && sport.Record!=null && sport.BookedOn<today &&
                sport.Result!=CourtResult.Withdrawn)
                yield return new(DecisionTopic.Court,DecisionPriority.Result,today,today,Amount:sport.Charge.HasValue ? fee : 0)
                    {Court=sport};
        }

        if (HomeDecision(career,today,end) is { } home) yield return home;

        foreach (var application in career.Commitments.AsEnumerable().Reverse()
                     .TakeWhile(c => today.DayNumber - c.On.DayNumber <= CareerReviewDeadline)
                     .Where(c => c.Kind is CareerCommitmentKind.Apply or CareerCommitmentKind.VouchForTrainee))
        {
            var bid = _world.MembershipCandidacies.FirstOrDefault(b => b.Id.Value == application.Subject);
            if (bid == null) continue;
            if (bid.ResolvedOn == today)
                yield return new(bid.Status == CandidacyStatus.Admitted ? DecisionTopic.Admission : DecisionTopic.Refusal,
                    DecisionPriority.Result, today, Group: bid.OrganizationId);
            if (!bid.IsOpen) continue;
            var closes = application.On.AddDays(CareerReviewDeadline);
            yield return new(DecisionTopic.MembershipReview, DecisionPriority.Commitment, closes, Group: bid.OrganizationId);
            if (application.Kind == CareerCommitmentKind.Apply && bid.Recommendation == null &&
                closes.DayNumber - 1 <= end.DayNumber && PersonalProgressionChoices(bid.OrganizationId)
                    .Any(c => c.Kind == CareerCommitmentKind.SeekSponsor && c.UnavailableReason == null))
                yield return new(DecisionTopic.Recommendation, DecisionPriority.Deadline, closes.AddDays(-1), closes, Group: bid.OrganizationId);
        }

        foreach (var group in career.Commitments.Where(c => c.Kind == CareerCommitmentKind.VouchForTrainee)
                     .Select(c => c.OrganizationId).OfType<OrganizationId>().Distinct())
            foreach (var review in DebriefOpportunities(career, GetOrganization(group)))
            {
                var expires = review.Plan.Outcome!.ResolvedOn.AddDays(PersonalCareer.DebriefDays);
                if (expires <= end && PersonalProgressionChoices(group).Any(c => c.Debrief?.Plan.Id == review.Plan.Id
                    && c.UnavailableReason == null))
                    yield return new(DecisionTopic.Debrief, DecisionPriority.Deadline, expires, Group: group);
            }

        var club = _world.PrimaryClub(career.CharacterId);
        foreach (var game in _world.Fixtures.Where(f => f.Date >= today && f.Date.DayNumber <= end.DayNumber +
                     (f.Kind == FootballFixtureKind.InternationalClubFriendly ? CoastAgreement.PermitDays : 4)
                     && _world.PersonalTravelSide(career,f,club) != null))
        {
            if (career.Trips.Any(t => t.FixtureId == game.Id && (!PersonalRefund.Closed(t) || JourneyHomeHours(game.Date) > 0))
                || career.AwayDays?.Any(d => d.Fixture == game.Id) == true)
            {
                // The sign-up reserves the person's time. It buys no transport.
                // Recheck after the council's turn and stop only if this member
                // can still fund a real departure for this date.
                if (game.Date > today && career.AwayDays?.Find(d => d.Fixture == game.Id) is
                    { Group: { } group, Choice: AwayDayChoice.WithGroup, Result: null } &&
                    SignedDeparture(group, game.Id) is { } fare && fare.LastDay <= end)
                    yield return new DecisionEntry(DecisionTopic.CrewBooking, DecisionPriority.Deadline,
                        fare.LastDay, game.Date, game.Id, group) { Crew = fare };
                // Only an already reserved home seat whose admission terms have actually
                // changed. A pass returns its share for this date. Requote on every step.
                if (game.Date > today && game.Date.DayNumber - 1 <= end.DayNumber &&
                    career.Trips.Any(t => t.FixtureId == game.Id && t.Travel == PersonalTravel.HomeTicket && t.Result == null) &&
                    PreviewTicketReturn(game.Id) is { Refund: > 0 } offer && offer.Tickets[0].Home is { } notice)
                    yield return new DecisionEntry(DecisionTopic.HomeAccess, DecisionPriority.Deadline,
                        game.Date.AddDays(-1), game.Date, game.Id) { Recoverable = offer.Refund, Admission = notice };
                // A returned fare can coexist with a later plan to stay home.
                // Present the activity which actually settled on the match day.
                var outcome = game.Result == null ? null :
                    career.AwayDays?.Find(d => d.Fixture == game.Id)?.Outcome ??
                    career.Trips.Find(t => t.FixtureId == game.Id && !PersonalRefund.Closed(t))?.OutcomeId;
                yield return new DecisionEntry(DecisionTopic.Match, game.Result == null ? DecisionPriority.Commitment : DecisionPriority.Result,
                    game.Date, Fixture: game.Id) { PersonalOutcome = outcome };
                continue;
            }
            if (game.Date <= today || game.Result != null) continue;
            // The transfer, rather than the outbound leg, can set the booking
            // cutoff. Keep ordinary single fares available after it closes.
            DateOnly? stayDeadline = null;
            if (game.AwayClubId == club && CityJourneyRegistry.ForVisitor(_world,club,game) is { } road)
            {
                foreach (var route in ItineraryConnections(game.Id))
                    if (route.Block == null)
                        yield return new DecisionEntry(DecisionTopic.PersonalTicket,DecisionPriority.Deadline,
                            route.Journey.Deadline,game.Date,game.Id)
                            { Connection = route.Journey.Last.Id, ThroughFare = route.Total };
                // The last evening to reserve the rooms may fall between
                // group sign-up and the last day for an express ticket.
                int roomDay = game.Date.DayNumber - AwayStay.LeadDays(road.Journey);
                if (roomDay >= today.DayNumber && roomDay <= end.DayNumber)
                {
                    var window = PersonalTripOffers(game.Id).Where(t => t.Hours>10 && t.Kilometres.HasValue)
                        .Select(t => PreviewAwayStay(game.Id,t.Travel)).OfType<AwayStayOffer>()
                        .Where(t => t.Block == null).OrderBy(t => t.Stay.Deadline)
                        .ThenBy(t => t.Stay.Total()).ThenBy(t => t.Travel).FirstOrDefault();
                    if (window != null)
                    {
                        stayDeadline = window.Stay.Deadline;
                        yield return new DecisionEntry(DecisionTopic.PersonalTicket,DecisionPriority.Deadline,
                            window.Stay.Deadline,game.Date,game.Id) { Stay = window };
                    }
                }
            }
            var away = PersonalAwayOffers(game.Id).Where(o => o.Block == null).ToArray();
            if (away.Length == 0)
            {
                var tickets = PersonalTripOffers(game.Id).Where(t => t.UnavailableReason == null).ToArray();
                if (tickets.Length == 0) continue;
                // Rail can close before express. A permit can close both at once.
                // Keep one actionable stop and allow a deliberate day step to
                // reveal the remaining fare, if any, on the following day.
                var crossing = tickets.Where(t => t.Passage != null)
                    .OrderBy(t => t.Passage!.Deadline).ThenBy(t => t.Cost).ThenBy(t => t.Travel).FirstOrDefault();
                if (crossing?.Passage is { } passage)
                {
                    yield return new DecisionEntry(DecisionTopic.PersonalTicket,DecisionPriority.Deadline,
                        passage.Deadline,game.Date,game.Id) { Crossing = crossing };
                    continue;
                }
            }
            // NPCs allocate seats at the end of their booking day. Protect the
            // preceding day, without exposing a group's cash or private plan.
            var lead = _autonomousMatchdayPlanning ? away.Where(o => o.Group.HasValue)
                .Select(o => RegionalJourneyFor(o.Group!.Value, game.Id)?.BookingDays ?? 1)
                .DefaultIfEmpty(0).Max() : 0;
            var deadline = game.Date.AddDays(-1 - lead);
            if (deadline < today) deadline = game.Date.AddDays(-1);
            if (deadline == stayDeadline) continue;
            yield return new(away.Length > 0 ? DecisionTopic.TravelResponse : DecisionTopic.PersonalTicket,
                DecisionPriority.Deadline, deadline, game.Date, game.Id);
        }
    }

    private IEnumerable<DecisionEntry> GroupJournal(Organization group, DateOnly today, DateOnly end)
    {
        var id = group.Id;
        if (OpenLeadershipDecision(id) is { } office)
            yield return new(DecisionTopic.Leadership, office.OpenedOn == today && ViewLeadership(id).Open!.Approaches
                .Any(a => a.UnavailableReason == null) ? DecisionPriority.Deadline : DecisionPriority.Opportunity, today, Group: id);
        foreach (var request in PendingPlayerEvents())
        {
            if (StandHandover.Applies(request.DefinitionId) || request.DefinitionId == GroupService.Key || request.DefinitionId == TraditionProject.Key
                || request.DefinitionId == ArchiveCustody.Key || StandReturn.Applies(request.DefinitionId))
            {
                var closes = request.TriggeredOn.AddDays(StandHandover.Applies(request.DefinitionId) ? StandHandover.Window
                    : request.DefinitionId == GroupService.Key ? GroupService.Window
                    : StandReturn.Applies(request.DefinitionId) ? StandReturn.Window
                    : request.DefinitionId == ArchiveCustody.Key ? ArchiveCustody.Window : TraditionProject.Current.DecisionDays);
                yield return new(DecisionTopic.Council, DecisionPriority.Deadline, closes.AddDays(-1), closes,
                    Group: id, Event: request.Id);
                continue;
            }
            var urgent = request.TriggeredOn == today && request.DefinitionId != DuesReviewDefinition
                && request.DefinitionId != FixtureReflectionDefinition && _world.EventDefinitions[request.DefinitionId].Choices
                    .Any(c => ChoiceUnavailableReason(request, c) == null);
            yield return new(DecisionTopic.Council, urgent ? DecisionPriority.Deadline : DecisionPriority.Opportunity,
                today, Group: id, Event: request.Id);
        }

        foreach (var e in _world.TriggeredEvents.Where(e => e.OrganizationId == id && StandReturn.Applies(e.DefinitionId)))
            if (StandReturn.Due(e) is { } due)
                yield return new(DecisionTopic.StandPartners, due == today ? DecisionPriority.Result : DecisionPriority.Commitment,
                    due,Group: id,Event: e.Id);

        if (_world.EventDefinitions.ContainsKey(ArchiveCustody.Key))
            foreach (var transfer in _world.TriggeredEvents.Where(e => e.OrganizationId == id && e.DefinitionId == ArchiveCustody.Key
                         && e.ResolvedOn != null && ArchiveCustody.Skill(e.SelectedChoiceId) != null))
            {
                var day = transfer.ResolvedOn!.Value.AddDays(ArchiveCustody.Delay);
                yield return new(DecisionTopic.ArchiveLesson,day == today ? DecisionPriority.Result : DecisionPriority.Commitment,
                    day,Group: id,Event: transfer.Id);
            }

        foreach (var date in CashbookPaymentsOf(id).Where(p => p.Due > today).GroupBy(p => p.Due))
        {
            var due = date.Sum(item => item.Amount);
            yield return due > group.Cash
                ? new(DecisionTopic.GroupBudget, DecisionPriority.Deadline, date.Key.AddDays(-1), date.Key, Group: id, Amount: due - group.Cash)
                : new(DecisionTopic.GroupBudget, DecisionPriority.Commitment, date.Key, date.Key, Group: id, Amount: due);
        }

        foreach (var game in _world.Fixtures.Where(f => f.Date >= today && f.Date.DayNumber <= end.DayNumber + DecisionWindowDays
                     && _world.SupporterVenueOf(group, f) != null))
        {
            var plan = MatchdayPlanRecord(id, game.Id);
            var display = ChoreographyFor(id, game.Id);
            if (plan is { Cancellation: null } || display is { Cancellation: null })
                yield return new(DecisionTopic.Match, game.Result == null ? DecisionPriority.Commitment : DecisionPriority.Result,
                    game.Date, Fixture: game.Id, Group: id);
            if (game.Date <= today || game.Result != null) continue;
            var days = game.Date.DayNumber - end.DayNumber;
            // A paid trip can lose its entire travelling party after booking.
            // Requote on the last recoverable day. No pause for a full or
            // partly filled trip, a locked rehearsal or a zero return.
            if (plan is { Venue: MatchdayVenue.Away, Cancellation: null, Outcome: null } &&
                days <= MatchdayPlanCancellation.RefundNoticeDays &&
                PreviewAwayTravelCancellation(id,game.Id) is
                    { CanCancel:true, Refund:>0, HalfRefundUntil:{ } last } terms &&
                ProjectedMatchdayMembers(id,game.Id).Count == 0)
                yield return new DecisionEntry(DecisionTopic.EmptyTravel,DecisionPriority.Deadline,
                    last,game.Date,game.Id,id) { Recoverable=terms.Refund };
            if (plan == null && (days <= 1 || game.AwayClubId == group.ClubId))
                foreach (var lead in PreviewMatchdayOptions(id, game.Id).Where(o => o.UnavailableReason == null)
                             .Select(o => o.BookingDays).Distinct())
                    yield return new(DecisionTopic.GroupBooking, DecisionPriority.Deadline,
                        game.Date.AddDays(-lead), game.Date, game.Id, id);
            if (display != null || game.HomeClubId != group.ClubId ||
                !_world.StandDesigns.Any(d => d.OwnerId == id)) continue;
            foreach (var lead in PreviewChoreographyOptions(id, game.Id)
                         .Where(o => o.UnavailableReason == null && o.Layout.Design != null && o.PartnerId == null)
                         .Select(o => o.Layout.Design!.PreparationDays).Distinct())
                yield return new(DecisionTopic.StandOrder, DecisionPriority.Deadline,
                    game.Date.AddDays(-lead), game.Date, game.Id, id);
        }
    }
}
