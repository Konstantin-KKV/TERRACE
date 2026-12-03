using Terrace.Core;

namespace Terrace.Simulation;

/// <summary>
/// Fictional, reversible pilot balance values for Phase 1 matchday planning. These are placeholders for playtesting the loop, not
/// researched prices or capacities. Confirmed plans copy cost and capacity, so changing these values only affects future plans.
/// </summary>
public static class MatchdayPlanCatalog
{
    public const string HomeBanner = "home-banner";
    public const string AwayRail = "away-rail";
    public const string AwayCharter = "away-charter";

    public static IReadOnlyList<MatchdayPlanOption> PilotOptions { get; } = new[]
    {
        new MatchdayPlanOption(HomeBanner, "Banner and stand materials", MatchdayVenue.Home, 80m, null,
            "Paint a group banner and prepare basic stand materials. Every available member attends the home match."),
        new MatchdayPlanOption(AwayRail, "Group rail tickets", MatchdayVenue.Away, 90m, 3,
            "Cheap block booking on a scheduled train. Only 3 seats were secured; members beyond that stay home."),
        new MatchdayPlanOption(AwayCharter, "Chartered coach", MatchdayVenue.Away, 280m, 8,
            "A hired coach with 8 seats. Costs considerably more but carries the whole pilot roster.")
    };

    public static MatchdayPlanOption? Find(string optionId) =>
        PilotOptions.SingleOrDefault(option => string.Equals(option.Id, optionId, StringComparison.Ordinal));
}

/// <summary>
/// What an option would cost and deliver if confirmed now. Projected attendance uses today's eligible roster; the actual outcome
/// uses the roster on matchday.
/// </summary>
public sealed record MatchdayPlanPreview(
    MatchdayPlanOption Option,
    int EligibleRoster,
    int ProjectedAttendance,
    decimal BalanceAfter,
    string? UnavailableReason);

public sealed partial class CampaignSimulator
{
    /// <summary>Unplayed fixtures after today that involve the organization's club, in date order.</summary>
    public IReadOnlyList<Fixture> UpcomingMatchdays(OrganizationId organizationId)
    {
        var organization = GetOrganization(organizationId);
        return _world.Fixtures
            .Where(fixture => fixture.Result is null && fixture.Date > _world.CurrentDate && VenueOf(organization, fixture) is not null)
            .OrderBy(fixture => fixture.Date)
            .ThenBy(fixture => fixture.Id.Value)
            .ToList();
    }

    /// <summary>Home or away from the organization's point of view, or null when its club does not play in the fixture.</summary>
    public MatchdayVenue? MatchdayVenueFor(OrganizationId organizationId, FixtureId fixtureId) =>
        VenueOf(GetOrganization(organizationId), GetFixture(fixtureId));

    public MatchdayPlan? MatchdayPlanFor(OrganizationId organizationId, FixtureId fixtureId) =>
        _world.MatchdayPlans.SingleOrDefault(plan => plan.OrganizationId == organizationId && plan.FixtureId == fixtureId);

    /// <summary>Options matching the fixture's venue for this organization, each previewed against current state.</summary>
    public IReadOnlyList<MatchdayPlanPreview> PreviewMatchdayOptions(OrganizationId organizationId, FixtureId fixtureId)
    {
        var organization = GetOrganization(organizationId);
        var fixture = GetFixture(fixtureId);
        var venue = VenueOf(organization, fixture);
        if (venue is null) return Array.Empty<MatchdayPlanPreview>();

        var roster = MatchdayRoster(organization).Count;
        return MatchdayPlanCatalog.PilotOptions
            .Where(option => option.Venue == venue)
            .Select(option => new MatchdayPlanPreview(option, roster, SeatsFor(option.Capacity, roster),
                organization.Cash - option.Cost, MatchdayPlanUnavailableReason(organization, fixture, option)))
            .ToList();
    }

