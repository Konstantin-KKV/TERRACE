using Terrace.Core;

namespace Terrace.Simulation;

public enum AwayDayBlock { Hours, Health, Access, Deadline, SoldOut, LocalBooking }
public sealed record AwayDayOffer(AwayDayChoice Choice, OrganizationId? Group, AwayDayBlock? Block)
{
    public GroupTravelHours? Journey { get; init; }
    public AwayShift? Shift { get; init; }
    public bool TransportPaid { get; init; }
    public bool TransportShortfall { get; init; }
    public int Hours => Journey?.Matchday ?? PersonalAwayDay.Hours(Choice);
}

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<AwayDayOffer> PersonalAwayOffers(FixtureId id)
    {
        var career = ActiveCareer();
        var fixture = GetFixture(id);
        var actor = GetCharacter(career.CharacterId);
        if (fixture.Kind != FootballFixtureKind.Club || fixture.AwayClubId != actor.ClubAffinity ||
            fixture.Result is not null || fixture.Date.DayNumber - _world.CurrentDate.DayNumber is < 1 or > PersonalAwayDay.NoticeDays
            || career.Trips.Any(t=>t.Morning?.TravelOn==fixture.Date)
            || career.OtherSportDay(fixture.Date) || ItineraryAt(career, fixture.Date) != null
            || career.AwayDays?.Any(d => d.Day == fixture.Date) == true)
            return [];
        // A surrendered ticket frees the date for local activities, never a second claim on
        // travel. ItineraryAt guards the lodging and return leg of an ongoing journey.
        bool released = false;
        foreach (var ticket in career.Trips)
        {
            if (GetFixture(ticket.FixtureId).Date != fixture.Date) continue;
            if (!PersonalRefund.Closed(ticket)) return [];
            released = true;
        }
        var hours = PersonalFreeHours(fixture.Date);
        List<AwayDayOffer> offers = [];
        void Offer(AwayDayChoice choice, OrganizationId? group = null, bool access = true)
        {
            var journey = group.HasValue ? GroupTravelHours.For(_world, actor.ClubAffinity, fixture) : null;
            var missed = journey != null && group is { } owner && MatchdayPlanFor(owner, id) == null &&
                RegionalJourneyFor(owner, id) is { } route &&
                fixture.Date.DayNumber - _world.CurrentDate.DayNumber <
                    route.BookingDays + (_autonomousMatchdayPlanning && !IsPlayerControlled(owner) ? 1 : 0);
            bool time = journey == null ? hours >= PersonalAwayDay.Hours(choice)
                : journey.Stages(fixture.Date).All(stage => ItineraryAt(career, stage.Day) == null && JourneyHomeHours(stage.Day)==0 &&
                    PersonalFreeHours(stage.Day) >= stage.Hours);
            AwayDayBlock? block = !access ? AwayDayBlock.Access
                : missed ? AwayDayBlock.Deadline
                : group is { } groupId && GuestTickets(fixture.Id, groupId) is { Allocated: 0 } blockSeats
                    && blockSeats.Remaining <= blockSeats.TotalWaiting ? AwayDayBlock.SoldOut
                : journey != null && journey.Stages(fixture.Date).Any(s => s.Day != fixture.Date &&
                    (career.SundayBooking(s.Day) != null ||
                        career.Activities.Any(a => a.On == s.Day && RequiresLocalDay(a.Kind)) ||
                        SportingCommitment(career,s.Day) || career.CityVisits?.Any(v => v.On == s.Day) == true ||
                        career.OtherSportDay(s.Day) || InTransit(career,s.Day))) ? AwayDayBlock.LocalBooking
                : !time ? AwayDayBlock.Hours
                : career.Health < PersonalAwayDay.MinimumHealth(choice) ? AwayDayBlock.Health : null;
            var shift = block == AwayDayBlock.Hours && journey != null
                ? PreviewAwayShift(career,fixture,journey.Matchday,PersonalAwayDay.MinimumHealth(choice),journey) : null;
            bool paid = group is { } payer && MatchdayPlanFor(payer,id) != null;
            offers.Add(new(choice, group, block)
            {
                Journey = journey, Shift = shift, TransportPaid = paid,
                TransportShortfall = !paid && group is { } organization &&
                    (shift != null || block == null) && GroupTravelShortfall(organization,fixture)
            });
        }
        if (!released)
            foreach (var group in CareerOrganizations().Where(o => MatchdayRoster(o).Contains(actor.Id)).OrderBy(o => o.Id.Value))
                if (CancelledMatchdayPlanFor(group.Id, id) == null && !_world.OutOfStandDuty(group.Id,actor.Id,fixture.Date))
                    Offer(AwayDayChoice.WithGroup, group.Id, CanAttendFixture(group, fixture, actor.Id));
        if (actor.Age(fixture.Date) >= 18) Offer(AwayDayChoice.StationShift);
        Offer(AwayDayChoice.AtHome);
        Offer(AwayDayChoice.ScoreDesk);
        return offers;
    }

    public void CommitPersonalAwayDay(FixtureId id, AwayDayChoice choice, OrganizationId? group = null) =>
        CommitAwayDay(id,choice,group,false);

    private void CommitAwayDay(FixtureId id,AwayDayChoice choice,OrganizationId? group,bool moveShift)
    {
        var career = ActiveCareer();
        var selection = PersonalAwayOffers(id).SingleOrDefault(o => o.Choice == choice && o.Group == group
            && (moveShift ? o.Shift != null : o.Block == null))
            ?? throw new InvalidOperationException("This away day option is unavailable.");
        var fixture = GetFixture(id);
        var refs = new List<Guid> { career.CharacterId.Value, id.Value };
        if (group.HasValue) refs.Add(group.Value.Value);
        else
            foreach (var returned in career.Trips.Where(t => PersonalRefund.Closed(t) && GetFixture(t.FixtureId).Date == fixture.Date))
                refs.Add(returned.OutcomeId!.Value.Value);
        int total = selection.Hours;
        if (selection.Journey is { } route)
        {
            refs.Add(route.Origin.Value);
            refs.Add(route.Destination.Value);
            total += route.Outward + route.Return;
        }
        var text = $"{Name(career.CharacterId)} set aside {total} hours for {FixtureLabel(fixture)} ({choice}).";
        if (selection.Shift is { } swap)
        {
            refs.Add(swap.Contract.Value);
            text += $" Moved {swap.Hours} h of work to {swap.WorkOn:yyyy-MM-dd} within the same pay week.";
        }
        var history = AddPersonalHistory(moveShift ? AwayShift.Evidence : PersonalAwayDay.DecisionType(choice),text,refs.ToArray());
        (career.AwayDays ??= []).Add(new(id, fixture.Date, choice, group, _world.CurrentDate, history.Id)
            { Journey = selection.Journey, Shift = selection.Shift });
    }

    // A group ticket is not a personal RSVP. The actor can buy their own ticket,
    // offer to travel with one group, or keep the day clear. Other members still go.
    private bool AvailableForGroupAway(Organization group, Fixture fixture, CharacterId member)
    {
        if (!_world.TakesGroupPlace(group.Id,member)) return false;
        if (_world.OutOfStandDuty(group.Id,member,fixture.Date)) return false;
        if (group.Members.GetValueOrDefault(member) == MembershipStatus.Veteran &&
            GetCharacter(member).SteppedBackOn != null && VenueOf(group, fixture) == MatchdayVenue.Away &&
            (fixture.Kind == FootballFixtureKind.Club && ManagementSeason(group) && HasIntake(group)
                || CanSimulateMembershipFor(group) && LatestService(group.Id,member)?.Type == SeasonOffice.Veteran)) return false;
        if (_world.Career is not { } career || member != career.CharacterId) return true;
        if(career.Trips.Exists(t=>t.FixtureId==fixture.Id && (t.Pledge!=null || SectionSwap.Active(t) || t.Welcome is { End:null }))) return false;
        if(fixture.Date==_world.CurrentDate && career.Trips.Find(t=>t.FixtureId==fixture.Id &&
            t.Travel==PersonalTravel.HomeTicket && t.Result==null) is { } homeTicket &&
            GateResult(career,fixture,homeTicket)!=PersonalTripResult.Attended) return false;
        // A voluntary separate end is not a denied admission or an unfilled seat.
        if (career.Continuity?.SitsOut(fixture.Id)==true || !SharesNationalStand(group,fixture,member)) return false;
        if (career.Trips.Any(t => t.FixtureId == fixture.Id && PersonalRefund.Closed(t)) ||
            ItineraryAt(career, fixture.Date) != null ||
            _world.GuestSectors.TryGetValue(fixture.Id, out var block) && block.Orders.Any(o => o.Group == null)) return false;
        if (fixture.Kind != FootballFixtureKind.Club
            || GetCharacter(member).ClubAffinity != fixture.AwayClubId || group.ClubId != fixture.AwayClubId) return true;
        var answer = career.AwayDays?.FirstOrDefault(d => d.Day == fixture.Date);
        if (answer != null)
            return answer.Fixture == fixture.Id && answer.Group == group.Id && answer.Choice == AwayDayChoice.WithGroup
                && AwayDayConflict(career, answer) == null;
        // Opening the organization desk does not undo a personal schedule,
        // restore a missed train or silently put the actor on the passenger list.
        if (!_recurringPilotSeasons) return true;
        if (career.Trips.FirstOrDefault(t => t.FixtureId == fixture.Id) is not { } ticket) return false;
        return PersonalAccess(career, fixture) && career.Health >= MinimumTripHealth(ticket.Travel)
            && PersonalHoursBalance(fixture.Date) >= 0;
    }

    private AwayDayResult? AwayDayConflict(PersonalCareer career, PersonalAwayDay day) =>
        day.Shift is { } shift && career.ShiftCurrent(shift) && PersonalHoursBalance(shift.WorkOn) < 0 ||
        day.ScheduleDates().Any(date => PersonalHoursBalance(date) < 0) ? AwayDayResult.TimeConflict :
        career.Health < PersonalAwayDay.MinimumHealth(day.Choice) ? AwayDayResult.HealthConflict : null;

    private void ResolvePersonalAwayDay(Fixture fixture,EventId fixtureResult)
    {
        if (_world.Career is not { AwayDays: { } days } career) return;
        var index = days.FindIndex(d => d.Fixture == fixture.Id && d.Result == null);
        if (index < 0) return;
        var day = days[index];
        var actor = career.CharacterId;
        var result = AwayDayConflict(career, day);
        Guid? wage = null;
        var refs = new List<Guid> { actor.Value, fixture.Id.Value, day.Decision.Value };
        if (result == null && day.Group is { } id)
        {
            var group = GetOrganization(id);
            if (!MatchdayRoster(group).Contains(actor) || !CanAttendFixture(group, fixture, actor))
                result = AwayDayResult.NoAccess;
            else if (MatchdayPlanFor(id, fixture.Id)?.Outcome is not { } allocation)
                result = AwayDayResult.NoTransport;
            else
            {
                refs.Add(allocation.HistoryId.Value);
                result = allocation.Attendees.Contains(actor) ? AwayDayResult.Travelled : AwayDayResult.NoPlace;
                if (result == AwayDayResult.Travelled)
                {
                    career.Health -= 12;
                }
            }
        }
        else if (result == null && day.Choice == AwayDayChoice.ScoreDesk)
        {
            refs.Add(fixtureResult.Value);
            result=AwayDayResult.FiledScore;
        }
        else if (result == null && day.Choice == AwayDayChoice.StationShift)
        {
            // Paid after payroll and the household settlement, never in advance.
            wage = PersonalPayment(actor, PersonalAwayDay.ShiftPay(career.LogisticsCourseBefore(day.Day)), PersonalAwayDay.WageCategory);
            refs.Add(wage.Value);
            career.Health -= PersonalAwayDay.ShiftFatigue;
            career.FamilySupport = Math.Max(0, career.FamilySupport - PersonalAwayDay.ShiftStrain);
            result = AwayDayResult.Worked;
        }
        else if (result == null)
        {
            career.FamilySupport = Math.Min(100, career.FamilySupport + PersonalAwayDay.HomeSupport);
            career.Health = Math.Min(100, career.Health + PersonalAwayDay.HomeRecovery);
            result = AwayDayResult.FamilyTime;
        }
        var record = AddPersonalHistory(PersonalAwayDay.ResultType(result.Value),
            $"{Name(actor)} · {FixtureLabel(fixture)} · {result}.", refs.ToArray());
        days[index] = day with { Result = result, Outcome = record.Id, Wage = wage };
        if (result == AwayDayResult.Travelled) UpdateRecognition(career);
    }
}
