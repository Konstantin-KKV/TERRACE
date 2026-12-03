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
    private OptionButton _archiveYear = null!;
    private LineEdit _archiveSearch = null!;
    private Label _archiveCount = null!;
    private Label _archiveKind = null!;
    private PanelContainer _archiveFile = null!;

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
        // Navigation over the observer's own visible records only: a year index and a plain-text search.
        var filters = new HBoxContainer();
        archive.AddChild(filters);
        _archiveYear = new OptionButton { CustomMinimumSize = new Vector2(150, 0), TooltipText = "Show one calendar year" };
        _archiveYear.ItemSelected += _ => ApplyArchiveFilter();
        filters.AddChild(_archiveYear);
        _archiveSearch = new LineEdit
        {
            PlaceholderText = "Search these records", ClearButtonEnabled = true, SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _archiveSearch.TextChanged += _ => ApplyArchiveFilter();
        filters.AddChild(_archiveSearch);
        _archiveCount = OverviewLabel(archive, string.Empty, 18, MutedInk);
        _historyList = NewList(175);
        _historyList.ItemSelected += index => ShowArchiveEntry(ArchiveIndexAt((int)index));
        archive.AddChild(_historyList);
        // The selected record reads as a filed sheet: burgundy spine, record kind, date, then the full wording.
        _archiveFile = new PanelContainer();
        var spine = PaperStyle(Sheet, Burgundy, 18, 12);
        spine.SetBorderWidthAll(0);
        spine.BorderWidthLeft = 4;
        _archiveFile.AddThemeStyleboxOverride("panel", spine);
        archive.AddChild(_archiveFile);
        var record = new VBoxContainer();
        record.AddThemeConstantOverride("separation", 6);
        _archiveFile.AddChild(record);
        _archiveKind = OverviewLabel(record, string.Empty, 18, MutedInk);
        _archiveDate = EditorialLabel(record, string.Empty, 24, Burgundy);
        _archiveDetail = OverviewLabel(record, string.Empty, 21, Ink);
        _archiveMatchday = RoomLink(record, "Open the fixture record", () => OpenMatchday(_archiveFixtureId));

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

    private void RefreshArchiveYears()
    {
        var chosenYear = _archiveYear.Selected > 0 ? _archiveYear.GetItemId(_archiveYear.Selected) : 0;
        _archiveYear.Clear();
        _archiveYear.AddItem("All years", 0);
        foreach (var year in _archiveEntries.Select(entry => entry.Date.Year).Distinct().OrderDescending())
            _archiveYear.AddItem(year.ToString(CultureInfo.InvariantCulture), year);
        _archiveYear.Select(Math.Max(0, _archiveYear.GetItemIndex(chosenYear)));
    }

    /// <summary>Filters the already authorized archive records and retains the selected record when visible.</summary>
    private void ApplyArchiveFilter()
    {
        var shownYear = _archiveYear.GetSelectedId();
        var query = _archiveSearch.Text.Trim();

        _historyList.Clear();
        var selectedRow = 0;
        for (var index = 0; index < _archiveEntries.Count; index++)
        {
            var entry = _archiveEntries[index];
            if (shownYear != 0 && entry.Date.Year != shownYear) continue;
            if (query.Length > 0 && !entry.Text.Contains(query, StringComparison.OrdinalIgnoreCase)
                && !ArchiveKind(entry.Type).Contains(query, StringComparison.OrdinalIgnoreCase)) continue;
            var row = _historyList.AddItem($"{FormatDate(entry.Date)}  |  {entry.Text}");
            _historyList.SetItemMetadata(row, index);
            if (entry.Id == _archiveEntryId) selectedRow = row;
        }
        var shown = _historyList.ItemCount;
        _archiveCount.Text = shown == _archiveEntries.Count
            ? $"{shown} records"
            : $"Showing {shown} of {_archiveEntries.Count} records";
        if (shown == 0)
            _historyList.SetItemSelectable(_historyList.AddItem(_archiveEntries.Count == 0 ? "No records yet." : "No records match."), false);
        else
        {
            _historyList.Select(selectedRow);
            _historyList.EnsureCurrentIsVisible();
        }
        ShowArchiveEntry(shown > 0 ? ArchiveIndexAt(selectedRow) : _archiveEntries.Count, remember: false);
    }

    private int ArchiveIndexAt(int row) =>
        _historyList.GetItemMetadata(row) is { VariantType: Variant.Type.Int } index ? index.AsInt32() : row;

    /// <summary>"FixtureResult" → "Fixture result": the record's own type, spaced for reading.</summary>
    private static string ArchiveKind(string type) =>
        string.Concat(type.Select((letter, at) => at > 0 && char.IsUpper(letter) ? " " + char.ToLowerInvariant(letter) : letter.ToString()));

    private void ShowArchiveEntry(int index, bool remember = true)
    {
        var entry = index < _archiveEntries.Count ? _archiveEntries[index] : null;
        if (remember) _archiveEntryId = entry?.Id;
        _archiveFile.Visible = entry is not null;
        _archiveKind.Text = entry is null ? string.Empty : ArchiveKind(entry.Type).ToUpperInvariant();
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
