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
        BuildHeadquartersDesk(place, organization);
        BuildPremisesDecision(place, organization);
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
        && _simulator.CancelledMatchdayPlanFor(organization.Id, fixture.Id) is null
        && _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id)
            .Any(option => fixture.Date.DayNumber - _world.CurrentDate.DayNumber >= option.BookingDays);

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
                var outcome = RoomText(preview.ProjectedResult == ChoreographyResult.Complete ? "outcome.complete"
                    : preview.ProjectedResult == ChoreographyResult.Partial ? "outcome.partial" : "outcome.none");
                var displayName = LayoutName(layout.Id, layout.Label);
                var partnerName = preview.PartnerId is { } partner ? OrganizationName(partner) : null;
                var label = partnerName is null ? displayName : RoomText("option.with_partner", displayName, partnerName);
                var need = RoomText("option.need_display", layout.MinimumParticipants, preview.ProjectedParticipants, outcome)
                    + (partnerName is null ? string.Empty
                        : RoomText("option.need_partner", preview.OrganizerParticipants, preview.PartnerParticipants, Money(preview.PartnerCost)))
                    + (preview.ProjectedQuality is { } quality ? RoomText("option.quality", quality) : string.Empty);
                var (followUp, atRisk) = TravelConsequence(organization, nextAway, preview.BalanceAfter);
                var layoutId = layout.Id;
                var fixtureId = fixture.Id;
                var key = preview.PartnerId is { } partnerId ? $"{layoutId}/{partnerId.Value}" : layoutId;
                var confirm = partnerName is null ? RoomText("confirm.display", Money(preview.OrganizerCost), displayName)
                    : RoomText("confirm.propose", displayName, partnerName);
                Action choose = preview.PartnerId is { } target
                    ? () => ProposeRoomDisplay(fixtureId, layoutId, target)
                    : () => ConfirmRoomDisplay(fixtureId, layoutId, displayName);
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
            var seats = option.Capacity is { } capacity ? RoomText("seats.count", capacity) : RoomText("seats.unlimited");
            var need = RoomText("option.need_travel", seats, preview.ProjectedAttendance, preview.EligibleRoster);
            if (IsCrossBorder(option.Id)) need += $" {ExchangeUi("ticket-deadline", MatchDate(fixture.Date.AddDays(-preview.BookingDays)))}";
            var optionId = option.Id;
            var travelName = OptionLabel(option.Id);
            var fixtureId = fixture.Id;
            rows.Add(new RoomOption(optionId, travelName, need, option.Cost, preview.BalanceAfter, string.Empty, false, preview.UnavailableReason,
                new TerracePlanView.Sketch(Array.Empty<string>(), option.Capacity ?? preview.EligibleRoster, preview.ProjectedAttendance,
                    TerracePlanView.Mark.Projected, true),
                RoomText("confirm.travel", Money(option.Cost), travelName),
                () => ConfirmRoomTravel(fixtureId, optionId, travelName)));
        }
        return rows;
    }

    /// <summary>What a display price leaves for the next away trip, from today's quote for the rail booking of that fixture.</summary>
    private (string Text, bool AtRisk) TravelConsequence(Organization organization, Fixture nextAway, decimal after)
    {
        if (nextAway is null) return (string.Empty, false);
        var date = OverviewDate(nextAway.Date);
        if (_simulator.MatchdayPlanFor(organization.Id, nextAway.Id) is { } booked)
            return (RoomText("followup.paid", date, Money(booked.Cost)), false);
        if (_simulator.CancelledMatchdayPlanFor(organization.Id, nextAway.Id)?.Cancellation is { } cancellation)
            return (CancelledTravelText(cancellation), false);
        var travel = _simulator.PreviewMatchdayOptions(organization.Id, nextAway.Id);
        var rail = travel.FirstOrDefault(item => item.Option.Id is MatchdayPlanCatalog.AwayRail or MatchdayPlanCatalog.InternationalRail)
            ?? travel.OrderBy(item => item.Option.Cost).FirstOrDefault();
        if (rail is null) return (string.Empty, false);
        var fare = rail.Option.Cost;
        var balance = after - fare;
        return balance >= 0
            ? (RoomText("followup.left", OptionLabel(rail.Option.Id), date, Money(balance)), false)
            : (RoomText("followup.short", OptionLabel(rail.Option.Id), date, Money(-balance)), true);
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
            SpreadLabel(place, RoomText("place.away_title", _world.Clubs[fixture.HomeClubId].Name), 32, TerracePlanView.Stock, serif: true);
            SpreadLabel(place, RoomText("place.away_cash", OverviewDate(fixture.Date), Money(organization.Cash)), 21, TerracePlanView.Pencil);
            foreach (var option in options)
            {
                SpreadLabel(place, RoomText("place.option_price", option.Label, Money(option.Price)), 22, TerracePlanView.Stock, bold: true);
                var line = new FareLineView();
                line.Show(organization.Cash, option.Price);
                place.AddChild(line);
                // The shortfall itself is stated once, in the option row of the minutes.
                if (option.After >= 0) SpreadLabel(place, RoomText("place.covered", Money(option.After)), 19, TerracePlanView.Stock);
            }
            return;
        }

        var ground = item is { } shown ? GroundName(shown.Fixture) : upcoming.Select(GroundName).FirstOrDefault();
        SpreadLabel(place, ground ?? RoomText("place.home_ground"), 32, TerracePlanView.Stock, serif: true);
        _roomPlanCaption = SpreadLabel(place, string.Empty, 22, TerracePlanView.Stock, bold: true);
        _roomPlan = new TerracePlanView { CompactPattern = true, UnfilledLabel = Ui("ground-missing"), CustomMinimumSize = new Vector2(0, 193) };
        place.AddChild(_roomPlan);
        if (item is { Display: true } display)
        {
            var people = _simulator.ProjectedMatchdayMembers(organization.Id, display.Fixture.Id);
            if (people.Count != 0)
                SpreadLabel(place, RoomText("place.group_today", Names(people.Take(5)))
                    + (people.Count > 5 ? RoomText("place.more_people", people.Count - 5) : string.Empty), 21, TerracePlanView.Stock);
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
                _roomPlanCaption.Text = RoomText("place.committed", LayoutName(committed.LayoutId, committed.LayoutLabel), OverviewDate(next.Date));
            }
            else
            {
                _roomPlan.Visible = false;
                _roomPlanCaption.Text = RoomText("place.nothing_planned");
            }
        }
    }

    private void BuildHeadquartersDesk(VBoxContainer place, Organization organization)
    {
        Rule(place, TerracePresentation.Rule, 1);
        var seat = organization.Seat;
        if (_russian && _world.HeadquartersTenancyOn(organization.Id, _world.CurrentDate) is not null)
            seat = $"Комната болельщиков · {_world.Clubs[organization.ClubId].City}";
        if (!string.IsNullOrWhiteSpace(seat))
            SpreadLabel(place, seat, 19, TerracePresentation.QuietText);

        var actions = new HFlowContainer { Theme = _campaignFrame };
        actions.AddThemeConstantOverride("h_separation", 8);
        actions.AddThemeConstantOverride("v_separation", 6);
        place.AddChild(actions);

        if (organization.LeaderId is { } leader && organization.Members.ContainsKey(leader))
            AddButton(actions, RoomText("desk.steward", CharacterName(leader)), () => OpenStewardProfile(leader)).Name = "hq-open-steward";

        var pending = _simulator.PendingPlayerEvents();
        if (pending.Count > 0)
        {
            var next = pending[0];
            SpreadLabel(place, pending.Count == 1 ? EventTitle(next)
                : RoomText("later.events_more", EventTitle(next), pending.Count - 1), 21, TerracePresentation.Text);
            AddButton(actions, RoomText("later.open_group"), () =>
            {
                _selectedPendingEventId = next.Id;
                RefreshPendingEvents();
                ShowWorkspace(Workspace.Group);
                _pendingEventList.GrabFocus();
            }).Name = "hq-open-council";
        }
        else if (_simulator.OpenDispute(organization.Id) is { } dispute)
        {
            SpreadLabel(place, PolicyTitle(dispute.PolicyId, dispute.Title), 21, TerracePresentation.Text);
            AddButton(actions, RoomText("later.open_group"), () => ShowWorkspace(Workspace.Group)).Name = "hq-open-council";
        }
    }

    private void OpenStewardProfile(CharacterId leader)
    {
        ShowWorkspace(Workspace.Group);
        ResetMemberFilters();
        RefreshMembers();
        for (var index = 0; index < _memberList.ItemCount; index++)
        {
            if (_memberList.GetItemMetadata(index).AsString() != leader.Value.ToString()) continue;
            _memberList.Select(index);
            OnMemberSelected(index);
            _memberList.GrabFocus();
            break;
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
        OverviewLabel(title, RoomText("minutes.supporters", _world.Clubs[organization.ClubId].Name), 20, MutedInk);
        var money = new VBoxContainer();
        money.AddThemeConstantOverride("separation", 0);
        head.AddChild(money);
        var cash = EditorialLabel(money, Money(organization.Cash), 46, Ink);
        cash.AutowrapMode = TextServer.AutowrapMode.Off;
        cash.HorizontalAlignment = HorizontalAlignment.Right;
        var unit = OverviewLabel(money, RoomText("minutes.cash_unit"), 19, MutedInk);
        unit.AutowrapMode = TextServer.AutowrapMode.Off;
        unit.HorizontalAlignment = HorizontalAlignment.Right;
        Rule(minutes, Ink, 2);

        if (item is { } open)
            BuildRoomItem(minutes, organization, open.Fixture, open.Display, options);
        else
        {
            EditorialLabel(minutes, RoomText("minutes.none_open"), 30, Ink);
            OverviewLabel(minutes, upcoming.Count == 0
                ? RoomText("minutes.no_fixtures")
                : RoomText("minutes.review_fixtures"), 20, MutedInk);
            var review = RoomLink(minutes, RoomText("minutes.open_plan"),() => OpenMatchday(upcoming.FirstOrDefault()?.Id));
            review.Disabled = upcoming.Count == 0;
        }

        if (LatestPlayedRecord(organization) is { } since) FieldLine(minutes, RoomText("minutes.last_match"), since);
        foreach (var record in CommittedRecords(organization, upcoming, item?.Fixture))
            AddStampedRecord(minutes, record.Text, record.Stamp, record.Fixture);
        BuildRoomLater(minutes, organization, item?.Fixture, upcoming);
    }

    private void BuildRoomItem(VBoxContainer minutes, Organization organization, Fixture fixture, bool display, IReadOnlyList<RoomOption> options)
    {
        var titles = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titles.AddThemeConstantOverride("separation", 4);
        minutes.AddChild(titles);
        var opponent = _world.Clubs[fixture.HomeClubId == organization.ClubId ? fixture.AwayClubId : fixture.HomeClubId].Name;
        EditorialLabel(titles, display ? RoomText("item.display_title") : RoomText("item.travel_title", opponent), 43, Ink);
        // Displays and domestic bookings close the day before the match. Cross-border trips need more notice, stated per option.
        var deadline = options.Any(option => IsCrossBorder(option.Key))
            ? RoomText("item.deadline_cross", MatchDate(fixture.Date), opponent)
            : RoomText("item.deadline", OverviewDate(fixture.Date), opponent, OverviewDate(fixture.Date.AddDays(-1)));
        BoldLabel(titles, deadline, 20, Ink);

        using var group = new ButtonGroup();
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

        var fixtureLinks = new HFlowContainer();
        minutes.AddChild(fixtureLinks);
        RoomLink(fixtureLinks, Ui("matchday-plan-link"), () => OpenMatchday(fixture.Id)).Name = "room-open-fixture-plan";
        var exchange = _simulator.InternationalProgramsOf(organization.Id).FirstOrDefault(item => item.FixtureId == fixture.Id);
        if (exchange is not null && ExchangeCounterpart(organization.Id, exchange) is { } counterpart)
            RoomLink(fixtureLinks, Ui("matchday-partner-link", OrganizationName(counterpart)), () => OpenRelationshipsFor(counterpart))
                .Name = "room-open-partner";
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
        TerracePresentation.UseStyle(letter, "normal", PaperStyle(Sheet, Ink, 14, 6));
        TerracePresentation.UseStyle(letter, "hover", PaperStyle(new Color("e2d7c6"), Ink, 14, 6));
        TerracePresentation.UseStyle(letter, "pressed", PaperStyle(Ink, Ink, 14, 6));
        TerracePresentation.UseStyle(letter, "hover_pressed", PaperStyle(Ink, Ink, 14, 6));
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
            BoldLabel(text, RoomText("row.short", Money(option.Price - cash), Money(option.Price)), 21, Ink);
        else
        {
            if (option.FollowUp.Length != 0)
                BoldLabel(text, option.FollowUp, 23, option.AtRisk ? Burgundy : Ink);
            else OverviewLabel(text, RoomText("row.left_after", Money(option.After)), 21, MutedInk);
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
            TerracePresentation.UseStyle(row, "panel", RowStyle(option.Key == _roomChoice));

        if (_roomPlan is not null && _roomRows.Count > 0 && _roomRows[0].Option.Sketch.Pattern.Count > 0)
        {
            if (selected.Option is { } chosen)
            {
                _roomPlan.Show(chosen.Sketch);
                _roomPlanCaption.Text = RoomText("plan.selected", chosen.Label, chosen.Sketch.Filled, chosen.Sketch.Places);
            }
            else
            {
                var example = _roomRows.Select(entry => entry.Option)
                    .OrderByDescending(option => option.Sketch.Places - option.Sketch.Filled).First();
                _roomPlan.Show(example.Sketch);
                _roomPlanCaption.Text = RoomText("plan.example", example.Label, example.Sketch.Places, example.Sketch.Filled);
            }
        }

        if (_roomDecision is null) return;
        ClearChildren(_roomDecision);
        Rule(_roomDecision, Ink, 1);
        if (selected.Option is not { } pick) return;

        var terms = pick.Key.Contains("/", StringComparison.Ordinal)
            ? RoomText("terms.joint", Money(pick.Price), Money(pick.After))
            : RoomText("terms.binding", Money(pick.Price), Money(pick.After));
        OverviewLabel(_roomDecision, terms, 21, Ink);
        var confirm = AddButton(_roomDecision, pick.ConfirmText, pick.Confirm);
        confirm.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        PrimaryStyle(confirm);
    }

    private void AddJointTerms(VBoxContainer minutes, Organization organization, Fixture fixture)
    {
        var joint = _simulator.PreviewChoreographyOptions(organization.Id, fixture.Id).Where(preview => preview.PartnerId is not null).ToList();
        if (joint.Count == 0) return;
        RoomLink(minutes, RoomText(_roomJointOptions ? "joint.hide" : "joint.compare"), () =>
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
        var homeBanner = upcoming.FirstOrDefault(fixture => fixture.Kind != FootballFixtureKind.NationalFriendly
            && _simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Home
            && _simulator.MatchdayPlanFor(organization.Id, fixture.Id) is null);
        if (homeBanner is not null && _simulator.PreviewMatchdayOptions(organization.Id, homeBanner.Id).FirstOrDefault() is { } banner)
            lines.Add((OverviewDate(homeBanner.Date), RoomText("later.banner", OptionLabel(banner.Option.Id), Money(banner.Option.Cost)),
                RoomText("later.matchday"), () => OpenMatchday(homeBanner.Id, legacy: true)));

        var following = upcoming.FirstOrDefault(fixture => itemFixture is null || fixture.Date > itemFixture.Date);
        if (following is not null)
            lines.Add((OverviewDate(following.Date),
                RoomText(_simulator.MatchdayVenueFor(organization.Id, following.Id) == MatchdayVenue.Home ? "later.following_home" : "later.following_away",
                    FixtureLabel(following)),
                RoomText("later.plan"), () => OpenMatchday(following.Id)));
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

    /// <summary>Payments and missed deadlines leading up to the open fixture decision.</summary>
    private IEnumerable<(string Text, string Stamp, Fixture Fixture)> CommittedRecords(Organization organization, IReadOnlyList<Fixture> upcoming, Fixture until)
    {
        foreach (var fixture in upcoming.Where(fixture => until is null || fixture.Date <= until.Date).Take(3))
        {
            if (_simulator.ChoreographyFor(organization.Id, fixture.Id) is { } display)
            {
                var paid = display.OrganizationId == organization.Id ? display.Cost : display.Partner!.Cost;
                var projected = ProjectedHolders(organization, fixture, display);
                var with = display.Partner is { } partner
                    ? RoomText("record.jointly", OrganizationName(display.OrganizationId == organization.Id ? partner.OrganizationId : display.OrganizationId))
                    : string.Empty;
                var projection = projected is { } count ? RoomText("record.projected", count) : RoomText("record.no_projection");
                yield return (RoomText("record.display", OverviewDate(fixture.Date), FixtureLabel(fixture), LayoutName(display.LayoutId, display.LayoutLabel), with,
                        display.MinimumParticipants, projection),
                    RoomText("record.stamp", Money(paid), OverviewDate(display.ConfirmedOn)), fixture);
            }
            if (_simulator.MatchdayPlanFor(organization.Id, fixture.Id) is { } plan)
            {
                var seats = plan.Capacity is { } capacity ? RoomText("seats.count", capacity) : RoomText("seats.unlimited");
                yield return (RoomText("record.travel", OverviewDate(fixture.Date), FixtureLabel(fixture), OptionLabel(plan.OptionId), seats),
                    RoomText("record.stamp", Money(plan.Cost), OverviewDate(plan.ConfirmedOn)), fixture);
            }
            else if (_simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Away)
            {
                var options = _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id);
                if (options.Count == 0) continue;
                var lastDay = fixture.Date.AddDays(-options.Min(option => option.BookingDays));
                if (lastDay < _world.CurrentDate)
                    yield return (RoomText("record.missed_travel", OverviewDate(fixture.Date), FixtureLabel(fixture), OverviewDate(lastDay)), null, fixture);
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
            parts.Add(RoomText("latest.display", LayoutName(display.LayoutId, display.LayoutLabel), ResultLabel(shown.Result), shown.Participants, display.MinimumParticipants));
        if (_simulator.MatchdayPlanFor(organization.Id, fixture.Id) is { Outcome: { } went } plan)
            parts.Add(RoomText("latest.travel", OptionLabel(plan.OptionId), went.Attendance, went.EligibleRoster));
        if (parts.Count == 0) parts.Add(RoomText("latest.nothing"));
        return RoomText("latest.line", OverviewDate(fixture.Date), FixtureLabel(fixture), score, string.Join(" ", parts));
    }

    private void ConfirmRoomDisplay(FixtureId fixtureId, string layoutId, string label) => RunRoomCommitment(
        () => _simulator.Execute(new ConfirmChoreographyCommand(GetSelectedOrganization().Id, fixtureId, layoutId)),
        RoomText("status.confirmed", GetSelectedOrganization().Name, label));

    private void ProposeRoomDisplay(FixtureId fixtureId, string layoutId, OrganizationId partnerId) => RunRoomCommitment(() =>
    {
        var proposal = _simulator.ProposeJointChoreography(GetSelectedOrganization().Id, fixtureId, layoutId, partnerId);
        return HistoryText(proposal.HistoryId);
    });

    private void ConfirmRoomTravel(FixtureId fixtureId, string optionId, string label) => RunRoomCommitment(
        () => _simulator.Execute(new ConfirmMatchdayPlanCommand(GetSelectedOrganization().Id, fixtureId, optionId)),
        RoomText("status.booked", GetSelectedOrganization().Name, label));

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
            // The exception text is the simulation's own validation message and is shown as given.
            _statusLabel.Text = RoomText("status.not_confirmed", exception.Message);
        }
    }

    /// <summary>Moves keyboard focus to the first enabled control in a rebuilt screen, after the rebuild has settled.</summary>
    private static void FocusFirstIn(Control root) => Callable.From(() =>
    {
        if (IsInstanceValid(root) && root.IsVisibleInTree() && FirstFocusable(root) is { } target && target.IsVisibleInTree())
            target.GrabFocus();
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
        TerracePresentation.UseStyle(panel, "panel", style);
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
        TerracePresentation.UseStyle(button, "normal", PaperStyle(Ink, Ink, 18, 10));
        TerracePresentation.UseStyle(button, "hover", PaperStyle(new Color("3a3a33"), Ink, 18, 10));
        TerracePresentation.UseStyle(button, "pressed", PaperStyle(Burgundy, Burgundy, 18, 10));
        button.AddThemeColorOverride("font_color", Sheet);
        button.AddThemeColorOverride("font_hover_color", Sheet);
        button.AddThemeColorOverride("font_focus_color", Sheet);
        button.AddThemeColorOverride("font_pressed_color", Sheet);
        using var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = Burgundy };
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

    private void AddStampedRecord(VBoxContainer parent, string text, string stamp, Fixture fixture)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        parent.AddChild(row);
        var binding = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddChild(binding);
        OverviewLabel(binding, text, 19, Ink);
        RoomLink(binding, stamp is null ? RoomText("record.open_fixture", OverviewDate(fixture.Date))
            : Ui("matchday-open-paid", OverviewDate(fixture.Date)), () => OpenMatchday(fixture.Id));
        if (stamp is not null) AddStamp(row, stamp);
        Rule(parent, RuleInk, 1);
    }

    /// <summary>Stamp violet means one thing: a binding payment, with the date it was actually made.</summary>
    private static void AddStamp(Container parent, string text)
    {
        var stamp = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        using var style = new StyleBoxFlat { DrawCenter = false, BorderColor = StampViolet };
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
            RailCount(rail, RoomText("rail.earlier", first));
        foreach (var fixture in shown)
        {
            var home = _simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Home;
            var venue = RoomText(home ? "rail.venue_home" : "rail.venue_away");
            var opponent = _world.Clubs[fixture.HomeClubId == organization.ClubId ? fixture.AwayClubId : fixture.HomeClubId].Name;
            var score = fixture.Result is { } result ? $", {result.HomeGoals}–{result.AwayGoals}" : string.Empty;
            var id = fixture.Id;
            var post = new Button
            {
                Text = compact ? $"{(_russian ? fixture.Date.ToString("dd.MM", UiCulture) : OverviewDate(fixture.Date))} · {RoomText(home ? "rail.home" : "rail.away")}"
                    : $"{OverviewDate(fixture.Date)}  {opponent}",
                ToggleMode = true,
                ClipText = true,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0, 54),
                TooltipText = RoomText("rail.tooltip", FixtureLabel(fixture), venue, MatchDate(fixture.Date), score)
            };
            post.SetPressedNoSignal(fixture.Id == current);
            post.AddThemeFontSizeOverride("font_size", compact ? 18 : 21);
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
            using var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = TerracePlanView.Stock };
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
            RailCount(rail, RoomText("rail.later", later));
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

    private string Money(decimal value) => value.ToString("0.##", UiCulture);

    private string LongDate(DateOnly date) => MatchDate(date);
}
