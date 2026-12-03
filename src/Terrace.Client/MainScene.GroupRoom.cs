using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>
/// The Group Room (Overview workspace): the minutes of the group beside the place the agenda item is about. The open item's
/// options are compared in aligned rows and committed here with an ordinary confirm button that names the quoted price. Every
/// number comes from the campaign or from <see cref="CampaignSimulator"/> previews; nothing is stored in the scene.
/// </summary>
public partial class MainScene
{
    private static readonly Color StampViolet = new("5a3f99");

    /// <summary>One row of the comparison. <see cref="Reason"/> is the simulation's own reason when it cannot be confirmed now.</summary>
    private sealed record RoomOption(
        string Key, string Label, string Need, decimal Price, decimal After, string FollowUp, bool AtRisk, string Reason,
        TerracePlanView.Sketch Sketch, string ConfirmText, Action Confirm);

    private readonly List<(RoomOption Option, Button Choice, PanelContainer Row)> _roomRows = new();
    private string _roomChoice;
    private bool _roomJointOptions;
    private FixtureId? _roomFixtureId;
    private DateOnly? _lastAdvanceFrom;
    private TerracePlanView _roomPlan;
    private Label _roomPlanCaption;
    private VBoxContainer _roomDecision;
    private Font _boldFont;

    private Font BoldFont => _boldFont ??= new FontVariation
    {
        BaseFont = GD.Load<Font>("res://fonts/PT_Sans-Web-Regular.ttf"),
        VariationEmbolden = 0.75f
    };

    private void BuildGroupRoom()
    {
        ClearChildren(_overview);
        _roomRows.Clear();
        _roomPlan = null;
        _roomPlanCaption = null;
        _roomDecision = null;
        var organization = GetSelectedOrganization();
        var upcoming = _simulator.UpcomingMatchdays(organization.Id);
        var item = OpenAgendaItem(organization, upcoming);
        if (item is null) _roomFixtureId = null;

        var spread = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 24);
        _overview.AddChild(spread);

        var place = Panel(spread, PlanSpreadStyle(), 1f);
        ((Control)place.GetParent()).SizeFlagsVertical = SizeFlags.ShrinkBegin;
        var minutes = Panel(spread, MinutesStyle(), 1.55f);

        var options = item is { } open ? RoomOptions(organization, open.Fixture, open.Display, upcoming) : new List<RoomOption>();
        if (options.All(option => option.Key != _roomChoice)) _roomChoice = null;

