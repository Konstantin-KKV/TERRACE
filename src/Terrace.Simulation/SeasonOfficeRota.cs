using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    private HistoricalEvent? RotaOrder(OrganizationId owner) =>
        _world.History.FindLast(h => SeasonOffice.IsOrder(h.Type) && h.RelatedEntityIds.First() == owner.Value);

    public bool IsDelegated(OrganizationId owner) => RotaOrder(owner)?.Type == SeasonOffice.Appointed;

    public CharacterId? TravelDelegate(OrganizationId owner) =>
        RotaOrder(owner) is { Type: SeasonOffice.Appointed } order
            ? new CharacterId(order.RelatedEntityIds.ElementAt(1)) : null;

    public IReadOnlyList<CharacterId> AvailableDelegates(OrganizationId owner)
    {
        var g = GetOrganization(owner);
        if (!ManagementSeason(g) || !HasIntake(g) || g.LeaderId is not { } leader || LeadershipQuestionPending(owner)
            || OpenDispute(owner) != null) return [];
        var previous = _world.MatchdayPlans.Where(p => p.OrganizationId == owner && p.Cost > 0 && p.Outcome != null)
            .SelectMany(p => p.Outcome!.Attendees).ToHashSet();
        return g.Members.Where(k => k.Key != leader && k.Value is MembershipStatus.ActiveMember or MembershipStatus.Organizer
                && previous.Contains(k.Key) && GetCharacter(k.Key).SteppedBackOn == null
                && TieOf(k.Key,leader) is not { Trust: < 0 } && TieOf(leader,k.Key) is not { Trust: < 0 })
            .OrderByDescending(k => GetCharacter(k.Key).Skills.Contains(CharacterSkill.Logistics))
            .ThenByDescending(k => k.Value).ThenByDescending(k => TieOf(leader,k.Key)?.Trust ?? 0)
            .ThenBy(k => k.Key.Value).Select(k => k.Key).ToList();
    }

    public void SetTravelDelegate(OrganizationId owner, CharacterId? person)
    {
        var g = GetOrganization(owner);
        var prior = TravelDelegate(owner);
        if (!ManagementSeason(g) || person == prior || person is { } next && !AvailableDelegates(owner).Contains(next))
            throw new InvalidOperationException("The selected council cannot issue this travel order.");
        var contact = person ?? prior!.Value;
        var evidence = _world.MatchdayPlans.Last(p => p.OrganizationId == owner && p.Cost > 0 &&
            p.Outcome != null && p.Outcome.Attendees.Contains(contact)).Outcome!;
        AddRestrictedHistory(person != null ? SeasonOffice.Appointed : SeasonOffice.Withdrawn, person != null
            ? $"{Name(contact)} took charge of the away list. Bookings and spending remain a council decision."
            : $"{Name(contact)} handed the away list back to the committee.", [owner],
            owner.Value, contact.Value, evidence.HistoryId.Value);
    }

    private readonly record struct TravelWork(int Places, CharacterId? Lead, string Result,
        int SharedLists = 0, int LeadExtra = 0);

    // Every passenger below the base committee limit can be checked without
    // an assistant on board. On larger trips assistants have to travel too.
    private const int CommitteePlaces = 8;
    private static bool IsTravelHelper(Organization group, CharacterId id) => id != group.LeaderId
        && group.Members[id] is MembershipStatus.ActiveMember or MembershipStatus.Organizer;

    // Ready includes both paid places and applicants beyond the vehicle limit.
    // Give the person waiting longest another chance. Use resolved paid journeys,
    // so cancelling, browsing and changing coordinators cannot reset the queue.
    private IReadOnlyList<CharacterId> CouncilSeats(Organization group, Fixture fixture, MatchdayPlan? plan,
        IReadOnlyList<CharacterId> ready)
    {
        var work = RotaFor(group, fixture, ready);
        var contact = work.Result == SeasonOffice.Delivered ? work.Lead : null;
        var held = SeatsFor(plan?.Capacity, ready.Count);
        if (Math.Min(held, work.Places) == ready.Count)
            return ready.OrderByDescending(id => id == group.LeaderId).ThenByDescending(id => id == contact).ToArray();
        var last = new Dictionary<CharacterId,DateOnly>();
        // Several people often share the same last departure. Prefer the
        // supporter who has had fewer paid turns in this competition season.
        var season = _world.Seasons.FirstOrDefault(s => s.FixtureIds.Contains(fixture.Id))?.FixtureIds.ToHashSet();
        var turns = new Dictionary<CharacterId,int>();
        foreach (var trip in _world.MatchdayPlans)
            if (trip.OrganizationId == group.Id && trip.Venue == MatchdayVenue.Away && trip.Cost > 0
                && trip.Outcome is { } visit && visit.ResolvedOn < fixture.Date)
                foreach (var id in visit.Attendees)
                {
                    if (visit.ResolvedOn > last.GetValueOrDefault(id)) last[id] = visit.ResolvedOn;
                    if (season?.Contains(trip.FixtureId) == true) turns[id] = turns.GetValueOrDefault(id) + 1;
                }
        return ready.OrderByDescending(id => id == group.LeaderId).ThenByDescending(id => id == contact)
            .ThenByDescending(id => held > CommitteePlaces && IsTravelHelper(group, id)
                && SeasonOffice.OtherWork(_world,id,fixture.Date) < CrewJob.Limit)
            .ThenBy(id => last.GetValueOrDefault(id)).ThenBy(id => turns.GetValueOrDefault(id)).ToArray();
    }

    public sealed record ShiftTradeOff(Fixture Departure, int Before, int After, int PreviousContacts, int NewContacts,
        int PriorLimit, int NextLimit);

    // Preview a named assignment through the same list calculation as departure.
    // Never book it, swap a delegate or touch the already paid vehicle here.
    public ShiftTradeOff? TravelEffect(CrewOffer offer)
    {
        if (offer.Block != null || _world.CommunityEvents.Find(e => e.Id == offer.Event && e.Outcome == null) is not {} meeting ||
            !IsPlayerControlled(meeting.OrganizationId)) return null;
        var group = GetOrganization(meeting.OrganizationId);
        if (!group.Members.ContainsKey(offer.Job.Worker) || !IsTravelHelper(group,offer.Job.Worker) ||
            meeting.Outcome != null || meeting.Team?.Jobs.Any(j => j.Worker == offer.Job.Worker || j.Task == offer.Job.Task) == true)
            return null;
        foreach (var game in UpcomingMatchdays(group.Id).Where(f => f.AwayClubId == group.ClubId &&
            f.Date.DayNumber - meeting.EventDate.DayNumber is >= 0 and < 7))
        {
            var ready = FixtureRoster(group,game);
            var before = RotaFor(group,game,ready);
            var after = RotaFor(group,game,ready,offer);
            int seats = SeatsFor(WithGuestLimit(MatchdayPlanFor(group.Id,game.Id))?.Capacity,ready.Count);
            if (before.Places != after.Places || before.Result != after.Result)
                return new(game,Math.Min(seats,before.Places),Math.Min(seats,after.Places),before.LeadExtra,after.LeadExtra,
                    before.Places,after.Places);
        }
        return null;
    }

    private TravelWork RotaFor(Organization group, Fixture fixture, IReadOnlyList<CharacterId> ready, CrewOffer? extra = null)
    {
        if (fixture.Kind != FootballFixtureKind.Club || group.ClubId != fixture.AwayClubId || !ManagementSeason(group)
            || !HasIntake(group)) return new(ready.Count,null,"");
        var duty = ready.Where(id => IsTravelHelper(group,id)).Distinct().ToDictionary(id => id,
            id => SeasonOffice.OtherWork(_world,id,fixture.Date) +
                  (extra?.Job.Worker == id ? CrewJob.Terms(extra.Job.Task).Hours : 0));
        var helpers = duty.Where(pair => pair.Value < CrewJob.Limit).Select(pair => pair.Key).ToArray();
        int places = CommitteePlaces + helpers.Length * 2;
        if (TravelDelegate(group.Id) is not { } lead) return new(places,null,"");
        if (!duty.ContainsKey(lead) || group.LeaderId is not { } chair)
            return new(places,lead,SeasonOffice.Failed);
        if (TieOf(lead,chair) is { Trust: < 0 } || TieOf(chair,lead) is { Trust: < 0 })
            return new(places,lead,SeasonOffice.Refused);
        // Same named helper can be at only one activity that day. A late
        // appointment cannot clear extra lists on the day of departure.
        var order = RotaOrder(group.Id)!;
        if (order.Date >= fixture.Date || _world.MatchdayPlans.Any(p => p.OrganizationId != group.Id
            && p.Outcome is { } o && o.ResolvedOn == fixture.Date && o.Attendees.Contains(lead)))
            return new(places,lead,SeasonOffice.Delayed);
        if (MatchdayPlanFor(group.Id, fixture.Id)?.Capacity is <= 1 && ready.Contains(chair))
            return new(places, lead, SeasonOffice.Failed);
        // The extra desk handles existing promises before adding new names.
        // Consulting old minutes makes recall, a new order and reload equivalent.
        var calls = SeasonOffice.PendingContacts(_world.History, group.Id, fixture.Date);
        int held = calls.GetValueOrDefault(lead.Value);
        if (held >= SeasonOffice.ContactLimit(GetCharacter(lead))) return new(places, lead, SeasonOffice.FollowUp);
        int direct = SeasonOffice.ExtraContacts(GetCharacter(lead), duty[lead]) - held;
        if (direct <= 0) return new(places, lead, SeasonOffice.OnShift);
        var skilled = GetCharacter(lead).Skills.Contains(CharacterSkill.Logistics);
        // The officer can take an extra pair, or two with logistics training.
        // Another pair per section requires recent joint work. A handover to
        // a stranger or a large new intake cannot multiply everyone's output.
        var since = fixture.Date.AddYears(-1);
        var shared = _world.MatchdayPlans.Where(p => p.OrganizationId == group.Id && p.Cost > 0
                && p.Venue == MatchdayVenue.Away && p.Outcome is { } trip && trip.ResolvedOn >= since
                && trip.ResolvedOn < fixture.Date && trip.Attendees.Contains(lead))
            .SelectMany(p => p.Outcome!.Attendees).ToHashSet();
        int sections = Math.Min(skilled ? 3 : 1, helpers.Count(id => id != lead && shared.Contains(id)
            && calls.GetValueOrDefault(id.Value) < SeasonOffice.ExtraContacts(GetCharacter(id), duty[id])
            && TieOf(id,lead) is not { Trust: < 0 } && TieOf(lead,id) is not { Trust: < 0 }));
        return new(places + direct + sections * 2,lead,SeasonOffice.Delivered,sections,direct);
    }

    public int TravelCapacity(OrganizationId owner, FixtureId id) => TravelWorkload(owner,id).Capacity;

    public (int Capacity, int Council, int LeadExtra, int Sections, string Result) TravelWorkload(
        OrganizationId owner, FixtureId id)
    {
        var group = GetOrganization(owner);
        var fixture = GetFixture(id);
        var eligible = FixtureRoster(group,fixture);
        var work = RotaFor(group,fixture,eligible);
        return (Math.Min(eligible.Count, work.Places),work.Places - work.LeadExtra - 2*work.SharedLists,
            work.LeadExtra,work.SharedLists,work.Result);
    }

    private void FileTravelWork(Organization group, MatchdayPlan plan, HistoricalEvent visit, TravelWork work,
        IReadOnlyList<CharacterId> ready, int seated)
    {
        if (work.Lead is { } lead)
        {
            var reason = work.Result switch
            {
                SeasonOffice.Failed => "could not run the list. The officer or coordinator was absent.",
                SeasonOffice.FollowUp => "was following up on unconfirmed paid places. The council ran the list.",
                SeasonOffice.OnShift => "had other volunteer work that week. The council ran the list.",
                SeasonOffice.Refused => "declined after losing trust in the committee.",
                SeasonOffice.Delayed => "missed the deadline due to a late order or another commitment.",
                _ => "confirmed the passenger list."
            };
            var order = RotaOrder(group.Id)!;
            var filed = AddRestrictedHistory(work.Result, $"{Name(lead)} {reason}", [group.Id],
                group.Id.Value, lead.Value, visit.Id.Value, order.Id.Value);
            AddMemories([lead],filed,filed.Description,2,true);
            if (work.Result == SeasonOffice.Delivered && group.LeaderId is { } chair)
            {
                var history = _world.History.Where(h => h.Type == SeasonOffice.Delivered &&
                    h.RelatedEntityIds.Last() == order.Id.Value).Take(3).Count();
                if (history == 2 && group.Members[lead] == MembershipStatus.ActiveMember)
                {
                    GetCharacter(lead).Skills.Add(CharacterSkill.Logistics);
                    ChangeMembershipStatus(group.Id,lead,MembershipStatus.Organizer);
                    ShiftPersonalTie(chair,lead,6,2,true);
                }
            }
        }
        // Only a purchased place that failed to clear is a staffing problem.
        var held = SeatsFor(plan.Capacity, ready.Count);
        if (seated >= held) return;
        var missed = ready.Skip(seated).Take(held-seated).ToArray();
        var note = AddRestrictedHistory(SeasonOffice.Short,
            $"Paid places went unused because the committee could not confirm the whole list. Missing confirmations · {missed.Length}.",
            [group.Id], [group.Id.Value,visit.Id.Value,..missed.Select(id => id.Value)]);
        AddMemories(missed,note,note.Description,2,true);
    }
}
