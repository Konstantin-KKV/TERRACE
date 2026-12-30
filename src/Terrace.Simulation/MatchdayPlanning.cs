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
    public const string InternationalRail = "international-rail";
    public const string InternationalCoach = "international-coach";
    public const string AwayFleet = "away-fleet";
    public const string InternationalFleet = "international-fleet";
    public const int CoachSeats = CombinedTravel.CoachSeats;
    public const string NationalStand = "national-stand";

    public static IReadOnlyList<MatchdayPlanOption> PilotOptions { get; } = new[]
    {
        new MatchdayPlanOption(HomeBanner, "Banner and stand materials", MatchdayVenue.Home, 80m, null,
            "Paint a group banner and prepare basic stand materials. Every available member attends the home match."),
        new MatchdayPlanOption(AwayRail, "Group rail tickets", MatchdayVenue.Away, 90m, CombinedTravel.DomesticRailSeats,
            "Cheap block booking on a scheduled train. Only 3 seats were secured; members beyond that stay home."),
        new MatchdayPlanOption(AwayCharter, "Chartered coach", MatchdayVenue.Away, 280m, CombinedTravel.SmallSeats,
            "A hired minibus with 8 seats. Larger groups can also request a fleet quote.")
    };

    public static IReadOnlyList<MatchdayPlanOption> CrossBorderOptions { get; } = new[]
    {
        new MatchdayPlanOption(InternationalRail, "Cross-border rail", MatchdayVenue.Away, 200m, CombinedTravel.InternationalRailSeats,
            "Four seats aboard the international train. Book at least two days ahead."),
        new MatchdayPlanOption(InternationalCoach, "Cross-border charter", MatchdayVenue.Away, 310m, CombinedTravel.SmallSeats,
            "A coach with eight seats. Book at least three days ahead.")
    };

    public static MatchdayPlanOption NationalOption { get; } = new(NationalStand, "National supporters' allocation", MatchdayVenue.Home, 55m, 6,
        "Six places for local supporters at the national friendly. Club loyalties stay with their respective clubs.");

    // A service unit is one 20-seat coach. The confirmed quote stores the resulting
    // seats and amount in the existing plan. Reopening an old order never resizes it.
    public static MatchdayPlanOption Fleet { get; } = new(AwayFleet, "Full group charter",
        MatchdayVenue.Away, 500m, CoachSeats, "One or more 20-seat coaches booked as a single trip.");
    public static MatchdayPlanOption ForeignFleet { get; } = new(InternationalFleet, "Cross-border group charter",
        MatchdayVenue.Away, 590m, CoachSeats, "A fleet for the international trip. Allow three days.");
    public static MatchdayPlanOption Combined { get; } = CombinedOption(CombinedTravel.Domestic, "Combined group travel", PilotOptions);
    public static MatchdayPlanOption ForeignCombined { get; } = CombinedOption(CombinedTravel.International, "Combined international travel", CrossBorderOptions);

    private static MatchdayPlanOption CombinedOption(string id, string label, IReadOnlyList<MatchdayPlanOption> options)
    {
        var blocks = options.Where(item => item.Venue == MatchdayVenue.Away).ToArray();
        return new(id, label, MatchdayVenue.Away, blocks.Sum(item => item.Cost), blocks.Sum(item => item.Capacity),
            "One booking for the whole party, using complete transport allocations.");
    }

    public static MatchdayPlanOption Representative { get; } = new(LeagueCalendar.PlayoffSeat,LeagueCalendar.PlayoffFare,
        MatchdayVenue.Away,18m,1,"One scheduled bus seat paid from the group treasury.");

    public static MatchdayPlanOption SharedBus { get; } = new(LeagueCalendar.LocalBus,LeagueCalendar.BusFare,
        MatchdayVenue.Away,60m,LeagueCalendar.BusSeats,"A block of four places on a regular bus.");

    public static MatchdayPlanOption Pair { get; } = new(RailPair.Id, RailPair.Label, MatchdayVenue.Away,
        RailPair.Fare(0), 2, "Two visitors on the scheduled train. No claim to a third place at release.");

    public static MatchdayPlanOption? Find(string optionId) =>
        PilotOptions.Concat(CrossBorderOptions).Append(NationalOption).Append(Fleet).Append(ForeignFleet)
            .Append(Combined).Append(ForeignCombined).Append(SharedBus).Append(Representative).Append(Pair).SingleOrDefault(option => string.Equals(option.Id, optionId, StringComparison.Ordinal));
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
    string? UnavailableReason)
{
    public int BookingDays { get; init; }
    public int? GuestLimit { get; init; }

    // Disjoint causes. A member who has no place on the vehicle is not
    // counted again on the guest waiting list or the unsigned manifest.
    public int TransportPlaces => Math.Min(EligibleRoster, Option.Capacity ?? EligibleRoster);
    public int WithoutTransport => EligibleRoster - TransportPlaces;
    public int WaitingForTicket => Math.Max(0, TransportPlaces - (GuestLimit ?? TransportPlaces));
    public int Unconfirmed => Math.Max(0, TransportPlaces - WaitingForTicket - ProjectedAttendance);
    // Zero for an earlier non-financial refusal, even if the group is also short.
    public decimal FundingGap { get; init; }
}