        BuildRoomPlace(place, organization, item, options, upcoming);
        BuildRoomMinutes(minutes, organization, item, options, upcoming);
        UpdateRoomSelection();
    }

    /// <summary>
    /// The earliest fixture with an open fixture decision: a home display not yet confirmed, or away travel not yet booked. The
    /// player can bring a later fixture forward from the Matchday screen.
    /// </summary>
    private (Fixture Fixture, bool Display)? OpenAgendaItem(Organization organization, IReadOnlyList<Fixture> upcoming)
    {
        var ordered = _roomFixtureId is { } wanted
            ? upcoming.Where(fixture => fixture.Id == wanted).Concat(upcoming.Where(fixture => fixture.Id != wanted))
            : upcoming;
        foreach (var fixture in ordered)
        {
            if (IsOpenDisplay(organization, fixture)) return (fixture, true);
            if (IsOpenTravel(organization, fixture)) return (fixture, false);
        }
        return null;
    }

    private bool IsOpenDisplay(Organization organization, Fixture fixture) =>
        fixture.Kind != FootballFixtureKind.NationalFriendly
        && _simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Home
        && _simulator.ChoreographyFor(organization.Id, fixture.Id) is null
        && _simulator.PreviewChoreographyOptions(organization.Id, fixture.Id).Any(preview => preview.PartnerId is null);

    private bool IsOpenTravel(Organization organization, Fixture fixture) =>
        _simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Away
        && _simulator.MatchdayPlanFor(organization.Id, fixture.Id) is null
        && _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id).Count > 0;

    private List<RoomOption> RoomOptions(Organization organization, Fixture fixture, bool display, IReadOnlyList<Fixture> upcoming)
    {
        var rows = new List<RoomOption>();
        if (display)
        {
            var nextAway = upcoming.FirstOrDefault(item => item.Date > fixture.Date
                && _simulator.MatchdayVenueFor(organization.Id, item.Id) == MatchdayVenue.Away);
            var displays = _simulator.PreviewChoreographyOptions(organization.Id, fixture.Id)
                .Where(preview => preview.PartnerId is null || _roomJointOptions)
                .OrderBy(preview => preview.PartnerId is not null).ToList();
            for (var index = 0; index < displays.Count; index++)
            {
                var preview = displays[index];
                var layout = preview.Layout;
                var outcome = preview.ProjectedResult == ChoreographyResult.Complete ? "complete display"
                    : preview.ProjectedResult == ChoreographyResult.Partial ? "incomplete display" : "not shown";
                var partnerName = preview.PartnerId is { } partner ? OrganizationName(partner) : null;
                var label = partnerName is null ? layout.Label : $"{layout.Label} with {partnerName}";
                var need = $"Needs {layout.MinimumParticipants} people. {preview.ProjectedParticipants} projected: {outcome}."
                    + (partnerName is null ? string.Empty
                        : $" {preview.OrganizerParticipants} from us and {preview.PartnerParticipants} from them. Their share is {Money(preview.PartnerCost)}.")
                    + (preview.ProjectedQuality is { } quality ? $" Projected quality {quality} of 100." : string.Empty);
                var (followUp, atRisk) = TravelConsequence(organization, nextAway, preview.BalanceAfter);
                var layoutId = layout.Id;
                var fixtureId = fixture.Id;
                var key = preview.PartnerId is { } partnerId ? $"{layoutId}/{partnerId.Value}" : layoutId;
                var confirm = partnerName is null ? $"Pay {Money(preview.OrganizerCost)} and confirm {layout.Label}"
                    : $"Propose {layout.Label} to {partnerName}";
                Action choose = preview.PartnerId is { } target
                    ? () => ProposeRoomDisplay(fixtureId, layoutId, target)
                    : () => ConfirmRoomDisplay(fixtureId, layoutId, layout.Label);
                rows.Add(new RoomOption(key, label, need, preview.OrganizerCost, preview.BalanceAfter, followUp, atRisk,
                    preview.UnavailableReason, new TerracePlanView.Sketch(layout.Pattern, layout.MinimumParticipants, preview.ProjectedParticipants,
                        TerracePlanView.Mark.Projected, preview.ProjectedResult == ChoreographyResult.Complete), confirm, choose));
            }
            return rows;
        }

        var previews = _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id);
        for (var index = 0; index < previews.Count; index++)
        {
            var preview = previews[index];
            var option = preview.Option;
            var seats = option.Capacity is { } capacity ? $"{capacity} seats" : "No seat limit";
            var need = $"{seats}. {preview.ProjectedAttendance} of {preview.EligibleRoster} available members projected to go.";
            // Cross-border bookings have their own lead time; the catalog's own wording states it.
            if (IsCrossBorder(option.Id)) need += $" {option.Summary}";
            var optionId = option.Id;
            var fixtureId = fixture.Id;
            rows.Add(new RoomOption(optionId, option.Label, need, option.Cost, preview.BalanceAfter, string.Empty, false, preview.UnavailableReason,
                new TerracePlanView.Sketch(Array.Empty<string>(), option.Capacity ?? preview.EligibleRoster, preview.ProjectedAttendance,
                    TerracePlanView.Mark.Projected, true),
                $"Pay {Money(option.Cost)} and book {option.Label}",
                () => ConfirmRoomTravel(fixtureId, optionId, option.Label)));
        }
        return rows;
    }

    /// <summary>What a display price leaves for the next away trip, from today's quote for the rail booking of that fixture.</summary>
    private (string Text, bool AtRisk) TravelConsequence(Organization organization, Fixture nextAway, decimal after)
    {
        if (nextAway is null) return (string.Empty, false);
        var date = OverviewDate(nextAway.Date);
        if (_simulator.MatchdayPlanFor(organization.Id, nextAway.Id) is { } booked)
            return ($"Travel on {date} is already paid · {Money(booked.Cost)}", false);
        var travel = _simulator.PreviewMatchdayOptions(organization.Id, nextAway.Id);
        var rail = travel.FirstOrDefault(item => item.Option.Id is MatchdayPlanCatalog.AwayRail or MatchdayPlanCatalog.InternationalRail)
            ?? travel.OrderBy(item => item.Option.Cost).FirstOrDefault();
        if (rail is null) return (string.Empty, false);
        var fare = rail.Option.Cost;
        var balance = after - fare;
        return balance >= 0
            ? ($"{rail.Option.Label} · {date} · {Money(balance)} left after fare", false)
            : ($"{rail.Option.Label} · {date} · {Money(-balance)} short", true);
    }

    private void BuildRoomPlace(VBoxContainer place, Organization organization, (Fixture Fixture, bool Display)? item,
        IReadOnlyList<RoomOption> options, IReadOnlyList<Fixture> upcoming)
    {
        var open = upcoming.Where(fixture => IsOpenDisplay(organization, fixture) || IsOpenTravel(organization, fixture)).ToList();
        if (open.Count > 1)
        {
            BuildFixtureRail(place, organization, item?.Fixture.Id, fixture =>
            {
                _roomFixtureId = fixture;
                _roomChoice = null;
                BuildGroupRoom();
                FocusPressedIn(_overview);
            }, open, compact: true);
        }

        if (item is { Display: false } travel)
        {
            var fixture = travel.Fixture;
            SpreadLabel(place, $"Away at {_world.Clubs[fixture.HomeClubId].Name}", 32, TerracePlanView.Stock, serif: true);
            SpreadLabel(place, $"{OverviewDate(fixture.Date)} · {Money(organization.Cash)} available for travel", 21, TerracePlanView.Pencil);
            foreach (var option in options)
            {
                SpreadLabel(place, $"{option.Label}, {Money(option.Price)}", 22, TerracePlanView.Stock, bold: true);
                var line = new FareLineView();
                line.Show(organization.Cash, option.Price);
                place.AddChild(line);
                // The shortfall itself is stated once, in the option row of the minutes.
                if (option.After >= 0) SpreadLabel(place, $"Covered, {Money(option.After)} would remain.", 19, TerracePlanView.Stock);
            }
            return;
        }

        var ground = item is { } shown ? GroundName(shown.Fixture) : upcoming.Select(GroundName).FirstOrDefault();
        SpreadLabel(place, ground ?? "Home ground", 32, TerracePlanView.Stock, serif: true);
        _roomPlanCaption = SpreadLabel(place, string.Empty, 22, TerracePlanView.Stock, bold: true);
        _roomPlan = new TerracePlanView { CompactPattern = true, CustomMinimumSize = new Vector2(0, 193) };
        place.AddChild(_roomPlan);
        if (item is { Display: true } display)
        {
            var people = _simulator.ProjectedMatchdayMembers(organization.Id, display.Fixture.Id);
            if (people.Count != 0)
                SpreadLabel(place, $"Our group today · {Names(people.Take(5))}"
                    + (people.Count > 5 ? $" · +{people.Count - 5}" : string.Empty), 21, TerracePlanView.Stock);
        }

        if (item is null)
        {
            // No open fixture decision: show what is already committed for the next home display, if anything.
            var next = upcoming.FirstOrDefault(fixture => _simulator.ChoreographyFor(organization.Id, fixture.Id) is not null);
            if (next is not null && _simulator.ChoreographyFor(organization.Id, next.Id) is { } committed)
            {
                var projected = ProjectedHolders(organization, next, committed);
                _roomPlan.Show(new TerracePlanView.Sketch(committed.Pattern, committed.MinimumParticipants, projected ?? 0,
                    TerracePlanView.Mark.Committed, projected >= committed.MinimumParticipants));
                _roomPlanCaption.Text = $"{committed.LayoutLabel} for {OverviewDate(next.Date)}, paid.";
            }
            else
            {
                _roomPlan.Visible = false;
                _roomPlanCaption.Text = "No display is planned for the coming fixtures.";
            }
        }
    }

    private void BuildRoomMinutes(VBoxContainer minutes, Organization organization, (Fixture Fixture, bool Display)? item,
        IReadOnlyList<RoomOption> options, IReadOnlyList<Fixture> upcoming)
    {
        // Head: the document, the meeting date, and the money the group holds as the largest figure.
        var head = new HBoxContainer();
        minutes.AddChild(head);
        var title = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        title.AddThemeConstantOverride("separation", 2);
        head.AddChild(title);
        EditorialLabel(title, organization.Name, 33, Ink);
        OverviewLabel(title, $"{_world.Clubs[organization.ClubId].Name} supporters", 20, MutedInk);
        var money = new VBoxContainer();
        money.AddThemeConstantOverride("separation", 0);
        head.AddChild(money);
        var cash = EditorialLabel(money, Money(organization.Cash), 46, Ink);
        cash.AutowrapMode = TextServer.AutowrapMode.Off;
        cash.HorizontalAlignment = HorizontalAlignment.Right;
        var unit = OverviewLabel(money, "in the group’s cash box", 19, MutedInk);
        unit.AutowrapMode = TextServer.AutowrapMode.Off;
        unit.HorizontalAlignment = HorizontalAlignment.Right;
        Rule(minutes, Ink, 2);

        if (LatestPlayedRecord(organization) is { } since) FieldLine(minutes, "Last match", since);

        // Commitments already paid for coming fixtures, each with its actual confirmation date.
        foreach (var record in CommittedRecords(organization, upcoming, item?.Fixture))
            AddStampedRecord(minutes, record.Text, record.Stamp);

        if (item is { } open)
            BuildRoomItem(minutes, organization, open.Fixture, open.Display, options);
        else
        {
            EditorialLabel(minutes, "No fixture decision is open.", 30, Ink);
            OverviewLabel(minutes, upcoming.Count == 0
                ? "There are no unplayed fixtures for the club in the calendar."
                : "Every coming fixture already has its display or travel committed. Review them in Matchday.", 20, MutedInk);
            var review = RoomLink(minutes, "Open the matchday plan", () => OpenMatchday(upcoming.FirstOrDefault()?.Id));
            review.Disabled = upcoming.Count == 0;
        }

        BuildRoomLater(minutes, organization, item?.Fixture, upcoming);
    }

    private void BuildRoomItem(VBoxContainer minutes, Organization organization, Fixture fixture, bool display, IReadOnlyList<RoomOption> options)
    {
        var titles = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titles.AddThemeConstantOverride("separation", 4);
        minutes.AddChild(titles);
        var opponent = _world.Clubs[fixture.HomeClubId == organization.ClubId ? fixture.AwayClubId : fixture.HomeClubId].Name;
        EditorialLabel(titles, display ? "What can we put on the stand?" : $"How do we get to {opponent}?", 43, Ink);
        // Displays and domestic bookings close the day before the match. Cross-border trips need more notice, stated per option.
        var deadline = options.Any(option => IsCrossBorder(option.Key))
            ? $"{LongDate(fixture.Date)} · Away at {opponent} · Check the booking deadlines below"
            : $"{OverviewDate(fixture.Date)} · {opponent} · Decide by {OverviewDate(fixture.Date.AddDays(-1))}";
        BoldLabel(titles, deadline, 20, Ink);

        var group = new ButtonGroup();
        var list = new VBoxContainer();
        list.AddThemeConstantOverride("separation", 0);
        minutes.AddChild(list);
        Rule(list, Ink, 1);
        foreach (var option in options)
            AddRoomOptionRow(list, option, group);

        if (display) AddJointTerms(minutes, organization, fixture);

        _roomDecision = new VBoxContainer();
        _roomDecision.AddThemeConstantOverride("separation", 8);
        minutes.AddChild(_roomDecision);
    }

    private void AddRoomOptionRow(VBoxContainer list, RoomOption option, ButtonGroup group)
    {
        var row = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddChild(row);
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 16);
        row.AddChild(line);

        var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        text.AddThemeConstantOverride("separation", 3);
        line.AddChild(text);

        var letter = new Button
        {
            Text = option.Label,
            ToggleMode = true,
            ButtonGroup = group,
            Alignment = HorizontalAlignment.Left,
            CustomMinimumSize = new Vector2(0, 46),
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            Disabled = option.Reason is not null,
            TooltipText = option.Reason ?? $"{Money(GetSelectedOrganization().Cash)} − {Money(option.Price)} = {Money(option.After)}"
        };
        letter.AddThemeFontOverride("font", BoldFont);
        letter.AddThemeFontSizeOverride("font_size", 24);
        letter.AddThemeStyleboxOverride("normal", PaperStyle(Sheet, Ink, 14, 6));
        letter.AddThemeStyleboxOverride("hover", PaperStyle(new Color("e2d7c6"), Ink, 14, 6));
        letter.AddThemeStyleboxOverride("pressed", PaperStyle(Ink, Ink, 14, 6));
        letter.AddThemeStyleboxOverride("hover_pressed", PaperStyle(Ink, Ink, 14, 6));
        var unavailable = PaperStyle(Sheet, RuleInk, 14, 6);
        letter.AddThemeStyleboxOverride("disabled", unavailable);
        letter.AddThemeColorOverride("font_pressed_color", Sheet);
        letter.AddThemeColorOverride("font_hover_pressed_color", Sheet);
        letter.AddThemeColorOverride("font_disabled_color", MutedInk);
        letter.Toggled += pressed =>
        {
            if (!pressed) return;
            _roomChoice = option.Key;
            UpdateRoomSelection();
        };
        text.AddChild(letter);

        OverviewLabel(text, option.Need, 21, Ink);
        var cash = GetSelectedOrganization().Cash;
        if (option.Reason is { } reason && IsShortfallOnly(reason, option.Price, cash))
            // One statement for money: the fare line on the left draws it, this says it.
            BoldLabel(text, $"Not available: {Money(option.Price - cash)} short of {Money(option.Price)}.", 21, Ink);
        else
        {
            if (option.FollowUp.Length != 0)
                BoldLabel(text, option.FollowUp, 23, option.AtRisk ? Burgundy : Ink);
            else OverviewLabel(text, $"{Money(option.After)} left after booking", 21, MutedInk);
            if (option.Reason is { } other) BoldLabel(text, other, 21, Burgundy);
        }

        var price = EditorialLabel(line, Money(option.Price), 38, option.Reason is null ? Ink : MutedInk);
        price.AutowrapMode = TextServer.AutowrapMode.Off;
        price.HorizontalAlignment = HorizontalAlignment.Right;
        price.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        price.CustomMinimumSize = new Vector2(96, 0);

        // The whole row picks the option, as the letter does.
        row.GuiInput += input =>
        {
            if (letter.Disabled || input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            letter.ButtonPressed = true;
            letter.GrabFocus();
        };
        if (option.Key == _roomChoice) letter.SetPressedNoSignal(true);
        _roomRows.Add((option, letter, row));
    }

    /// <summary>Repaints the selected row, the plan, and the decision line without rebuilding the rows, so focus stays put.</summary>
    private void UpdateRoomSelection()
    {
        var selected = _roomRows.FirstOrDefault(entry => entry.Option.Key == _roomChoice);
        foreach (var (option, _, row) in _roomRows)
            row.AddThemeStyleboxOverride("panel", RowStyle(option.Key == _roomChoice));

        if (_roomPlan is not null && _roomRows.Count > 0 && _roomRows[0].Option.Sketch.Pattern.Count > 0)
        {
            if (selected.Option is { } chosen)
            {
                _roomPlan.Show(chosen.Sketch);
                _roomPlanCaption.Text = $"{chosen.Label} · {chosen.Sketch.Filled} available / {chosen.Sketch.Places} needed";
            }
            else
            {
                var example = _roomRows.Select(entry => entry.Option)
                    .OrderByDescending(option => option.Sketch.Places - option.Sketch.Filled).First();
                _roomPlan.Show(example.Sketch);
                _roomPlanCaption.Text = $"{example.Label} would need {example.Sketch.Places} · {example.Sketch.Filled} available";
            }
        }

        if (_roomDecision is null) return;
        ClearChildren(_roomDecision);
        Rule(_roomDecision, Ink, 1);
        if (selected.Option is not { } pick) return;

        var terms = pick.Key.Contains("/", StringComparison.Ordinal)
            ? $"If the partner agrees, {Money(pick.Price)} is paid from our funds and {Money(pick.After)} remains."
            : $"The payment is binding. {Money(pick.Price)} leaves {Money(pick.After)}.";
        OverviewLabel(_roomDecision, terms, 21, Ink);
        var confirm = AddButton(_roomDecision, pick.ConfirmText, pick.Confirm);
        confirm.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        PrimaryStyle(confirm);
    }

    private void AddJointTerms(VBoxContainer minutes, Organization organization, Fixture fixture)
    {
        var joint = _simulator.PreviewChoreographyOptions(organization.Id, fixture.Id).Where(preview => preview.PartnerId is not null).ToList();
        if (joint.Count == 0) return;
        RoomLink(minutes, _roomJointOptions ? "Hide joint options" : "Compare joint displays", () =>
        {
            _roomJointOptions = !_roomJointOptions;
            _roomChoice = null;
            BuildGroupRoom();
            FocusFirstIn(_overview);
        });
    }

    /// <summary>Further items, by date: other decisions waiting, the separate banner commitment, and the following fixture.</summary>
    private void BuildRoomLater(VBoxContainer minutes, Organization organization, Fixture itemFixture, IReadOnlyList<Fixture> upcoming)
    {
        var lines = new List<(string Date, string Text, string Action, Action Go)>();
        var pending = _simulator.PendingPlayerEvents();
        if (pending.Count > 0)
            lines.Add((OverviewDate(pending[0].TriggeredOn), pending.Count == 1 ? EventTitle(pending[0]) : $"{EventTitle(pending[0])} and {pending.Count - 1} more",
                "Open in Group", () => ShowWorkspace(Workspace.Group)));

        var homeBanner = upcoming.FirstOrDefault(fixture => fixture.Kind != FootballFixtureKind.NationalFriendly
            && _simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Home
            && _simulator.MatchdayPlanFor(organization.Id, fixture.Id) is null);
        if (homeBanner is not null && _simulator.PreviewMatchdayOptions(organization.Id, homeBanner.Id).FirstOrDefault() is { } banner)
            lines.Add((OverviewDate(homeBanner.Date), $"{banner.Option.Label}, quoted {Money(banner.Option.Cost)}. A separate commitment from the display.",
                "Matchday", () => OpenMatchday(homeBanner.Id, legacy: true)));

        var following = upcoming.FirstOrDefault(fixture => itemFixture is null || fixture.Date > itemFixture.Date);
        if (following is not null)
            lines.Add((OverviewDate(following.Date), $"{FixtureLabel(following)}, {(_simulator.MatchdayVenueFor(organization.Id, following.Id) == MatchdayVenue.Home ? "home" : "away")}.",
                "Plan", () => OpenMatchday(following.Id)));
        if (lines.Count == 0) return;

        Rule(minutes, Ink, 1);
        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 6);
        minutes.AddChild(grid);
        foreach (var (date, text, action, go) in lines)
        {
            var when = BoldLabel(grid, date, 19, Ink);
            when.AutowrapMode = TextServer.AutowrapMode.Off;
            when.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            OverviewLabel(grid, text, 19, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var link = RoomLink(grid, action, go);
            link.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        }
    }

    /// <summary>Paid commitments for fixtures up to the open item (or all coming ones when nothing is open), newest fixture last.</summary>
    private IEnumerable<(string Text, string Stamp)> CommittedRecords(Organization organization, IReadOnlyList<Fixture> upcoming, Fixture until)
    {
        foreach (var fixture in upcoming.Where(fixture => until is null || fixture.Date <= until.Date).Take(3))
        {
            if (_simulator.ChoreographyFor(organization.Id, fixture.Id) is { } display)
            {
                var paid = display.OrganizationId == organization.Id ? display.Cost : display.Partner!.Cost;
                var projected = ProjectedHolders(organization, fixture, display);
                var with = display.Partner is { } partner
                    ? $" Jointly with {OrganizationName(display.OrganizationId == organization.Id ? partner.OrganizationId : display.OrganizationId)}."
                    : string.Empty;
                yield return ($"{OverviewDate(fixture.Date)}, {FixtureLabel(fixture)}: {display.LayoutLabel}.{with} Needs {display.MinimumParticipants}; "
                    + (projected is { } count ? $"{count} projected from today's members." : "no projection for this design today.")
                    + " Binding.", $"Paid {Money(paid)}\n{OverviewDate(display.ConfirmedOn)}");
            }
            if (_simulator.MatchdayPlanFor(organization.Id, fixture.Id) is { } plan)
            {
                var seats = plan.Capacity is { } capacity ? $"{capacity} seats." : "No seat limit.";
                yield return ($"{OverviewDate(fixture.Date)}, {FixtureLabel(fixture)}: {OptionLabel(plan.OptionId)}. {seats} Binding.",
                    $"Paid {Money(plan.Cost)}\n{OverviewDate(plan.ConfirmedOn)}");
            }
        }
    }

    /// <summary>The projected number of the group's own holders for a confirmed display, from today's preview of the same terms.</summary>
    private int? ProjectedHolders(Organization organization, Fixture fixture, Choreography display)
    {
        // Previewed from the organizer's side, with the same partner, so a joined display is counted on the same terms.
        var partner = display.Partner?.OrganizationId;
        var preview = _simulator.PreviewChoreographyOptions(display.OrganizationId, fixture.Id)
            .FirstOrDefault(item => item.Layout.Id == display.LayoutId && item.PartnerId == partner);
        return preview?.ProjectedParticipants;
    }

    /// <summary>The most recent played fixture of the club, with what the group's commitments actually produced.</summary>
    private string LatestPlayedRecord(Organization organization)
    {
        var fixture = _world.Fixtures
            .Where(item => item.Result is not null && _simulator.MatchdayVenueFor(organization.Id, item.Id) is not null)
            .OrderByDescending(item => item.Date).FirstOrDefault();
        if (fixture is null) return null;
        var score = fixture.Result is { } result ? $" {result.HomeGoals}–{result.AwayGoals}" : string.Empty;
        var parts = new List<string>();
        if (_simulator.ChoreographyFor(organization.Id, fixture.Id) is { Outcome: { } shown } display)
            parts.Add($"{display.LayoutLabel}: {ResultLabel(shown.Result)}, {shown.Participants} of {display.MinimumParticipants} needed took part.");
        if (_simulator.MatchdayPlanFor(organization.Id, fixture.Id) is { Outcome: { } went } plan)
            parts.Add($"{OptionLabel(plan.OptionId)}: {went.Attendance} of {went.EligibleRoster} members attended.");
        if (parts.Count == 0) parts.Add("The group had nothing committed.");
        return $"{OverviewDate(fixture.Date)}, {FixtureLabel(fixture)}{score}. {string.Join(" ", parts)}";
    }

    private void ConfirmRoomDisplay(FixtureId fixtureId, string layoutId, string label) => RunRoomCommitment(
        () => _simulator.Execute(new ConfirmChoreographyCommand(GetSelectedOrganization().Id, fixtureId, layoutId)),
        $"{GetSelectedOrganization().Name} confirmed {label}. The payment was recorded in the ledger with today's date.");

    private void ProposeRoomDisplay(FixtureId fixtureId, string layoutId, OrganizationId partnerId) => RunRoomCommitment(() =>
    {
        var proposal = _simulator.ProposeJointChoreography(GetSelectedOrganization().Id, fixtureId, layoutId, partnerId);
        return HistoryText(proposal.HistoryId);
    });

    private void ConfirmRoomTravel(FixtureId fixtureId, string optionId, string label) => RunRoomCommitment(
        () => _simulator.Execute(new ConfirmMatchdayPlanCommand(GetSelectedOrganization().Id, fixtureId, optionId)),
        $"{GetSelectedOrganization().Name} booked {label}. The payment was recorded in the ledger with today's date.");

    private void RunRoomCommitment(Action command, string message) => RunRoomCommitment(() =>
    {
        command();
        return message;
    });

    private void RunRoomCommitment(Func<string> command)
    {
        try
        {
            var message = command();
            _roomChoice = null;
            _roomFixtureId = null;
            RefreshAll();
            _statusLabel.Text = message;
            FocusFirstIn(_overview);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or KeyNotFoundException or InvalidDataException)
        {
            // Commands validate before mutating; nothing was paid.
            BuildGroupRoom();
            _statusLabel.Text = $"Not confirmed: {exception.Message} No funds were spent.";
        }
    }

    /// <summary>Moves keyboard focus to the first enabled control in a rebuilt screen, after the rebuild has settled.</summary>
    private static void FocusFirstIn(Control root) => Callable.From(() =>
    {
        if (FirstFocusable(root) is { } target) target.GrabFocus();
    }).CallDeferred();

    private static Control FirstFocusable(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is BaseButton { Disabled: false, Visible: true } button && button.FocusMode != Control.FocusModeEnum.None) return button;
            if (child is Control { Visible: false }) continue;
            if (FirstFocusable(child) is { } found) return found;
        }
        return null;
    }

    // ---- shared paper and spread elements for the Group Room and the matchday plan ----

    private VBoxContainer Panel(HBoxContainer parent, StyleBox style, float ratio)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = ratio };
        panel.AddThemeStyleboxOverride("panel", style);
        parent.AddChild(panel);
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 10);
        panel.AddChild(body);
        return body;
    }

    private static StyleBoxFlat PlanSpreadStyle()
    {
        var style = PaperStyle(TerracePlanView.Spread, TerracePlanView.Spread, 26, 22);
        return style;
    }

    private static StyleBoxFlat MinutesStyle()
    {
        var style = PaperStyle(Sheet, RuleInk, 30, 24);
        style.BorderColor = Ink;
        return style;
    }

    private static StyleBoxFlat RowStyle(bool selected)
    {
        var style = PaperStyle(selected ? new Color("ece4d2") : Sheet, RuleInk, 10, 12);
        style.SetBorderWidthAll(0);
        style.BorderWidthBottom = 1;
        style.BorderWidthLeft = selected ? 5 : 0;
        style.BorderColor = selected ? Ink : RuleInk;
        return style;
    }

    private static void PrimaryStyle(Button button)
    {
        button.AddThemeStyleboxOverride("normal", PaperStyle(Ink, Ink, 18, 10));
        button.AddThemeStyleboxOverride("hover", PaperStyle(new Color("3a3a33"), Ink, 18, 10));
        button.AddThemeStyleboxOverride("pressed", PaperStyle(Burgundy, Burgundy, 18, 10));
        button.AddThemeColorOverride("font_color", Sheet);
        button.AddThemeColorOverride("font_hover_color", Sheet);
        button.AddThemeColorOverride("font_focus_color", Sheet);
        button.AddThemeColorOverride("font_pressed_color", Sheet);
        var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = Burgundy };
        focus.SetBorderWidthAll(3);
        focus.SetExpandMarginAll(4);
        button.AddThemeStyleboxOverride("focus", focus);
    }

    /// <summary>A secondary action that reads as a link on paper.</summary>
    private Button RoomLink(Container parent, string text, Action action)
    {
        var button = AddButton(parent, text + "  →", action);
        button.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        var plain = PaperStyle(Sheet, Ink, 10, 5);
        plain.SetBorderWidthAll(0);
        plain.BorderWidthBottom = 2;
        button.AddThemeStyleboxOverride("normal", plain);
        var hover = PaperStyle(new Color("e2d7c6"), Ink, 10, 5);
        hover.SetBorderWidthAll(0);
        hover.BorderWidthBottom = 2;
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", hover);
        button.AddThemeFontSizeOverride("font_size", 19);
        return button;
    }

    private void AddStampedRecord(VBoxContainer parent, string text, string stamp)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        parent.AddChild(row);
        OverviewLabel(row, text, 19, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        AddStamp(row, stamp);
        Rule(parent, RuleInk, 1);
    }

    /// <summary>Stamp violet means one thing: a binding payment, with the date it was actually made.</summary>
    private static void AddStamp(Container parent, string text)
    {
        var stamp = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var style = new StyleBoxFlat { DrawCenter = false, BorderColor = StampViolet };
        style.SetBorderWidthAll(3);
        style.ContentMarginLeft = style.ContentMarginRight = 10;
        style.ContentMarginTop = style.ContentMarginBottom = 4;
        stamp.AddThemeStyleboxOverride("panel", style);
        parent.AddChild(stamp);
        var label = OverviewLabel(stamp, text.ToUpperInvariant(), 19, StampViolet);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        label.HorizontalAlignment = HorizontalAlignment.Center;
    }

    private void FieldLine(VBoxContainer parent, string field, string value)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        parent.AddChild(row);
        var name = OverviewLabel(row, field, 19, MutedInk);
        name.AutowrapMode = TextServer.AutowrapMode.Off;
        name.CustomMinimumSize = new Vector2(118, 0);
        OverviewLabel(row, value, 19, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    private static void Rule(Container parent, Color colour, int width)
    {
        var rule = new ColorRect { Color = colour, CustomMinimumSize = new Vector2(0, width), MouseFilter = Control.MouseFilterEnum.Ignore };
        parent.AddChild(rule);
    }

    private Label BoldLabel(Container parent, string text, int size, Color colour)
    {
        var label = OverviewLabel(parent, text, size, colour);
        label.AddThemeFontOverride("font", BoldFont);
        return label;
    }

    private Label SpreadLabel(Container parent, string text, int size, Color colour, bool serif = false, bool bold = false)
    {
        var label = serif ? EditorialLabel(parent, text, size, colour) : bold ? BoldLabel(parent, text, size, colour) : OverviewLabel(parent, text, size, colour);
        return label;
    }

    /// <summary>Fixtures as posts on a rail, in date order; the one shown is pressed.</summary>
    private void BuildFixtureRail(VBoxContainer parent, Organization organization, FixtureId? current, Action<FixtureId> choose,
        IReadOnlyList<Fixture> fixtures, bool compact = false)
    {
        if (fixtures.Count == 0) return;
        // A short window over the whole calendar, centred on the fixture shown: one row of large posts at any width. Picking an
        // edge post recentres the window, so every fixture through the end of the season stays reachable.
        const int window = 3;
        var at = Math.Max(0, fixtures.ToList().FindIndex(item => item.Id == current));
        var first = Math.Clamp(at - window / 2, 0, Math.Max(0, fixtures.Count - window));
        var shown = fixtures.Skip(first).Take(window).ToList();
        var rail = new HBoxContainer();
        rail.AddThemeConstantOverride("separation", 8);
        parent.AddChild(rail);
        if (first > 0)
            RailCount(rail, $"{first} earlier");
        foreach (var fixture in shown)
        {
            var venue = _simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Home ? "home" : "away";
            var opponent = _world.Clubs[fixture.HomeClubId == organization.ClubId ? fixture.AwayClubId : fixture.HomeClubId].Name;
            var score = fixture.Result is { } result ? $", {result.HomeGoals}–{result.AwayGoals}" : string.Empty;
            var id = fixture.Id;
            var post = new Button
            {
                Text = compact ? $"{OverviewDate(fixture.Date)} · {CultureInfo.InvariantCulture.TextInfo.ToTitleCase(venue)}"
                    : $"{OverviewDate(fixture.Date)}  {opponent}",
                ToggleMode = true,
                ClipText = true,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0, 54),
                TooltipText = $"{FixtureLabel(fixture)}, {venue}, {LongDate(fixture.Date)}{score}"
            };
            post.SetPressedNoSignal(fixture.Id == current);
            post.AddThemeFontSizeOverride("font_size", 21);
            var idle = PaperStyle(TerracePlanView.Spread, TerracePlanView.Dim, 10, 5);
            idle.SetBorderWidthAll(0);
            idle.BorderWidthTop = 3;
            var here = PaperStyle(TerracePlanView.Spread, TerracePlanView.Club, 10, 5);
            here.SetBorderWidthAll(0);
            here.BorderWidthTop = 6;
            post.AddThemeStyleboxOverride("normal", idle);
            post.AddThemeStyleboxOverride("hover", here);
            post.AddThemeStyleboxOverride("pressed", here);
            post.AddThemeStyleboxOverride("hover_pressed", here);
            var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = TerracePlanView.Stock };
            focus.SetBorderWidthAll(2);
            post.AddThemeStyleboxOverride("focus", focus);
            foreach (var colour in new[] { "font_color", "font_hover_color", "font_focus_color" })
                post.AddThemeColorOverride(colour, TerracePlanView.Pencil);
            post.AddThemeColorOverride("font_pressed_color", TerracePlanView.Stock);
            post.AddThemeColorOverride("font_hover_pressed_color", TerracePlanView.Stock);
            post.Pressed += () => choose(id);
            rail.AddChild(post);
        }
        var later = fixtures.Count - first - shown.Count;
        if (later > 0)
            RailCount(rail, $"{later} later");
    }

    private static void RailCount(Container rail, string text)
    {
        var label = OverviewLabel(rail, text, 18, TerracePlanView.Pencil);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        label.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    private static bool IsCrossBorder(string optionId) =>
        optionId is MatchdayPlanCatalog.InternationalRail or MatchdayPlanCatalog.InternationalCoach;

    /// <summary>
    /// True when money is the only obstacle: the simulation checks affordability last, so its "cannot afford" reason means every
    /// other condition passed. Any other reason is shown in the simulation's own words.
    /// </summary>
    private static bool IsShortfallOnly(string reason, decimal price, decimal cash) =>
        price > cash && reason.Contains("cannot afford", StringComparison.Ordinal);

    private string GroundName(Fixture fixture) => _world.VenueOf(fixture).Ground;

    private static string Money(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string LongDate(DateOnly date) => date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);
}
