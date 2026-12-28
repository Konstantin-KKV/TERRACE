using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    /// <summary>
    /// After a repository pilot league season completes, each simulated supporter group of a participating club may fund one
    /// community event (culture, charity or supporter sport) through the ordinary scheduling receipt. Runs once per day after
    /// the day's completed seasons are recorded and the next calendar is planned, and acts only on the completion date itself.
    /// <list type="bullet">
    /// <item>Groups are those of the season's participant clubs that <see cref="CanSimulateMembershipFor"/> allows: never the
    /// selected or player-controlled group, the personal career's group, or an affiliated branch of the selected group.</item>
    /// <item>Only ordinary cash is used, never restricted funds, and one month's dues at today's rate stays in reserve.</item>
    /// <item>An event is feasible when today's matchday roster meets its required participants, its cost fits the spendable cash,
    /// and a date inside the existing lead time and planning window passes the existing fixture and pending-event rules. The
    /// larger open event is chosen over the local one whenever it is feasible by those same criteria.</item>
    /// <item>Among feasible kinds: one with a tradition (established, or established by the next completion) first, then the
    /// most roster members with the event's skill, then catalogue order. For the first booking after an NPC retirement,
    /// a staffed alternative can replace an established tradition with no skilled hosts. After losing a member to seat
    /// shortages, a current volunteer can propose a local alternative at the next booking. After five seasons of story
    /// evenings, a younger incoming leader can host a different event once. The earliest available date is used.</item>
    /// <item>The scheduling record links the season, so a repeated call or a reload on the same day schedules nothing more.
    /// A group with nothing feasible keeps its cash and nothing is recorded, so no identifier is drawn.</item>
    /// </list>
    /// The event is resolved, archived and may become a tradition only through the ordinary community event resolver.
    /// </summary>
    private void PlanNpcCommunityEvents(DateOnly date)
    {
        // Change only new invitations. Already financed commitments always settle.
        if (!_autonomousCommunityEvents || date != _world.CurrentDate ||
            _world.Sandbox?.Rules?.GatheringDue(date) == false
            || date.DayNumber > DateOnly.MaxValue.DayNumber - CommunityEventCatalog.MaximumPlanningDays)
            return;

        var seasons = _world.Seasons
            .Where(season => IsLiveCompetition(season.CompetitionId) && season.CompletedOn == date)
            .OrderBy(season => season.Id.Value)
            .ToList();
        foreach (var season in seasons)
        {
            var groups = _world.Organizations.Values
                .Where(group => season.Participants.Contains(group.ClubId) && CanSimulateMembershipFor(group))
                .OrderBy(group => group.Id.Value)
                .Select(group => group.Id)
                .ToList();
            foreach (var groupId in groups)
            {
                var group = GetOrganization(groupId);
                if (HeldCommunityEventAfter(group.Id, season)) continue;
                if (ChooseNpcCommunityEvent(group) is not { } choice) continue;
                Guid[] context = [season.Id.Value];
                string? proposal = null;
                if (choice.Handover is { } transfer) context = [season.Id.Value, transfer.Value];
                if (choice.Renewal is { } renewal)
                {
                    context = [.. context, renewal.Host.Value, .. renewal.Stories.Select(id => id.Value)];
                    proposal = $"{Name(renewal.Host)} proposed a change after five seasons of story evenings. "
                        + "The group kept its tradition for future gatherings.";
                }
                if (choice.Initiative is { } civic)
                {
                    context = [season.Id.Value, civic.Departure.Value, civic.Host.Value];
                    proposal = $"{Name(civic.Host)} proposed a local food drive after repeated travel exclusions cost the group a member.";
                }
                if (choice.Hosted is { } hosted)
                {
                    context = [season.Id.Value, hosted.Proof.Value, hosted.Host.Value];
                    proposal = $"{Name(hosted.Host)} offered to host a different gathering after delivering the promised group trip.";
                }
                if (choice.Pair is { } pair)
                {
                    context = [season.Id.Value, pair.Newcomer.Value, pair.Regular.Value, pair.Visit.Value,
                        .. pair.Gatherings.Select(id => id.Value), .. pair.Home.Select(id => id.Value)];
                    proposal = $"{Name(pair.Newcomer)} joined {Name(pair.Regular)} at the last gathering. "
                        + "After travelling to an away match together they offered to run something different.";
                }
                WriteCommunityEvent(group, choice.Scale, choice.Preview, choice.Preview.Funding[0], null, context, proposal);
            }
        }
    }

    /// <summary>Whether the group already scheduled the event belonging to this completed season.</summary>
    private bool HeldCommunityEventAfter(OrganizationId organizationId, LeagueSeason season) =>
        _world.CommunityEvents.Any(item => item.OrganizationId == organizationId && item.ScheduledOn == season.CompletedOn
            && _world.History.Any(record => record.Id == item.SchedulingHistoryId && record.RelatedEntityIds.Contains(season.Id.Value)));

    private sealed record LocalInitiative(EventId Departure, CharacterId Host);
    private sealed record MandateHost(CharacterId Host, EventId Proof);
    private sealed record IncomingHost(CharacterId Host, EventId[] Stories);
    private sealed record JointHosts(CharacterId Newcomer, CharacterId Regular, EventId Visit, EventId[] Gatherings, EventId[] Home);

    private (CommunityEventScale Scale, CommunityEventPreview Preview, EventId? Handover, LocalInitiative? Initiative, IncomingHost? Renewal, MandateHost? Hosted, JointHosts? Pair)?
        ChooseNpcCommunityEvent(Organization group)
    {
        var roster = MatchdayRoster(group);
        var spendable = group.Cash - _world.MonthlyDues(group, _world.CurrentDate) - TravelReserve(group);
        var options = new List<(CommunityEventTemplate Template, CommunityEventScale Scale, DateOnly Date, bool Tradition, int Skilled)>();
        foreach (var template in CommunityEventCatalog.Events)
        {
            foreach (var scale in new[] { CommunityEventScale.Open, CommunityEventScale.Local })
            {
                var (_, required, cost) = CommunityTerms(template, scale);
                var leadDays = CommunityLeadDays(group.Id,template.Kind,scale);
                if (roster.Count < required) continue;
                var localPress = template.Kind==CommunityEventKind.Culture && scale==CommunityEventScale.Local &&
                    FleetbogenPress.Participates(_world,group.Id);
                if (!localPress && cost > spendable) continue;
                if (FirstCommunityEventDate(group, template.Kind, leadDays) is not { } date) continue;
                var available=roster;
                if (localPress)
                {
                    if (CommunityTerms(template,scale,group.Id,date).Cost > spendable) continue;
                    available=CommunityVenueRoster(group,template.Kind,date,scale,_world.CurrentDate,out _).Roster;
                    if (available.Count < required) continue;
                }
                var skilled = available.Count(id => _world.Characters.TryGetValue(id, out var member) && member.Skills.Contains(template.Skill));
                // An old catalogue entry alone cannot outrank today's volunteers.
                var tradition = StoryLink(group.Id, template.Kind, date, available, required) is { Stories: > 0 }
                    || CompletionEstablishesTradition(group.Id, template.Kind);
                options.Add((template, scale, date, tradition, skilled));
                break; // the open event when it is feasible, otherwise the local one
            }
        }

        if (options.Count == 0) return null;
        var best = options
            .OrderByDescending(option => option.Tradition)
            .ThenByDescending(option => option.Skilled)
            .ThenBy(option => (int)option.Template.Kind)
            .First();
        EventId? handover = null;
        LocalInitiative? initiative = null;
        IncomingHost? renewal = null;
        if (best.Tradition && best.Skilled == 0 && HasCommunityTradition(group.Id, best.Template.Kind)
            && options.Any(o => !o.Tradition && o.Skilled > 0) && FirstBookingAfterHandover(group, out _) is { } transfer)
        {
            best = options.Where(o => !o.Tradition && o.Skilled > 0)
                .OrderByDescending(o => o.Skilled).ThenBy(o => (int)o.Template.Kind).First();
            handover = transfer;
        }
        else if (best.Template.Kind == CommunityEventKind.Culture
            && options.Any(o => o.Template.Kind == CommunityEventKind.Charity && o.Skilled > 0)
            && InitiativeAfterDeparture(group, roster) is { } civic)
        {
            best = options.Single(o => o.Template.Kind == CommunityEventKind.Charity);
            initiative = civic;
        }
        else if (_contextualEvents && best.Template.Kind == CommunityEventKind.Culture && best.Skilled > 0
            && HasCommunityTradition(group.Id, best.Template.Kind) && group.LeaderId is { } leader
            && leader != _world.Career?.CharacterId && roster.Contains(leader)
            && !LeadershipQuestionPending(group.Id) && OpenDispute(group.Id) is null
            && FirstBookingAfterHandover(group, out var previous) is { } appointment
            && GetCharacter(leader).BirthDate > GetCharacter(previous).BirthDate)
        {
            // The new leader must be personally qualified to host the proposed
            // gathering. A veteran with the skill cannot sponsor it for them.
            var alternative = options.Where(o => !o.Tradition && o.Skilled > 0
                    && GetCharacter(leader).Skills.Contains(o.Template.Skill))
                .OrderByDescending(o => o.Skilled).ThenBy(o => o.Template.Kind).FirstOrDefault();
            if (alternative.Template is not null && RecentStoryRun(group.Id, leader) is { } stories)
            {
                best = alternative;
                handover = appointment;
                renewal = new IncomingHost(leader, stories);
            }
        }
        // The newly elected chair has delivered a shared journey. Prefer a
        // different activity they can personally host. Their first funded
        // booking can fall next season when the trip used the available cash.
        // Never pre-empt the earlier departure and retirement proposals.
        MandateHost? hosted = null;
        if (_contextualEvents && handover == null && initiative == null && group.LeaderId is { } chair
            && roster.Contains(chair) && chair != _world.Career?.CharacterId
            && _world.LeadershipDecisions.LastOrDefault(d => d.OrganizationId == group.Id)
                is { Outcome: { Kind: LeadershipOutcomeKind.Succession } result } vote && result.LeaderId == chair
            && _world.History.LastOrDefault(h => h.Type == TravelMandate.Kept && _world.CurrentDate.Year - h.Date.Year <= 1
                && h.RelatedEntityIds.First() == group.Id.Value) is { } success
            && _world.History.Any(h => h.Id.Value == success.RelatedEntityIds.ElementAt(1)
                && h.RelatedEntityIds.Contains(vote.Id.Value))
            && !_world.CommunityEvents.Any(e => e.OrganizationId == group.Id && e.ScheduledOn >= success.Date))
        {
            var alternative = options.Where(o => o.Template.Kind != best.Template.Kind && !o.Tradition
                && GetCharacter(chair).Skills.Contains(o.Template.Skill))
                .OrderByDescending(o => o.Skilled).ThenBy(o => o.Template.Kind).FirstOrDefault();
            if (alternative.Template != null)
            {
                best = alternative;
                hosted = new MandateHost(chair, success.Id);
            }
        }
        JointHosts? pair = null;
        if (_contextualEvents && best.Tradition && best.Template.Kind == CommunityEventKind.Culture
            && handover == null && initiative == null && hosted == null
            && options.Count > 1 && !LeadershipQuestionPending(group.Id) && OpenDispute(group.Id) == null)
        {
            // A regular can back a recent arrival. Require a shared trip
            // since the gathering and a real host for the proposed activity.
            foreach (var other in options.Where(o => o.Template.Kind != best.Template.Kind && o.Skilled > 0)
                         .OrderBy(o => _world.CommunityEvents.LastOrDefault(e => e.OrganizationId == group.Id
                             && e.Kind == o.Template.Kind)?.EventDate ?? DateOnly.MinValue)
                         .ThenByDescending(o => o.Skilled).ThenBy(o => o.Template.Kind))
            {
                var (room, _) = CommunityVenueRoster(group, other.Template.Kind, other.Date, other.Scale, _world.CurrentDate, out _);
                pair = JointProposal(group, best.Template.Kind, other.Template.Skill, room);
                if (pair == null) continue;
                best = other;
                break;
            }
        }
        // The returning host may lead the first programme of the next season
        // after another shared paid trip. Do not displace a mandate or a dispute.
        if(_contextualEvents && best.Template.Kind==CommunityEventKind.Culture && handover==null &&
           initiative==null && hosted==null && pair==null && !LeadershipQuestionPending(group.Id) &&
           OpenDispute(group.Id)==null && ProgrammeReturn.For(_world,group.Id,_world.CurrentDate) is {ReturnTrip:not null} voice &&
           voice.Regular!=_world.Career?.CharacterId && voice.NewHost!=_world.Career?.CharacterId)
        {
            var alternative=options.FirstOrDefault(o=>o.Template.Kind==voice.Learned);
            if(alternative.Template!=null)
            {
                var (room,_)=CommunityVenueRoster(group,voice.Learned,alternative.Date,alternative.Scale,_world.CurrentDate,out _);
                var (_,need,_)=CommunityTerms(alternative.Template,alternative.Scale);
                if(room.Count>=need && ProgrammeVoices(group,voice.Learned,room)!=null) best=alternative;
            }
        }
        var funding = new[] { new CommunityFundingOption(null, "Ordinary cash", null) };
        return (best.Scale, CommunityPreviewFor(group, best.Template, best.Scale, best.Date, funding), handover, initiative, renewal, hosted, pair);
    }

    private JointHosts? JointProposal(Organization group, CommunityEventKind current, CharacterSkill skill,
        IReadOnlyList<CharacterId> room)
    {
        var run = _world.CommunityEvents.Where(e => e.OrganizationId == group.Id && e.Outcome != null)
            .OrderByDescending(e => e.EventDate).Take(3).ToArray();
        var gap = CommunityHosting.MissingYear(run, _world.CurrentDate.Year);
        if (run.Length != 3 || run.Where((e, i) => e.Kind != current || e.Outcome!.Result != CommunityEventResult.Completed
                || gap == null && e.EventDate.Year != _world.CurrentDate.Year - i - 1).Any()) return null;
        var eligible = room.Where(id => id != _world.Career?.CharacterId
            && GetCharacter(id).SteppedBackOn == null && run[0].Outcome!.Participants.Contains(id)).ToArray();
        var newcomers = eligible.Where(id => id != group.LeaderId && !GetCharacter(id).Skills.Contains(skill)
            && !run[1].Outcome!.Participants.Contains(id) && !run[2].Outcome!.Participants.Contains(id)).ToArray();
        if (newcomers.Length == 0) return null;
        var regulars = eligible.Where(id => GetCharacter(id).Skills.Contains(skill) && run.Skip(1).All(e => e.Outcome!.Participants.Contains(id))).ToArray();
        if (regulars.Length == 0) return null;
        foreach (var plan in _world.MatchdayPlans.Where(p => p.OrganizationId == group.Id && p.Venue == MatchdayVenue.Away && p.Cost > 0
                     && p.Cancellation == null && p.Outcome?.ResolvedOn > run[0].EventDate)
                 .OrderByDescending(p => p.Outcome!.ResolvedOn).ThenBy(p => p.Id.Value))
        {
            var visit = plan.Outcome!;
            var first = newcomers.FirstOrDefault(visit.Attendees.Contains);
            var regular = regulars.FirstOrDefault(visit.Attendees.Contains);
            if (first == default || regular == default) continue;
            EventId[] home = [];
            if (gap != null)
            {
                // Both people returned together in the year without an event.
                // A single appearance might be incidental. The chair cannot
                // underwrite this exception on their own.
                var dates = _world.MatchdayPlans.Where(p => p.OrganizationId == group.Id &&
                    p.Venue == MatchdayVenue.Home && p.Cost > 0 && p.Cancellation == null &&
                    p.Outcome?.ResolvedOn.Year == gap).Select(p => p.Outcome!)
                    .OrderBy(o => o.ResolvedOn).ThenBy(o => o.HistoryId.Value).ToArray();
                var shared = (from person in newcomers where visit.Attendees.Contains(person)
                              from mentor in regulars where mentor != @group.LeaderId && visit.Attendees.Contains(mentor)
                              let games = dates.Where(o => o.Attendees.Contains(person) && o.Attendees.Contains(mentor))
                                  .DistinctBy(o => o.ResolvedOn).Take(2).Select(o => o.HistoryId).ToArray()
                              where games.Length == 2 select (person, mentor, games)).FirstOrDefault();
                if (shared.games == null) continue;
                (first, regular, home) = shared;
            }
            return new(first, regular, visit.HistoryId, run.Select(e => e.Outcome!.HistoryId).ToArray(),home);
        }
        return null;
    }

    private void TeachCommunityHost(Organization group, CommunityEvent item, CharacterSkill skill)
    {
        if (item.Outcome is not { Result: CommunityEventResult.Completed } done
            || _world.History.LastOrDefault(h => h.Id == item.SchedulingHistoryId) is not { } booking
            || !CommunityHosting.TryPair(booking, out var newcomer, out var regular)
            || newcomer == _world.Career?.CharacterId || regular == _world.Career?.CharacterId
            || !done.Participants.Contains(newcomer) || !done.Participants.Contains(regular)
            || GetCharacter(newcomer).SteppedBackOn != null || GetCharacter(regular).SteppedBackOn != null
            || !GetCharacter(regular).Skills.Contains(skill) || !GetCharacter(newcomer).Skills.Add(skill)) return;
        RecordInternal(group, CommunityHosting.Learned,
            $"{Name(newcomer)} helped {Name(regular)} run {item.Name} and can now host it.",
            null, group.Id.Value, item.Id.Value, booking.Id.Value, done.HistoryId.Value, newcomer.Value, regular.Value);
    }

    // Five successive completed seasons with no intervening alternative.
    // The incoming host must have witnessed the most recent evening.
    private EventId[]? RecentStoryRun(OrganizationId group, CharacterId host)
    {
        var stories = new List<EventId>();
        var year = _world.CurrentDate.Year - 1;
        foreach (var item in _world.CommunityEvents.Where(e => e.OrganizationId == group
                     && e.Outcome?.Result == CommunityEventResult.Completed).OrderByDescending(e => e.EventDate))
        {
            if (item.Kind != CommunityEventKind.Culture) return null;
            if (item.EventDate.Year > year) continue;
            if (item.EventDate.Year != year || stories.Count == 0 && !item.Outcome!.Participants.Contains(host)) return null;
            stories.Add(item.Outcome!.HistoryId);
            if (stories.Count == 5) return stories.ToArray();
            --year;
        }
        return null;
    }

    // The departure already records distinct seasons without a seat. Only the next
    // booking can respond to it. Never fabricate a volunteer or re-admit the leaver.
    private LocalInitiative? InitiativeAfterDeparture(Organization group, IReadOnlyList<CharacterId> roster)
    {
        if (!_autonomousSeasonReview || LeadershipQuestionPending(group.Id) || OpenDispute(group.Id) != null) return null;
        var host = roster.FirstOrDefault(id => id != _world.Career?.CharacterId
            && GetCharacter(id).Skills.Contains(CharacterSkill.CommunityWork));
        if (host == default) return null;
        for (var index = _world.History.Count - 1; index >= 0; index--)
        {
            var record = _world.History[index];
            if (record.Date.Year <= _world.CurrentDate.Year - SeatReviewYears) break;
            if (record.Type == "CommunityEventScheduled" && record.RelatedEntityIds.Contains(group.Id.Value)) break;
            if (record.Type != "NpcAwayMemberLeft" || record.RestrictedTo is not { Count: 1 }
                || !record.RestrictedTo.Contains(group.Id) || record.RelatedEntityIds.Count < 3 + RepeatedShortageSeasons
                || record.RelatedEntityIds.First() != group.Id.Value) continue;
            var former = new CharacterId(record.RelatedEntityIds.ElementAt(1));
            if (group.Members.GetValueOrDefault(former) != MembershipStatus.FormerMember) return null;
            return new(record.Id, host);
        }
        return null;
    }

    // The automatic handover vacates and fills the office on the same day.
    // A rescheduled gathering, an ordinary appointment or a renewed mandate
    // cannot open this window. Journal order also distinguishes same-day actions.
    private EventId? FirstBookingAfterHandover(Organization group, out CharacterId previous)
    {
        previous = default;
        if (!_autonomousSuccession || group.LeaderId is not { } leader) return null;
        HistoricalEvent? appointment = null;
        Guid? outgoing = null;
        for (var index = _world.History.Count - 1; index >= 0; index--)
        {
            var record = _world.History[index];
            if (appointment != null && record.Date != appointment.Date) return null;
            if (!record.RelatedEntityIds.Contains(group.Id.Value)) continue;
            if (record.Type == "CommunityEventScheduled") return null;
            if (record.Type == "LeadershipSuccession")
            {
                if (appointment != null || record.RelatedEntityIds.FirstOrDefault() != leader.Value) return null;
                appointment = record;
            }
            if (record.Type == "LeadershipVacated") outgoing = record.RelatedEntityIds.FirstOrDefault();
            if (record.Type == "NpcLeaderSteppedBack")
            {
                if (outgoing is not { } former || former != record.RelatedEntityIds.FirstOrDefault()) return null;
                previous = new CharacterId(former);
                return appointment?.Id;
            }
        }
        return null;
    }

    private DateOnly? FirstCommunityEventDate(Organization group, CommunityEventKind kind, int leadDays)
    {
        for (var days = leadDays; days <= CommunityEventCatalog.MaximumPlanningDays; days++)
        {
            var date = _world.CurrentDate.AddDays(days);
            if (_world.DueAsVisitor(group.Id,date)==null &&
                CommunityCalendarReason(group, kind, date, leadDays) is null) return date;
        }

        return null;
    }
}
