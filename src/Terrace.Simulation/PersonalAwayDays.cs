using Terrace.Core;

namespace Terrace.Simulation;

public enum AwayDayBlock { Hours, Health, Access }
public sealed record AwayDayOffer(AwayDayChoice Choice, OrganizationId? Group, AwayDayBlock? Block);

public sealed partial class CampaignSimulator
{
    public IReadOnlyList<AwayDayOffer> PersonalAwayOffers(FixtureId id)
    {
        var career = ActiveCareer();
        var fixture = GetFixture(id);
        var actor = GetCharacter(career.CharacterId);
        if (fixture.Kind != FootballFixtureKind.Club || fixture.AwayClubId != actor.ClubAffinity ||
            fixture.Result is not null || fixture.Date.DayNumber - _world.CurrentDate.DayNumber is < 1 or > PersonalAwayDay.NoticeDays
            || career.Trips.Any(t => GetFixture(t.FixtureId).Date == fixture.Date)
            || career.AwayDays?.Any(d => d.Day == fixture.Date) == true)
            return [];
        var hours = PersonalFreeHours(fixture.Date);
        List<AwayDayOffer> offers = [];
        void Offer(AwayDayChoice choice, OrganizationId? group = null, bool access = true)
        {
            AwayDayBlock? block = !access ? AwayDayBlock.Access
                : hours < PersonalAwayDay.Hours(choice) ? AwayDayBlock.Hours
                : career.Health < PersonalAwayDay.MinimumHealth(choice) ? AwayDayBlock.Health : null;
            offers.Add(new(choice, group, block));
        }
        foreach (var group in CareerOrganizations().Where(o => MatchdayRoster(o).Contains(actor.Id)).OrderBy(o => o.Id.Value))
            if (CancelledMatchdayPlanFor(group.Id, id) == null)
                Offer(AwayDayChoice.WithGroup, group.Id, CanAttendFixture(group, fixture, actor.Id));
        if (actor.Age(fixture.Date) >= 18) Offer(AwayDayChoice.StationShift);
        Offer(AwayDayChoice.AtHome);
        return offers;
    }

    public void CommitPersonalAwayDay(FixtureId id, AwayDayChoice choice, OrganizationId? group = null)
    {
        var career = ActiveCareer();
        if (!PersonalAwayOffers(id).Any(o => o.Choice == choice && o.Group == group && o.Block == null))
            throw new InvalidOperationException("This away day option is unavailable.");
        var fixture = GetFixture(id);
        var refs = new List<Guid> { career.CharacterId.Value, id.Value };
        if (group.HasValue) refs.Add(group.Value.Value);
        var history = AddPersonalHistory(PersonalAwayDay.DecisionType(choice),
            $"{Name(career.CharacterId)} set aside {PersonalAwayDay.Hours(choice)} hours for {FixtureLabel(fixture)} ({choice}).", refs.ToArray());
        (career.AwayDays ??= []).Add(new(id, fixture.Date, choice, group, _world.CurrentDate, history.Id));
    }

    // A group ticket is not a personal RSVP. The actor can buy their own ticket,
    // offer to travel with one group, or keep the day clear. Other members still go.
    private bool AvailableForGroupAway(Organization group, Fixture fixture, CharacterId member)
    {
        if (group.Members.GetValueOrDefault(member) == MembershipStatus.Veteran &&
            GetCharacter(member).SteppedBackOn != null && VenueOf(group, fixture) == MatchdayVenue.Away &&
            (fixture.Kind == FootballFixtureKind.Club && ManagementSeason(group) && HasIntake(group)
                || CanSimulateMembershipFor(group) && LatestService(group.Id,member)?.Type == SeasonOffice.Veteran)) return false;
        if (_world.Career is not { } career || member != career.CharacterId || fixture.Kind != FootballFixtureKind.Club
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
        PersonalHoursBalance(day.Day) < 0 ? AwayDayResult.TimeConflict :
        career.Health < PersonalAwayDay.MinimumHealth(day.Choice) ? AwayDayResult.HealthConflict : null;

    private void ResolvePersonalAwayDay(Fixture fixture)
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
