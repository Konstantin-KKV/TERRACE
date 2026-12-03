using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private List<Fixture> _calendarFixtures = [];
    private FixtureId? _calendarFixtureId;
    private Label _calendarStamp = null!;
    private Label _calendarFixtureTitle = null!;
    private Label _calendarFixtureDetail = null!;
    private Button _calendarMatchday = null!;
    private Button _calendarAccess = null!;
    private VBoxContainer _worldClubRules = null!;

    private List<FinancialTransaction> _ledgerEntries = [];
    private List<VisibleHistoryEntry> _archiveEntries = [];
    private Guid? _ledgerEntryId;
    private EventId? _archiveEntryId;
    private Label _ledgerDetail = null!;
    private Label _archiveDate = null!;
    private Label _archiveDetail = null!;
    private Button _ledgerMatchday = null!;
    private Button _archiveMatchday = null!;
    private FixtureId? _ledgerFixtureId;
    private FixtureId? _archiveFixtureId;

    private static VBoxContainer AddDetailTab(TabContainer tabs, string title)
    {
        var body = new VBoxContainer { Name = title };
        tabs.AddChild(body);
        return body;
    }

    private VBoxContainer BuildWorldFixtureSheet(VBoxContainer world)
    {
        EditorialLabel(world, "Football calendar", 37, Ink);
        var fixtureStrip = new PanelContainer();
        fixtureStrip.AddThemeStyleboxOverride("panel", PaperStyle(Ink, Ink, 19, 13));
        world.AddChild(fixtureStrip);
        var ticket = new HBoxContainer();
        ticket.AddThemeConstantOverride("separation", 20);
        fixtureStrip.AddChild(ticket);
        _calendarStamp = EditorialLabel(ticket, string.Empty, 32, Sheet);
        _calendarStamp.CustomMinimumSize = new Vector2(120, 0);
        ticket.AddChild(new VSeparator());
        var summary = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        ticket.AddChild(summary);
        _calendarFixtureTitle = EditorialLabel(summary, string.Empty, 31, Sheet);
        _calendarFixtureDetail = OverviewLabel(summary, string.Empty, 21, new Color("dfd8ca"));
        var actions = new HFlowContainer();
        summary.AddChild(actions);
        _calendarMatchday = AddButton(actions, "Open matchday →", () => OpenMatchday(_calendarFixtureId));
        _calendarAccess = AddButton(actions, "Read club rules ↓", () =>
        {
            var tabs = (TabContainer)_worldClubRules.GetParent();
            tabs.CurrentTab = tabs.GetTabIdxFromControl(_worldClubRules);
            tabs.GetTabBar().GrabFocus();
            _campaignScroll.EnsureControlVisible(tabs);
        });
        return world;
    }

    private void ShowWorldFixture(int index)
    {
        var fixture = index < _calendarFixtures.Count ? _calendarFixtures[index] : null;
        _calendarFixtureId = fixture?.Id;
        _calendarMatchday.Visible = false;
        _calendarAccess.Visible = false;
        if (fixture is null)
        {
            _calendarStamp.Text = OverviewDate(_world.CurrentDate);
            _calendarFixtureTitle.Text = "No fixtures on the calendar";
            _calendarFixtureDetail.Text = string.Empty;
            return;
        }

        _calendarStamp.Text = fixture.Date.ToString("d MMM\nyyyy", CultureInfo.InvariantCulture);
        _calendarFixtureTitle.Text = FixtureLabel(fixture);
        var venue = _world.VenueOf(fixture);
        var matchday = _simulator.MatchdayVenueFor(GetSelectedOrganization().Id, fixture.Id);
        var facts = new List<string> { $"{venue.Ground} · {venue.City}" };
        if (matchday is { } ownVenue)
            facts.Add(ownVenue.ToString());
        if (_world.StadiumIdentificationOn(fixture) is { } policy)
        {
            facts.Add("Fan ID required at the ground");
            if (policy.TransferOn > _world.CurrentDate)
                facts.Add($"Registration opens {OverviewDate(policy.TransferOn)}");
            _calendarAccess.Visible = _simulator.DomesticInstitutionOf(GetSelectedOrganization().Id)?.Id == policy.Id;
        }
        if (fixture.Result is { } score)
            facts.Add($"Result {score.HomeGoals}–{score.AwayGoals}");
        _calendarFixtureDetail.Text = string.Join("   /   ", facts);
        _calendarMatchday.Visible = matchday is not null;
    }

    private VBoxContainer BuildLedgerSheet(VBoxContainer records)
    {
        EditorialLabel(records, "Ledger and archive", 37, Ink);
        var binding = new PanelContainer();
        binding.AddThemeStyleboxOverride("panel", PaperStyle(Sheet, RuleInk, 20, 15));
        records.AddChild(binding);
        var spread = new HBoxContainer();
        spread.AddThemeConstantOverride("separation", 23);
        binding.AddChild(spread);

        var cashbook = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddChild(cashbook);
        EditorialLabel(cashbook, "Cashbook", 28, Ink);
        var balance = new HBoxContainer();
        cashbook.AddChild(balance);
        _balanceLabel = EditorialLabel(balance, string.Empty, 38, Ink);
        _balanceLabel.AutowrapMode = TextServer.AutowrapMode.Off;
        var balanceCaption = OverviewLabel(balance, "available to spend", 21, MutedInk);
        balanceCaption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        balanceCaption.VerticalAlignment = VerticalAlignment.Center;
        _transactionList = NewList(175);
        _transactionList.ItemSelected += index => ShowLedgerEntry((int)index);
        cashbook.AddChild(_transactionList);
        _ledgerDetail = OverviewLabel(cashbook, string.Empty, 21, Ink);
        _ledgerMatchday = RoomLink(cashbook, "Open the paid fixture", () => OpenMatchday(_ledgerFixtureId));

        spread.AddChild(new VSeparator());
        var archive = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.15f };
        spread.AddChild(archive);
        EditorialLabel(archive, "Campaign archive", 28, Ink);
        _historyList = NewList(175);
        _historyList.ItemSelected += index => ShowArchiveEntry((int)index);
        archive.AddChild(_historyList);
        _archiveDate = EditorialLabel(archive, string.Empty, 24, Burgundy);
        _archiveDetail = OverviewLabel(archive, string.Empty, 21, Ink);
        _archiveMatchday = RoomLink(archive, "Open the fixture record", () => OpenMatchday(_archiveFixtureId));

        return AddSection(records, "Record an expense");
    }

    private void ShowLedgerEntry(int index, bool remember = true)
    {
        var entry = index < _ledgerEntries.Count ? _ledgerEntries[index] : null;
        if (remember) _ledgerEntryId = entry?.Id;
        _ledgerFixtureId = null;
        _ledgerDetail.Text = string.Empty;
        if (entry is not null)
        {
            var organization = GetSelectedOrganization().Id;
            var counterparty = entry.Source == organization.Value.ToString() ? entry.Destination : entry.Source;
            _ledgerDetail.Text = $"{OverviewDate(entry.Date)} · {entry.Category}\n{counterparty}";
            _ledgerFixtureId = _world.MatchdayPlans.FirstOrDefault(plan => plan.OrganizationId == organization
                    && plan.TransactionId == entry.Id)?.FixtureId
                ?? _world.Choreographies.FirstOrDefault(display =>
                    (display.OrganizationId == organization && display.TransactionId == entry.Id)
                    || (display.Partner is { } partner && partner.OrganizationId == organization && partner.TransactionId == entry.Id))?.FixtureId;
        }
        _ledgerMatchday.Visible = _ledgerFixtureId is not null
            && _simulator.MatchdayVenueFor(GetSelectedOrganization().Id, _ledgerFixtureId.Value) is not null;
    }

    private void ShowArchiveEntry(int index, bool remember = true)
    {
        var entry = index < _archiveEntries.Count ? _archiveEntries[index] : null;
        if (remember) _archiveEntryId = entry?.Id;
        _archiveDate.Text = entry is null ? string.Empty : FormatDate(entry.Date);
        _archiveDetail.Text = entry?.Text ?? string.Empty;
        _archiveFixtureId = null;
        if (entry is not null && _world.History.FirstOrDefault(item => item.Id == entry.Id) is { } record)
        {
            var group = GetSelectedOrganization().Id;
            _archiveFixtureId = _world.Fixtures.FirstOrDefault(fixture => record.RelatedEntityIds.Contains(fixture.Id.Value)
                && _simulator.MatchdayVenueFor(group, fixture.Id) is not null)?.Id;
        }
        _archiveMatchday.Visible = _archiveFixtureId is not null;
    }
}
