using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>
/// Matchday: the plan of one day at the ground. The left spread shows the group's places with what is committed and, after the
/// match, what actually happened; the ticket on the right lists payments with their actual dates and the recorded outcome.
/// Options are not compared here: an open item links back to the Group Room. The older booking, partner and design controls
/// stay below this plan, unchanged, for cross-border, national and joint terms.
/// </summary>
public partial class MainScene
{
    private VBoxContainer _matchdayGround;
    private Control _legacyMatchday;
    private FixtureId? _planFixtureId;

    /// <summary>Forgets which fixture the player picked, so both screens return to the current agenda.</summary>
    private void ResetPlanSelection()
    {
        _planFixtureId = null;
        _roomFixtureId = null;
        _roomChoice = null;
        _roomJointOptions = false;
        ShowMatchdayError(string.Empty);
        ShowChoreographyError(string.Empty);
    }

    private void BuildMatchdayGround(VBoxContainer matchday)
    {
        _matchdayGround = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        matchday.AddChild(_matchdayGround);
        matchday.MoveChild(_matchdayGround, 0);
    }

    /// <summary>The fixture the plan shows: the player's pick, else a match played since the last advance, else the next one.</summary>
    private Fixture PlanFixture(Organization organization, IReadOnlyList<Fixture> fixtures)
    {
        if (_planFixtureId is { } chosen && fixtures.FirstOrDefault(item => item.Id == chosen) is { } picked) return picked;
        if (_lastAdvanceFrom is { } from && fixtures.Where(item => item.Result is not null && item.Date > from)
                .OrderByDescending(item => item.Date).FirstOrDefault() is { } played)
            return played;
        return _simulator.UpcomingMatchdays(organization.Id).FirstOrDefault() ?? fixtures.LastOrDefault();
    }

    private List<Fixture> MatchdayFixtures(Organization organization) => _world.Fixtures
        .Where(item => _world.SupporterVenueOf(organization, item) is not null)
        .OrderBy(item => item.Date).ThenBy(item => item.Id.Value).ToList();