    /// <summary>
    /// Returns null when the option can be confirmed now, otherwise a player-facing reason. Missing organizations or fixtures throw
    /// <see cref="KeyNotFoundException"/>; unknown options throw <see cref="ArgumentException"/>.
    /// </summary>
    public string? MatchdayPlanUnavailableReason(OrganizationId organizationId, FixtureId fixtureId, string optionId) =>
        MatchdayPlanUnavailableReason(GetOrganization(organizationId), GetFixture(fixtureId), GetOption(optionId));

    /// <summary>
    /// Confirmation policy: a plan is a binding commitment. It is validated in full, then paid immediately and exactly once through
    /// the ledger. There is at most one plan per organization and fixture, and it cannot be changed or refunded in this slice.
    /// The outcome is simulated when the fixture is resolved.
    /// </summary>
    public MatchdayPlan ConfirmMatchdayPlan(OrganizationId organizationId, FixtureId fixtureId, string optionId)
    {
        var organization = GetOrganization(organizationId);
        var fixture = GetFixture(fixtureId);
        var option = GetOption(optionId);
        if (MatchdayPlanUnavailableReason(organization, fixture, option) is { } reason)
            throw new InvalidOperationException(reason);

        var planId = new MatchdayPlanId(_world.NextDeterministicGuid());
        var transactionId = _world.NextDeterministicGuid();
        _world.Organizations[organization.Id] = organization with { Cash = organization.Cash - option.Cost };
        _world.Transactions.Add(new FinancialTransaction(transactionId, _world.CurrentDate, -option.Cost,
            organization.Id.Value.ToString(), option.Label, LedgerCategory(option.Venue)));
        var history = RecordOrganizationEvent(organization, "MatchdayPlanConfirmed",
            $"{organization.Name} confirmed {option.Label} for {FixtureLabel(fixture)} on {fixture.Date:yyyy-MM-dd} ({option.Cost:0.00} units).",
            new[] { planId.Value, organization.Id.Value, fixture.Id.Value, transactionId });
        var plan = new MatchdayPlan(planId, organization.Id, fixture.Id, option.Id, option.Venue, option.Cost, option.Capacity,
            _world.CurrentDate, transactionId, history.Id);
        _world.MatchdayPlans.Add(plan);
        return plan;
    }

    public static string LedgerCategory(MatchdayVenue venue) => venue == MatchdayVenue.Home ? "Matchday preparation" : "Away travel";

    private string? MatchdayPlanUnavailableReason(Organization organization, Fixture fixture, MatchdayPlanOption option)
    {
        if (!IsPlayerControlled(organization.Id))
            return "Only the selected organization can confirm matchday plans in this slice.";
        var venue = VenueOf(organization, fixture);
        if (venue is null)
            return $"{ClubName(organization.ClubId)} does not play in {FixtureLabel(fixture)}.";
        if (venue != option.Venue)
            return option.Venue == MatchdayVenue.Home
                ? "Home preparation is only available for home fixtures."
                : "Away travel is only available for away fixtures.";
        if (fixture.Result is not null || fixture.Date <= _world.CurrentDate)
            return "Plans must be confirmed before matchday.";
        if (MatchdayPlanFor(organization.Id, fixture.Id) is not null)
            return $"{organization.Name} has already confirmed a plan for this fixture.";
        if (option.Cost > organization.Cash)
            return $"{organization.Name} cannot afford {option.Label}: {option.Cost:0.00} units needed, {organization.Cash:0.00} available.";
        return null;
    }

