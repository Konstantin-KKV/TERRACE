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

    private void RefreshMatchdayGround()
    {
        if (_matchdayGround is null) return;
        ClearChildren(_matchdayGround);
        var organization = GetSelectedOrganization();
        var fixtures = _world.Fixtures.Where(item => _simulator.MatchdayVenueFor(organization.Id, item.Id) is not null)
            .OrderBy(item => item.Date).ThenBy(item => item.Id.Value).ToList();
        var fixture = PlanFixture(organization, fixtures);
        if (fixture is null)
        {
            OverviewLabel(_matchdayGround, "The club has no fixtures in the calendar.", 22, MutedInk);
            return;
        }

        var spread = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 0);
        _matchdayGround.AddChild(spread);
        var ground = Panel(spread, PlanSpreadStyle(), 1.25f);
        var ticket = Panel(spread, TicketStyle(), 1f);

        BuildFixtureRail(ground, organization, fixture.Id, ChoosePlanFixture, fixtures);
        BuildGroundPlan(ground, organization, fixture);
        BuildTicket(ticket, organization, fixture);
    }

    private void ChoosePlanFixture(FixtureId id)
    {
        _planFixtureId = id;
        var organization = GetSelectedOrganization();
        if (_simulator.UpcomingMatchdays(organization.Id).Any(item => item.Id == id))
        {
            // The booking controls below follow the plan to the same fixture.
            _selectedMatchdayFixtureId = id;
            ShowMatchdayError(string.Empty);
            ShowChoreographyError(string.Empty);
            RefreshMatchdays();
        }
        RefreshMatchdayGround();
        FocusPressedIn(_matchdayGround);
    }

    private void BuildGroundPlan(VBoxContainer ground, Organization organization, Fixture fixture)
    {
        var caption = SpreadLabel(ground, string.Empty, 25, TerracePlanView.Stock, serif: true);
        var plan = new TerracePlanView { SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 280) };
        ground.AddChild(plan);
        var people = SpreadLabel(ground, string.Empty, 19, TerracePlanView.Stock);
        SpreadLabel(ground, $"{GroundName(fixture)}: the group's places in order. Not a seat allocation.", 18, TerracePlanView.Pencil);
        AddPlanLegend(ground);

        var played = fixture.Result is not null;
        var venue = _simulator.MatchdayVenueFor(organization.Id, fixture.Id);
        var displayFixture = venue == MatchdayVenue.Home && fixture.Kind != FootballFixtureKind.NationalFriendly;

        if (displayFixture && _simulator.ChoreographyFor(organization.Id, fixture.Id) is { } display)
        {
            if (display.Outcome is { } outcome)
            {
                plan.Show(new TerracePlanView.Sketch(display.Pattern, display.MinimumParticipants, outcome.Participants,
                    TerracePlanView.Mark.Actual, outcome.Result == ChoreographyResult.Complete));
                caption.Text = $"{display.LayoutLabel} as shown on {OverviewDate(fixture.Date)}: {outcome.Participants} of {display.MinimumParticipants} needed.";
                people.Text = ParticipantLine(display, outcome);
            }
            else
            {
                var projected = ProjectedHolders(organization, fixture, display);
                plan.Show(new TerracePlanView.Sketch(display.Pattern, display.MinimumParticipants, projected ?? 0,
                    TerracePlanView.Mark.Committed, projected >= display.MinimumParticipants));
                caption.Text = $"{display.LayoutLabel}, paid. {display.MinimumParticipants} places needed.";
                people.Text = projected is { } holders
                    ? $"Projection from today's members: {holders} of {display.MinimumParticipants} places held. Who takes part is settled on matchday."
                    : "No projection is available for these terms today. Who takes part is settled on matchday.";
            }
            return;
        }

        if (_simulator.MatchdayPlanFor(organization.Id, fixture.Id) is { } booking && !displayFixture)
        {
            if (booking.Outcome is { } went)
            {
                plan.Show(new TerracePlanView.Sketch(Array.Empty<string>(), booking.Capacity ?? went.EligibleRoster, went.Attendance,
                    TerracePlanView.Mark.Actual, true));
                caption.Text = $"{OptionLabel(booking.OptionId)}: {went.Attendance} of {went.EligibleRoster} members went.";
                people.Text = $"Went: {Names(went.Attendees)}."
                    + (went.LeftBehind.Count > 0 ? $" Did not go: {Names(went.LeftBehind)}." : string.Empty);
            }
            else
            {
                var preview = _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id).FirstOrDefault(item => item.Option.Id == booking.OptionId);
                var seats = booking.Capacity ?? preview?.EligibleRoster ?? 0;
                plan.Show(new TerracePlanView.Sketch(Array.Empty<string>(), seats, preview?.ProjectedAttendance ?? 0,
                    TerracePlanView.Mark.Committed, true));
                caption.Text = $"{OptionLabel(booking.OptionId)}, paid. " + (booking.Capacity is { } capacity ? $"{capacity} seats." : "No seat limit.");
                people.Text = preview is null ? "Who goes is settled on matchday."
                    : $"Projection from today's members: {preview.ProjectedAttendance} of {preview.EligibleRoster} go. Who goes is settled on matchday.";
            }
            return;
        }

        if (played)
        {
            plan.Visible = false;
            caption.Text = displayFixture ? "No display was prepared for this match." : "Nothing was booked for this match.";
            people.Text = "The group had nothing committed, so no attendance was recorded for it.";
            return;
        }

        // Open: nothing committed yet. Only today's projected head count is drawn; the choice is made in the Group Room.
        var available = displayFixture
            ? _simulator.PreviewChoreographyOptions(organization.Id, fixture.Id).FirstOrDefault(item => item.PartnerId is null)?.OrganizerParticipants
            : _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id).FirstOrDefault()?.EligibleRoster;
        plan.Show(new TerracePlanView.Sketch(Array.Empty<string>(), 0, available ?? 0, TerracePlanView.Mark.Projected, true));
        caption.Text = displayFixture ? $"Nothing is committed for the display on {OverviewDate(fixture.Date)}." : $"No travel is booked for {OverviewDate(fixture.Date)}.";
        people.Text = available is { } count ? $"{count} {(count == 1 ? "member" : "members")} projected to be available today." : string.Empty;
    }

    private void BuildTicket(VBoxContainer ticket, Organization organization, Fixture fixture)
    {
        var venue = _simulator.MatchdayVenueFor(organization.Id, fixture.Id);
        var played = fixture.Result is not null;
        var displayFixture = venue == MatchdayVenue.Home && fixture.Kind != FootballFixtureKind.NationalFriendly;
        var (groundName, city) = _world.VenueOf(fixture);

        OverviewLabel(ticket, "Matchday plan", 18, MutedInk);
        EditorialLabel(ticket, FixtureLabel(fixture), 30, Ink);
        var date = new HBoxContainer();
        date.AddThemeConstantOverride("separation", 14);
        ticket.AddChild(date);
        var day = EditorialLabel(date, OverviewDate(fixture.Date), 52, Ink);
        day.AutowrapMode = TextServer.AutowrapMode.Off;
        var where = OverviewLabel(date, $"{fixture.Date.Year}, {(venue == MatchdayVenue.Home ? "home" : "away")}. {groundName}, {city}.", 19, Ink);
        where.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        where.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        if (fixture.Result is { } result)
            BoldLabel(ticket, $"Result: {_world.Clubs[fixture.HomeClubId].Name} {result.HomeGoals}–{result.AwayGoals} {_world.Clubs[fixture.AwayClubId].Name}", 20, Ink);
        Rule(ticket, Ink, 2);

        var members = organization.Members.Where(entry => WorldState.IsCurrentMember(entry.Value)).Select(entry => entry.Key)
            .OrderBy(CharacterName, StringComparer.Ordinal).ToList();
        FieldLine(ticket, "Members", members.Count == 0 ? "No current members." : string.Join(", ", members.Select(CharacterName)));
        if (_world.StadiumIdentificationOn(fixture) is not null)
        {
            var without = members.Where(id => _world.RequiresIdentification(fixture, id)).ToList();
            FieldLine(ticket, "Access", "Fan ID is required at this ground. "
                + (without.Count == 0 ? "Every member holds one." : $"Without one: {Names(without)}."));
        }
        Rule(ticket, RuleInk, 1);

        // Money: what was paid for this day, each payment stamped with the date it was actually made.
        var display = displayFixture ? _simulator.ChoreographyFor(organization.Id, fixture.Id) : null;
        var booking = _simulator.MatchdayPlanFor(organization.Id, fixture.Id);
        var payments = new List<(string Label, decimal Cost, DateOnly On)>();
        if (display is not null)
            payments.Add((display.LayoutLabel, display.OrganizationId == organization.Id ? display.Cost : display.Partner!.Cost, display.ConfirmedOn));
        if (booking is not null)
            payments.Add((OptionLabel(booking.OptionId), booking.Cost, booking.ConfirmedOn));
        var money = new HBoxContainer();
        money.AddThemeConstantOverride("separation", 14);
        ticket.AddChild(money);
        var paidText = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        money.AddChild(paidText);
        OverviewLabel(paidText, payments.Count == 0 ? "Nothing paid for this day" : "Paid for this day, binding", 19, Ink);
        OverviewLabel(paidText, $"The group holds {Money(organization.Cash)} now.", 19, MutedInk);
        var total = EditorialLabel(money, Money(payments.Sum(item => item.Cost)), 50, payments.Count == 0 ? MutedInk : Ink);
        total.AutowrapMode = TextServer.AutowrapMode.Off;
        foreach (var (label, cost, on) in payments)
        {
            var line = new HBoxContainer();
            line.AddThemeConstantOverride("separation", 12);
            ticket.AddChild(line);
            OverviewLabel(line, label, 19, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            AddStamp(line, $"Paid {Money(cost)}, {LongDate(on)}");
        }
        Rule(ticket, RuleInk, 1);

        // Commitments of the day, numbered as on a ticket.
        var number = 1;
        if (displayFixture)
        {
            (string, Action) displayAction = default;
            if (!played && display is null) displayAction = ("Compare options in the Group Room", () => OpenRoomFor(fixture.Id));
            TicketItem(ticket, number++, "Display", DisplayStatus(organization, fixture, display), displayAction);
        }
        var bookingLabel = venue == MatchdayVenue.Home ? fixture.Kind == FootballFixtureKind.NationalFriendly ? "Allocation" : "Banner and stand materials" : "Travel";
        var quote = booking is null && !played ? _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id) : Array.Empty<MatchdayPlanPreview>();
        string bookingStatus;
        if (booking?.Outcome is { } went)
            bookingStatus = $"{OptionLabel(booking.OptionId)}: {went.Attendance} of {went.EligibleRoster} members attended.";
        else if (booking is not null)
            bookingStatus = $"{OptionLabel(booking.OptionId)}, confirmed {LongDate(booking.ConfirmedOn)}. Settled on matchday.";
        else if (played)
            bookingStatus = "Nothing was booked.";
        else
            bookingStatus = quote.Count == 0 ? "No option serves this match."
                : $"Not booked. Quoted today: {string.Join(", ", quote.Select(item => $"{item.Option.Label} {Money(item.Option.Cost)}"))}.";
        (string, Action) bookingAction = default;
        if (booking is null && !played && quote.Count > 0)
        {
            if (venue == MatchdayVenue.Away) bookingAction = ("Compare options in the Group Room", () => OpenRoomFor(fixture.Id));
            else bookingAction = ("Book it below", FocusLegacyMatchday);
        }
        TicketItem(ticket, number, bookingLabel, bookingStatus, bookingAction);

        // Outcome, in the record's own words.
        Rule(ticket, Ink, 2);
        EditorialLabel(ticket, "Outcome", 24, Ink);
        if (!played)
            OverviewLabel(ticket, $"Recorded when the match is played on {LongDate(fixture.Date)}.", 19, MutedInk);
        else
        {
            var records = new List<string>();
            if (display?.Outcome is { } shown)
            {
                records.Add(HistoryText(shown.HistoryId));
                if (shown.RelationshipHistoryId is { } relation) records.Add(HistoryText(relation));
            }
            if (booking?.Outcome is { } settled) records.Add(HistoryText(settled.HistoryId));
            if (records.Count == 0) records.Add("The group had nothing committed for this match.");
            foreach (var record in records) OverviewLabel(ticket, record, 19, Ink);
        }

        var legacy = RoomLink(ticket, "Bookings, partners and designs for any fixture", FocusLegacyMatchday);
        legacy.TooltipText = "Cross-border and national options, joint proposals, saved stand designs, and the full matchday record.";
    }

    private string DisplayStatus(Organization organization, Fixture fixture, Choreography display)
    {
        if (display is null)
            return fixture.Result is not null ? "No display was prepared." : "Not decided.";
        var joint = display.Partner is { } partner
            ? $" Jointly with {OrganizationName(display.OrganizationId == organization.Id ? partner.OrganizationId : display.OrganizationId)}."
            : string.Empty;
        if (display.Outcome is { } outcome)
            return $"{display.LayoutLabel}: {ResultLabel(outcome.Result)}. {outcome.Participants} of {display.MinimumParticipants} needed took part."
                + (outcome.Quality is { } quality ? $" Scored {quality} of 100." : string.Empty) + joint;
        return $"{display.LayoutLabel}, confirmed {LongDate(display.ConfirmedOn)}. Needs {display.MinimumParticipants}.{joint}";
    }

    private void TicketItem(VBoxContainer ticket, int number, string title, string status, (string Text, Action Go) action)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        ticket.AddChild(row);
        var no = EditorialLabel(row, number.ToString(), 30, Ink);
        no.AutowrapMode = TextServer.AutowrapMode.Off;
        no.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 4);
        row.AddChild(body);
        BoldLabel(body, title, 20, Ink);
        OverviewLabel(body, status, 19, Ink);
        if (action.Text is not null) RoomLink(body, action.Text, action.Go);
        Rule(ticket, RuleInk, 1);
    }

    private string ParticipantLine(Choreography display, ChoreographyOutcome outcome)
    {
        if (outcome.Participants == 0) return "Nobody took part.";
        var line = outcome.OrganizerParticipants.Count > 0 ? $"Took part: {Names(outcome.OrganizerParticipants)}." : string.Empty;
        if (outcome.PartnerParticipants.Count > 0 && display.Partner is { } partner)
            line += $" From {OrganizationName(partner.OrganizationId)}: {Names(outcome.PartnerParticipants)}.";
        var empty = display.MinimumParticipants - outcome.Participants;
        if (empty > 0) line += $" {empty} {(empty == 1 ? "place" : "places")} stayed empty.";
        return line.Trim();
    }

    private string Names(IEnumerable<CharacterId> ids)
    {
        var names = ids.Select(CharacterName).ToList();
        return names.Count == 0 ? "nobody" : string.Join(", ", names);
    }

    /// <summary>Opens the Matchday plan on a fixture; with <paramref name="legacy"/> it moves on to the booking controls below.</summary>
    private void OpenMatchday(FixtureId? fixtureId, bool legacy = false)
    {
        _planFixtureId = fixtureId;
        if (fixtureId is { } id && _simulator.UpcomingMatchdays(GetSelectedOrganization().Id).Any(item => item.Id == id))
        {
            _selectedMatchdayFixtureId = id;
            RefreshMatchdays();
        }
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

    private void FocusLegacyMatchday()
    {
        _legacyMatchday.Visible = true;
        Callable.From(() =>
        {
            if (!_legacyMatchday.IsVisibleInTree()) return;
            _campaignScroll.EnsureControlVisible(_legacyMatchday);
            _matchdayList.GrabFocus();
        }).CallDeferred();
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
        if (FirstPressed(root) is { } target) target.GrabFocus();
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