    private void RefreshMatchdayGround()
    {
        if (_matchdayGround is null) return;
        ClearChildren(_matchdayGround);
        var organization = GetSelectedOrganization();
        var fixtures = MatchdayFixtures(organization);
        var fixture = PlanFixture(organization, fixtures);
        if (fixture is null)
        {
            OverviewLabel(_matchdayGround, Ui("matchday-no-calendar"), 22, MutedInk);
            return;
        }

        var rail = new PanelContainer();
        TerracePresentation.UseStyle(rail, "panel", PaperStyle(TerracePlanView.Spread, TerracePlanView.Spread, 18, 8));
        _matchdayGround.AddChild(rail);
        var fixtureStrip = new VBoxContainer();
        rail.AddChild(fixtureStrip);
        BuildFixtureRail(fixtureStrip, organization, fixture.Id, ChoosePlanFixture, fixtures);

        var spread = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 24);
        _matchdayGround.AddChild(spread);
        var ticket = Panel(spread, TicketStyle(), 1.32f);
        var ground = Panel(spread, PlanSpreadStyle(), 1f);
        ((Control)ground.GetParent()).SizeFlagsVertical = SizeFlags.ShrinkBegin;
        BuildTicket(ticket, organization, fixture);
        BuildGroundPlan(ground, organization, fixture);
        BuildMatchdaySectors(ticket, organization, fixture);
    }

    private void ChoosePlanFixture(FixtureId id)
    {
        _planFixtureId = id;
        ShowMatchdayError(string.Empty);
        ShowChoreographyError(string.Empty);
        RefreshMatchdays();
        RefreshMatchdayGround();
        if (!_legacyMatchday.Visible) FocusPressedIn(_matchdayGround);
    }

    private void BuildGroundPlan(VBoxContainer ground, Organization organization, Fixture fixture)
    {
        var caption = SpreadLabel(ground, string.Empty, 25, TerracePlanView.Stock, serif: true);
        var plan = new TerracePlanView { UnfilledLabel = Ui("ground-empty"), CustomMinimumSize = new Vector2(0, 232) };
        ground.AddChild(plan);
        var people = SpreadLabel(ground, string.Empty, 21, TerracePlanView.Stock);

        var played = fixture.Result is not null;
        var venue = _simulator.MatchdayVenueFor(organization.Id, fixture.Id);
        var displayFixture = venue == MatchdayVenue.Home && fixture.Kind != FootballFixtureKind.NationalFriendly;

        if (displayFixture && _simulator.ChoreographyFor(organization.Id, fixture.Id) is { } display)
        {
            if (display.Outcome is { } outcome)
            {
                plan.Show(new TerracePlanView.Sketch(display.Pattern, display.MinimumParticipants, outcome.Participants,
                    TerracePlanView.Mark.Actual, outcome.Result == ChoreographyResult.Complete));
                caption.Text = Ui("matchday-participated", outcome.Participants, display.MinimumParticipants);
                people.Text = ParticipantLine(display, outcome)
                    + (outcome.Result == ChoreographyResult.Complete ? string.Empty : Ui("matchday-outline"));
            }
            else
            {
                var projected = ProjectedHolders(organization, fixture, display);
                plan.Show(new TerracePlanView.Sketch(display.Pattern, display.MinimumParticipants, projected ?? 0,
                    TerracePlanView.Mark.Committed, projected >= display.MinimumParticipants));
                caption.Text = Ui("matchday-display-paid", LayoutName(display.LayoutId, display.LayoutLabel), display.MinimumParticipants);
                people.Text = projected is { } holders
                    ? Ui("matchday-holders", holders, display.MinimumParticipants)
                    : Ui("matchday-holders-unknown");
            }
            return;
        }

        if (_simulator.CancelledMatchdayPlanFor(organization.Id, fixture.Id)?.Cancellation is { } withdrawal)
        {
            plan.Visible = false;
            caption.Text = Ui("matchday-withdrawal-date", MatchDate(withdrawal.CancelledOn));
            people.Text = Ui(played ? "matchday-withdrawal-played" : "matchday-withdrawal-upcoming");
            return;
        }

        if (_simulator.MatchdayPlanFor(organization.Id, fixture.Id) is { } booking && !displayFixture)
        {
            if (booking.Outcome is { } went)
            {
                plan.Show(new TerracePlanView.Sketch(Array.Empty<string>(), booking.Capacity ?? went.EligibleRoster, went.Attendance,
                    TerracePlanView.Mark.Actual, true));
                caption.Text = Ui("matchday-went", OptionLabel(booking.OptionId), went.Attendance, went.EligibleRoster);
                people.Text = Ui("matchday-names-went", Names(went.Attendees))
                    + (went.LeftBehind.Count > 0 ? Ui("matchday-left", Names(went.LeftBehind)) : string.Empty);
            }
            else
            {
                var preview = _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id).FirstOrDefault(item => item.Option.Id == booking.OptionId);
                var seats = booking.Capacity ?? preview?.EligibleRoster ?? 0;
                plan.Show(new TerracePlanView.Sketch(Array.Empty<string>(), seats, preview?.ProjectedAttendance ?? 0,
                    TerracePlanView.Mark.Committed, true));
                caption.Text = Ui("matchday-travel-paid", OptionLabel(booking.OptionId), booking.Capacity is { } capacity ? Ui("matchday-seats", capacity) : Ui("matchday-no-limit"));
                people.Text = preview is null ? Ui("matchday-travel-unknown")
                    : Ui("matchday-travel-projected", preview.ProjectedAttendance, preview.EligibleRoster);
            }
            return;
        }

        if (played)
        {
            plan.Visible = false;
            caption.Text = displayFixture ? Ui("matchday-no-display") : Ui("matchday-no-booking");
            people.Text = Ui("matchday-no-attendance");
            return;
        }

        // Open: nothing committed yet. Only today's projected head count is drawn; the choice is made in the Group Room.
        var available = displayFixture
            ? _simulator.PreviewChoreographyOptions(organization.Id, fixture.Id).FirstOrDefault(item => item.PartnerId is null)?.OrganizerParticipants
            : _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id).FirstOrDefault()?.EligibleRoster;
        plan.Show(new TerracePlanView.Sketch(Array.Empty<string>(), 0, available ?? 0, TerracePlanView.Mark.Projected, true));
        caption.Text = Ui(displayFixture ? "matchday-display-open" : "matchday-travel-open", OverviewDate(fixture.Date));
        people.Text = available is { } count ? Ui(count == 1 ? "matchday-projected-one" : "matchday-projected-many", count) : string.Empty;
    }

    private string CancelledTravelText(MatchdayPlanCancellation cancellation) =>
        BiographyText($"Away travel cancelled on {MatchDate(cancellation.CancelledOn)}. Refund {Money(cancellation.Refund)}.",
            $"Выезд отменён {MatchDate(cancellation.CancelledOn)}. Возврат {Money(cancellation.Refund)}.");

    private string AwayTravelCancellationReason(AwayTravelCancellationPreview preview) => preview.Block switch
    {
        AwayTravelCancellationBlock.RehearsalBooked => BiographyText(preview.UnavailableReason,
            "К этому матчу уже оплачена репетиция заряда."),
        AwayTravelCancellationBlock.FixtureStarted => BiographyText(preview.UnavailableReason, "Отмена возможна до дня матча."),
        _ => preview.UnavailableReason
    };

    private void ConfirmAwayTravelCancellation(OrganizationId organization, FixtureId fixture)
    {
        var preview = _simulator.PreviewAwayTravelCancellation(organization, fixture);
        if (!preview.CanCancel || HasNode("cancel-away-travel-dialog")) return;
        var dialog = new ConfirmationDialog
        {
            Name = "cancel-away-travel-dialog",
            Title = BiographyText("Cancel away travel", "Отменить выезд"),
            DialogText = BiographyText(
                $"Refund {Money(preview.Refund)}. The group will have {Money(preview.BalanceAfter)} in its cash box. An exchange arrangement, if paid, stays paid.",
                $"Возврат {Money(preview.Refund)}. В кассе группы будет {Money(preview.BalanceAfter)}. Оплата организации обмена сохраняется."),
            OkButtonText = BiographyText("Cancel booking", "Отменить бронь"),
            CancelButtonText = BiographyText("Keep booking", "Сохранить бронь")
        };
        dialog.Confirmed += () => RunCultureAction(() =>
        {
            var booking = _simulator.CancelAwayTravel(organization, fixture);
            return CancelledTravelText(booking.Cancellation!);
        });
        dialog.VisibilityChanged += () => { if (!dialog.Visible) dialog.QueueFree(); };
        AddChild(dialog);
        dialog.PopupCentered();
    }

    private void BuildTicket(VBoxContainer ticket, Organization organization, Fixture fixture)
    {
        var venue = _simulator.MatchdayVenueFor(organization.Id, fixture.Id);
        var played = fixture.Result is not null;
        var displayFixture = venue == MatchdayVenue.Home && fixture.Kind != FootballFixtureKind.NationalFriendly;
        var (groundName, city) = _world.VenueOf(fixture);

        EditorialLabel(ticket, FixtureLabel(fixture), 40, Ink).Name = "matchday-ticket-title";
        var date = new HBoxContainer();
        date.AddThemeConstantOverride("separation", 14);
        ticket.AddChild(date);
        var day = EditorialLabel(date, OverviewDate(fixture.Date), 52, Ink);
        day.Name = "matchday-fixture-date";
        day.SetMeta("fixture_date", fixture.Date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        day.AutowrapMode = TextServer.AutowrapMode.Off;
        var where = OverviewLabel(date, Ui("matchday-ground", fixture.Date.Year, venue == MatchdayVenue.Home ? Ui("home") : Ui("away"), groundName, city), 19, Ink);
        where.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        where.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        if (fixture.Result is { } result)
            BoldLabel(ticket, Ui("matchday-score", _world.Clubs[fixture.HomeClubId].Name, result.HomeGoals, result.AwayGoals, _world.Clubs[fixture.AwayClubId].Name), 20, Ink);
        Rule(ticket, Ink, 2);

        var members = organization.Members.Where(entry => WorldState.IsCurrentMember(entry.Value)).Select(entry => entry.Key)
            .OrderBy(CharacterName, StringComparer.Ordinal).ToList();
        FieldLine(ticket, Ui("matchday-members"), members.Count == 0 ? Ui("matchday-no-members") : string.Join(", ", members.Select(CharacterName)));
        if (_world.StadiumIdentificationOn(fixture) is not null)
        {
            var without = members.Where(id => _world.RequiresIdentification(fixture, id)).ToList();
            FieldLine(ticket, Ui("matchday-access"), Ui("matchday-fan-id")
                + (without.Count == 0 ? Ui("matchday-id-held") : $"Without one: {Names(without)}."));
        }
        Rule(ticket, RuleInk, 1);

        // Money: what was paid for this day, each payment stamped with the date it was actually made.
        var display = displayFixture ? _simulator.ChoreographyFor(organization.Id, fixture.Id) : null;
        var withdrawn = _simulator.CancelledMatchdayPlanFor(organization.Id, fixture.Id);
        var booking = withdrawn ?? _simulator.MatchdayPlanFor(organization.Id, fixture.Id);
        var exchange = _simulator.InternationalProgramsOf(organization.Id).FirstOrDefault(item => item.FixtureId == fixture.Id);
        var payments = new List<(string Label, decimal Cost, DateOnly On)>();
        if (exchange?.OrganizerId == organization.Id)
            payments.Add((Ui("matchday-exchange-arrangement"), exchange.Cost, exchange.AgreedOn));
        if (display is not null)
            payments.Add((LayoutName(display.LayoutId, display.LayoutLabel), display.OrganizationId == organization.Id ? display.Cost : display.Partner!.Cost, display.ConfirmedOn));
        if (booking is not null)
            payments.Add((OptionLabel(booking.OptionId), booking.Cost, booking.ConfirmedOn));
        var money = new HBoxContainer();
        money.AddThemeConstantOverride("separation", 14);
        ticket.AddChild(money);
        var paidText = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        money.AddChild(paidText);
        var refund = withdrawn?.Cancellation;
        OverviewLabel(paidText, refund is { Refund: > 0 } ? Ui("matchday-net-paid")
            : payments.Count == 0 ? Ui("matchday-unpaid") : Ui("matchday-paid"), 19, Ink);
        OverviewLabel(paidText, Ui("matchday-bal", Money(organization.Cash)), 19, MutedInk);
        var netPaid = payments.Sum(item => item.Cost) - (refund?.Refund ?? 0m);
        var total = EditorialLabel(money, Money(netPaid), 50, payments.Count == 0 ? MutedInk : Ink);
        total.Name = "matchday-net-paid";
        total.AutowrapMode = TextServer.AutowrapMode.Off;
        foreach (var (label, cost, on) in payments)
        {
            var line = new HBoxContainer();
            line.AddThemeConstantOverride("separation", 12);
            ticket.AddChild(line);
            OverviewLabel(line, label, 19, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            AddStamp(line, Ui("matchday-stamp", Money(cost), MatchDate(on)));
        }
        if (refund is not null)
            FieldLine(ticket, BiographyText("Travel refund", "Возврат за выезд"), $"{Money(refund.Refund)} · {MatchDate(refund.CancelledOn)}");
        Rule(ticket, RuleInk, 1);

        // Commitments of the day, numbered as on a ticket.
        if (displayFixture)
        {
            (string, Action) displayAction = default;
            if (!played && display is null) displayAction = (Ui("matchday-compare"), () => OpenRoomFor(fixture.Id));
            TicketItem(ticket, Ui("matchday-display"), DisplayStatus(organization, fixture, display), displayAction);
            if (!played && display is null)
                RoomLink(ticket, Ui("matchday-open-stand-workshop"), () => OpenStandWorkshopForFixture(fixture.Id))
                    .Name = "matchday-open-stand-workshop";
        }
        var bookingLabel = venue == MatchdayVenue.Home ? fixture.Kind == FootballFixtureKind.NationalFriendly ? Ui("matchday-allocation") : Ui("matchday-home-banner") : Ui("matchday-travel");
        var quote = booking is null && !played ? _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id) : Array.Empty<MatchdayPlanPreview>();
        var closedAway = venue == MatchdayVenue.Away && quote.Count > 0
            && fixture.Date.AddDays(-quote.Min(item => item.BookingDays)) < _world.CurrentDate;
        string bookingStatus;
        if (withdrawn?.Cancellation is { } cancellation)
            bookingStatus = CancelledTravelText(cancellation);
        else if (booking?.Outcome is { } went)
            bookingStatus = Ui("matchday-booking-actual", OptionLabel(booking.OptionId), went.Attendance, went.EligibleRoster);
        else if (booking is not null)
            bookingStatus = Ui("matchday-booking-confirmed", OptionLabel(booking.OptionId), MatchDate(booking.ConfirmedOn));
        else if (played)
            bookingStatus = Ui("matchday-not-booked");
        else if (closedAway)
            bookingStatus = Ui("matchday-travel-closed", MatchDate(fixture.Date.AddDays(-quote.Min(item => item.BookingDays))));
        else
            bookingStatus = quote.Count == 1 && venue == MatchdayVenue.Home && quote[0].UnavailableReason is null
                ? Ui("matchday-booking-inline-terms", MatchDate(fixture.Date.AddDays(-quote[0].BookingDays)), Money(quote[0].BalanceAfter))
                : quote.Count == 0 ? Ui("matchday-not-served")
                : Ui("matchday-quote", string.Join(", ", quote.Select(item => $"{OptionLabel(item.Option.Id)} {Money(item.Option.Cost)}")));
        (string, Action) bookingAction = quote.Count > 0 && venue == MatchdayVenue.Away && !closedAway
            ? (Ui("matchday-compare"), () => OpenRoomFor(fixture.Id)) : default;
        TicketItem(ticket, bookingLabel, bookingStatus, bookingAction);
        if (booking is { Venue: MatchdayVenue.Away, Cancellation: null } && !played)
        {
            var cancellationQuote = _simulator.PreviewAwayTravelCancellation(organization.Id, fixture.Id);
            var cancel = RoomLink(ticket, BiographyText("Cancel away travel", "Отменить выезд"),
                () => ConfirmAwayTravelCancellation(organization.Id, fixture.Id));
            cancel.Name = "matchday-cancel-travel";
            SetAvailability(cancel, AwayTravelCancellationReason(cancellationQuote));
            if (!cancellationQuote.CanCancel)
                OverviewLabel(ticket, AwayTravelCancellationReason(cancellationQuote), 18, Burgundy);
        }
        if (withdrawn?.Cancellation is { } receipt)
            RoomLink(ticket, BiographyText("Open cancellation record", "Открыть запись об отмене"),
                () => OpenArchiveRecord(receipt.HistoryId)).Name = "matchday-cancellation-record";
        if (venue == MatchdayVenue.Home && quote.Count > 0)
        {
            var actions = new HFlowContainer();
            ticket.AddChild(actions);
            foreach (var preview in quote)
            {
                var button = AddMatchdayBookingButton(actions, fixture, preview, "matchday-book-on-ticket");
                if (!button.Disabled) PrimaryStyle(button);
            }
            foreach (var preview in quote.Where(item => item.UnavailableReason is not null))
                OverviewLabel(ticket, MatchdayBookingReason(preview.UnavailableReason, fixture, preview), 19, Burgundy);
        }
        if (!played && displayFixture && PilotPyramid.IsEnrolled(_world) && _simulator.PendingCandidates(organization.Id).Count > 0)
            OverviewLabel(ticket, Ui("matchday-trial-spot"), 19, MutedInk);

        var chant = _simulator.ChantsOf(organization.Id).FirstOrDefault(item => item.FixtureId == fixture.Id);
        if (chant?.Outcome is { } performance)
            FieldLine(ticket, ChantUi("heading"), DescribeChant(chant, performance));

        if (display?.Outcome?.RelationshipHistoryId is { } relation)
            OverviewLabel(ticket, HistoryText(relation), 21, Ink);

        var partner = exchange is not null ? ExchangeCounterpart(organization.Id, exchange)
            : display?.Partner is { } joint ? display.OrganizationId == organization.Id ? joint.OrganizationId : display.OrganizationId : null;
        if (partner is { } counterpart)
            RoomLink(ticket, Ui("matchday-partner-link", OrganizationName(counterpart)), () => OpenRelationshipsFor(counterpart))
                .Name = "matchday-open-partner";

        var legacy = RoomLink(ticket, Ui("matchday-bookings-link"), FocusLegacyMatchday);
        legacy.TooltipText = Ui("matchday-bookings-tip");
    }

    private string DisplayStatus(Organization organization, Fixture fixture, Choreography display)
    {
        if (display is null)
            return fixture.Result is not null ? Ui("matchday-no-preparation") : Ui("matchday-pending");
        var joint = display.Partner is { } partner
            ? $" Jointly with {OrganizationName(display.OrganizationId == organization.Id ? partner.OrganizationId : display.OrganizationId)}."
            : string.Empty;
        if (display.Outcome is { } outcome)
            return Ui("matchday-display-status", LayoutName(display.LayoutId, display.LayoutLabel), ResultLabel(outcome.Result), outcome.Participants, display.MinimumParticipants)
                + (outcome.Quality is { } quality ? Ui("matchday-display-result-quality", quality) : string.Empty) + joint;
        return Ui("matchday-display-on", LayoutName(display.LayoutId, display.LayoutLabel), MatchDate(display.ConfirmedOn), display.MinimumParticipants, joint);
    }

    private void TicketItem(VBoxContainer ticket, string title, string status, (string Text, Action Go) action)
    {
        BoldLabel(ticket, title, 23, Ink);
        OverviewLabel(ticket, status, 21, Ink);
        if (action.Text is not null) RoomLink(ticket, action.Text, action.Go);
        Rule(ticket, RuleInk, 1);
    }

    private string ParticipantLine(Choreography display, ChoreographyOutcome outcome)
    {
        if (outcome.Participants == 0) return Ui("matchday-no-participants");
        var line = outcome.OrganizerParticipants.Count > 0 ? Ui("matchday-participants", Names(outcome.OrganizerParticipants)) : string.Empty;
        if (outcome.PartnerParticipants.Count > 0 && display.Partner is { } partner)
            line += $" From {OrganizationName(partner.OrganizationId)}: {Names(outcome.PartnerParticipants)}.";
        var empty = display.MinimumParticipants - outcome.Participants;
        if (empty > 0) line += $" {empty} {(empty == 1 ? "place" : "places")} stayed empty.";
        return line.Trim();
    }

    private string Names(IEnumerable<CharacterId> ids)
    {
        var names = ids.Select(CharacterName).ToList();
        return names.Count == 0 ? Ui("matchday-nobody") : string.Join(", ", names);
    }

    /// <summary>Opens the Matchday plan on a fixture; with <paramref name="legacy"/> it moves on to the booking controls below.</summary>
    private void OpenMatchday(FixtureId? fixtureId, bool legacy = false)
    {
        _planFixtureId = fixtureId;
        ShowMatchdayError(string.Empty);
        ShowChoreographyError(string.Empty);
        RefreshMatchdays();
        RefreshMatchdayGround();
        ShowWorkspace(Workspace.Matchday);
        if (legacy) FocusLegacyMatchday();
        else LeaveLegacyMatchday();
    }

    private void OpenRoomFor(FixtureId fixtureId)
    {
        _roomFixtureId = fixtureId;
        _roomChoice = null;
        BuildGroupRoom();
        ShowWorkspace(Workspace.Overview);
        FocusFirstIn(_overview);
    }

    private async void FocusLegacyMatchday()
    {
        _legacyMatchday.Visible = true;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInsideTree() || !_legacyMatchday.IsVisibleInTree()) return;
        _campaignScroll.ScrollVertical += (int)Math.Ceiling(_legacyMatchday.GlobalPosition.Y - _campaignScroll.GlobalPosition.Y);
        if (_matchdayPicker.Visible) _matchdayPicker.GrabFocus();
    }

    private void LeaveLegacyMatchday()
    {
        _legacyMatchday.Visible = false;
        _campaignScroll.ScrollVertical = 0;
        Callable.From(() =>
        {
            if (!_matchdayGround.IsVisibleInTree() || _legacyMatchday.Visible) return;
            _campaignScroll.ScrollVertical = 0;
            if (FirstPressed(_matchdayGround) is { } target) target.GrabFocus();
        }).CallDeferred();
    }

    private static void FocusPressedIn(Control root) => Callable.From(() =>
    {
        if (IsInstanceValid(root) && root.IsVisibleInTree() && FirstPressed(root) is { } target && target.IsVisibleInTree())
            target.GrabFocus();
    }).CallDeferred();

    private static Control FirstPressed(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is BaseButton { ToggleMode: true, ButtonPressed: true } button) return button;
            if (FirstPressed(child) is { } found) return found;
        }
        return null;
    }

    private static StyleBoxFlat TicketStyle()
    {
        var style = PaperStyle(Sheet, Ink, 30, 24);
        style.SetBorderWidthAll(1);
        style.BorderWidthLeft = 4;
        return style;
    }
}