    /// <summary>
    /// Settles every pending plan for a just-resolved fixture. Plans are applied in ID order; fixtures without plans consume no
    /// identifiers, so plans-free progression is unchanged.
    /// </summary>
    private void ResolveMatchdayPlans(Fixture fixture, HistoricalEvent fixtureHistory)
    {
        var pending = _world.MatchdayPlans
            .Select((plan, index) => (Plan: plan, Index: index))
            .Where(entry => entry.Plan.FixtureId == fixture.Id && entry.Plan.Outcome is null)
            .OrderBy(entry => entry.Plan.Id.Value)
            .ToList();
        foreach (var (plan, index) in pending)
        {
            var organization = GetOrganization(plan.OrganizationId);
            var roster = MatchdayRoster(organization);
            var seats = SeatsFor(plan.Capacity, roster.Count);
            var attendees = roster.Take(seats).ToArray();
            var leftBehind = roster.Skip(seats).ToArray();
            var label = MatchdayPlanCatalog.Find(plan.OptionId)?.Label ?? plan.OptionId;

            // The plan was paid on confirmation and is not refunded, but the record must only claim what actually happened.
            var description = (plan.Venue, attendees.Length) switch
            {
                (MatchdayVenue.Home, 0) =>
                    $"{organization.Name} had prepared {label} for {FixtureLabel(fixture)}, but no eligible members attended and the banner was not raised.",
                (MatchdayVenue.Home, _) =>
                    $"{organization.Name} raised its prepared banner at {FixtureLabel(fixture)}: {attendees.Length} of {roster.Count} eligible members attended.",
                (_, 0) =>
                    $"{organization.Name} had booked {label} for {FixtureLabel(fixture)}, but no eligible members travelled and the booking went unused.",
                _ =>
                    $"{organization.Name} travelled to {FixtureLabel(fixture)} by {label}: {attendees.Length} of {roster.Count} eligible members travelled"
                    + (leftBehind.Length > 0 ? $"; {leftBehind.Length} stayed home for lack of seats." : ".")
            };
            var history = AddHistory(_world.CurrentDate, "MatchdayOutcome", description,
                plan.Id.Value, organization.Id.Value, fixture.Id.Value, fixtureHistory.Id.Value);
            AddMemories(attendees, history,
                plan.Venue == MatchdayVenue.Home ? "Raised the group banner at the home match." : $"Travelled to the away match ({label}).",
                3, true);
            AddMemories(leftBehind, history, $"Stayed home: {label} had no seat left.", 2, true);

            _world.MatchdayPlans[index] = plan with
            {
                Outcome = new MatchdayOutcome(_world.CurrentDate, roster.Count, attendees, leftBehind, history.Id)
            };
            // Passports are stamped from the attendance just recorded. This draws no identifiers and adds no records.
            _world.StampPassports(plan.Id);
        }
    }

    /// <summary>
    /// Members who can attend a match (new, regular, active, organizer, veteran; not candidates or inactive members), in seat
    /// priority order: current leader, then role seniority, then stable ID.
    /// </summary>
    private IReadOnlyList<CharacterId> MatchdayRoster(Organization organization) =>
        organization.Members
            .Where(entry => entry.Value is MembershipStatus.NewMember or MembershipStatus.RegularMember or MembershipStatus.ActiveMember
                or MembershipStatus.Organizer or MembershipStatus.Veteran)
            .Select(entry => entry.Key)
            .OrderByDescending(id => id == organization.LeaderId)
            .ThenByDescending(id => LeadershipRank(organization.Members[id]))
            .ThenBy(id => id.Value)
            .ToList();

    private static int SeatsFor(int? capacity, int roster) => capacity is { } limit ? Math.Min(limit, roster) : roster;

    private static MatchdayVenue? VenueOf(Organization organization, Fixture fixture) =>
        fixture.HomeClubId == organization.ClubId ? MatchdayVenue.Home
        : fixture.AwayClubId == organization.ClubId ? MatchdayVenue.Away
        : (MatchdayVenue?)null;

    private static MatchdayPlanOption GetOption(string optionId)
    {
        if (string.IsNullOrWhiteSpace(optionId)) throw new ArgumentException("A matchday plan option is required.", nameof(optionId));
        return MatchdayPlanCatalog.Find(optionId)
            ?? throw new ArgumentException($"Matchday plan option '{optionId}' does not exist.", nameof(optionId));
    }

    private Fixture GetFixture(FixtureId fixtureId) =>
        _world.Fixtures.SingleOrDefault(fixture => fixture.Id == fixtureId)
        ?? throw new KeyNotFoundException($"Fixture {fixtureId.Value} does not exist.");

    private string FixtureLabel(Fixture fixture) => $"{ClubName(fixture.HomeClubId)} v {ClubName(fixture.AwayClubId)}";
}