/// <summary>Why confirmed away travel cannot be cancelled now. Stable values for the presentation layer to word and localize.</summary>
public enum AwayTravelCancellationBlock
{
    /// <summary>The organization is not the one the player controls.</summary>
    NotSelectedOrganization,
    /// <summary>The organization has no plan on record for the fixture.</summary>
    NoBooking,
    /// <summary>The plan on record is home preparation, not travel.</summary>
    NotAwayTravel,
    /// <summary>The travel was already cancelled; it cannot be cancelled again or rebooked.</summary>
    AlreadyCancelled,
    /// <summary>Matchday has arrived or the fixture is already played.</summary>
    FixtureStarted,
    /// <summary>A paid chant rehearsal for the same fixture is still to be settled from this booking's attendance.</summary>
    RehearsalBooked
}

/// <summary>
/// What cancelling the organization's away travel for one fixture would do if confirmed now. <see cref="Booking"/> is the plan on
/// record (active or already cancelled), or null when there is none. <see cref="Refund"/> and <see cref="BalanceAfter"/> describe
/// a cancellation made today and are meaningful only when <see cref="Block"/> is null; a blocked preview reports no refund and the
/// unchanged balance. <see cref="UnavailableReason"/> is the English wording of <see cref="Block"/>.
/// </summary>
public sealed record AwayTravelCancellationPreview(
    MatchdayPlan? Booking,
    int DaysBeforeFixture,
    decimal Refund,
    decimal BalanceAfter,
    AwayTravelCancellationBlock? Block,
    string? UnavailableReason)
{
    /// <summary>The last date on which cancelling still returns half of the booking; null when there is no away booking.</summary>
    public DateOnly? HalfRefundUntil { get; init; }
    public bool CanCancel => Block is null;
}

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

    /// <summary>
    /// The organization's standing plan for the fixture: confirmed and not cancelled. Cancelled travel is deliberately not returned,
    /// so everything that asks whether the group has a way to attend (banners, chants, exchange attendance, headquarters status)
    /// treats a cancelled booking as no attendance. The cancelled record is read through <see cref="CancelledMatchdayPlanFor"/>.
    /// </summary>
    public MatchdayPlan? MatchdayPlanFor(OrganizationId organizationId, FixtureId fixtureId) =>
        MatchdayPlanRecord(organizationId, fixtureId) is { Cancellation: null } plan ? plan : null;

    /// <summary>The organization's cancelled away travel for the fixture, with its original booking terms, or null.</summary>
    public MatchdayPlan? CancelledMatchdayPlanFor(OrganizationId organizationId, FixtureId fixtureId) =>
        MatchdayPlanRecord(organizationId, fixtureId) is { Cancellation: not null } plan ? plan : null;

    /// <summary>The one commitment on record for the organization and fixture, standing or cancelled.</summary>
    private MatchdayPlan? MatchdayPlanRecord(OrganizationId organizationId, FixtureId fixtureId) =>
        PlansForMatch(fixtureId).SingleOrDefault(plan => plan.OrganizationId == organizationId);

    /// <summary>Current eligible members in the same order used for a matchday projection.</summary>
    public IReadOnlyList<CharacterId> ProjectedMatchdayMembers(OrganizationId organizationId, FixtureId fixtureId)
    {
        var organization = GetOrganization(organizationId);
        var fixture = GetFixture(fixtureId);
        if (VenueOf(organization, fixture) is null) return [];
        var plan = MatchdayPlanFor(organizationId, fixtureId);
        var limited = WithGuestLimit(plan);
        var projected = AssignAwaySeats(organization, fixture, limited, FixtureRoster(organization, fixture), limited == plan, out _, out _);
        if (fixture.HomeClubId == organization.ClubId && YardAllocation.For(_world,fixture) is {} yard)
            return projected.Take(yard.Places).ToArray();
        return plan != null && _world.GuestSectors.ContainsKey(fixture.Id) && plan.Venue == MatchdayVenue.Away
            ? projected.Take(limited!.Capacity!.Value).ToArray() : projected;
    }

    /// <summary>Order of the eligible party for one displayed away offer.
    /// The order can change with admissions, other bookings or membership.
    /// A filed plan always takes precedence over a preview.</summary>
    public IReadOnlyList<CharacterId> PreviewAwayParty(OrganizationId owner, FixtureId id, MatchdayPlanPreview fare)
    {
        var group = GetOrganization(owner);
        var fixture = GetFixture(id);
        if (fare.Option.Venue != MatchdayVenue.Away || VenueOf(group, fixture) != MatchdayVenue.Away)
            return [];
        if (MatchdayPlanRecord(owner, id) is not null) return ProjectedMatchdayMembers(owner, id);
        var capacity = fare.Option.Capacity;
        int? places = fare.GuestLimit is { } limit ? Math.Min(capacity ?? limit, limit) : capacity;
        return RankParty(group, fixture, places, FixtureRoster(group, fixture),
            places == capacity && fare.Option.Cost > 0, out _, out _);
    }

    public decimal LowestExchangeAttendanceQuote(OrganizationId organizationId, InternationalProgramKind kind)
    {
        var organization = GetOrganization(organizationId);
        return kind switch
        {
            InternationalProgramKind.VisitAbroad =>
                MatchdayPlanCatalog.CrossBorderOptions.Min(option => QuoteMatchdayOption(organization, option).Cost),
            InternationalProgramKind.HostExchange =>
                QuoteMatchdayOption(organization, GetOption(MatchdayPlanCatalog.HomeBanner)).Cost,
            InternationalProgramKind.NationalMatch => QuoteMatchdayOption(organization, MatchdayPlanCatalog.NationalOption).Cost,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }

    /// <summary>Options matching the fixture's venue for this organization, each previewed against current state.</summary>
    public IReadOnlyList<MatchdayPlanPreview> PreviewMatchdayOptions(OrganizationId organizationId, FixtureId fixtureId)
    {
        var organization = GetOrganization(organizationId);
        var fixture = GetFixture(fixtureId);
        var venue = VenueOf(organization, fixture);
        if (venue is null) return Array.Empty<MatchdayPlanPreview>();

        var ready = FixtureRoster(organization, fixture);
        var roster = ready.Count;
        var staffed = RotaFor(organization, fixture, ready).Places;
        var guest = GroupWindow(organization, fixture);
        var limit = guest is { Allocated: > 0 } ? guest.Allocated : guest?.ForGroups;
        if (limit.HasValue) staffed = Math.Min(staffed, limit.Value);
        return AvailableMatchdayOptions(organization, fixture, venue.Value)
            .Select(option => QuoteMatchdayOption(organization, option, fixture))
            .Select(option =>
            {
                var reason = MatchdayPlanUnavailableReason(organization, fixture, option, out var gap);
                return new MatchdayPlanPreview(option, roster, Math.Min(staffed, SeatsFor(option.Capacity, roster)),
                    organization.Cash - option.Cost, reason)
                {
                    FundingGap = gap,
                    GuestLimit = limit,
                    BookingDays = MatchdayBookingDays(organization.Id, fixture.Id, option)
                };
            })
            .ToList();
    }

    /// <summary>
    /// Returns null when the option can be confirmed now, otherwise a player-facing reason. Missing organizations or fixtures throw
    /// <see cref="KeyNotFoundException"/>; unknown options throw <see cref="ArgumentException"/>.
    /// </summary>
    public string? MatchdayPlanUnavailableReason(OrganizationId organizationId, FixtureId fixtureId, string optionId)
    {
        var organization = GetOrganization(organizationId);
        var fixture = GetFixture(fixtureId);
        return MatchdayPlanUnavailableReason(organization, fixture, QuoteMatchdayOption(organization, GetOption(optionId), fixture));
    }

    /// <summary>
    /// Confirmation policy: a plan is a binding commitment. It is validated in full, then paid immediately and exactly once through
    /// the ledger. There is at most one plan per organization and fixture and it cannot be changed. Away travel can be cancelled
    /// once before matchday (see <see cref="CancelAwayTravel"/>); a cancelled commitment stays on record and cannot be rebooked.
    /// The outcome is simulated when the fixture is resolved.
    /// </summary>
    public MatchdayPlan ConfirmMatchdayPlan(OrganizationId organizationId, FixtureId fixtureId, string optionId)
    {
        var organization = GetOrganization(organizationId);
        var fixture = GetFixture(fixtureId);
        var option = QuoteMatchdayOption(organization, GetOption(optionId), fixture);
        if (MatchdayPlanUnavailableReason(organization, fixture, option) is { } reason)
            throw new InvalidOperationException(reason);

        return RecordPaidMatchdayPlan(organization, fixture, option);
    }

    private MatchdayPlan RecordPaidMatchdayPlan(Organization organization, Fixture fixture, MatchdayPlanOption option)
    {
        var sector = option.Venue == MatchdayVenue.Away ? GuestWindow(fixture) : null;
        var demand = sector == null ? 0 : SeatsFor(option.Capacity, Math.Max(1, FixtureRoster(organization, fixture).Count));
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
        IssueGuestTicket(sector, transactionId, organization.Id.Value, organization.Id, demand);
        return plan;
    }

    public static string LedgerCategory(MatchdayVenue venue) => venue == MatchdayVenue.Home ? "Matchday preparation" : "Away travel";

    /// <summary>
    /// What <see cref="CancelAwayTravel"/> would do now. Reads state only: it draws no identifiers and records nothing. Missing
    /// organizations or fixtures throw <see cref="KeyNotFoundException"/>.
    /// </summary>
    public AwayTravelCancellationPreview PreviewAwayTravelCancellation(OrganizationId organizationId, FixtureId fixtureId)
    {
        var organization = GetOrganization(organizationId);
        var fixture = GetFixture(fixtureId);
        var booking = MatchdayPlanRecord(organizationId, fixtureId);
        var blocked = AwayTravelCancellationBlockFor(organization, fixture, booking);
        var refund = blocked is null && booking is not null
            ? MatchdayPlanCancellation.RefundFor(booking.Cost, _world.CurrentDate, fixture.Date)
            : 0m;
        return new AwayTravelCancellationPreview(booking, fixture.Date.DayNumber - _world.CurrentDate.DayNumber, refund,
            organization.Cash + refund, blocked?.Block, blocked?.Reason)
        {
            HalfRefundUntil = booking is { Venue: MatchdayVenue.Away } && fixture.Date.DayNumber >= MatchdayPlanCancellation.RefundNoticeDays
                ? fixture.Date.AddDays(-MatchdayPlanCancellation.RefundNoticeDays)
                : null
        };
    }

    /// <summary>
    /// Cancellation policy (fictional pilot terms): only the selected organization can withdraw, only from away travel, only once
    /// and only before matchday. The booking, its payment and its confirmation record are kept unchanged; the plan gains a
    /// <see cref="MatchdayPlanCancellation"/>. Cancelling at least <see cref="MatchdayPlanCancellation.RefundNoticeDays"/> calendar
    /// days before the fixture returns half of the price paid as a separate ledger entry; later than that returns nothing. Either
    /// way a dated record states the notice given and the amount returned. A cancelled plan is never resolved and cannot be
    /// rebooked, and any exchange arranged around the fixture stays arranged and paid.
    /// </summary>
    public MatchdayPlan CancelAwayTravel(OrganizationId organizationId, FixtureId fixtureId)
    {
        var preview = PreviewAwayTravelCancellation(organizationId, fixtureId);
        if (preview.UnavailableReason is { } reason)
            throw new InvalidOperationException(reason);

        var organization = GetOrganization(organizationId);
        var fixture = GetFixture(fixtureId);
        var index = _world.MatchdayPlans.FindIndex(plan => plan.OrganizationId == organizationId && plan.FixtureId == fixtureId);
        var booking = _world.MatchdayPlans[index];
        var label = FiledTransportLabel(booking);
        var refund = preview.Refund;
        var related = new List<Guid>
        {
            booking.Id.Value, organization.Id.Value, fixture.Id.Value, booking.TransactionId, booking.ConfirmationHistoryId.Value
        };

        Guid? refundId = null;
        if (refund > 0)
        {
            refundId = _world.NextDeterministicGuid();
            related.Add(refundId.Value);
            _world.Organizations[organization.Id] = organization with { Cash = organization.Cash + refund };
            _world.Transactions.Add(new FinancialTransaction(refundId.Value, _world.CurrentDate, refund, label,
                organization.Id.Value.ToString(), MatchdayPlanCancellation.RefundLedgerCategory));
        }

        var notice = preview.DaysBeforeFixture == 1 ? "1 day" : FormattableString.Invariant($"{preview.DaysBeforeFixture} days");
        var terms = refund > 0
            ? FormattableString.Invariant(
                $"Half of the {booking.Cost:0.00}-unit booking was refunded ({refund:0.00} units); the original payment stays on record.")
            : FormattableString.Invariant(
                $"With less than {MatchdayPlanCancellation.RefundNoticeDays} days' notice nothing was refunded; the {booking.Cost:0.00}-unit booking stays paid.");
        var history = RecordOrganizationEvent(organization, MatchdayPlanCancellation.HistoryType,
            FormattableString.Invariant(
                $"{organization.Name} cancelled {label} for {FixtureLabel(fixture)} on {fixture.Date:yyyy-MM-dd}, {notice} before the match. {terms}"),
            related);

        var cancelled = booking with
        {
            Cancellation = new MatchdayPlanCancellation(_world.CurrentDate, refund, refundId, history.Id)
        };
        _world.MatchdayPlans[index] = cancelled;
        ReturnGuestTickets(booking);
        RecordExchangeTravelWithdrawal(organization, fixture);
        return cancelled;
    }

    private (AwayTravelCancellationBlock Block, string Reason)? AwayTravelCancellationBlockFor(
        Organization organization, Fixture fixture, MatchdayPlan? booking)
    {
        if (!IsPlayerControlled(organization.Id))
            return (AwayTravelCancellationBlock.NotSelectedOrganization, "Only the selected organization can cancel its away travel.");
        if (booking is null)
            return (AwayTravelCancellationBlock.NoBooking, $"{organization.Name} has no confirmed away travel for {FixtureLabel(fixture)}.");
        if (booking.Venue != MatchdayVenue.Away)
            return (AwayTravelCancellationBlock.NotAwayTravel, "Only away travel can be cancelled. Home preparation stays as confirmed.");
        if (booking.Cancellation is { } earlier)
            return (AwayTravelCancellationBlock.AlreadyCancelled, FormattableString.Invariant(
                $"{organization.Name} already cancelled this travel on {earlier.CancelledOn:yyyy-MM-dd}."));
        if (booking.Outcome is not null || fixture.Result is not null || fixture.Date <= _world.CurrentDate)
            return (AwayTravelCancellationBlock.FixtureStarted, "Away travel can only be cancelled before matchday.");
        // A rehearsal is settled from this booking's attendance record, which a cancelled booking never gets.
        if (_world.ChantPlans.Any(chant => chant.OrganizationId == organization.Id && chant.FixtureId == fixture.Id && chant.Outcome is null))
            return (AwayTravelCancellationBlock.RehearsalBooked,
                "A chant rehearsal is confirmed for this trip and is settled from who travels. The travel cannot be cancelled.");
        return null;
    }

    private string? MatchdayPlanUnavailableReason(Organization organization, Fixture fixture, MatchdayPlanOption option)
        => MatchdayPlanUnavailableReason(organization, fixture, option, out _);

    private string? MatchdayPlanUnavailableReason(Organization organization, Fixture fixture, MatchdayPlanOption option,
        out decimal gap)
    {
        gap = 0;
        if (!IsPlayerControlled(organization.Id))
            return "Only the selected organization can confirm matchday plans in this slice.";
        return MatchdayPlanBlockedReason(organization, fixture, option, out gap);
    }

    private string? MatchdayPlanBlockedReason(Organization organization, Fixture fixture, MatchdayPlanOption option)
        => MatchdayPlanBlockedReason(organization, fixture, option, out _);

    private string? MatchdayPlanBlockedReason(Organization organization, Fixture fixture, MatchdayPlanOption option,
        out decimal gap)
    {
        gap = 0;
        var venue = VenueOf(organization, fixture);
        if (venue is null)
            return $"{ClubName(organization.ClubId)} does not play in {FixtureLabel(fixture)}.";
        if (venue != option.Venue)
            return option.Venue == MatchdayVenue.Home
                ? "Home preparation is only available for home fixtures."
                : "Away travel is only available for away fixtures.";
        if (fixture.Result is not null || fixture.Date <= _world.CurrentDate)
            return "Plans must be confirmed before matchday.";
        // One commitment per organization and fixture, standing or cancelled: cancelled travel cannot be rebooked.
        if (MatchdayPlanRecord(organization.Id, fixture.Id) is { } existing)
            return existing.Cancellation is { } withdrawal
                ? FormattableString.Invariant(
                    $"{organization.Name} cancelled its travel to this fixture on {withdrawal.CancelledOn:yyyy-MM-dd}. A cancelled booking cannot be replaced.")
                : $"{organization.Name} has already confirmed a plan for this fixture.";
        if (_world.CollectivePaused(organization.Id)) return StandCompact.Blocked;
        if (_world.HomeOrderPaused(organization.Id,fixture)) return HomeMandate.Block;
        if (AvailableMatchdayOptions(organization, fixture, venue.Value).All(available => available.Id != option.Id))
            return "This itinerary does not serve the selected match.";
        if (_world.CoastTravelBlock(organization.ClubId,fixture,_world.CurrentDate) is { } border) return border;
        var lead = MatchdayBookingDays(organization.Id, fixture.Id, option);
        if (fixture.Date.DayNumber - _world.CurrentDate.DayNumber < lead)
            return $"{option.Label} requires a booking at least {lead} days before the fixture.";
        if (fixture.Kind == FootballFixtureKind.InternationalClubFriendly
            && _world.ClubCompetitionSuspended(organization.ClubId, fixture.Date))
            return "The club's international competition licence is suspended until the federation clears it.";
        if (_world.StadiumIdentificationOn(fixture) is not null && MatchdayRoster(organization).Any(m => AvailableForGroupAway(organization, fixture, m))
            && FixtureRoster(organization, fixture).Count == 0)
            return "No available attendees can enter under Fan ID or the group's boycott.";
        if (GroupWindow(organization, fixture) is { ForGroups: 0 } quota)
            return quota.Remaining > 0 ? OpenSaleOnly : SoldOut;
        if (option.Cost > organization.Cash)
        {
            gap = option.Cost - organization.Cash;
            return $"{organization.Name} cannot afford {option.Label}: {option.Cost:0.00} units needed, {organization.Cash:0.00} available.";
        }
        return null;
    }

    private int MatchdayBookingDays(OrganizationId owner, FixtureId fixture, MatchdayPlanOption option)
    {
        var transport = option.Id switch
        {
            MatchdayPlanCatalog.InternationalCoach or MatchdayPlanCatalog.InternationalFleet or CombinedTravel.International => 3,
            MatchdayPlanCatalog.InternationalRail => 2,
            _ => 1
        };
        if (option.Id is RailPair.Id or LeagueCalendar.LocalBus or LeagueCalendar.PlayoffSeat or MatchdayPlanCatalog.AwayRail or MatchdayPlanCatalog.AwayCharter or MatchdayPlanCatalog.AwayFleet or CombinedTravel.Domestic
            && RegionalJourneyFor(owner, fixture) is { } route)
            return route.BookingDays;
        return option.Venue == MatchdayVenue.Away ? Math.Max(transport, InternationalVisitBookingDays(fixture, owner)) : transport;
    }

    /// <summary>
    /// Settles every pending plan for a just-resolved fixture. Plans are applied in ID order; fixtures without plans consume no
    /// identifiers, so plans-free progression is unchanged. Cancelled travel is skipped: it gets no outcome, so it has no
    /// attendees, leaves no attendance memories and stamps no passports, and it consumes no identifiers here.
    /// </summary>
    private void ResolveMatchdayPlans(Fixture fixture, HistoricalEvent fixtureHistory)
    {
        var pending = IndexedPlans(fixture.Id)
            .Where(entry => entry.Plan.Outcome is null && entry.Plan.Cancellation is null)
            .OrderBy(entry => entry.Plan.Id.Value)
            .ToList();
        var admitted = _world.GuestSectors.ContainsKey(fixture.Id) ? new HashSet<CharacterId>() : null;
        foreach (var (plan, index) in pending)
        {
            var organization = GetOrganization(plan.OrganizationId);
            // Someone already working or staying home never took a seat and is
            // neither a capacity refusal nor an access/identification refusal.
            IReadOnlyList<CharacterId> roster = WillingParty(organization,fixture)
                .Where(member => AvailableForGroupAway(organization, fixture, member)).ToArray();
            var limited = WithGuestLimit(plan)!;
            var ready = FixtureRoster(organization, fixture);
            if (admitted != null && plan.Venue == MatchdayVenue.Away && admitted.Count > 0)
            {
                roster = roster.Where(id => !admitted.Contains(id)).ToArray();
                ready = ready.Where(id => !admitted.Contains(id)).ToArray();
            }
            var eligible = AssignAwaySeats(organization, fixture, limited, ready, limited == plan, out var delegation, out var turn);
            // A volunteer is neither denied admission nor turned down for lack of places.
            if (delegation is { Refusal: null })
                roster = roster.Where(id => id != delegation.Organizer).ToArray();
            var staffing = RotaFor(organization, fixture, eligible);
            var seats = Math.Min(SeatsFor(limited.Capacity, eligible.Count), staffing.Places);
            var attendees = eligible.Take(seats).ToArray();
            if (plan.Venue == MatchdayVenue.Away) admitted?.UnionWith(attendees);
            var ticketed = SeatsFor(limited.Capacity, eligible.Count);
            var capacityExcluded = eligible.Skip(ticketed).ToArray();
            var unconfirmed = ticketed - seats;
            var accessExcluded = roster.Except(eligible).ToArray();
            var leftBehind = roster.Except(attendees).ToArray();
            var label = FiledTransportLabel(plan);

            // The plan was paid on confirmation and is not refunded, but the record must only claim what actually happened.
            var description = (plan.Venue, attendees.Length) switch
            {
                (MatchdayVenue.Home, _) when fixture.Kind == FootballFixtureKind.NationalFriendly =>
                    $"{attendees.Length} of {roster.Count} eligible members of {organization.Name} attended the national friendly.",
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
            if (accessExcluded.Length > 0)
                description = $"{organization.Name}: {attendees.Length} of {roster.Count} available members attended {FixtureLabel(fixture)}. "
                    + $"{accessExcluded.Length} stayed away under access rules or a boycott, and {capacityExcluded.Length} missed a seat. The original booking remained paid.";
            if (unconfirmed > 0)
                description = $"{organization.Name} travelled to {FixtureLabel(fixture)} by {label}. "
                    + $"{seats} attended, {unconfirmed} paid {(unconfirmed == 1 ? "place" : "places")} went unconfirmed, {capacityExcluded.Length} lacked seats "
                    + $"and {accessExcluded.Length} were unavailable under access rules.";
            var history = AddHistory(_world.CurrentDate, "MatchdayOutcome", description,
                plan.Id.Value, organization.Id.Value, fixture.Id.Value, fixtureHistory.Id.Value);
            AddMemories(attendees, history,
                fixture.Kind == FootballFixtureKind.NationalFriendly ? "Attended the national friendly with the group."
                : plan.Venue == MatchdayVenue.Home ? "Raised the group banner at the home match." : $"Travelled to the away match ({label}).",
                3, true);
            AddMemories(capacityExcluded, history, $"Stayed home: {label} had no seat left.", 2, true);
            AddMemories(accessExcluded, history, "Stayed away under access rules or a boycott.", 2, true);

            _world.MatchdayPlans[index] = plan with
            {
                Outcome = new MatchdayOutcome(_world.CurrentDate, roster.Count, attendees, leftBehind, history.Id)
            };
            // Passports are stamped from the attendance just recorded. This draws no identifiers and adds no records.
            _world.StampPassports(plan.Id);
            CompleteIndependentRole(_world.MatchdayPlans[index]);
            FileTravelWork(organization, limited, history, staffing, eligible, seats);
            // Capacity lost at the gate is not a shortage of charter seats.
            if (plan == limited) RecordNpcSeatShortage(organization, fixture, plan, history, capacityExcluded);
            if (delegation is not null) RecordSeatDelegation(organization, history, delegation);
            if (turn != null && attendees.Contains(turn.Rider) && capacityExcluded.Contains(turn.Waiting))
                _world.History.Add(turn.Receipt(organization.Id, history, Name(turn.Rider), Name(turn.Waiting)));
        }
        DistributeFanzines(fixture);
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

    private static string FiledTransportLabel(MatchdayPlan plan) =>
        CombinedTravel.FromReceipt(plan.OptionId, plan.Capacity)?.ReceiptLabel
        ?? MatchdayPlanCatalog.Find(plan.OptionId)?.Label ?? plan.OptionId;

    private MatchdayVenue? VenueOf(Organization organization, Fixture fixture) => _world.SupporterVenueOf(organization, fixture);

    private IEnumerable<MatchdayPlanOption> AvailableMatchdayOptions(Organization organization, Fixture fixture, MatchdayVenue venue)
    {
        if (venue == MatchdayVenue.Home && fixture.Kind == FootballFixtureKind.NationalFriendly)
            return new[] { MatchdayPlanCatalog.NationalOption };
        var domestic = MatchdayPlanCatalog.PilotOptions.Where(option => option.Venue == venue);
        if (venue != MatchdayVenue.Away) return domestic;
        bool foreign = _world.CountryOf(organization.ClubId) is { } origin
            && _world.CountryOf(fixture) is { } destination && origin.Id != destination.Id;
        var byRoad = !foreign && CityJourneyRegistry.RegularBus(_world,organization.ClubId,fixture);
        var regular = foreign ? MatchdayPlanCatalog.CrossBorderOptions : byRoad
            ? domestic.Select(o=>o.Id==MatchdayPlanCatalog.AwayRail ? MatchdayPlanCatalog.SharedBus : o)
            : domestic;
        var fleet = foreign ? MatchdayPlanCatalog.ForeignFleet : MatchdayPlanCatalog.Fleet;
        var mixed = foreign ? MatchdayPlanCatalog.ForeignCombined : MatchdayPlanCatalog.Combined;
        var filed = MatchdayPlanRecord(organization.Id, fixture.Id);
        var count = organization.Members.Count > CombinedTravel.SmallSeats ? FixtureRoster(organization, fixture).Count : 0;
        var offers = count > CombinedTravel.SmallSeats || filed?.OptionId == fleet.Id ? regular.Append(fleet) : regular;
        // Mixed offers include rail blocks. On a Turna playoff road journey
        // a single representative can take a bus seat instead of a block.
        if (byRoad) return LeagueCalendar.IsPlayoffGame(fixture) && _world.CircuitOrigin?.Key==LeagueCalendar.Turna
            ? offers.Append(MatchdayPlanCatalog.Representative) : offers;
        // The small fare needs two actual visitors and two issued places. A regular
        // block can still wait for another place. Waiving its queue is an explicit
        // group decision. Never apply the discount to an automatic reservation.
        if (filed?.OptionId == RailPair.Id || filed == null && IsPlayerControlled(organization.Id) &&
            !foreign && fixture.Result == null && !LeagueCalendar.IsTurnaFinal(fixture) &&
            GroupWindow(organization, fixture) is { ForGroups: >= 2 } pool &&
            CityJourneyRegistry.ForVisitor(_world, organization.ClubId, fixture) is { } corridor &&
            corridor.Origin.CountryId == corridor.Destination.CountryId &&
            FixtureRoster(organization, fixture) is { Count: >= 2 } ready &&
            (pool.ForGroups == 2 || ready.Count == 2) && RotaFor(organization, fixture, ready).Places >= 2)
            offers = offers.Append(MatchdayPlanCatalog.Pair);
        if (filed is not null) return filed.OptionId == mixed.Id ? offers.Append(mixed) : offers;
        if (CombinedTravel.ForRoster(mixed.Id, count) is null) return offers;
        var bundle = QuoteMatchdayOption(organization, mixed, fixture);
        return bundle.Cost < QuoteMatchdayOption(organization, fleet, fixture).Cost ? offers.Append(mixed) : offers;
    }

    private MatchdayPlanOption QuoteMatchdayOption(Organization organization, MatchdayPlanOption option, Fixture? fixture = null)
    {
        var rates = _world.EconomyAt(organization.ClubId, _world.CurrentDate, organization.Id);
        if (fixture is not null && option.Id == MatchdayPlanCatalog.HomeBanner)
            return option with
            {
                Cost = QuoteHomeMaterials(organization, fixture, option, rates),
                Capacity = fixture.Id == InterruptedSeason.First && _world.Interruption is {Reissued:not null} pause
                    ? pause.Places() : option.Capacity
            };
        if (fixture is not null && option.Id is MatchdayPlanCatalog.AwayFleet or MatchdayPlanCatalog.InternationalFleet
            or CombinedTravel.Domestic or CombinedTravel.International)
        {
            if (MatchdayPlanRecord(organization.Id,fixture.Id) is { } filed && filed.OptionId == option.Id)
                return option with { Cost = filed.Cost, Capacity = filed.Capacity, Label = FiledTransportLabel(filed) };
            const int seats = MatchdayPlanCatalog.CoachSeats;
            var count = FixtureRoster(organization, fixture).Count;
            var foreign = option.Id is MatchdayPlanCatalog.InternationalFleet or CombinedTravel.International;
            var fleet = foreign ? MatchdayPlanCatalog.ForeignFleet : MatchdayPlanCatalog.Fleet;
            decimal each = !foreign && RegionalJourneyFor(organization.Id, fixture.Id) is { } regional
                ? regional.Fare(MatchdayPlanCatalog.AwayCharter) * 1.8m : fleet.Cost;
            if (option.Id is CombinedTravel.Domestic or CombinedTravel.International)
            {
                // Invalid combinations never appear in AvailableMatchdayOptions. A direct
                // command still goes through that gate before any debit or identifier.
                if (CombinedTravel.ForRoster(option.Id, count) is not { } bundle) return option;
                var priceForGroup = rates.Quote(each * bundle.Coaches, true);
                if (bundle.SmallCharter)
                    priceForGroup += QuoteMatchdayOption(organization, GetOption(foreign ? MatchdayPlanCatalog.InternationalCoach : MatchdayPlanCatalog.AwayCharter), fixture).Cost;
                if (bundle.RailSeats > 0)
                    priceForGroup += QuoteMatchdayOption(organization, GetOption(foreign ? MatchdayPlanCatalog.InternationalRail : MatchdayPlanCatalog.AwayRail), fixture).Cost;
                return option with { Capacity = bundle.Capacity, Cost = priceForGroup, Label = bundle.ReceiptLabel };
            }
            int units = Math.Max(1, (count + seats - 1) / seats);
            return option with { Capacity = units * seats, Cost = rates.Quote(each * units, true) };
        }
        return QuoteIndividualRoute(organization, option, fixture, rates);
    }

    private MatchdayPlanOption QuoteIndividualRoute(Organization organization, MatchdayPlanOption option,
        Fixture? fixture, EconomyRates rates)
    {
        var price = fixture is not null && option.Id is RailPair.Id or LeagueCalendar.LocalBus or LeagueCalendar.PlayoffSeat or MatchdayPlanCatalog.AwayRail or MatchdayPlanCatalog.AwayCharter
            && RegionalJourneyFor(organization.Id, fixture.Id) is { } route ? route.Fare(option.Id) : option.Cost;
        return option with { Cost = rates.Quote(price, option.Id != MatchdayPlanCatalog.HomeBanner) };
    }

    private static MatchdayPlanOption GetOption(string optionId)
    {
        if (string.IsNullOrWhiteSpace(optionId)) throw new ArgumentException("A matchday plan option is required.", nameof(optionId));
        return MatchdayPlanCatalog.Find(optionId)
            ?? throw new ArgumentException($"Matchday plan option '{optionId}' does not exist.", nameof(optionId));
    }

    private Fixture GetFixture(FixtureId fixtureId) =>
        (_advancing != null ? _advancing.Fixture(fixtureId) : _world.Fixtures.SingleOrDefault(fixture => fixture.Id == fixtureId))
        ?? throw new KeyNotFoundException($"Fixture {fixtureId.Value} does not exist.");

    private string FixtureLabel(Fixture fixture) => $"{ClubName(fixture.HomeClubId)} v {ClubName(fixture.AwayClubId)}";
}
