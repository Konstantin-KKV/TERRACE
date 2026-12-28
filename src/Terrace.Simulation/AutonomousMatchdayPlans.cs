using Terrace.Core;

namespace Terrace.Simulation;

public sealed partial class CampaignSimulator
{
    /// <summary>
    /// NPC groups consider a fixture at the route’s booking deadline. They cover the
    /// eligible roster with the cheapest domestic option while retaining one
    /// ordinary month's dues as a reserve; otherwise they can travel with fewer seats
    /// or let the fixture go. The same confirmation and outcome records are used as
    /// when a player makes the commitment.
    /// </summary>
    private void PlanNpcMatchdays(DateOnly date)
    {
        if (!_autonomousMatchdayPlanning || date == DateOnly.MaxValue) return;

        var lookAhead = CityJourneyRegistry.Covers(_world) || SerrandiaPyramid.IsEnrolled(_world) ? 3 : 1;
        var fixtures = _world.Fixtures
            .Where(item => item.Date > date && item.Date.DayNumber - date.DayNumber <= lookAhead
                && item.Result is null && item.Kind == FootballFixtureKind.Club)
            .OrderBy(item => item.Id.Value)
            .ToList();

        foreach (var fixture in fixtures)
        {
            var groups = _world.Organizations.Values
                .Where(group => !IsPlayerControlled(group.Id) && VenueOf(group, fixture) is not null)
                .OrderBy(group => group.Id.Value)
                .Select(group => group.Id)
                .ToList();
            foreach (var groupId in groups)
            {
                var bookingDays = RegionalJourneyFor(groupId, fixture.Id)?.BookingDays ?? 1;
                if (fixture.Date.DayNumber - date.DayNumber == bookingDays)
                    ConsiderNpcMatchday(GetOrganization(groupId), fixture);
            }
        }
    }

    private decimal NpcMatchBudget(Organization group,Fixture fixture,MatchdayVenue venue)
    {
        var available = group.Cash - _world.MonthlyDues(group, _world.CurrentDate) - RegionalHospitalityReserve(group, fixture);
        return available - (venue == MatchdayVenue.Home ? TravelReserve(group) : AwayBuffer(group,fixture,available));
    }

    private void ConsiderNpcMatchday(Organization group, Fixture fixture)
    {
        if (_world.CollectivePaused(group.Id)) return;
        if (VenueOf(group, fixture) is not { } venue || MatchdayPlanFor(group.Id, fixture.Id) is not null) return;
        int quota = GroupWindow(group, fixture)?.ForGroups ?? int.MaxValue;
        if (quota == 0) return;
        var eligible = FixtureRoster(group, fixture).Count;
        var available = NpcMatchBudget(group,fixture,venue);
        if (eligible == 0)
        {
            var paid = SponsorNpcDelegation(group, fixture, venue, available);
            if (paid == 0) return;
            available -= paid;
            // Payment replaced the organization record. Never debit a booking against its old balance.
            group = GetOrganization(group.Id);
            eligible = FixtureRoster(group, fixture).Count;
        }
        var option = AvailableMatchdayOptions(group, fixture, venue)
            .Select(candidate => QuoteMatchdayOption(group, candidate, fixture))
            .Where(candidate => candidate.Cost <= available && MatchdayPlanBlockedReason(group, fixture, candidate) is null)
            .OrderByDescending(candidate => SeatsFor(candidate.Capacity, Math.Min(eligible, quota)))
            .ThenBy(candidate => candidate.Cost)
            .ThenBy(candidate => candidate.Id, StringComparer.Ordinal)
            .FirstOrDefault();

        if (option is not null)
            RecordPaidMatchdayPlan(group, fixture, option);
    }

    // Otherwise an association-wide rule can empty every NPC stand indefinitely.
    // Use the ordinary payment and history path, limited to a delegation that could actually travel.
    private decimal SponsorNpcDelegation(Organization group, Fixture fixture, MatchdayVenue venue, decimal available)
    {
        const decimal fee = ClubTransition.CredentialPrice;
        if (fixture.Kind != FootballFixtureKind.Club || IsPlayerControlled(group.Id) || group.LeaderId == null ||
            available < fee || _world.IsDissolved(group.Id) || MatchdayPlanRecord(group.Id, fixture.Id) != null ||
            _world.StadiumIdentificationOn(fixture) is not { TransferId: not null } policy ||
            _world.CountryOf(group.ClubId)?.Id != policy.CountryId)
            return 0;
        var local = WorldState.AdoptedAccessOn(policy, fixture.Date) == null;
        // A public concession can bring back one volunteer while this club
        // is still testing identification. A member-only deal cannot.
        if (local && (venue != MatchdayVenue.Home || policy.ClubId != group.ClubId ||
            _world.PriceOrder(fixture.Id) is not {} appeal || appeal.OrganizationId == group.Id ||
            _world.HomeReduction(fixture.Id, _world.CurrentDate) <= 0 ||
            _world.CoastTravelBlock(group.ClubId,fixture,_world.CurrentDate) != null ||
            policy.Boycotts.Any(b=>b.Approved && b.OrganizationId==group.Id && b.FixtureId==fixture.Id)))
            return 0;
        var willing = MatchdayRoster(group).Where(member => member != _world.Career?.CharacterId &&
            !SupportsBoycott(member) && !BoycottsFixture(group, fixture, member) &&
            (!local || AvailableBeforeGate(group, fixture, member)) &&
            AvailableForGroupAway(group, fixture, member) && _world.RequiresIdentification(fixture, member)).ToList();
        if (willing.Count == 0) return 0;
        var seats = AvailableMatchdayOptions(group, fixture, venue)
            .Select(candidate => QuoteMatchdayOption(group, candidate, fixture))
            .Where(option => option.Venue == venue && option.Cost + fee <= available &&
                fixture.Date.DayNumber - _world.CurrentDate.DayNumber >= MatchdayBookingDays(group.Id, fixture.Id, option))
            .Select(option => (int)Math.Min(SeatsFor(option.Capacity, willing.Count), (available - option.Cost) / fee))
            .DefaultIfEmpty().Max();
        if (seats == 0) return 0;
        if (local) return fee * SponsorCredentials(group, policy, [willing.OrderBy(id=>id.Value).First()], fixture.Id);
        return fee * SponsorCredentials(group, policy, willing.Take(seats).ToArray());
    }
}
