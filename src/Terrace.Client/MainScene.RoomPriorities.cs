using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private sealed record DeskQuote(string Key, string Label, decimal Amount, bool Available);
    private readonly List<DeskQuote> _roomPrices = new();
    private OrganizationId? _rentPriority;
    private HeadquartersPreview _roomLease;
    private bool _roomPriorityIsHome;
    private Fixture _roomQuotedFixture;

    private void BuildPriorityStrip(VBoxContainer minutes, Organization group, (Fixture Fixture, bool Display)? item, IReadOnlyList<Fixture> upcoming)
    {
        _roomPrices.Clear();
        _roomLease = _simulator.PreviewHeadquarters(group.Id);
        _roomPriorityIsHome = item?.Display == true;
        _roomQuotedFixture = item?.Fixture;
        var journal = minutes == _roomFocusRoot && minutes.Name == "hq-journal";
        Container strip = journal ? new HBoxContainer() : new HFlowContainer();
        strip.Name = "hq-priority-tabs";
        strip.AddThemeConstantOverride(journal ? "separation" : "h_separation", 3);
        minutes.AddChild(strip);
        void Tab(string key, string title, bool selected, Action choose)
        {
            var button = AddButton(strip, title, choose);
            button.Name = "hq-priority-" + key;
            button.ToggleMode = true;
            button.SetPressedNoSignal(selected);
            button.AccessibilityName = title;
            if (!journal) return;
            button.TooltipText = title;
            // Keep the action and price on two separate lines even at 720p and 125%.
            var split = title.IndexOf(" · ", StringComparison.Ordinal);
            var heading = key switch
            {
                "home" => BiographyText("Display", "Трибуна"),
                "travel" => BiographyText("Travel", "Выезд"),
                _ => split < 0 ? title : title[..split]
            };
            button.Text = split < 0 ? title : heading + "\n" + title[(split + 3)..];
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            button.Alignment = HorizontalAlignment.Center;
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.CustomMinimumSize = new Vector2(0, 62);
            button.AddThemeFontSizeOverride("font_size", 19);
            TerraceDesign.ApplyNavButtonStyles(button, TerraceDesign.ResolveClubTheme(_world.Clubs[group.ClubId]));
        }
        void SelectFixture(Fixture fixture)
        {
            _rentPriority = null;
            _roomFixtureId = fixture.Id;
            _roomChoice = null;
            BuildGroupRoom();
            FocusPressedIn(_overview);
        }
        var home = item is { Display: true } h ? h.Fixture : upcoming.FirstOrDefault(f => IsOpenDisplay(group, f));
        if (home is not null)
        {
            var layout = _simulator.PreviewChoreographyOptions(group.Id, home.Id).Where(p => p.PartnerId is null)
                .OrderBy(p => p.UnavailableReason is not null).ThenBy(p => p.OrganizerCost).First();
            _roomPrices.Add(new("home", LayoutName(layout.Layout.Id, layout.Layout.Label), layout.OrganizerCost, layout.UnavailableReason is null));
            Tab("home", BiographyText("Home display · from ", "Перформанс · от ") + Money(layout.OrganizerCost), _rentPriority != group.Id && _roomPriorityIsHome, () => SelectFixture(home));
        }
        var away = item is { Display: false } a ? a.Fixture : upcoming.FirstOrDefault(f => IsOpenTravel(group, f));
        if (away is not null)
        {
            var trip = _simulator.PreviewMatchdayOptions(group.Id, away.Id).OrderBy(p => p.UnavailableReason is not null).ThenBy(p => p.Option.Cost).First();
            _roomPrices.Add(new("travel", OptionLabel(trip.Option.Id), trip.Option.Cost, trip.UnavailableReason is null));
            Tab("travel", BiographyText("Away travel · from ", "Выезд · от ") + Money(trip.Option.Cost), _rentPriority != group.Id && !_roomPriorityIsHome, () => SelectFixture(away));
        }
        var rented = _roomLease.Premises == HeadquartersPremisesKind.RentedRoom;
        var leasePrice = rented ? _roomLease.WeeklyRent : _roomLease.CostToRent;
        _roomPrices.Add(new("rent", rented ? BiographyText("Next rent", "Ближайшая аренда") : BiographyText("Deposit and first week", "Залог и первая неделя"), leasePrice,
            rented ? _roomLease.NextRentDueOn is not null : _roomLease.CanRent));
        Tab("rent", BiographyText("Room", "Комната") + " · " + Money(leasePrice), _rentPriority == group.Id, OpenCoverRent);
    }

    private void OpenCoverRent()
    {
        _rentPriority = GetSelectedOrganization().Id;
        _roomChoice = null;
        BuildGroupRoom();
        Callable.From(() => (_overview.FindChild("hq-priority-rent", true, false) as Button)?.GrabFocus()).CallDeferred();
    }

    private void ShowPriorityBalance(VBoxContainer page, decimal after, string choice)
    {
        var others = _roomPrices.Where(q => q.Key != choice && q.Available).ToList();
        if (others.Count == 0) return;
        var lines = new List<string> { BiographyText("At today’s prices, before other receipts", "По текущим ценам, до других поступлений") };
        foreach (var other in others)
        {
            var remaining = after - other.Amount;
            var dated = other.Key == "rent" && _roomLease.NextRentDueOn is { } due ? " · " + OverviewDate(due) : string.Empty;
            var balance = remaining >= 0 ? BiographyText("left ", "останется ") + Money(remaining) : BiographyText("short ", "не хватит ") + Money(-remaining);
            lines.Add($"{other.Label}{dated} · {Money(other.Amount)} · {balance}");
            if (other.Key == "rent" && remaining < 0 && _roomLease.NextRentDueOn is not null)
                lines.Add(BiographyText("If the rent goes unpaid, the group loses the room and the deposit of ",
                    "При неуплате группа потеряет комнату и залог ") + Money(_roomLease.Deposit) + ".");
        }
        if (others.Count > 1 && others.All(q => q.Amount <= after) && others.Sum(q => q.Amount) > after)
            lines.Add(BiographyText("To cover both, short ", "На оба платежа не хватит ") + Money(others.Sum(q => q.Amount) - after));
        OverviewLabel(page, string.Join("\n", lines), 18, Ink).Name = "hq-choice-tradeoff";
    }

    private void BuildRentPriority(VBoxContainer minutes, Organization group)
    {
        var offer = _roomLease;
        var held = offer.Premises == HeadquartersPremisesKind.RentedRoom;
        EditorialLabel(minutes, held ? offer.Place : offer.RoomOffered, 30, Ink);
        var due = offer.NextRentDueOn ?? _world.CurrentDate.AddDays(HeadquartersCatalog.RentPeriodDays);
        var debit = held ? offer.WeeklyRent : offer.CostToRent;
        var after = group.Cash - debit;
        var terms = held ? BiographyText("Weekly rent", "Недельная аренда") + " · " + Money(debit) :
            BiographyText("Deposit", "Залог") + " " + Money(offer.Deposit) + " + " + BiographyText("first week", "первая неделя") + " " + Money(offer.WeeklyRent);
        BoldLabel(minutes, terms, 21, Ink).Name = "hq-rent-terms";
        var members = group.Members.Count(member => WorldState.IsCurrentMember(member.Value));
        OverviewLabel(minutes, BiographyText("Current members", "Действующие участники") + " · " + members + "\n"
            + BiographyText("Indoor places", "Мест в помещении") + " · " + (held ? offer.IndoorCapacity : offer.IndoorCapacityWithRoom)
            + "\n" + BiographyText("Next rent", "Следующая аренда") + " · " + MatchDate(due) + " · " + Money(offer.WeeklyRent), 19, Ink).Name = "hq-rent-next";
        OverviewLabel(minutes, (after < 0 ? BiographyText("Short for payment", "Не хватает на оплату") : BiographyText("Spendable after payment", "Свободно после оплаты")) + " · " + Money(Math.Abs(after)), 20, after < 0 ? Burgundy : Ink).Name = "hq-rent-after";
        if (!held && after >= 0 && after < offer.WeeklyRent)
            BoldLabel(minutes, BiographyText("Next week is short ", "На следующую неделю не хватает ") + Money(offer.WeeklyRent - after), 18, Burgundy);
        ShowPriorityBalance(minutes, after, "rent");
        if (held)
        {
            OverviewLabel(minutes, BiographyText("Rent is collected when the calendar reaches the due date.", "Аренда списывается при переходе к дате платежа."), 18, MutedInk);
            if (due > _world.CurrentDate)
                AddButton(minutes, BiographyText("Advance to rent day", "Перейти ко дню оплаты") + " · " + OverviewDate(due), () => AdvanceTo(due)).Name = "hq-advance-rent";
        }
        else
        {
            var pay = AddButton(minutes, BiographyText("Pay deposit and first week", "Оплатить залог и первую неделю") + " · " + Money(debit),
                () => RunCultureAction(() =>
                {
                    _simulator.RentHeadquartersRoom(group.Id);
                    return BiographyText("Deposit and first week paid.", "Залог и первая неделя оплачены.");
                }));
            pay.Name = "hq-confirm-rent";
            SetAvailability(pay, LocalizedPremisesBlock(offer.RentUnavailableReason, offer.NextDecisionFrom,
                BiographyText("Insufficient cash for the room.", "На аренду комнаты не хватает денег.")));
            PrimaryStyle(pay);
        }
    }

    private void BuildPriorityReceipt(VBoxContainer minutes, Organization group)
    {
        var entries = new List<(DateOnly Day, EventId History, string Text)>();
        var display = _world.Choreographies.Where(d => d.Involves(group.Id) && d.Outcome is not null).MaxBy(d => d.Outcome.ResolvedOn);
        if (display?.Outcome is { } shown)
            entries.Add((shown.ResolvedOn, shown.HistoryId, LayoutName(display.LayoutId, display.LayoutLabel) + " · " + ResultLabel(shown.Result) + " · " + shown.Participants + "/" + display.MinimumParticipants));
        var trip = _world.MatchdayPlans.Where(p => p.OrganizationId == group.Id && p.Venue == MatchdayVenue.Away && p.Outcome is not null).MaxBy(p => p.Outcome.ResolvedOn);
        if (trip?.Outcome is { } went)
            entries.Add((went.ResolvedOn, went.HistoryId, OptionLabel(trip.OptionId) + " · " + BiographyText("attended ", "поехали ") + went.Attendance + "/" + went.EligibleRoster));
        var rent = _world.HeadquartersCharges.LastOrDefault(p => p.OrganizationId == group.Id && p.Kind == HeadquartersChargeKind.WeeklyRent);
        if (rent is not null)
            entries.Add((rent.PaidOn, rent.HistoryId, BiographyText("Rent paid", "Аренда оплачена") + " · " + Money(rent.Amount)));
        var lease = _world.HeadquartersDecisions.LastOrDefault(d => d.OrganizationId == group.Id);
        if (lease?.Kind == HeadquartersDecisionKind.RoomLostForArrears)
            entries.Add((lease.EffectiveOn, lease.HistoryId, BiographyText("Room lost · deposit forfeited ", "Комната утрачена · залог удержан ") + Money(lease.Deposit)));
        foreach (var entry in entries.OrderByDescending(e => e.Day))
        {
            if (_simulator.HistoryTextFor(entry.History, group.Id) is null) continue;
            var link = RoomLink(minutes, OverviewDate(entry.Day) + " · " + entry.Text, () => OpenArchiveRecord(entry.History));
            link.Name = "hq-evidence-" + entry.History.Value.ToString("N");
            link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            link.Alignment = HorizontalAlignment.Left;
            link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
    }
}
