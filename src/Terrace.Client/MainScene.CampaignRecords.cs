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

    private List<FinancialTransaction> _ledgerEntries = [];
    private List<VisibleHistoryEntry> _archiveEntries = [];
    private readonly Dictionary<EventId, HistoricalEvent> _archiveMemberWork = new();

    // Index only records already visible to this observer. Searching long careers
    // should not scan the full campaign again for each matchday in the results.
    private readonly Dictionary<Guid, Guid> _visibleSponsors = new();

    private void IndexMemberWork()
    {
        _archiveMemberWork.Clear();
        _visibleSponsors.Clear();
        var visible = _archiveEntries.Where(e => e.Type is CampaignSimulator.NpcIntroductionType
            or CampaignSimulator.NpcSupporterDutyType or CampaignSimulator.NpcSupporterRoleType
            or VolunteerEvening.Invited or VolunteerEvening.Signed or VolunteerEvening.Absent or "NpcLeaderSteppedBack"
            or "CandidateAdmitted" or "CandidateDeclined" or "RecommendationRecorded"
            or "RecommendationDeclined" or "AdmissionRuleWaived" or "CandidateNominated" or "MemberRecruited"
            || ClubInvitations.IsAnswer(e.Type)).Select(e => e.Id).ToHashSet();
        if (visible.Count == 0) return;
        foreach (var item in _world.History)
            if (visible.Contains(item.Id))
            {
                _archiveMemberWork[item.Id] = item;
                if (item.Type == "RecommendationRecorded" && item.RelatedEntityIds.Count >= 4)
                    _visibleSponsors[item.RelatedEntityIds.First()] = item.RelatedEntityIds.ElementAt(3);
            }
    }
    private bool _archiveNeedsRefresh = true;
    private int _archivePreferredYear;
    private Guid? _ledgerEntryId;
    private Button _relatedCashMovement;
    private Guid? _relatedCashId;
    private EventId? _archiveEntryId;
    private Label _ledgerAmount = null!;
    private Label _ledgerDetail = null!;
    private Label _ledgerFixtureCaption = null!;
    private Label _archiveDate = null!;
    private Label _archiveDetail = null!;
    private Button _ledgerMatchday = null!;
    private Button _archiveMatchday = null!;
    private Button _archiveMandate = null!;
    private EventId? _archiveMandateId;
    private Button _archiveFanzine = null!;
    private FanzineIssueId? _archiveFanzineId;
    private FixtureId? _ledgerFixtureId;
    private FixtureId? _archiveFixtureId;
    private OptionButton _archiveYear = null!;
    private Button _clearArchiveFilters;
    private LineEdit _archiveSearch = null!;
    private const int ArchivePageSize = 80;
    private readonly List<int> _archiveMatches = [];
    private int _archivePage;
    private Button _archivePrevious = null!;
    private Button _archiveNext = null!;
    private Label _archiveCount = null!;
    private Label _archiveKind = null!;
    private PanelContainer _archiveFile = null!;
    private Button _archiveNews = null!;
    private EventId? _archiveShownId;

    // The selected group's own books, read once per ledger refresh; see ReconcileLedger.
    private sealed record LedgerFundMove(RestrictedFund Fund, FundMovement Movement, decimal BalanceAfter);
    private readonly Dictionary<Guid, decimal> _ledgerCashAfter = new();
    // Index separate debits for one display. The combined price and outcome never create movements.
    private readonly Dictionary<Guid, Choreography> _standPayments = new();
    private readonly Dictionary<EventId, Choreography> _standPapers = new();

    private Choreography StandPayment(OrganizationId owner, Guid id) =>
        _standPayments.TryGetValue(id, out var order) && order.OrganizationId == owner ? order : null;

    private Choreography StandRecord(OrganizationId owner, EventId id) =>
        _standPapers.TryGetValue(id, out var order) && order.OrganizationId == owner ? order : null;

    private string PaidPrintSubject(Choreography order)
    {
        var title = LayoutName(order.LayoutId, order.LayoutLabel);
        return order.Design is { } design
            ? title + BiographyText($" · revision {design.Revision}", $" · версия {design.Revision}") : title;
    }

    private readonly Dictionary<Guid, LedgerFundMove> _ledgerFundMoves = new();
    private List<FinancialTransaction> _ledgerBooksFor;
    private bool _ledgerCashReconciled;
    private Label _ledgerFunds = null!;
    private Label _ledgerDirection = null!;
    private Label _ledgerBalance = null!;
    private Button _ledgerRecord = null!;
    private Control _cashbookReceipt = null!;
    private EventId? _ledgerRecordId;

    private static VBoxContainer AddDetailTab(TabContainer tabs, string title)
    {
        var body = new VBoxContainer { Name = title };
        tabs.AddChild(body);
        return body;
    }

    private VBoxContainer BuildWorldFixtureSheet(VBoxContainer world)
    {
        EditorialLabel(world, Ui("calendar"), 37, Ink);
        var fixtureStrip = new PanelContainer();
        TerracePresentation.UseStyle(fixtureStrip, "panel", PaperStyle(Ink, Ink, 19, 13));
        world.AddChild(fixtureStrip);
        PrintPhoto(fixtureStrip, TerraceKitArt.Photo("world_ground_gate"), .34f, .52f);
        var ticket = new HBoxContainer();
        ticket.AddThemeConstantOverride("separation", 20);
        fixtureStrip.AddChild(ticket);
        _calendarStamp = EditorialLabel(ticket, string.Empty, 32, Sheet);
        _calendarStamp.CustomMinimumSize = new Vector2(132, 0);
        _calendarStamp.VerticalAlignment = VerticalAlignment.Center;
        _calendarStamp.HorizontalAlignment = HorizontalAlignment.Center;
        _calendarStamp.AddThemeColorOverride("font_color", new Color("efc984"));
        ticket.AddChild(new VSeparator());
        var summary = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        ticket.AddChild(summary);
        _calendarFixtureTitle = EditorialLabel(summary, string.Empty, 31, Sheet);
        _calendarFixtureTitle.Name = "calendar-match-title";
        _calendarFixtureDetail = OverviewLabel(summary, string.Empty, 21, new Color("dfd8ca"));
        var actions = new HFlowContainer();
        summary.AddChild(actions);
        _calendarMatchday = AddButton(actions, Ui("calendar-matchday"), () => OpenMatchday(_calendarFixtureId));
        _calendarAccess = AddButton(actions, Ui("calendar-rules"), () => OpenWorldPage(2));
        _calendarAccess.Name = "calendar-access-rules";
        return world;
    }

    private void ShowWorldFixture(int index)
    {
        var fixture = index < _calendarFixtures.Count ? _calendarFixtures[index] : null;
        _calendarFixtureId = fixture?.Id;
        _calendarFixtureTitle.SetMeta("fixture_id", fixture?.Id.Value.ToString() ?? string.Empty);
        _calendarMatchday.Visible = false;
        _calendarAccess.Visible = false;
        if (fixture is null)
        {
            _calendarStamp.Text = OverviewDate(_world.CurrentDate);
            _calendarFixtureTitle.Text = Ui("calendar-empty");
            _calendarFixtureDetail.Text = string.Empty;
            return;
        }

        _calendarStamp.Text = fixture.Date.ToString("d MMM\nyyyy", UiCulture);
        _calendarFixtureTitle.Text = FixtureLabel(fixture);
        var venue = _world.VenueOf(fixture);
        var matchday = _simulator.MatchdayVenueFor(GetSelectedOrganization().Id, fixture.Id);
        var facts = new List<string> { $"{venue.Ground} · {AtlasCityLabel(venue.City)}" };
        if (matchday is { } ownVenue)
            facts.Add(_russian ? Ui(ownVenue == MatchdayVenue.Home ? "home" : "away") : ownVenue.ToString());
        if (_world.StadiumIdentificationOn(fixture) is { } policy)
        {
            facts.Add(Ui("calendar-fan-id"));
            if (policy.TransferOn > _world.CurrentDate)
                facts.Add(Ui("calendar-registration", OverviewDate(policy.TransferOn)));
            _calendarAccess.Visible = _simulator.DomesticInstitutionOf(GetSelectedOrganization().Id)?.Id == policy.Id;
        }
        if (fixture.Result is { } score)
            facts.Add(Ui("calendar-result", score.HomeGoals, score.AwayGoals));
        _calendarFixtureDetail.Text = string.Join("   /   ", facts);
        _calendarMatchday.Visible = matchday is not null;
    }

    private Label _ledgerColumns;

    private static void RegisterEndKeys(ItemList list, int first = 0)
    {
        list.GuiInput += input =>
        {
            if (input is not InputEventKey { Pressed: true, Echo: false } key || key.AltPressed || key.MetaPressed ||
                key.CtrlPressed || key.Keycode is not (Key.Home or Key.End) || list.ItemCount == 0) return;
            int row = key.Keycode == Key.Home ? first : list.ItemCount - 1;
            if (row >= list.ItemCount || !list.IsItemSelectable(row)) return;
            list.AcceptEvent();
            list.Select(row);
            list.EnsureCurrentIsVisible();
            list.EmitSignal(ItemList.SignalName.ItemSelected, row);
        };
    }

    // Register pages can show either one fresh entry or decades of history.
    // Recalculate on data changes as well as when switching papers or filtering.
    private static void FitRegisterRows(ItemList list, int limit)
    {
        var font = list.GetThemeFont("font");
        var line = font.GetHeight(list.GetThemeFontSize("font_size")) + list.GetThemeConstant("v_separation");
        var inset = list.GetThemeStylebox("panel").GetMinimumSize().Y + 9;
        var height = Mathf.Clamp(Mathf.Ceil(line * list.ItemCount + inset), 61, limit);
        list.CustomMinimumSize = new Vector2(list.CustomMinimumSize.X, height);
    }

    // Keep the index scannable at 125%. Detailed names and counterparties remain on the
    // selected receipt and in the native tooltip. The sign follows the recorded posting.
    private Func<FinancialTransaction, string> LedgerPurposeIndex(OrganizationId owner)
    {
        var purposes = new Dictionary<Guid, string>();
        foreach (var order in _world.MatchdayPlans.Where(p => p.OrganizationId == owner))
            purposes[order.TransactionId] = order.OptionId switch
            {
                MatchdayPlanCatalog.AwayRail or RailPair.Id or MatchdayPlanCatalog.InternationalRail => BiographyText("Away · Rail", "Выезд · Поезд"),
                CombinedTravel.Domestic or CombinedTravel.International => TravelContract(order.OptionId, order.Capacity),
                MatchdayPlanCatalog.AwayCharter or MatchdayPlanCatalog.InternationalCoach or MatchdayPlanCatalog.AwayFleet or MatchdayPlanCatalog.InternationalFleet => BiographyText("Away · Coach", "Выезд · Автобус"),
                MatchdayPlanCatalog.HomeBanner => BiographyText("Home banner", "Баннер на матч"),
                _ => OptionLabel(order.OptionId)
            };
        foreach (var charge in _world.HeadquartersCharges.Where(c => c.OrganizationId == owner))
            purposes[charge.TransactionId] = charge.Kind switch
            {
                HeadquartersChargeKind.Deposit => BiographyText("Room deposit", "Залог за штаб"),
                HeadquartersChargeKind.WeeklyRent => BiographyText("Weekly rent", "Аренда штаба"),
                HeadquartersChargeKind.DepositRefund => BiographyText("Deposit return", "Возврат залога"),
                _ => BiographyText("Room fit-out", "Обустройство штаба")
            };
        string Purpose(FinancialTransaction entry) => purposes.TryGetValue(entry.Id, out var label) ? label :
            entry.Category switch
            {
                ClubMaterials.Category => LedgerCategoryText(entry.Category),
                ChoreographyCatalog.LedgerCategory => BiographyText("Stand display", "Хореография"),
                CampaignSimulator.OperatingCostLedgerCategory => BiographyText("Running costs", "Содержание группы"),
                BannerCatalog.LedgerCategory => BiographyText("Banner making", "Пошив баннера"),
                BannerRestoration.LedgerCategory => BiographyText("Banner repair", "Ремонт баннера"),
                "Branch allocation (restricted)" => BiographyText("Branch grant", "Перевод отделению"),
                "Restricted allocation received" => BiographyText("Grant received", "Получен перевод"),
                MatchGrant.Account => LedgerCategoryText(entry.Category),
                "Restricted fund spending" => BiographyText("Fund spending", "Целевой расход"),
                "Restricted funds spent off purpose" => BiographyText("Off-purpose use", "Нецелевой расход"),
                "Allocation returned at split" => BiographyText("Returned grant", "Возврат средств"),
                "Restriction released at split" => BiographyText("Funds released", "Снят запрет"),
                DepotPantry.Account => BiographyText("Grocery delivery","Доставка продуктов"),
                PrintResidency.Account => BiographyText("Guest lodging","Жильё для гостя"),
                SupporterFestival.Category => BiographyText("Supporter festival","Встреча трибун"),
                NationsCup.Account => NationsName(),
                InvitationShield.Account => ShieldTitle(),
                "International program" => BiographyText("Exchange", "Обмен групп"),
                "Organizational expense" => LedgerCounterparty(entry, owner),
                _ => LedgerCategoryText(entry.Category)
            };
        return Purpose;
    }

    private void AddLedgerPostings(OrganizationId owner, FinancialTransaction[] page)
    {
        var amountWidth = Math.Max(8, page.Max(e => Signed(e.Amount).Length));
        string Row(string date, string value, string reason) => $"{date.PadRight(10)} {value.PadLeft(amountWidth)}   {reason}";
        _ledgerColumns.Text = Row(BiographyText("DATE", "ДАТА"), BiographyText("AMOUNT", "СУММА"), BiographyText("PURPOSE", "НАЗНАЧЕНИЕ"));
        foreach (var entry in page)
        {
            var date = entry.Date.ToString(_russian ? "dd.MM.yyyy" : "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var row = _transactionList.AddItem(Row(date, Signed(entry.Amount), _postingLabel(entry)));
            _transactionList.SetItemMetadata(row, entry.Id.ToString("N"));
            _transactionList.SetItemTooltip(row, $"{MatchDate(entry.Date)}  ·  {Signed(entry.Amount)}\n{LedgerCategoryText(entry.Category)}  ·  {LedgerCounterparty(entry, owner)}");
        }
        FitRegisterRows(_transactionList, 325);
    }

    private VBoxContainer BuildLedgerSheet(VBoxContainer records)
    {
        _archiveNeedsRefresh = true;
        BuildCashbookOpening(records);
        var binding = DocumentSurface(records, "panel_inset", new Color("242522"), 1, 10, 10);
        _cashMovementsBinding = binding.GetParent<Control>();
        var spread = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 9);
        binding.AddChild(spread);

        var books = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.16f };
        books.AddThemeConstantOverride("separation", 9);
        spread.AddChild(books);
        var cashbook = DocumentSurface(books, "panel_dark", new Color("20211f"), 1f, 14, 12);
        cashbook.GetParent<Control>().SizeFlagsVertical = SizeFlags.ShrinkBegin;
        EditorialLabel(cashbook, _russian ? "КНИГА ПРОВОДОК" : "CASH MOVEMENTS", 26, Sheet);
        BuildPostingFilters(cashbook);
        _ledgerColumns = OverviewLabel(cashbook, "", 18, new Color("e6c690"));
        _ledgerColumns.Name = "cashbook-columns";
        _ledgerColumns.AddThemeFontOverride("font", _figureFont);
        _ledgerColumns.AutowrapMode = TextServer.AutowrapMode.Off;
        _ledgerColumns.AddThemeStyleboxOverride("normal", TerraceDesign.FlatStyle(Colors.Transparent, Ink, 9, 1, 0));
        _transactionList = NewList(172);
        _transactionList.Name = "cashbook-movements";
        _transactionList.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        StyleRegisterIndex(_transactionList);
        RegisterEndKeys(_transactionList);
        _transactionList.AddThemeFontOverride("font", _figureFont);
        _transactionList.AddThemeFontSizeOverride("font_size", 18);
        _transactionList.AddThemeConstantOverride("v_separation", 13);
        // ItemList's native focus is drawn over the page footer in a scrolled receipt.
        // Draw the ring on the clipped control itself, leaving selection and keys native.
        var list = _transactionList;
        TerracePresentation.UseStyle(list, "focus", new StyleBoxEmpty());
        list.FocusEntered += list.QueueRedraw;
        list.FocusExited += list.QueueRedraw;
        list.Draw += () =>
        {
            if (list.HasFocus()) list.DrawRect(new Rect2(Vector2.One * 1.5f, list.Size - Vector2.One * 3),
                TerraceDesign.Focus, false, 3);
        };
        _transactionList.ItemSelected += index => ShowLedgerEntry(SourceForPosting((int)index));
        cashbook.AddChild(_transactionList);
        BuildMonthlyAccounts(binding, books);
        var receipt = DocumentSurface(spread, "receipt", Sheet, 1.34f, 22, 12);
        _cashbookReceipt = receipt.GetParent<Control>();
        _cashbookReceipt.Name = "cashbook-receipt";
        _cashbookReceipt.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        _receiptTitle = EditorialLabel(receipt, string.Empty, 29, Ink);
        _receiptTitle.Name = "cashbook-receipt-title";
        Rule(receipt, Ink, 1);
        _ledgerDirection = OverviewLabel(receipt, string.Empty, 17, MutedInk);
        _ledgerDirection.Name = "ledger-selected-direction";
        _ledgerAmount = EditorialLabel(receipt, string.Empty, 32, Ink);
        _ledgerAmount.Name = "ledger-selected-amount";
        _ledgerAmount.AddThemeFontOverride("font", _figureFont);
        _ledgerDetail = OverviewLabel(receipt, string.Empty, 21, Ink);
        _ledgerDetail.Name = "ledger-selected-detail";
        _ledgerBalance = OverviewLabel(receipt, string.Empty, 19, Ink);
        _ledgerBalance.Name = "ledger-selected-balance";
        _receiptFacts = OverviewLabel(receipt, string.Empty, 18, Ink);
        _receiptFacts.Name = "cashbook-receipt-facts";
        BuildPaymentPaperForm(receipt);
        _ledgerFixtureCaption = BoldLabel(receipt, string.Empty, 21, Ink);
        _ledgerFixtureCaption.Name = "ledger-ticket-caption";
        var receiptLinks = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        receiptLinks.AddThemeConstantOverride("h_separation", 14);
        receipt.AddChild(receiptLinks);
        _ledgerMatchday = RoomLink(receiptLinks, Ui("ledger-fixture"), () => OpenMatchday(_ledgerFixtureId));
        _ledgerMatchday.Name = "ledger-open-paid-fixture";
        _ledgerRecord = RoomLink(receiptLinks, LedgerUi("open-record"), () =>
        {
            if (_ledgerRecordId is { } id && _selectedReceiptTransaction is { } payment)
                OpenArchiveRecord(id, transaction: payment);
        });
        _ledgerRecord.Name = "ledger-open-record";
        _relatedCashMovement = RoomLink(receipt, string.Empty, () =>
        {
            if (_relatedCashId is { } id) FocusPayment(id);
        });
        _relatedCashMovement.Name = "cashbook-related-payment";
        _relatedCashMovement.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _relatedCashMovement.Alignment = HorizontalAlignment.Left;
        _relatedCashMovement.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _paymentReturn = RoomLink(receipt, _russian ? "Назад к строке описи" : "Return to the index entry",
            () => RestoreArchivePlace(_paymentBookmark));
        _paymentReturn.Name = "ledger-return-to-index";

        var desk = _archiveDesk = new HBoxContainer { Name = "archive-desk", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        desk.AddThemeConstantOverride("separation", 9);
        records.AddChild(desk);
        var archive = DocumentSurface(desk, "document", Newsprint, 1, 18, 15);
        var index = new PanelContainer { Name = "archive-index-print", CustomMinimumSize = new Vector2(0, 140) };
        archive.AddChild(index);
        TerracePresentation.UseStyle(index, "panel", PaperStyle(Ink, Ink, 18, 11));
        PrintPhoto(index, PhaseSixArt.Environment("gallery") ?? GD.Load<Texture2D>("res://art/supporter-register.jpg"), .46f, .43f);
        var indexTitle = OverviewLabel(index, Ui("archive-title").ToUpper(UiCulture), 42, Newsprint);
        indexTitle.VerticalAlignment = VerticalAlignment.Bottom;
        indexTitle.AddThemeFontOverride("font", _editorialFont);
        Rule(archive, Ink, 4);
        // Navigation over the observer's own visible records only: a year index and a plain-text search.
        var filters = new HBoxContainer();
        archive.AddChild(filters);
        _archiveYear = new OptionButton { Name = "archive-year", CustomMinimumSize = new Vector2(115, 0), TooltipText = Ui("archive-year-tip") };
        _archiveYear.ItemSelected += _ =>
        {
            _archivePreferredYear = _archiveYear.GetSelectedId();
            ApplyArchiveFilter();
        };
        filters.AddChild(_archiveYear);
        _archiveSearch = new LineEdit
        {
            Name = "archive-search", PlaceholderText = Ui("archive-search"), ClearButtonEnabled = true, SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _archiveSearch.TextChanged += _ => ApplyArchiveFilter();
        filters.AddChild(_archiveSearch);
        _onlyPinned = AddButton(filters, BiographyText("Bookmarks", "Закладки"), SetPinFilter);
        _onlyPinned.Name = "archive-bookmarks";
        _clearArchiveFilters = AddButton(filters, BiographyText("Reset", "Сбросить"), () =>
        {
            _pinnedOnly = false;
            _archivePreferredYear = 0;
            _archiveYear.Select(0);
            RestoreChronicle(new());
            _archiveSearch.Text = "";
            ApplyArchiveFilter();
            _archiveSearch.GrabFocus();
        });
        _clearArchiveFilters.Name = "archive-clear-filters";
        BuildArchiveTimeline(archive);
        var pagination = new HFlowContainer();
        archive.AddChild(pagination);
        _archiveCount = OverviewLabel(pagination, string.Empty, 18, Burgundy);
        _archiveCount.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _archiveCount.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _archivePrevious = AddButton(pagination, Ui("archive-previous"), () => StepArchivePage(-1));
        _archivePrevious.Name = "archive-previous-page";
        _archiveNext = AddButton(pagination, Ui("archive-next"), () => StepArchivePage(1));
        _archiveNext.Name = "archive-next-page";
        _historyList = NewList(215);
        _historyList.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        StyleRegisterIndex(_historyList);
        TerracePresentation.UseStyle(_historyList, "panel", PaperStyle(new Color("e9deca"), Ink, 9, 8));
        _historyList.AddThemeColorOverride("font_color", Ink);
        _historyList.AddThemeFontOverride("font", _editorialFont);
        _historyList.AddThemeFontSizeOverride("font_size", 19);
        _historyList.AddThemeConstantOverride("v_separation", 13);
        _historyList.Name = "archive-records";
        _historyList.ItemSelected += index =>
        {
            if (_archiveMatches.Count != 0) ShowArchiveEntry(ArchiveIndexAt((int)index));
        };
        _historyList.ItemActivated += index =>
        {
            if (_archiveMatches.Count == 0) return;
            ShowArchiveEntry(ArchiveIndexAt((int)index));
            if (!_archiveFile.Visible) return;
            _archiveFile.GrabFocus();
            _campaignScroll.EnsureControlVisible(_archiveFile);
        };
        archive.AddChild(_historyList);
        var record = DocumentSurface(desk, "document", Sheet, 1.6f, 20, 15);
        _archiveFile = record.GetParent<PanelContainer>();
        _archiveFile.Name = "archive-open-document";
        _archiveFile.FocusMode = FocusModeEnum.All;
        ConnectArchiveKeyboard();
        var filing = new HFlowContainer();
        filing.AddThemeConstantOverride("h_separation", 16);
        record.AddChild(filing);
        _archiveKind = OverviewLabel(filing, string.Empty, 18, MutedInk);
        _archiveDate = EditorialLabel(filing, string.Empty, 22, Burgundy);
        _archiveDate.AddThemeFontOverride("font", _figureFont);
        // The flow can wrap whole labels to a new line. A word-wrapped child otherwise collapses to a one-letter column.
        _archiveKind.Name = "archive-selected-kind";
        _archiveDate.Name = "archive-selected-date";
        _archivePin = AddButton(filing, BiographyText("Bookmark", "В закладки"), ToggleArchivePin);
        _archivePin.Name = "archive-bookmark";
        _archiveKind.AutowrapMode = TextServer.AutowrapMode.Off;
        _archiveDate.AutowrapMode = TextServer.AutowrapMode.Off;
        _archiveKind.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _archiveDate.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        Rule(record, RuleInk, 1);
        _archiveReceiptTitle = PressName(record, string.Empty, 43);
        _archiveReceiptTitle.Name = "archive-paper-title";
        _archiveReceiptFacts = OverviewLabel(record, string.Empty, 19, Ink);
        _archiveReceiptFacts.Name = "archive-paper-facts";
        _archiveDetail = OverviewLabel(record, string.Empty, 23, Ink);
        _archiveDetail.AddThemeFontOverride("font", _editorialFont);
        _archiveDetail.Name = "archive-selected-detail";
        _standAccounts=new VBoxContainer { Name="stand-testimony", Visible=false };
        record.AddChild(_standAccounts);
        _showing=new VBoxContainer { Name="loan-print-file",Visible=false };
        record.AddChild(_showing);
        _lineageSheet=new VBoxContainer { Name="archive-lineage",Visible=false };
        record.AddChild(_lineageSheet);
        _gateProofs=new VBoxContainer { Name="gate-proofs", Visible=false };
        record.AddChild(_gateProofs);
        _boundAlbum=new VBoxContainer { Name="archive-album",Visible=false };
        record.AddChild(_boundAlbum);
        _chronicleLinks=OverviewLabel(record,"",16,Burgundy);
        _chronicleLinks.Name="archive-context";
        _chronicleObject=RoomLink(record,BiographyText("Museum record","Музейная карточка"),()=>
        {
            if(_chronicleFocus.Subject is {Domain:TimelineDomain.Object} item)
                OpenCaseObject(GetSelectedOrganization().Id,item.Id);
        });
        _chronicleObject.Name="timeline-object";
        _chronicleObject.Visible=false;
        _chronicleLinks.Visible=false;
        _archivePrint=new GridContainer { Name="archive-guest-print", Visible=false, SizeFlagsHorizontal=SizeFlags.ShrinkBegin };
        record.AddChild(_archivePrint);
        BuildOriginalWording(record);
        var sources = BuildArchiveSourceTray(desk, record);
        _archiveMatchday = RoomLink(sources, Ui("archive-fixture"), () => OpenMatchday(_archiveFixtureId));
        _archiveMatchday.Name = "archive-open-fixture";
        _archiveMandate = RoomLink(sources, BiographyText("Rule at payment", "Правило на дату оплаты"), () =>
        {
            if (_archiveMandateId is { } id) OpenArchiveRecord(id);
        });
        _archiveMandate.Name = "archive-mandate";
        _archiveFanzine = RoomLink(sources, FanzineCopy("Open printed issue", "Открыть номер"), () =>
        {
            if (_archiveFanzineId is { } id) OpenPrintedFanzine(id);
        });
        _archiveFanzine.Name = "archive-open-fanzine";
        _archiveNews = RoomLink(sources, (_russian ? "Открыть выпуск газеты" : "Read the paper"), () =>
        {
            if (_archiveShownId is { } id) ShowInNewsDesk(id);
        });
        _archiveNews.Name = "archive-open-news-desk";

        _archiveSourceReturn = RoomLink(sources, string.Empty, ReturnToArchiveSource);
        _archiveSourceReturn.Name = "archive-return-to-source";
        _archiveIndexReturn = RoomLink(sources, _russian ? "Вернуться к отбору" : "Return to previous results", RestoreArchivePlace);
        _archiveIndexReturn.Name = "archive-restore-index";
        KeepArchivePlaceAcrossWorkspaces(records);
        BuildNewsDesk(records);
        return AddSection(records, Ui("ledger-expense"));
    }

    private void ShowLedgerEntry(int index, bool remember = true)
    {
        var organization = GetSelectedOrganization();
        // RefreshFinance replaces the entry list on every refresh and ends here, so the books are read once per list.
        if (!ReferenceEquals(_ledgerBooksFor, _ledgerEntries)) ReconcileLedger(organization);
        var entry = index >= 0 && index < _ledgerEntries.Count ? _ledgerEntries[index] : null;
        if (remember) _ledgerEntryId = entry?.Id;
        _ledgerFixtureId = null;
        _ledgerRecordId = null;
        _relatedCashId = null;
        _selectedReceiptTransaction = entry?.Id;
        if (_paymentBookmark?.Owner != organization.Id) _paymentBookmark = null;
        _paymentReturn.Visible = entry is not null && _paymentBookmark is not null;
        _cashMovementsBinding.Visible = _ledgerEntries.Count > 0;
        _cashbookReceipt.Visible = entry is not null;
        _ledgerAmount.Visible = entry is not null;
        _ledgerDirection.Visible = entry is not null;
        _ledgerDetail.Text = string.Empty;
        _ledgerBalance.Text = string.Empty;
        if (entry is not null)
        {
            var group = organization.Id;
            var move = _ledgerFundMoves.GetValueOrDefault(entry.Id);
            var journey = _world.MatchdayPlans.FirstOrDefault(plan => plan.OrganizationId == group
                && (plan.TransactionId == entry.Id || plan.Cancellation?.RefundTransactionId == entry.Id));
            var stand = StandPayment(group, entry.Id);
            if (stand?.ClubPayment is { } subsidy && (entry.Id == subsidy.Transfer || stand.Edition == null && stand.SecondSector == null))
            {
                var viewingCredit = entry.Id == subsidy.Transfer;
                _relatedCashId = viewingCredit ? stand.TransactionId : subsidy.Transfer;
                _relatedCashMovement.SetMeta("transaction_id",_relatedCashId.Value.ToString("N"));
                _relatedCashMovement.Text = viewingCredit ? BiographyText("Original expense", "Оплата показа") : LedgerCategoryText(ClubMaterials.Category);
            }
            else if (stand?.SecondSector is { } segment && (entry.Id == segment.Payment || stand.Edition == null))
            {
                bool viewingSide = entry.Id == segment.Payment;
                var counterpart = viewingSide ? stand.TransactionId : segment.Payment;
                if (_ledgerEntries.Any(item => item.Id == counterpart))
                {
                    _relatedCashId = counterpart;
                    _relatedCashMovement.SetMeta("transaction_id", counterpart.ToString("N"));
                    _relatedCashMovement.Text = viewingSide ? BiographyText("Priority print", "Первый заказ")
                        : ArchiveKind(SecondSectorPrint.Ordered);
                }
            }
            else if (stand?.Edition is { } paid)
            {
                var viewingProgramme = paid.Payment == entry.Id;
                var counterpart = viewingProgramme ? stand.TransactionId : paid.Payment;
                if (_ledgerEntries.Any(item => item.Id == counterpart))
                {
                    _relatedCashId = counterpart;
                    _relatedCashMovement.SetMeta("transaction_id", counterpart.ToString("N"));
                    _relatedCashMovement.Text = viewingProgramme
                        ? BiographyText($"Print receipt · {Money(stand.Cost)}", $"Чек за эскиз · {Money(stand.Cost)}")
                        : BiographyText($"Programme receipt · {Money(paid.Cost)}", $"Чек за оформление · {Money(paid.Cost)}");
                }
            }
            if (journey?.Cancellation is { RefundTransactionId: { } refundId } cancellation)
            {
                var viewingCredit = refundId == entry.Id;
                var counterpart = viewingCredit ? journey.TransactionId : refundId;
                if (_ledgerEntries.Any(transaction => transaction.Id == counterpart))
                {
                    _relatedCashId = counterpart;
                    _relatedCashMovement.SetMeta("transaction_id", counterpart.ToString("N"));
                    _relatedCashMovement.Text = viewingCredit
                        ? BiographyText($"Original ticket · {Money(journey.Cost)}", $"Исходный билет · {Money(journey.Cost)}")
                        : BiographyText($"Refund issued · {Money(cancellation.Refund)}", $"Возврат за билет · {Money(cancellation.Refund)}");
                }
            }
            _ledgerDirection.Text = LedgerDirection(entry, move).ToUpper(UiCulture);
            _ledgerAmount.Text = (entry.Amount < 0 ? "−" : "+") + Money(Math.Abs(entry.Amount));
            _ledgerAmount.AddThemeColorOverride("font_color", entry.Amount < 0 ? Burgundy : Ink);
            _ledgerDetail.Text = $"{OverviewDate(entry.Date)} · {LedgerCategoryText(entry.Category)}\n{LedgerCounterparty(entry, group)}";
            _ledgerBalance.Text = LedgerStanding(entry, move);
            if (journey?.Cancellation?.RefundTransactionId == entry.Id && _ledgerEntries.FirstOrDefault()?.Id == entry.Id && move is null)
                _ledgerBalance.Text = BiographyText($"Spendable cash now · {Money(organization.Cash)}", $"Свободно в кассе сейчас · {Money(organization.Cash)}");
            FixtureId? trialFixture=null;
            if (entry.Category=="Fan ID registration" || journey?.Venue==MatchdayVenue.Home)
            {
                foreach(var delegateId in _world.ClubTransitions.SelectMany(t=>t.Credentials))
                {
                    if (delegateId.SponsorId!=group || delegateId.TrialMatch is not {} game ||
                        _world.History.Find(e=>e.Id==delegateId.RecordId)?.RelatedEntityIds.LastOrDefault() is not {} fee ||
                        (entry.Id!=fee && journey?.FixtureId!=game) ||
                        _simulator.MatchdayPlanFor(group,game) is not {} booking) continue;
                    bool registered=entry.Id==fee;
                    var other=registered ? booking.TransactionId : fee;
                    if (!_ledgerEntries.Any(t=>t.Id==other)) continue;
                    trialFixture=game;
                    _relatedCashId=other;
                    _relatedCashMovement.SetMeta("transaction_id",other.ToString("N"));
                    _relatedCashMovement.Text=registered
                        ? BiographyText("Match preparation · ","Подготовка к матчу · ")+Money(booking.Cost)
                        : BiographyText("Fan ID receipt · ","Квитанция за Fan ID · ")+Money(ClubTransition.CredentialPrice);
                    if (registered) _ledgerDetail.Text+=" · "+CharacterName(delegateId.CharacterId);
                    break;
                }
            }
            _ledgerFixtureId = stand?.FixtureId ?? journey?.FixtureId ?? trialFixture
                ?? (entry.Category==GuestPetition.Category ? _world.GuestSectors.Values.FirstOrDefault(p=>
                       p.Petition is { } submission && submission.Owner==group && submission.Payment==entry.Id)?.Match : null)
                ?? _world.ChantPlans.FirstOrDefault(song => song.OrganizationId == group && song.TransactionId == entry.Id)?.FixtureId
                ?? _world.Choreographies.FirstOrDefault(display =>
                    (display.OrganizationId == group && display.TransactionId == entry.Id)
                    || (display.Partner is { } partner && partner.OrganizationId == group && partner.TransactionId == entry.Id))?.FixtureId
                ?? _world.InternationalPrograms.FirstOrDefault(program => program.OrganizerId == group
                    && (program.TransactionId == entry.Id || program.Festival?.Debit==entry.Id))?.FixtureId;
            _ledgerRecordId = LedgerRecordOf(entry, group, move);
            var paper = PaymentPaper(group, entry.Id);
            SetReceiptStock(_cashbookReceipt, paper?.Kind ?? "entry");
            _receiptTitle.Text = paper?.Title ?? LedgerCategoryText(entry.Category);
            _receiptFacts.Text = paper?.Facts ?? string.Empty;
            _receiptFacts.Visible = paper is not null;
            ShowPaymentPaperForm(paper);
            _cashbookReceipt.SetMeta("transaction_id", entry.Id.ToString("N"));
            _cashbookReceipt.SetMeta("receipt_kind", paper?.Kind ?? "entry");
            _ledgerRecord.SetMeta("history_id", _ledgerRecordId?.Value.ToString("N") ?? string.Empty);
        }
        else ShowPaymentPaperForm(null);
        _ledgerBalance.Visible = _ledgerBalance.Text.Length > 0;
        _ledgerMatchday.Visible = _ledgerFixtureId is not null
            && _simulator.MatchdayVenueFor(organization.Id, _ledgerFixtureId.Value) is not null;
        if (_ledgerMatchday.Visible && _world.Fixtures.FirstOrDefault(item => item.Id == _ledgerFixtureId) is { } fixture)
        {
            _ledgerFixtureCaption.Text = FixtureLabel(fixture);
            _ledgerMatchday.Text = Ui("ledger-fixture-date", MatchDate(fixture.Date)) + "  →";
        }
        _ledgerFixtureCaption.Visible = _ledgerMatchday.Visible;
        _ledgerRecord.Visible = _ledgerRecordId is not null;
        _relatedCashMovement.Visible = _relatedCashId is not null;
    }

    /// <summary>
    /// Reads the selected group's own books. Restricted money is held outside ordinary cash, so an entry that moved a fund this
    /// group holds is matched to that movement and to the fund's balance after it; every other entry moved ordinary cash.
    /// Walking back from today's cash through those entries gives the cashbook balance after each one. Funds held by another
    /// group are never read, even ones this group granted: its own payment is in its ledger, the branch's balance is not.
    /// </summary>
    private void ReconcileLedger(Organization organization)
    {
        _ledgerBooksFor = _ledgerEntries;
        _ledgerCashAfter.Clear();
        _standPayments.Clear();
        _standPapers.Clear();
        foreach (var order in _world.Choreographies)
        {
            if (order.OrganizationId != organization.Id || order.Edition == null && order.SecondSector == null && order.ClubPayment == null) continue;
            _standPayments[order.TransactionId] = order;
            _standPapers[order.ConfirmationHistoryId] = order;
            if (order.ClubPayment is { } subsidy)
            {
                _standPayments[subsidy.Transfer] = order;
                _standPapers[subsidy.Receipt] = order;
            }
            if (order.SecondSector is { } side)
            {
                _standPayments[side.Payment] = order;
                _standPapers[side.Receipt] = order;
                if (side.Deployment is { } used) _standPapers[used.HistoryId] = order;
            }
            if (order.Edition is { } edition)
            {
                _standPayments[edition.Payment] = order;
                _standPapers[new EventId(edition.Receipt)] = order;
            }
            if (order.Cancellation is { } cancelled) _standPapers[cancelled.HistoryId] = order;
            if (order.Outcome is { } outcome) _standPapers[outcome.HistoryId] = order;
        }
        _ledgerFundMoves.Clear();
        var open = 0;
        var restricted = 0m;
        foreach (var fund in _world.RestrictedFunds)
        {
            if (fund.HolderId != organization.Id) continue;
            var balance = 0m;
            foreach (var movement in fund.Movements)
            {
                balance += movement.Kind == FundMovementKind.Credit ? movement.Amount : -movement.Amount;
                _ledgerFundMoves[movement.TransactionId] = new LedgerFundMove(fund, movement, balance);
            }
            if (!fund.IsOpen) continue;
            open++;
            restricted += balance;
        }

        // A balance that dips below zero means some earlier movement of cash was never entered (an older save, for example):
        // the ledger then states amounts and direction only, and no balance is offered.
        var cash = organization.Cash;
        _ledgerCashReconciled = cash >= 0;
        foreach (var entry in _ledgerEntries)
        {
            _ledgerCashAfter[entry.Id] = cash;
            cash -= LedgerCashEffect(entry);
            if (cash < 0) _ledgerCashReconciled = false;
        }
        RefreshCashbookOpening(organization);
        _ledgerFunds.Visible = open > 0;
        _ledgerFunds.Text = open > 0 ? LedgerUi("funds-held", Money(restricted), open) : string.Empty;
    }

    /// <summary>What an entry did to ordinary cash: nothing when it moved a restricted fund, except a restriction being lifted.</summary>
    private decimal LedgerCashEffect(FinancialTransaction entry) =>
        _ledgerFundMoves.TryGetValue(entry.Id, out var move) && move.Movement.Kind != FundMovementKind.Released ? 0m : entry.Amount;

    private string LedgerDirection(FinancialTransaction entry, LedgerFundMove move) => move?.Movement.Kind switch
    {
        FundMovementKind.Credit => LedgerUi("into-fund"),
        FundMovementKind.PurposeSpend => LedgerUi("from-fund"),
        FundMovementKind.OffPurposeSpend => LedgerUi("from-fund-off-purpose"),
        FundMovementKind.Returned => LedgerUi("fund-returned"),
        FundMovementKind.Released => LedgerUi("fund-released"),
        _ => LedgerUi(entry.Amount < 0 ? "from-cash" : "into-cash")
    };

    /// <summary>Where the money stands after the entry: the fund it moved, when this group holds one, and ordinary cash.</summary>
    private string LedgerStanding(FinancialTransaction entry, LedgerFundMove move)
    {
        var lines = new List<string>();
        if (move is not null)
        {
            var purpose = LedgerPurpose(move.Fund.PurposeId);
            lines.Add(move.Fund.Source == FundSource.Allocation && move.Fund.GrantorId is { } grantor
                ? LedgerUi("fund-allocated", OrganizationName(grantor), purpose)
                : LedgerUi("fund-donated", purpose));
            lines.Add(LedgerUi("fund-after", Money(move.BalanceAfter)));
        }
        if (move is not null && move.Movement.Kind != FundMovementKind.Released)
            lines.Add(LedgerUi("cash-unchanged"));
        else if (_ledgerCashReconciled && _ledgerCashAfter.TryGetValue(entry.Id, out var cash))
            lines.Add(LedgerUi("cash-after", Money(cash)));
        return string.Join("\n", lines);
    }

    private string LedgerPurpose(string purposeId) => purposeId switch
    {
        BranchPolicy.AwayTravel => LedgerUi("purpose-travel"),
        BranchPolicy.LocalBanner => LedgerUi("purpose-banner"),
        CommunityEventCatalog.FundingPurpose => LedgerUi("purpose-community"),
        DepotPantry.Appeal => BiographyText("Food drives only","только на продукты"),
        _ => BranchPolicy.PurposeLabel(purposeId)
    };

    /// <summary>
    /// The dated record filed with a payment, where the campaign keeps the two together. Only this group's own typed records
    /// are consulted, and the link is offered only if the group may read the record.
    /// </summary>
    private EventId? LedgerRecordOf(FinancialTransaction entry, OrganizationId group, LedgerFundMove move)
    {
        if (entry.Category == ClubMaterials.Category && StandPayment(group,entry.Id)?.ClubPayment is {} compensation &&
            _simulator.HistoryTextFor(compensation.Receipt,group) != null) return compensation.Receipt;
        if (entry.Category==RecordingMotion.Order && _world.CommunityEvents.Find(e=>
            e.OrganizationId==group && e.Team?.Recording?.Payment==entry.Id) is {} night)
            return _simulator.InterviewFor(group,night.Id)?.Minutes;
        if (entry.Category == AssociationUnion.Category && UnionPayment(group, entry.Id) is { } union &&
            union.Paper() is { } minutes && _simulator.HistoryTextFor(minutes.Id, group) != null)
            return minutes.Id;
        if(entry.Category==BranchRedress.Category && _world.History.FirstOrDefault(e=>BranchRedress.Signed(e) &&
            e.RelatedEntityIds.Contains(entry.Id)) is { } treaty && _simulator.HistoryTextFor(treaty.Id,group)!=null)
            return treaty.Id;
        if(entry.Category==GuestPetition.Category &&
           _world.History.FirstOrDefault(h=>h.Type==GuestPetition.FiledType && h.RestrictedTo?.Contains(group)==true &&
             h.RelatedEntityIds.LastOrDefault()==entry.Id) is { } vote)
            return _simulator.HistoryTextFor(vote.Id,group)!=null ? vote.Id : null;
        if (SectionPayment(group,entry) is { } section && _simulator.HistoryTextFor(section.OrderId(),group)!=null)
            return section.OrderId();
        if (entry.Category is GoodsRun.Cost or GoodsRun.Refund or GoodsRun.Income or GoodsConsignment.Rent or GoodsConsignment.Income && GoodsPayment(group,entry.Id) is { } run)
            return GoodsReceiptId(run,entry.Id);
        if (StandPayment(group, entry.Id)?.SecondSector is { } side && side.Payment == entry.Id)
            return _simulator.HistoryTextFor(side.Receipt, group) != null ? side.Receipt : null;
        if (StandPayment(group, entry.Id)?.Edition is { } edition && edition.Payment == entry.Id)
        {
            var receipt = new EventId(edition.Receipt);
            return _simulator.HistoryTextFor(receipt, group) != null ? receipt : null;
        }
        if (_world.Nations is {} series && series.Organizer==group && series.Transfer==entry.Id) return series.Record;
        var filed = move?.Movement.HistoryId
            ?? _world.ClubTransitions.FirstOrDefault(t=>t.Federation?.TransactionId==entry.Id &&
                entry.Source==group.Value.ToString())?.Federation?.SubmissionId
            ?? _world.ExpensePayments.FirstOrDefault(item => item.OrganizationId == group && item.TransactionId == entry.Id)?.HistoryId
            ?? _world.HeadquartersCharges.FirstOrDefault(item => item.OrganizationId == group && item.TransactionId == entry.Id)?.HistoryId
            ?? _world.MatchdayPlans.FirstOrDefault(item => item.OrganizationId == group && item.TransactionId == entry.Id)?.ConfirmationHistoryId
            ?? _world.MatchdayPlans.FirstOrDefault(item => item.OrganizationId == group
                && item.Cancellation?.RefundTransactionId == entry.Id)?.Cancellation?.HistoryId
            ?? _world.Choreographies.FirstOrDefault(item => (item.OrganizationId == group && item.TransactionId == entry.Id)
                || (item.Partner is { } partner && partner.OrganizationId == group && partner.TransactionId == entry.Id))?.ConfirmationHistoryId
            ?? _world.FanzineIssues.FirstOrDefault(item => item.OrganizationId == group && item.TransactionId == entry.Id)?.HistoryId
            ?? _world.ChantPlans.FirstOrDefault(item => item.OrganizationId == group && item.TransactionId == entry.Id)?.ConfirmationHistoryId
            ?? _world.CommunityEvents.FirstOrDefault(item => item.OrganizationId == group && item.TransactionId == entry.Id)?.SchedulingHistoryId
            ?? _world.InternationalPrograms.FirstOrDefault(item=>item.OrganizerId==group && item.Shield?.Payment==entry.Id)?.Shield?.Entry
            ?? _world.InternationalPrograms.FirstOrDefault(item=>item.OrganizerId==group && item.Festival?.Debit==entry.Id)?.Festival?.Invitation
            ?? _world.InternationalPrograms.FirstOrDefault(item => item.OrganizerId == group && item.TransactionId == entry.Id)?.AgreementHistoryId;
        return filed is { } id && _simulator.HistoryTextFor(id, group) is not null ? id : (EventId?)null;
    }

    private string LedgerUi(string key, params object[] args) => LocalText(LedgerText, key, args);

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> LedgerText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["funds-held"] = ("Held apart in restricted funds: {0} · open funds: {1}", "Целевые средства вне кассы: {0} · открытых фондов: {1}"),
            ["into-cash"] = ("Received into ordinary cash", "Поступило в кассу"),
            ["from-cash"] = ("Paid out of ordinary cash", "Выплачено из кассы"),
            ["into-fund"] = ("Received into a restricted fund", "Поступило в целевой фонд"),
            ["from-fund"] = ("Paid from a restricted fund", "Оплачено из целевого фонда"),
            ["from-fund-off-purpose"] = ("Paid from a restricted fund, off its purpose", "Оплачено из целевого фонда не по назначению"),
            ["fund-returned"] = ("Returned from a restricted fund to the grantor", "Возвращено из целевого фонда тем, кто выделил деньги"),
            ["fund-released"] = ("Released from a restricted fund into ordinary cash", "Переведено из целевого фонда в кассу"),
            ["fund-allocated"] = ("Restricted fund: allocated by {0} for {1}", "Целевой фонд: выделено группой «{0}» — {1}"),
            ["fund-donated"] = ("Restricted fund: members' donations for {0}", "Целевой фонд: пожертвования участников — {0}"),
            ["fund-after"] = ("Fund balance after this entry: {0}", "В фонде после операции: {0}"),
            ["cash-after"] = ("Ordinary cash after this entry: {0}", "В кассе после операции: {0}"),
            ["cash-unchanged"] = ("Ordinary cash unchanged.", "Касса не изменилась."),
            ["purpose-travel"] = ("away travel", "выезды"),
            ["purpose-banner"] = ("a local banner", "местный баннер"),
            ["purpose-community"] = ("community events", "общие события"),
            ["open-record"] = ("Open the filed record", "Открыть запись в архиве"),
            ["category-dues"] = ("Membership dues", "Членские взносы"),
            ["category-fundraising"] = ("Restricted fundraising", "Целевой сбор"),
            ["category-allocation"] = ("Branch allocation (restricted)", "Целевые средства отделению"),
            ["category-allocation-received"] = ("Restricted allocation received", "Получены целевые средства"),
            ["category-fund-spending"] = ("Restricted fund spending", "Расход из целевого фонда"),
            ["category-off-purpose"] = ("Restricted funds spent off purpose", "Целевые средства не по назначению"),
            ["category-returned"] = ("Allocation returned at split", "Возврат целевых средств при выходе"),
            ["category-released"] = ("Restriction released at split", "Снятие ограничения при выходе")
        };

    private string LedgerCategoryText(string category) => category switch
    {
        ReadingRoom.SurveyCharge => BiographyText("Room survey","Обследование зала"),
        ReadingRoom.Pledge => BiographyText("Restoration deposit","Резерв на ремонт зала"),
        ReadingRoom.Refund => BiographyText("Restoration refund","Возврат средств на ремонт"),
        ReadingRoom.Contract => BiographyText("Room renovation","Ремонт зала"),
        SupporterTrust.Fund => BiographyText("Club preservation deposit","Фонд клуба · взнос группы"),
        SupporterTrust.Returned => BiographyText("Club preservation refund","Фонд клуба · возврат взноса"),
        GateContribution.Category => BiographyText("Licence · ticket income","Лицензия · билетная выручка"),
        "Federation licensing review" => BiographyText("Federation review","Заявка в федерацию"),
        SupporterTrust.Licence => BiographyText("Club licence","Лицензия клуба"),
        SupporterTrust.Equity => BiographyText("Cooperative share","Пай кооператива"),
        RecordingMotion.Order => BiographyText("Interview supplies","Материалы для интервью"),
        CrewJob.Bought => BiographyText("Event supplies","Материалы для встречи"),
        GroundTransfer.Filing => BiographyText("Heritage application","Заявка на сохранение трибуны"),
        GroundTransfer.Transfer => BiographyText("Archive plate","Выкуп таблички"),
        GroundTransfer.Conservation => BiographyText("Gate conservation","Сохранение ворот"),
        GroundTransfer.Publication => BiographyText("Sector anniversary","Годовщина сектора"),
        SectionPrint.DebitType => BiographyText("Section display","Показ секции"),
        GoodsRun.Cost => BiographyText("Club goods","Атрибутика"),
        GoodsRun.Refund => BiographyText("Unfinished goods","Возврат за тираж"),
        GoodsRun.Income => BiographyText("Member purchase","Покупка участника"),
        GoodsConsignment.Rent=>BiographyText("Shelf rent","Аренда полки"),
        GoodsConsignment.Income=>BiographyText("Shop proceeds","Выручка из лавки"),
        GoodsConsignment.ArtistPay=>BiographyText("Artist royalty","Доля автора"),
        GoodsConsignment.ShopPay=>BiographyText("Shop commission","Доля лавки"),
        SecondSectorPrint.Category => BiographyText("Second sector", "Второй сектор"),
        ClubMaterials.Category => BiographyText("Club reimbursement", "Возмещение от клуба"),
        StandEdition.Category => BiographyText("Stand programme", "Программа показа"),
        ChoreographyCatalog.LedgerCategory => Ui("ledger-display"),
        HarbourReturn.Account => BiographyText("Return to Harbour Field","Возвращение на Harbour Field"),
        InterruptedSeason.RemovalAccount => BiographyText("Temporary supporters’ room","Переезд объединения"),
        InterruptedSeason.ShareAccount => BiographyText("Mill Yard reservation","Аренда Mill Yard"),
        MatchGrant.Account => BiographyText("Matchday reimbursement","Возмещение за матч"),
        GuestPetition.Category => BiographyText("Guest allocation · filing fee","Гостевая квота · сбор за заявку"),
        "Away travel" => Ui("ledger-travel"),
        MatchdayPlanCancellation.RefundLedgerCategory => BiographyText("Away travel refund", "Возврат за выезд"),
        "Matchday preparation" => Ui("ledger-preparation"),
        "Organizational expense" => Ui("ledger-group-expense"),
        DepotPantry.Account => BiographyText("Grocery delivery","Доставка продуктов"),
        PrintResidency.Account => BiographyText("Guest lodging","Жильё для гостя"),
        SupporterFestival.Category => BiographyText("Festival venue hire","Аренда площадки для встречи"),
        NationsCup.Account => NationsName(),
        InvitationShield.Account => ShieldTitle(),
        PortTerms.Purpose => BiographyText("Licence grant","Взнос на лицензию"),
        PortRegistration.Purpose => BiographyText("Club registration","Регистрация клуба"),
        HarbourLease.Purpose => BiographyText("Ground lease grant","Взнос на аренду поля"),
        "International program" => Ui("matchday-exchange-arrangement"),
        HeadquartersCatalog.LedgerCategory => PremisesCopy("Headquarters", "Помещение штаба"),
        BannerCatalog.LedgerCategory => BiographyText("Banner", "Изготовление баннера"),
        BannerRestoration.LedgerCategory => FanzineCopy("Banner restoration", "Реставрация баннера"),
        FanzineCatalog.LedgerCategory => FanzineCopy("Fanzine printing", "Печать фанзина"),
        ChantCatalog.LedgerCategory => BiographyText("Chant rehearsal", "Репетиция заряда"),
        GroupService.Expense => BiographyText("Anniversary booklet", "Юбилейный сборник"),
        ArchiveCustody.Expense => BiographyText("Programme facsimile", "Копия программки"),
        ArchiveVisit.Account => BiographyText("Reading room travel","Поездка читальни"),
        YearbookImprint.Account => BiographyText("Yearbook printing","Печать ежегодника"),
        CommunityEventCatalog.LedgerCategory => BiographyText("Community event", "Событие группы"),
        BranchRedress.Category => BiographyText("Separation settlement","Расчёт после отделения"),
        RelationshipIcebergPolicy.LedgerCategory => BiographyText("Relations", "Отношения"),
        CampaignSimulator.OperatingCostLedgerCategory => Ui("ledger-operations"),
        "Fan ID registration" => BiographyText("Fan ID registration","Регистрация Fan ID"),
        AssociationUnion.Category => BiographyText("Merger transfer","Перевод при объединении"),
        BranchPolicy.RemittanceCategory => BiographyText("Branch remittance", "Отчисления в штаб"),
        BranchPolicy.GrantCategory => BiographyText("Branch grant", "Помощь отделению"),
        "Membership dues" => LedgerUi("category-dues"),
        "Restricted fundraising" => LedgerUi("category-fundraising"),
        "Branch allocation (restricted)" => LedgerUi("category-allocation"),
        "Restricted allocation received" => LedgerUi("category-allocation-received"),
        "Restricted fund spending" => LedgerUi("category-fund-spending"),
        "Restricted funds spent off purpose" => LedgerUi("category-off-purpose"),
        "Allocation returned at split" => LedgerUi("category-returned"),
        "Restriction released at split" => LedgerUi("category-released"),
        _ => category
    };

    private string LedgerCounterparty(FinancialTransaction transaction, OrganizationId organization)
    {
        if (transaction.Category == ClubMaterials.Category && StandPayment(organization, transaction.Id) is {} covered)
            return _world.Clubs[_world.Organizations[organization].ClubId].Name+" · "+PaidPrintSubject(covered);
        if(transaction.Category is PortTerms.Purpose or HarbourLease.Purpose &&
            Guid.TryParse(transaction.Destination,out var portClub) && _world.Clubs.TryGetValue(new(portClub),out var local))
            return local.Name;
        if(transaction.Category==PortRegistration.Purpose && _world.PortRegistrations.Find(r=>r.Payment==transaction.Id) is {} fee)
            return _world.Clubs[fee.Club].Name;
        if (transaction.Category==ArchiveVisit.Account) return BiographyText("Berlin – Novopolotsk","Берлин – Новополоцк");
        if (transaction.Category==YearbookImprint.Account) return BiographyText("Programme press","Типография программок");
        if (transaction.Category==HarbourReturn.Account) return "Harbour Field";
        if (transaction.Category==InterruptedSeason.RemovalAccount)
            return BiographyText("Millhaven reading room","Читальня в Миллхейвене");
        if (transaction.Category==InterruptedSeason.ShareAccount) return InterruptedSeason.Yard.Name;
        if (transaction.Category==MatchGrant.Account)
            return transaction.Source=="Travel donations" ? BiographyText("Travel donations","Сбор на выезд") : BiographyText("Banner donations","Сбор на баннер");
        if (SectionPayment(organization,transaction) is { } section)
            return SectionTitle(section.Game)+"   /   "+MatchDate(section.Day);
        if (transaction.Category is GoodsRun.Cost or GoodsRun.Refund or GoodsRun.Income or GoodsConsignment.Rent or GoodsConsignment.Income)
            return GoodsPayment(organization,transaction.Id) is { } product ? GoodsLabel(product) : LedgerCategoryText(transaction.Category);
        if (transaction.Category==RecordingMotion.Order)
        {
            var night=_world.CommunityEvents.Find(e=>e.OrganizationId==organization && e.Team?.Recording?.Payment==transaction.Id);
            return night==null ? LedgerCategoryText(transaction.Category) :
                CommunityEventName(night.Kind)+" · "+MatchDate(night.EventDate);
        }
        if (transaction.Category==CrewJob.Bought)
        {
            var job=_world.CommunityEvents.Where(e=>e.OrganizationId==organization && e.Team!=null)
                .SelectMany(e=>e.Team!.Jobs).FirstOrDefault(j=>j.Materials==transaction.Id);
            return job==null ? LedgerCategoryText(transaction.Category) : CrewTitle(job.Task)+" · "+CharacterName(job.Worker)
                +(job.Appeal is {} call ? " · "+DivisionCallName(call) : "");
        }
        if (transaction.Category == SecondSectorPrint.Category)
            return StandPayment(organization, transaction.Id)?.SecondSector is { } side
                ? SectorPrintLabel(side) : LedgerCategoryText(transaction.Category);
        if (transaction.Category=="Fan ID registration") return BiographyText("Stadium office","Касса стадиона");
        if (transaction.Category == StandEdition.Category && StandPayment(organization, transaction.Id)?.Edition is { } edition)
            return EditionName(edition.Programme);
        var counterparty = transaction.Source == organization.Value.ToString() ? transaction.Destination : transaction.Source;
        if (transaction.Category is BranchPolicy.RemittanceCategory or BranchPolicy.GrantCategory or AssociationUnion.Category)
        {
            // Preserve the name on the original posting even if a chapter later changes name or splits.
            var outgoing = transaction.Amount < 0;
            var prefix = transaction.Category + (outgoing ? " to " : " from ");
            if (counterparty.StartsWith(prefix, StringComparison.Ordinal))
                return (outgoing ? BiographyText("To · ", "Кому · ") : BiographyText("From · ", "От кого · ")) + counterparty[prefix.Length..];
        }
        if (!_russian) return counterparty;
        if (transaction.Category == ChantCatalog.LedgerCategory && _world.ChantPlans.FirstOrDefault(c =>
                c.OrganizationId == organization && c.TransactionId == transaction.Id) is { } chant)
            return ChantName(chant.MotifId, chant.MotifName);
        if (transaction.Category == GroupService.Expense) return "Юбилейный сборник";
        if (transaction.Category == ArchiveCustody.Expense) return "Копия программки";
        if (transaction.Category == CommunityEventCatalog.LedgerCategory && _world.CommunityEvents.FirstOrDefault(e =>
                e.OrganizationId == organization && e.TransactionId == transaction.Id) is { } activity)
            return activity.Name == CommunityEventCatalog.Find(activity.Kind).Name ? CommunityEventName(activity.Kind) : activity.Name;
        if (transaction.Category==BranchRedress.Category &&
            _world.History.FirstOrDefault(e=>BranchRedress.Signed(e) && e.RelatedEntityIds.Contains(transaction.Id)) is { } treaty)
            return OrganizationName(new(treaty.RelatedEntityIds.ElementAt(transaction.Amount>0?0:1)));
        if (transaction.Category == RelationshipIcebergPolicy.LedgerCategory)
        {
            foreach (var (prefix, translation) in new[] { ("Inquiries about ", "Сбор сведений о группе "),
                ("Open meeting with ", "Открытая встреча с группой "), ("Second source about ", "Второй источник о группе ") })
                if (counterparty.StartsWith(prefix, StringComparison.Ordinal)) return translation + counterparty[prefix.Length..];
        }
        if (transaction.Category == "Membership dues" && counterparty == "Members") return "Участники группы";
        if (transaction.Category == HeadquartersCatalog.LedgerCategory && _world.HeadquartersCharges.FirstOrDefault(item =>
                item.OrganizationId == organization && item.TransactionId == transaction.Id) is { } charge)
            return charge.Kind switch
            {
                HeadquartersChargeKind.Deposit => "Залог за помещение",
                HeadquartersChargeKind.WeeklyRent => $"Аренда за неделю с {OverviewDate(charge.DueOn)}",
                HeadquartersChargeKind.DepositRefund => "Возврат залога",
                HeadquartersChargeKind.FitOut => "Обустройство помещения",
                _ => counterparty
            };
        if (transaction.Category == DepotPantry.Account) return "Пункт помощи в Калиновке";
        if (transaction.Category == PrintResidency.Account) return "Жильё для печатника из Нортпорта";
        if (transaction.Category == SupporterFestival.Category) return "Площадка у стадиона";
        if (transaction.Category == "Federation licensing review") return "Комиссия по лицензированию";
        if (transaction.Category == NationsCup.Account) return "Заявка на Кубок трёх сборных";
        if (transaction.Category == InvitationShield.Account) return "Заявка на суперкубок";
        if (transaction.Category == "International program" && _world.InternationalPrograms.FirstOrDefault(item =>
                item.OrganizerId == organization && item.TransactionId == transaction.Id) is { } program)
            return program.PartnerId is { } partner
                ? ExchangeUi(program.Kind == InternationalProgramKind.VisitAbroad ? "ledger-visit" : "ledger-host", OrganizationName(partner))
                : ExchangeUi("national-action");
        if (transaction.Category == CampaignSimulator.OperatingCostLedgerCategory)
            return transaction.Destination == "Season register and member cards" ? "Сезонная опись и членские билеты" : Ui("ledger-operations-recurring");
        if (transaction.Category == ChoreographyCatalog.LedgerCategory && _world.Choreographies.FirstOrDefault(item =>
                item.TransactionId == transaction.Id || item.Partner?.TransactionId == transaction.Id) is { } display)
            return LayoutName(display.LayoutId, display.LayoutLabel) +
                (display.Cancellation is { } cancelled ? " · " + DisplayCalledOff(cancelled) : string.Empty);
        if(transaction.Category==GuestPetition.Category)
            return BiographyText("Host ticket office","Билетная служба хозяев");
        if (transaction.Category is "Away travel" or "Matchday preparation"
            && _world.MatchdayPlans.FirstOrDefault(item => item.TransactionId == transaction.Id) is { } plan)
            return OptionLabel(plan.OptionId);
        return counterparty;
    }

    private void RefreshArchiveYears()
    {
        _archiveYear.Clear();
        _archiveYear.AddItem(Ui("archive-all-years"), 0);
        foreach (var year in _archiveEntries.Select(entry => entry.Date.Year).Distinct().OrderDescending())
            _archiveYear.AddItem(year.ToString(CultureInfo.InvariantCulture), year);
        _archiveYear.Select(Math.Max(0, _archiveYear.GetItemIndex(_archivePreferredYear)));
        _archivePreferredYear = _archiveYear.GetSelectedId();
        // RefreshHistory calls this once each time it re-reads the observer's records, which is when the news desk goes stale.
        RefreshNewsDesk();
    }

    /// <summary>Searches only records already authorized for the current observer.</summary>
    private void ConnectArchiveKeyboard()
    {
        _archiveSearch.TextSubmitted += _ =>
        {
            if (_archiveMatches.Count > 0) _historyList.GrabFocus();
        };
        _historyList.GuiInput += input =>
        {
            if (input is not InputEventKey { Pressed: true } key) return;
            if (key.Keycode == Key.Escape)
            {
                _historyList.AcceptEvent();
                _archiveSearch.GrabFocus();
                _archiveSearch.SelectAll();
            }
        };
        _archiveFile.GuiInput += input =>
        {
            if (input is not InputEventKey { Pressed: true, Keycode: Key.Escape }) return;
            _archiveFile.AcceptEvent();
            _historyList.GrabFocus();
        };
    }

    private void ApplyArchiveFilter()
    {
        var year = _archiveYear.GetSelectedId();
        var query = _archiveSearch.Text.Trim();
        var interval=TimelineFilter.Interval(query);
        _clearArchiveFilters.Visible = _pinnedOnly || year != 0 || query.Length > 0 || _chronicleFocus.Active;
        var dated = DateOnly.TryParseExact(query, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var queryDate);
        _archiveMatches.Clear();
        var selectedMatch = -1;
        for(int ordinal=0;ordinal<_archiveEntries.Count;ordinal++)
        {
            int index=_chronicleFocus.Oldest ? _archiveEntries.Count-1-ordinal : ordinal;
            var entry = _archiveEntries[index];
            if (_pinnedOnly && !_visiblePins.Contains(entry.Id)) continue;
            if(!_chronicleFocus.Includes(entry,_chronicle)) continue;
            if(interval is { } span && (entry.Date<span.Start || entry.Date>span.End)) continue;
            if (year != 0 && entry.Date.Year != year) continue;
            if (dated && entry.Date != queryDate) continue;
            if (interval==null && !dated && query.Length > 0 && !entry.Text.Contains(query, StringComparison.OrdinalIgnoreCase)
                && (entry.Type != StandEdition.Ordered || !entry.Type.Contains(query, StringComparison.OrdinalIgnoreCase))
                && !ArchiveKind(entry.Type).Contains(query, StringComparison.OrdinalIgnoreCase)
                && !ArchiveText(entry).Contains(query, StringComparison.OrdinalIgnoreCase)) continue;
            if (entry.Id == _archiveEntryId) selectedMatch = _archiveMatches.Count;
            _archiveMatches.Add(index);
        }
        _archivePage = Math.Max(0, selectedMatch) / ArchivePageSize;
        DisplayArchivePage(Math.Max(0, selectedMatch) % ArchivePageSize);
    }

    private void StepArchivePage(int direction)
    {
        _archivePage += direction;
        DisplayArchivePage(0);
        if (_historyList.ItemCount > 0)
            ShowArchiveEntry(ArchiveIndexAt(0));
    }

    private void DisplayArchivePage(int selection)
    {
        _historyList.Clear();
        var first = _archivePage * ArchivePageSize;
        var end = Math.Min(first + ArchivePageSize, _archiveMatches.Count);
        for (var position = first; position < end; position++)
        {
            var index = _archiveMatches[position];
            var entry = _archiveEntries[index];
            var text = ArchiveText(entry);
            var summary = text.Split('\n', 2)[0];
            var row = _historyList.AddItem($"{FormatDate(entry.Date)}  ·  {ArchiveKind(entry.Type)}  |  {summary}");
            _historyList.SetItemMetadata(row, index);
            _historyList.SetItemTooltip(row, text);
        }
        var shown = _archiveMatches.Count;
        var lineHeight = _historyList.GetThemeFont("font").GetHeight(_historyList.GetThemeFontSize("font_size"))
            + _historyList.GetThemeConstant("v_separation");
        var pageRows = Math.Clamp(end - first, 3, 9);
        _historyList.CustomMinimumSize = new Vector2(0, pageRows * lineHeight + 20);
        _archivePrevious.Visible = _archiveNext.Visible = shown > ArchivePageSize;
        _archivePrevious.Disabled = first == 0;
        _archiveNext.Disabled = end == shown;
        _archiveCount.Text = shown > ArchivePageSize
            ? Ui("archive-range", first + 1, end, shown)
            : shown == _archiveEntries.Count ? Ui("archive-count", shown) : Ui("archive-filtered-count", shown, _archiveEntries.Count);
        if (shown == 0)
        {
            var empty = _pinnedOnly && _visiblePins.Count == 0 && _archiveEntries.Count > 0
                ? BiographyText("Select All records and bookmark an open document.",
                    "Нажмите «Все записи» и добавьте открытый документ в закладки.")
                : _archiveEntries.Count == 0 ? Ui("archive-empty") : Ui("archive-no-match");
            _historyList.SetItemSelectable(_historyList.AddItem(empty), false);
            ShowArchiveEntry(_archiveEntries.Count, remember: false);
        }
        else
        {
            _historyList.Select(selection);
            _historyList.EnsureCurrentIsVisible();
            ShowArchiveEntry(ArchiveIndexAt(selection), remember: false);
        }
    }

    private int ArchiveIndexAt(int row) =>
        _historyList.GetItemMetadata(row) is { VariantType: Variant.Type.Int } index ? index.AsInt32() : row;

    /// <summary>"FixtureResult" → "Fixture result": the record's own type, spaced for reading.</summary>
    private string ArchiveKind(string type) => type switch
    {
        PortReview.Open=>BiographyText("Exchange licence hearing","Рассмотрение лицензий"),
        PortReview.Paid=>BiographyText("Restricted licence grant","Целевой взнос на лицензию"),
        PortReview.Retained=>BiographyText("Club restructuring","Реструктуризация клуба"),
        PortReview.Combined=>BiographyText("Club merger","Объединение клубов"),
        PortReview.Closed=>BiographyText("Club insolvency","Банкротство клуба"),
        PortRegistration.Registered=>BiographyText("New club registration","Регистрация нового клуба"),
        HarbourLease.Closed=>BiographyText("Club dissolved","Клуб распущен"),
        HarbourLease.Opened or HarbourLease.Assessed or HarbourLease.Paid or HarbourLease.Extended=>
            BiographyText("Ground lease","Аренда поля"),
        OfficialStatement.Reply => BiographyText("Official reply", "Ответ группы"),
        OfficialStatement.Published => BiographyText("Official statement", "Заявление группы"),
        "InquiryMade" => BiographyText("First account","Первое сообщение"),
        "ClaimChecked" => BiographyText("Independent check","Независимая проверка"),
        "ClaimQuestioned" => BiographyText("Direct question","Прямой вопрос"),
        "OpenMeetingHeld" => BiographyText("Open meeting held","Открытая встреча"),
        "ObligationMissed" => BiographyText("Repayment missed","Просрочка возврата"),
        "ObligationSettled" => BiographyText("Advance repaid","Аванс возвращён"),
        "CooperationRequested" => BiographyText("Request for an advance","Просьба об авансе"),
        StandRelief.Opened or StandRelief.Reviewed or StandRelief.Deferred or StandRelief.Ended => DutyHeading(type),
        CupRuling.Issued => BiographyText("Cup registration on hold","Пауза в заявках на кубок"),
        CupRuling.Elapsed or CupRuling.Restored => BiographyText("Cup registration reopened","Допуск к кубку"),
        DebateEntry.Depot => BiographyText("Joint depot shift","Общая смена у депо"),
        DebateEntry.Kind => BiographyText("Programme byline","Подпись под отчётом"),
        GoodsThanks.Evidence => BiographyText("Volunteer gift","Подарок добровольцу"),
        FoodCall.Opened => BiographyText("Food drive pledges","Обещанные взносы"),
        FoodCall.Closed => BiographyText("Food drive decision","Сверка взносов"),
        "FundraiserHeld" => BiographyText("Member collection","Целевой сбор"),
        "DepotCrisisAnnounced" => BiographyText("Depot funding dispute", "Спор о финансировании депо"),
        "DepotServiceDisrupted" => BiographyText("Depot closure", "Закрытие депо"),
        "DepotHearingRequested" => BiographyText("Hearing request", "Заявка на слушания"),
        "DepotMutualAidAgreed" => BiographyText("Shared travel contract", "Совместный проезд"),
        "DepotRecoveryStarted" => BiographyText("Limited service", "Частичное движение"),
        "DepotServiceStabilized" => BiographyText("Full service", "Движение восстановлено"),
        "DepotHearingHeld" => BiographyText("Depot hearing minutes", "Протокол слушаний по депо"),
        DepotPantry.Booked or DepotPantry.Delivered => PantryTitle(type),
        GateCollection.Record => BiographyText("A collection in two cities","Сбор в двух городах"),
        HomeMandate.Evidence => BiographyText("Home booking vote","Голосование по домашним заявкам"),
        LetterVote.Evidence => BiographyText("Decision on future readings","Решение о совместных чтениях"),
        TwinEdition.Opened or TwinEdition.Done => BiographyText("Letters between stands","Письма между трибунами"),
        PrintLesson.Type => BiographyText("Print credits","Редакторы выпуска"),
        GuestShow.Permit or GuestShow.Published or GuestShow.Missed => GuestPrintTitle(type),
        GroupMark.Evidence => BiographyText("Vote on printing mark","Голосование по знаку группы"),
        PrintResidency.Began or PrintResidency.Stayed or PrintResidency.Left => PrintStayTitle(type),
        MillhavenArchive.Evidence => BiographyText("Reading room application","Заявка в читальню"),
        YearbookImprint.Evidence => BiographyText("Yearbook vote","Голосование по ежегоднику"),
        "BoycottResolved" => BiographyText("Attendance boycott","Итоги бойкота"),
        "BoycottVote" => BiographyText("Boycott vote","Голосование о бойкоте"),
        ArchiveVisit.Invite or ArchiveVisit.Decision or ArchiveVisit.Report=>BiographyText("Archive exchange","Встреча архивистов"),
        ArchiveLetter.Evidence => BiographyText("Reading room letters","Письма из читальни"),
        MillhavenDesk.Evidence => BiographyText("Reading room · Ferrybank edition","Читальня · выпуск о Ferrybank"),
        MillhavenDesk.Reply => BiographyText("Letter to the reading room","Письмо в читальню"),
        MillhavenLetter.Evidence => BiographyText("A letter from Millhaven","Письмо из Миллхейвена"),
        HarbourReturn.Evidence => BiographyText("Home programme","Возвращение на своё поле"),
        CupSlot.Switch => BiographyText("Harbour Cup · Saturday date","Кубок гавани · перенос на субботу"),
        CupSlot.Ticket => BiographyText("Train tickets reissued","Переоформление билетов на поезд"),
        InterruptedSeason.Halt => BiographyText("Harbour Cup suspended","Кубок гавани приостановлен"),
        InterruptedSeason.Backing => BiographyText("Mill Yard reserved","Аренда Mill Yard"),
        InterruptedSeason.Return => BiographyText("Harbour Cup rescheduled","Новые даты Кубка гавани"),
        CoastAgreement.Source => BiographyText("Two Coasts agreement","Соглашение «Два берега»"),
        NationalInstitutionalProfile.Source => BiographyText("World chronicle","Хроника мира"),
        GateDiscussion.Type => BiographyText("Reading the ruling","Обсуждение решения"),
        AccessInquiry.Opened => BiographyText("Stadium consultation", "Обсуждение правил входа"),
        AccessInquiry.Submission => BiographyText("Supporter report", "Обращение группы"),
        AccessInquiry.Adopted => BiographyText("Association ruling", "Решение ассоциации"),
        AccessInquiry.Applied => BiographyText("Stadium rules in force", "Правила вступили в силу"),
        _ when SeasonOffice.IsOrder(type) || SeasonOffice.IsReview(type) || SeasonOffice.IsOutcome(type) => OfficeKind(type),
        "ChantRehearsalConfirmed" => BiographyText("Chant rehearsal confirmed","Репетиция заряда оплачена"),
        "ChantPerformance" => BiographyText("Chant performance","Заряд на трибуне"),
        "ChantTraditionEstablished" => BiographyText("Chant tradition established","Новая традиция трибуны"),
        "ChantTraditionRevived" => BiographyText("Chant tradition revived","Возвращение заряда"),
        MatchChronicle.Link => BiographyText("Two generations on the stand","Два поколения на трибуне"),
        StandHandover.Invitation => BiographyText("A lesson from the stand", "Урок у старших"),
        StandHandover.Followup => BiographyText("An apprentice returns", "Ученик вернулся"),
        ArchivePrint.Lent => BiographyText("Print on loan","Снимок на временном хранении"),
        ArchivePrint.Recalled => BiographyText("Print returned","Возврат снимка"),
        StandInterview.FiledKind => BiographyText("Private testimony","Личное свидетельство"),
        StandHandover.Taught => BiographyText("Apprentice lesson", "Занятие с наставником"),
        DepotPlacement.Outward => BiographyText("Temporary move","Временный переезд"),
        DepotPlacement.Homeward => BiographyText("Back at the depot","Возвращение в депо"),
        LeavingContact.Thanks => BiographyText("Workshop farewell","Благодарность за смену"),
        PracticeConversation.Evidence => BiographyText("First shift review","Разбор первой смены"),
        CampaignSimulator.NpcIntroductionType => BiographyText("Meeting after the match", "Знакомство после матча"),
        VolunteerEvening.Invited => BiographyText("Invitation to the stand", "Приглашение на трибуну"),
        VolunteerEvening.Signed => BiographyText("New volunteer", "Новая подпись"),
        VolunteerEvening.Absent => BiographyText("Roll unchanged", "Список без изменений"),
        "NpcLeaderSteppedBack" => BiographyText("End of tenure", "Сложение полномочий"),
        CampaignSimulator.NpcSupporterDutyType => BiographyText("Matchday duty", "Дежурство на матче"),
        CampaignSimulator.NpcSupporterRoleType => BiographyText("New responsibility", "Новая роль в группе"),
        ClubInvitations.Contact or ClubInvitations.Attendance or ClubInvitations.Wait or ClubInvitations.FollowUp =>
            BiographyText("Competing invitations", "Приглашения от разных групп"),
        IndependentRole.Chosen => BiographyText("Apprentice choice","Выбор ученика"),
        IndependentRole.Earned => BiographyText("Independent practice","Своя практика"),
        StandHandover.Proposed => BiographyText("Apprentice nomination", "Кандидатура ученика"),
        StandHandover.Lapsed => BiographyText("Missed apprenticeship review", "Встреча не состоялась"),
        _ when LifeChapter.IsRecord(type) => BiographyText("Collection project","Проект музея"),
        GroupService.Source => BiographyText("Years on the terrace", ServiceTitleRu),
        AnniversaryEdition.Shown => BiographyText("Anniversary presentation","Юбилейный показ"),
        AnniversaryEdition.Missed => BiographyText("Presentation fell through","Показ сорвался"),
        GroupService.Paid => BiographyText("Anniversary booklet", "Юбилейный сборник"),
        GroupService.Taught => BiographyText("Passing on experience", "Передача опыта"),
        AssociationMinute.RoomWarning => BiographyText("Room lost", "Потеря помещения"),
        AssociationMinute.RoomWalkout => BiographyText("Committee split", "Раскол в группе"),
        AssociationMinute.RoomVacancy => BiographyText("Vacant office", "Некому возглавить группу"),
        AssociationMinute.RoomRecovery => BiographyText("Shared work resumed", "Снова вместе"),
        AssociationMinute.DuesBreak => BiographyText("Contributions suspended", "Взносы приостановлены"),
        AssociationMinute.DuesReturn => BiographyText("Contributions resumed", "Сбор взносов возобновлён"),
        StandReturn.Source => BiographyText("Two returning supporters", "Повторная встреча"),
        StandReturn.Trained => BiographyText("Joint practice", "Совместная практика"),
        StandReturn.Closer => BiographyText("Growing trust", "Рост доверия"),
        StandReturn.Missed => BiographyText("Missed assignment", "Сорванное поручение"),
        ArchiveCustody.Found => BiographyText("Programme rediscovered", "Найдена программка"),
        ArchiveCustody.Paid => BiographyText("Programme facsimile", "Копия программки"),
        ArchiveCustody.Taught => BiographyText("Programme handover", "Передача программки"),
        ArchiveCustody.Lost => BiographyText("Missed lesson", "Занятие сорвалось"),
        "EventTriggered" => BiographyText("Event triggered", "Событие кампании"),
        "EventResolved" => BiographyText("Event resolved", "Принятое решение"),
        "EventSuperseded" => BiographyText("Event superseded", "Вопрос снят"),
        AssociationUnion.Accepted=>BiographyText("Associations merged","Объединение групп"),
        AssociationUnion.Refused=>BiographyText("Union declined","Отказ от объединения"),
        OrganizationLifecycle.DissolvedHistoryType=>BiographyText("Association dissolved","Группа распущена"),
        OrganizationLifecycle.RevivedHistoryType=>BiographyText("Association reconvened","Новый созыв группы"),
        BranchRedress.Full or BranchRedress.Half => BiographyText("Separation dispute settled","Соглашение после отделения"),
        "OrganizationRelationshipChanged" => BiographyText("Group relations","Отношения групп"),
        "ChoreographyProposalAccepted" => BiographyText("Joint display agreed","Совместный показ согласован"),
        "ChoreographyProposalDeclined" => BiographyText("Joint display declined","Отказ от совместного показа"),
        LocalAllocation.HistoryType => BiographyText("League ticket allocation","Билетные квоты лиги"),
        LocalCharter.HistoryType => BiographyText("Founding charter", "Учредительная запись"),
        StandSchool.HistoryType => BiographyText("Organizer training", "Подготовка организатора"),
        "FinancialReview" => BiographyText("Financial review", "Акт ревизии"),
        "FinancialReviewFinding" => BiographyText("Review finding", "Нецелевой расход"),
        "BranchBudgetAllocated" => BiographyText("Branch funding","Финансирование отделения"),
        "BranchIndependenceNotBacked" => BiographyText("Separation declined","Отказ от отделения"),
        "LeadershipDecisionOpened" => BiographyText("Leadership review","Обсуждение руководства"),
        CharterMotion.Adopted => BiographyText("Charter vote passed","Изменение устава одобрено"),
        CharterMotion.Declined => BiographyText("Charter vote lost","Изменение устава отклонено"),
        CharterMotion.Lapsed => BiographyText("Charter amendment lapsed","Изменение устава отменено"),
        CharterMotion.Applied => BiographyText("Charter in force","Устав вступил в силу"),
        "MembersConsulted" => BiographyText("Members consulted","Опрос участников"),
        "RecommendationRecorded" => BiographyText("Recommendation recorded","Поручительство"),
        "RecommendationDeclined" => BiographyText("Recommendation declined","Отказ от поручительства"),
        "CandidateDeclined" => BiographyText("Application declined","Заявка отклонена"),
        "AdmissionRuleWaived" => BiographyText("Admission exception","Исключение из правил приёма"),
        "LeadershipDecisionConcluded" => BiographyText("Leadership decision","Решение о руководстве"),
        "LeadershipNegotiationFailed" => BiographyText("Settlement refused", "Условия отклонены"),
        "LeadershipRetained" => BiographyText("Leadership retained","Полномочия продлены"),
        "RelationshipChanged" => BiographyText("Relationship changed","Перемена в отношениях"),
        "FundRedesignated" => BiographyText("Spending change approved","Смена назначения средств"),
        "FundRedesignationRefused" => BiographyText("Spending change refused","Отказ сменить назначение средств"),
        "OrganizationSplit" => BiographyText("Branch independence","Отделение группы"),
        "BranchFounded" => BiographyText("Branch founded","Основание отделения"),
        "MemberTransferredToBranch" => BiographyText("Transfer to branch","Переход в отделение"),
        "BranchRemittance" => BiographyText("Branch remittance","Отчисления отделения"),
        "MembershipIncome" => LedgerUi("category-dues"),
        "CommunityEventResolved" => BiographyText("Community event result", "Итоги встречи болельщиков"),
        ArchiveReturn.Signed => BiographyText("Two returns to the stand","Дважды на одной трибуне"),
        MuseumWish.Requested => BiographyText("Museum ticket request", "Билет для музея"),
        MuseumWish.Withdrawn => BiographyText("Ticket request withdrawn", "Поиск билета прекращён"),
        HeadquartersCase.Placed => BiographyText("Headquarters display", "Передача в штаб"),
        HeadquartersCase.Removed => BiographyText("Return to storage", "Возврат в хранилище"),
        ReadingRoom.FiledType => BiographyText("Reading room application","Заявка на ремонт зала"),
        ReadingRoom.AwardType => BiographyText("Reading room decision","Решение по читальному залу"),
        SupporterTrust.Ballot => BiographyText("Community share ballot","Голосование по паю"),
        SupporterTrust.Judgement => BiographyText("Community share ruling","Решение по паю"),
        SeasonAlbum.Bound=>AlbumHeading(false),
        SeasonAlbum.CelebrationBound=>AlbumHeading(true),
        GateRefit.Work => BiographyText("Gate renovation","Ремонт ворот"),
        GateRefit.Open => BiographyText("Gate reopening","Открытие ворот"),
        SeasonNote.Evidence => BiographyText("Two seasons","Два сезона"),
        DeskReturn.Evidence => BiographyText("Group trip review","Пересмотр состава на выезд"),
        CampaignOpening.Filed => BiographyText("Opening register","В начале сезона"),
        RecordingMotion.Minutes => BiographyText("Interview vote","Голосование по интервью"),
        RecordingMotion.Closed => BiographyText("Interview report","Отчёт об интервью"),
        CrewJob.Assigned => BiographyText("Volunteer shift","Смена волонтёра"),
        CrewJob.Closed => BiographyText("Shift report","Итог смены"),
        WharfHearing.Decision => BiographyText("Opening layout","Трибуна к открытию"),
        GroundTransfer.FiledKind => BiographyText("Ground handover","Заявка на сохранение трибуны"),
        GroundTransfer.FarewellKind => BiographyText("Last game at North Bank","Последняя игра на North Bank"),
        GroundTransfer.ClosedKind => BiographyText("Heritage decision","Решение попечителей стадиона"),
        GroundTransfer.AnniversaryKind => BiographyText("Sector anniversary","Годовщина сектора"),
        MuseumTicket.Received => BiographyText("Donated ticket", "Билет в дар музею"),
        "CommunityCollectibleAcquired" => BiographyText("Museum accession", "Пополнение музея"),
        "CommunityTraditionEstablished" => BiographyText("New tradition", "Новая традиция"),
        ProgrammeReturn.Chosen => BiographyText("Who leads next","Кто ведёт следующую встречу"),
        ProgrammeReturn.Met or ProgrammeReturn.Missed => BiographyText("Returning hosts","Снова вместе"),
        CommunityHosting.Learned => BiographyText("A new host", "Новый организатор встречи"),
        StandBallot.Record => BiographyText("Signed response to the stand council","Подписанный ответ совету"),
        StandMinute.Record => BiographyText("Stand council minutes","Протокол о возвращении на трибуну"),
        "CommunityEventScheduled" => BiographyText("Community event booked", "Встреча запланирована"),
        "MemberRecruited" => BiographyText("Direct recruitment","Приём в группу"),
        "CandidateNominated" => BiographyText("Nomination","Новая кандидатура"),
        "CandidateAdmitted" => BiographyText("Admission","Решение о приёме"),
        "MembershipChanged" => BiographyText("Membership change","Изменение статуса"),
        "LeadershipSuccession" => BiographyText("Leadership succession", "Смена руководства"),
        "OrganizationalExpense" => BiographyText("Organizational expense", "Расход группы"),
        "ClubTransferAnnounced" => BiographyText("Ownership notice","Уведомление о смене владельца"),
        "ClubOwnershipChanged" => BiographyText("Change of ownership","Смена владельца клуба"),
        "FederationReviewSubmitted" => BiographyText("Licence application","Заявка на лицензию"),
        "FederationClearanceGranted" => BiographyText("Club licence restored","Лицензия клуба восстановлена"),
        NorhavenRegister.Evidence => BiographyText("Northport register","Реестр Нортпорта"),
        NationsCup.Evidence => NationsName(),
        InvitationShield.Evidence => ShieldTitle(),
        "InternationalProgramAgreed" => BiographyText("International invitation","Международное приглашение"),
        "InternationalProgramResolved" => BiographyText("International attendance","Участие в международном матче"),
        "FixtureResult" => BiographyText("Fixture result", "Результат матча"),
        "ChoreographyCancelled" => BiographyText("Stand display withdrawn", "Показ на трибуне отменён"),
        "ChoreographyOutcome" => BiographyText("Stand display result", "Итог оформления трибуны"),
        "StandDesignCreated" => BiographyText("Stand design created", "Эскиз создан"),
        "StandDesignRevised" => BiographyText("Stand design revised", "Новая версия эскиза"),
        "MatchdayOutcome" => BiographyText("Match attendance", "Посещаемость матча"),
        PeerTravel.Evidence => BiographyText("Away seat by rotation", "Место на выезде по очереди"),
        CampaignSimulator.NpcSeatGiven => BiographyText("Away seat offered", "Место на выезде уступлено"),
        CampaignSimulator.NpcSeatKept => BiographyText("Away seat retained", "Место на выезде сохранено"),
        TravelMandate.Renewal => BiographyText("Confidence vote", "Вотум доверия"),
        TravelMandate.Exits => BiographyText("Travel vote", "Голосование по выездам"),
        TravelMandate.Kept => BiographyText("Travel promise kept", "Обещание выполнено"),
        TravelMandate.Missed => BiographyText("Travel promise missed", "Выезд не состоялся в полном составе"),
        "NpcReturningContingent" => BiographyText("Familiar supporters", "Знакомые на трибуне"),
        CampaignSimulator.NpcContactFaded => BiographyText("Lost contact", "Редкие встречи"),
        WorldState.SeasonCompletedHistoryType => BiographyText("Season completed", "Итоги сезона"),
        "CampaignStarted" => Ui("archive-start-kind"),
        TicketMeeting.Kind=>BiographyText("Ticket office meeting","Встреча в кассе клуба"),
        HomeAppeal.FiledKind=>BiographyText("Home prices · vote","Цена билета · голосование"),
        HomeAppeal.LetterKind=>BiographyText("Home prices · club reply","Цена билета · ответ клуба"),
        GuestPetition.FiledType=>BiographyText("Guest allocation · vote","Гостевая квота · голосование"),
        GuestPetition.DecisionType=>BiographyText("Guest allocation · reply","Гостевая квота · ответ клуба"),
        GuestOrder.Evidence => BiographyText("Guest allocation", "Гостевая квота"),
        GuestReissue.EvidenceType => BiographyText("Guest name change","Замена в гостевой заявке"),
        StepFreePlace.Assigned => BiographyText("Step-free place", "Место без ступеней"),
        StepFreePlace.Surrendered => BiographyText("Back to regular seating","Возврат к обычному месту"),
        "MatchdayPlanConfirmed" => Ui("archive-booking-kind"),
        MatchdayPlanCancellation.HistoryType => BiographyText("Away travel cancelled", "Отмена выезда"),
        SupporterFestival.Reserved => BiographyText("Invitation to the stand","Приглашение на встречу"),
        SupporterFestival.Answered => BiographyText("Delegation reply","Ответ делегации"),
        SupporterFestival.Finished => BiographyText("Supporter festival","Встреча трибун"),
        CampaignSimulator.ExchangeTravelWithdrawalHistoryType => ExchangeUi("withdrawal-record"),
        ClubMaterials.Settled => LedgerCategoryText(ClubMaterials.Category),
        MatchGrant.Evidence => LedgerCategoryText(MatchGrant.Account),
        PortDistrict.Evidence => BiographyText("Port district review","Полномочия портового округа"),
        HarbourCharter.Evidence => BiographyText("Port programme register","Реестр программок порта"),
        MotifReview.Issued => BiographyText("Signed print","Печать согласована"),
        MotifReview.Evidence => BiographyText("Design minutes","Обсуждение эскиза"),
        SectionPrint.OrderedType => BiographyText("Section order","Заказ для секции"),
        SectionPrint.SettledType => BiographyText("Section report","Показ на игре секции"),
        GoodsRun.Final => BiographyText("Print balance","Доплата за тираж"),
        GoodsRun.Paid => BiographyText("Goods order","Заказ атрибутики"),
        GoodsRun.Deferred => BiographyText("Delivery postponed","Перенос выдачи"),
        GoodsRun.Delivered => BiographyText("Goods delivery","Выдача тиража"),
        GoodsRun.Cancelled => BiographyText("Print run stopped","Остановка тиража"),
        GoodsRun.Sold => BiographyText("Copy transferred","Передача экземпляра"),
        GoodsConsignment.Placed=>StallHeading(false),
        GoodsConsignment.Closed=>StallHeading(true),
        GoodsConsignment.Cut=>BiographyText("Shop markdown","Уценка в лавке"),
        SecondSectorPrint.Ordered => BiographyText("Second sector receipt", "Чек второго сектора"),
        SecondSectorPrint.Played => BiographyText("Second sector report", "Отчёт второго сектора"),
        DisplayRevision.EvidenceType => BiographyText("Next stand order","Следующий заказ для трибуны"),
        StandEdition.Ordered => BiographyText("Programme receipt", "Чек за оформление"),
        "ChoreographyConfirmed" => Ui("archive-display-confirmed"),
        "PolicyQuestionRaised" => BiographyText("Motion tabled", "Вопрос внесён"),
        "PolicySettled" => Ui("archive-policy-settled"),
        "PolicyLapsed" => BiographyText("Motion lapsed", "Вопрос снят"),
        "PersonalGroupDuty" => BiographyText("Member duty", "Поручение участника"),
        HeadquartersCatalog.RoomRentedHistoryType => PremisesCopy("Lease signed", "Договор аренды"),
        HeadquartersCatalog.RentPaidHistoryType => PremisesCopy("Weekly rent", "Аренда за неделю"),
        HeadquartersCatalog.RoomLostHistoryType => PremisesCopy("Tenancy ended in arrears", "Потеря помещения за неуплату"),
        HeadquartersCatalog.ReturnedHistoryType => PremisesCopy("Room returned", "Возврат помещения"),
        HeadquartersCatalog.FitOutStartedHistoryType => PremisesCopy("Room fit-out", "Обустройство комнаты"),
        "BannerCreated" => BiographyText("Banner created", "Баннер изготовлен"),
        "BannerBooked" => BiographyText("Banner booked", "Баннер назначен на матч"),
        "BannerDisplayed" => BiographyText("Banner displayed", "Баннер поднят на матче"),
        "BannerNotDisplayed" => BiographyText("Banner not displayed", "Баннер не подняли"),
        "BannerRetired" => BiographyText("Banner retired", "Баннер выведен из обращения"),
        RepairLining.Evidence => BiographyText("Exhibition work","Работа на выставке"),
        BannerRestoration.HistoryType => FanzineCopy("Banner restored", "Баннер восстановлен"),
        FanzineCatalog.HistoryType => FanzineCopy("Fanzine printed", "Фанзин напечатан"),
        FanzineCatalog.DistributionHistory => FanzineCopy("Fanzine circulation", "Раздача фанзина"),
        PilotPyramid.DecisionHistoryType or SerrandiaPyramid.DecisionHistoryType or LeagueCalendar.MoveRecord
            => Ui("archive-division-decision"),
        CampaignSimulator.MuseumExhibitionContactHistoryType => BiographyText("Exhibition letter","Письмо с выставки"),
        CampaignSimulator.MuseumCollaborationInvitedHistoryType => BiographyText("Invitation","Приглашение"),
        CampaignSimulator.MuseumCollaborationAgreedHistoryType => BiographyText("Evening agreed","Вечер согласован"),
        CampaignSimulator.MuseumCollaborationHeldHistoryType => BiographyText("Joint reading","Совместное чтение"),
        CampaignSimulator.MuseumCollaborationMissedHistoryType => BiographyText("Missed reading","Несостоявшееся чтение"),
        CampaignSimulator.MuseumExhibitionOpenedHistoryType => Ui("archive-exhibition-opened"),
        CampaignSimulator.MuseumExhibitionClosedHistoryType => Ui("archive-exhibition-closed"),
        CampaignSimulator.OperatingCostHistoryType => Ui("ledger-operations"),
        _ => string.Concat(type.Select((letter, at) => at > 0 && char.IsUpper(letter) ? " " + char.ToLowerInvariant(letter) : letter.ToString()))
    };

    private string MemberWorkText(VisibleHistoryEntry entry)
    {
        if (entry.Type is VolunteerEvening.Invited or VolunteerEvening.Signed or VolunteerEvening.Absent &&
            _archiveMemberWork.TryGetValue(entry.Id, out var evening) &&
            evening.RelatedEntityIds.ToArray() is [_, var recruit, var guarantor, ..])
        {
            var names = CharacterName(new CharacterId(recruit)) + BiographyText(" · Sponsor ", " · Поручитель ") +
                CharacterName(new CharacterId(guarantor));
            return names + "\n" + (entry.Type switch
            {
                VolunteerEvening.Invited => BiographyText("Invited to discuss joining the stand. The room was paid for by the group.",
                    "Приглашение на встречу о выездах и домашних матчах. Зал оплатила группа."),
                VolunteerEvening.Signed => BiographyText("Signed up for group matches. The original vote stands.",
                    "Есть подпись на участие в матчах группы. Прежнее решение остаётся в силе."),
                _ => BiographyText("No signature. The meeting left the roll unchanged.",
                    "Подписи нет. После встречи список остался прежним.")
            });
        }
        if (entry.Type == "NpcLeaderSteppedBack" && _archiveMemberWork.TryGetValue(entry.Id, out var step) &&
            step.RelatedEntityIds.ToArray() is [var former, ..])
            return CharacterName(new CharacterId(former)) + BiographyText(
                " stepped down as chair and stayed on as a veteran.", " · Сложение полномочий. В группе остаётся в статусе ветерана.");
        if (entry.Type is CampaignSimulator.NpcSupporterDutyType or CampaignSimulator.NpcSupporterRoleType &&
            _archiveMemberWork.TryGetValue(entry.Id, out var shift) &&
            shift.RelatedEntityIds.ToArray() is [var worker, var sponsor, _, var match, ..] &&
            _world.Fixtures.FirstOrDefault(f => f.Id.Value == match) is { } dutyMatch)
        {
            var member = CharacterName(new CharacterId(worker));
            var mentor = CharacterName(new CharacterId(sponsor));
            // Use the role as recorded on this date, even if the person later left.
            var task = entry.Type == CampaignSimulator.NpcSupporterDutyType
                ? BiographyText("Matchday duty", "Дежурство на матче")
                : entry.Text.Contains("an organizer's duties", StringComparison.Ordinal)
                    ? MembershipStatusLabel(MembershipStatus.Organizer)
                    : entry.Text.Contains("an active member's duties", StringComparison.Ordinal)
                        ? MembershipStatusLabel(MembershipStatus.ActiveMember)
                        : ArchiveKind(entry.Type);
            return $"{member} · {task}\n{FixtureLabel(dutyMatch)}\n" + BiographyText("Mentor · ", "Наставник · ") + mentor;
        }
        if (entry.Type == CampaignSimulator.NpcIntroductionType &&
            _archiveMemberWork.TryGetValue(entry.Id, out var meeting) &&
            CampaignSimulator.TryReadNpcIntroduction(meeting, out var intro) &&
            _world.Fixtures.FirstOrDefault(f => f.Id == intro.FixtureId) is { } introductionMatch)
        {
            var guest = CharacterName(intro.GuestId);
            var host = CharacterName(intro.HostId);
            return FixtureLabel(introductionMatch) + "\n" + BiographyText(
                $"After the home match · {host} and {guest} met outside the ground. This meeting gives no admission or travel credit.",
                $"После домашнего матча · {host} и {guest} встретились у стадиона. Знакомство не даёт членства или отметки о поездке.");
        }
        if (ClubInvitations.IsAnswer(entry.Type) && _archiveMemberWork.TryGetValue(entry.Id, out var invitation))
            return InvitationText(invitation);
        return null;
    }

    private string ReceiptName(HistoricalEvent source, int index, string original) =>
        Terrace.Application.PilotNames.Recorded(source.RelatedEntityIds.ElementAtOrDefault(index), original).In(_russian);

    private AdmissionReceipt PrintedAdmission(VisibleHistoryEntry entry, AdmissionReceipt note)
    {
        if (!_archiveMemberWork.TryGetValue(entry.Id, out var source)) return note;
        var ids = source.RelatedEntityIds;
        var memberId = entry.Type is "RecommendationRecorded" or "RecommendationDeclined" or "AdmissionRuleWaived"
            ? ids.ElementAtOrDefault(3) : _visibleSponsors.GetValueOrDefault(ids.FirstOrDefault());
        return note with
        {
            Candidate = ReceiptName(source, 2, note.Candidate),
            Group = note.Group == null ? null : ReceiptName(source, 1, note.Group),
            Member = note.Member == null ? null : Terrace.Application.PilotNames.Recorded(memberId, note.Member).In(_russian)
        };
    }

    private static string AdmissionArchive(AdmissionReceipt receipt, string original) =>
        receipt.Kind switch
        {
            AdmissionNote.Vouched => $"{receipt.Member} поручается за {receipt.Candidate} при вступлении в «{receipt.Group}».",
            AdmissionNote.Unwilling => $"{receipt.Candidate} не удалось получить поручительство. К кому обращались — {receipt.Member}.",
            AdmissionNote.Waived => $"Руководитель {receipt.Member} делает исключение для {receipt.Candidate} под свою ответственность. " +
                $"«{receipt.Group}» · доверие к руководству {receipt.Previous} → {receipt.Current}.",
            AdmissionNote.Sponsored => $"{receipt.Candidate} теперь в составе «{receipt.Group}» по рекомендации {receipt.Member}.",
            AdmissionNote.Trial => $"{receipt.Candidate} теперь в составе «{receipt.Group}». Вместе на трибуне на матче «{receipt.Fixture}».",
            AdmissionNote.Exception => $"{receipt.Candidate} теперь в составе «{receipt.Group}». Руководитель сделал исключение.",
            AdmissionNote.Refused => $"«{receipt.Group}» отклоняет заявку {receipt.Candidate}." +
                (receipt.Member is null ? "" : $" Поручитель — {receipt.Member}."),
            _ => original
        };

    private string ArchiveText(VisibleHistoryEntry entry)
    {
        if (entry.Type is "LeadershipDecisionOpened" or "LeadershipNegotiationFailed" or "LeadershipRetained" or "LeadershipDecisionConcluded"
            && LeadershipEntry(entry) is { } minutes)
            return minutes;
        if (entry.Type==RepairLining.Evidence && _world.History.Find(h=>h.Id==entry.Id) is { } label &&
            RepairLining.Read(label) is { } lining && _simulator.GetBanner(lining.Item) is { } fabric &&
            _simulator.ExhibitionWorkOf(fabric,lining.Exhibition) is { } cut)
        {
            var cost = $"{Money(cut.Price)} → {Money(RepairLining.WithLining(cut.Price))}";
            return BiographyText(
                $"A volunteer cut a lining for {fabric.Name} at {cut.Condition}/100. Repair after closing, before the next stand display · {cost}.",
                $"На выставке раскроили подкладку для «{fabric.Name}» при состоянии {cut.Condition}/100. Ремонт после закрытия до следующего показа · {cost}.");
        }
        if (entry.Type == ClubMaterials.Settled && StandRecord(GetSelectedOrganization().Id, entry.Id) is { } covered)
            return MaterialsProof(covered);
        if (entry.Type is CharterMotion.Adopted or CharterMotion.Declined or CharterMotion.Lapsed or CharterMotion.Applied &&
            _world.CharterMotions.FirstOrDefault(m=>m.Owner==GetSelectedOrganization().Id &&
                (m.Closed?.Record==entry.Id || m.Paper().Id==entry.Id)) is {} vote)
        {
            var filed=vote.Closed?.Record==entry.Id ? vote : vote with { Closed=null };
            return CharterRoll(filed)+"   /   "+CharterReasons(filed)+"   /   "+CharterNotice(filed)+
                (vote.Reply==null ? "" : "\n"+ReturnHearing(vote));
        }
        if (!_russian && entry.Type=="OpenMeetingHeld" && _world.History.Find(h=>h.Id==entry.Id)?.Response is {} posted)
            return entry.Text+PublicProgrammeLine(posted);
        if (entry.Type is AssociationUnion.Accepted or AssociationUnion.Refused &&
            _world.Unions.Find(u=>u.Paper().Id==entry.Id) is {} consolidation)
            return UnionReport(consolidation);
        if (entry.Type==GoodsThanks.Evidence && _world.GoodsRuns.Find(r=>r.Thanks?.Record==entry.Id) is {} volunteerRun)
            return VolunteerCredit(volunteerRun);
        if (entry.Type is FoodCall.Opened or FoodCall.Closed &&
            _world.FoodCalls.Find(c=>c.Record==entry.Id || c.Answer?.Record==entry.Id) is {} call)
            return FoodNote(call,entry.Type==FoodCall.Closed);
        if (MemberWorkText(entry) is { } memberWork) return memberWork;
        if(entry.Type==SeasonNote.Evidence) return SeasonEntry(entry.Id);
        if(entry.Type==DeskReturn.Evidence && _world.PauseCase()?.ReturnDesk is {} reviewedTrip)
            return CharacterName(reviewedTrip.Signer)+" · "+LongDate(reviewedTrip.Filed)+"\n"+
                BiographyText("Cleared for group duties · ","Возвращение в состав · ")+CharacterName(reviewedTrip.Returning);
        if(entry.Type==CampaignOpening.Filed && _world.Opening is {} story && story.Group==GetSelectedOrganization().Id)
            return StoryCopy.Title(story.Kind,_russian)+"   /   "+LongDate(story.Day)+"\n"+StoryCopy.Lead(story.Kind,_russian)+
                "\n"+BiographyText("Active ","Активны ")+story.Active+BiographyText("   ·   On leave ","   ·   На паузе ")+story.Inactive+
                BiographyText("   /   Group cash ","   /   Касса ")+Money(story.Cash);
        if(entry.Type is RecordingMotion.Minutes or RecordingMotion.Closed)
            return RecordingRecord(entry) ?? entry.Text;
        if(entry.Type is CrewJob.Assigned or CrewJob.Closed) return CrewRecord(entry) ?? entry.Text;
        if (entry.Type == "MembershipChanged" && RosterTransition.ReadBody(entry.Text) is { } movement)
            return $"{movement.Person}   ·   {movement.Group}\n{MembershipStatusLabel(movement.Change.From)}  →  {MembershipStatusLabel(movement.Change.To)}";
        if (_russian && AdmissionReceipt.Read(entry.Type, entry.Text) is { } membershipNote)
            return AdmissionArchive(PrintedAdmission(entry, membershipNote), entry.Text);
        if (_russian && entry.Type is "MemberRecruited" or "CandidateNominated")
        {
            var join = entry.Type == "MemberRecruited";
            var wording = join ? " joined " : " became a candidate for ";
            int split = entry.Text.IndexOf(wording,StringComparison.Ordinal);
            if (split > 0 && entry.Text.EndsWith('.'))
            {
                var candidate = entry.Text[..split];
                var team = entry.Text[(split + wording.Length)..^1];
                if (_archiveMemberWork.TryGetValue(entry.Id, out var record))
                {
                    candidate = ReceiptName(record, 0, candidate);
                    team = ReceiptName(record, 1, team);
                }
                return candidate + "   /   " + team + "   ·   " +
                    MembershipStatusLabel(join ? MembershipStatus.RegularMember : MembershipStatus.Candidate);
            }
        }
        if (PrintFor(entry) is { } displayFile) return FiledCredit(displayFile);
        if(entry.Type==ArchivePrint.Recalled) return BiographyText("The photographer ended the display early.",
            "Автор забрал копию до конца срока показа.");
        if(entry.Type is SeasonAlbum.Bound or SeasonAlbum.CelebrationBound)
            return AlbumHeading(entry.Type==SeasonAlbum.CelebrationBound)+"   /   "+entry.Text[..4];
        if(entry.Type is GateRefit.Open or GateRefit.Work && _world.OldEnd is {Refit:{ } gate} site)
            return GateWorkText(site,gate,entry.Type==GateRefit.Open);
        if(entry.Type==StandInterview.FiledKind) return FiledInterview(entry);
        if (entry.Type is BranchRedress.Half or BranchRedress.Full &&
            _world.History.FirstOrDefault(e=>e.Id==entry.Id) is { } agreement)
        {
            var ids=agreement.RelatedEntityIds.ToArray();
            var value=ids.Length>6 ? _world.Transactions.First(t=>t.Id==ids[7]).Amount : 0;
            return OrganizationName(new(ids[0]))+"   →   "+OrganizationName(new(ids[1]))+"   /   "+Money(value)+"\n"+
                BiographyText("The groups settled the objection after a meeting and a joint display. Both remain independent.",
                    "После встречи и совместного показа группы урегулировали спор об отделении. Обе сохранили независимость.");
        }
        if (_russian && entry.Type is "ChoreographyProposalAccepted" or "ChoreographyProposalDeclined" &&
            _world.ChoreographyProposals.FirstOrDefault(p=>p.HistoryId==entry.Id) is { } idea)
        {
            var parties=OrganizationName(idea.ProposerId)+"   /   "+OrganizationName(idea.PartnerId);
            return idea.Response==ProposalResponse.Accepted ?
                $"{parties} · расходы на совместный показ {Money(idea.ProposerCost)} и {Money(idea.PartnerCost)}.":
                $"{parties} · предложение отклонено, деньги остались в кассах.";
        }
        if (_russian && entry.Type=="OrganizationRelationshipChanged" &&
            _world.Choreographies.FirstOrDefault(c=>c.Outcome?.RelationshipHistoryId==entry.Id) is {Partner:{ } partner,Outcome:{ } jointResult} joint)
        {
            var first=OrganizationName(joint.OrganizationId);
            var second=OrganizationName(partner.OrganizationId);
            return $"{first}   /   {second} · на показ вышли {jointResult.OrganizerParticipants.Count} и {jointResult.PartnerParticipants.Count}. "+
                (jointResult.OrganizerParticipants.Count>0 && jointResult.PartnerParticipants.Count>0?
                    "Общая работа укрепила доверие.":"Неявка подорвала доверие.");
        }
        if (entry.Type==LocalAllocation.HistoryType &&
            _world.History.Find(h=>h.Id==entry.Id)?.RelatedEntityIds.FirstOrDefault() is {} groundKey &&
            _world.LocalGate(new VenueId(groundKey)) is {} localSeats)
            return _world.Venues[new(groundKey)].Name+" · "+BiographyText(
                $"Public {localSeats.Public}, gallery {localSeats.Gallery}, step-free {localSeats.Level}. Guests {localSeats.Visitors}. Individual protection ends {localSeats.ReleaseDays} days before kickoff.",
                $"Обычные {localSeats.Public}, галерея {localSeats.Gallery}, без ступеней {localSeats.Level}. Гостям {localSeats.Visitors}. Личная бронь снимается за {localSeats.ReleaseDays} дн. до игры.");
        if (entry.Type == LocalCharter.HistoryType &&
            _world.History.Find(h => h.Id == entry.Id)?.RelatedEntityIds.FirstOrDefault() is { } charterGroup &&
            _world.LocalCharterOf(new(charterGroup)) is { } localCharter)
            return OrganizationName(new(charterGroup)) + " · " + MatchDate(localCharter.Founded) + "\n" +
                BiographyText(localCharter.English, localCharter.Russian);
        if (entry.Type == StandSchool.HistoryType && _world.StandSchools.Find(s => s.Minute == entry.Id) is { } school)
            return $"{CharacterName(school.Tutor)} → {CharacterName(school.Learner)} · " + CommunityEventName(school.Kind) +
                " · " + CrewTitle(school.Task) + " · " + MatchDate(school.Started) + "\n" +
                BiographyText("Repeat from ", "Повторить с ") + MatchDate(school.Earliest()) +
                BiographyText(" through ", " до ") + MatchDate(school.Until());
        if(_russian && BranchArchiveNote(entry) is { } branchNote) return branchNote;
        if(entry.Type is AnniversaryEdition.Shown or AnniversaryEdition.Missed)
            return EditionArchiveNote(entry)??entry.Text;
        if (PortReview.IsRecord(entry.Type) && _world.NorthportLease?.Review is {} portCase)
            return LicenceText(portCase,entry.Type);
        if (entry.Type==PortRegistration.Registered && _world.PortRegistrations.Find(c=>c.Record==entry.Id) is { } charter)
            return CharterReport(charter);
        if (entry.Type==MillhavenArchive.Evidence)
            return BiographyText("Liv Halm applied to study Erik Vale’s account of the move from Northport to Millhaven.",
                "Лив Хальм подала заявку, чтобы изучить рассказ Эрика Вейла о переезде из Нортпорта в Миллхейвен.");
        if(entry.Type==YearbookImprint.Evidence && _world.Imprints.FirstOrDefault(e=>e.Entry().Id==entry.Id) is { } imprintVote)
            return EditionLine(imprintVote);
        if (entry.Type is "BoycottResolved" or "BoycottVote" && ProtestRecord(entry.Id) is {Length:>0} protestText)
            return protestText;
        if(entry.Type is ArchiveVisit.Invite or ArchiveVisit.Decision or ArchiveVisit.Report &&
            _world.History.FirstOrDefault(e=>e.Id==entry.Id) is {} readingProof &&
            _world.ArchiveVisits.Find(v=>readingProof.RelatedEntityIds.Contains(v.Night.Value)) is {} travel)
            return ReadingVisitLine(travel,entry.Type);
        if(entry.Type==ArchiveLetter.Evidence && _world.ArchiveLetters.FirstOrDefault(l=>
            l.Paper(_world.CommunityEvents.Single(e=>e.Id==l.Source)).Id==entry.Id) is { } berlinArchiveEntry) return LetterText(berlinArchiveEntry);
        if (entry.Type is MillhavenDesk.Evidence or MillhavenDesk.Reply && _world.ReadingDesk is {} copyDesk)
            return MillhavenStory(copyDesk.Column,entry.Type==MillhavenDesk.Reply);
        if (entry.Type==MillhavenLetter.Evidence && _world.MillhavenLetters.Find(l=>l.Record==entry.Id) is { } reader)
            return MillhavenLine(reader);
        if (entry.Type==HarbourReturn.Evidence && _world.Homecoming is { } returned)
            return ReturnLine(returned);
        if (InterruptedSeason.IsRecord(entry.Type) && _world.Interruption is { } pause)
            return InterruptionLine(entry.Type,pause with {Saturday=null});
        if (entry.Type is CupSlot.Switch or CupSlot.Ticket && _world.Interruption?.Saturday is {} slot)
            return SaturdayLine(slot,entry.Type==CupSlot.Ticket);
        if (HarbourLease.IsRecord(entry.Type) && _world.NorthportLease is { } fieldLease)
            return LeaseLine(entry.Type,fieldLease);
        if (entry.Type==MatchGrant.Evidence)
            foreach (var fund in _world.RestrictedFunds.Where(f=>f.HolderId==GetSelectedOrganization().Id))
                if (fund.Movements.FirstOrDefault(m=>m.HistoryId==entry.Id && m.Kind==FundMovementKind.Released &&
                    m.ExpenseId?.StartsWith(MatchGrant.Prefix,StringComparison.Ordinal)==true) is { } release)
                    return GrantSummary(fund,release);
        if (entry.Type==PortDistrict.Evidence && _world.Harbour is { } grant && grant.Owner==GetSelectedOrganization().Id &&
            _world.PortDistricts.FirstOrDefault(d=>d.Effective==entry.Date) is {} review)
            return DistrictEvidence(review,grant);
        if (entry.Type == HarbourCharter.Evidence && _world.Harbour is { } port && port.Owner==GetSelectedOrganization().Id)
        {
            var country = _world.Cities[port.City].CountryId;
            var issuer = SymbolRegistry.Official(country,entry.Date);
            var union = SymbolRegistry.Union(port.Union,entry.Date);
            return HarbourReport(port,entry.Date) + (issuer == null ? "" : "\n" + SymbolBlock.Caption(issuer,_russian))
                + (union == null ? "" : "\n" + union.Name(_russian));
        }
        if (_russian && entry.Type is "ObligationMissed" or "ObligationSettled" &&
            _world.History.FirstOrDefault(h=>h.Id==entry.Id) is {RelatedEntityIds.Count:3} terms &&
            _simulator.IsHistoryVisibleTo(terms,GetSelectedOrganization().Id) &&
            _world.RelationshipFacts.FirstOrDefault(f=>f.Id.Value==terms.RelatedEntityIds.First()) is {To:{ } lender} debt)
        {
            var parties=$"{OrganizationName(debt.From)} → {OrganizationName(lender)} · {Money(debt.Amount)}";
            return parties+"\n"+(entry.Type=="ObligationSettled" ? "Аванс вернули." : "В срок аванс не вернули. На эту дату долг остался открытым.");
        }
        if (_russian && entry.Type is "InquiryMade" or "ClaimChecked" or "ClaimQuestioned" &&
            _world.History.Find(h=>h.Id==entry.Id) is { } claimPaper && _simulator.IsHistoryVisibleTo(claimPaper,GetSelectedOrganization().Id) &&
            _world.KnowledgeClaims.FirstOrDefault(c=>c.Evidence.Any(e=>e.HistoryId==entry.Id)) is { } claim)
        {
            var checkNote=claim.Evidence.First(e=>e.HistoryId==entry.Id);
            var statement=IcebergClaimStatement(claim.LeadId,claim.Statement);
            var parties=OrganizationName(claim.ObserverId)+" → "+OrganizationName(claim.SubjectId);
            var price=checkNote.Method switch
            {
                EvidenceMethod.Inquiry => RelationshipIcebergPolicy.InquiryCost,
                EvidenceMethod.SecondSource => RelationshipIcebergPolicy.SecondSourceCost,
                _ => 0m
            };
            return parties+"\n"+statement+"\n"+EvidenceResult(checkNote.Method,checkNote.Finding)+
                (price>0 ? " · "+Money(price) : "");
        }
        if (_russian && entry.Type is "OpenMeetingHeld" or "CooperationRequested"
            && _world.History.FirstOrDefault(h=>h.Id==entry.Id) is {RelatedEntityIds.Count:>=2} original
            && _simulator.IsHistoryVisibleTo(original,GetSelectedOrganization().Id))
        {
            var first=new OrganizationId(original.RelatedEntityIds.ElementAt(0));
            var second=new OrganizationId(original.RelatedEntityIds.ElementAt(1));
            if (entry.Type=="CooperationRequested") return AdvanceRequestRu(first);
            return MeetingRu(OrganizationName(first),OrganizationName(second))+PublicProgrammeLine(original.Response);
        }
        if (_russian && entry.Type is "CommunityEventScheduled" or "CommunityCollectibleAcquired" &&
            _world.Compact(GetSelectedOrganization().Id)!=null &&
            _world.CommunityEvents.FirstOrDefault(e=>e.OrganizationId==GetSelectedOrganization().Id && e.Kind==CommunityEventKind.Culture &&
                (e.SchedulingHistoryId==entry.Id || e.Outcome?.CollectibleId is { } savedId &&
                    _world.Collectibles.Any(c=>c.Id==savedId && c.HistoryId==entry.Id))) is { } evening)
        {
            var name=OrganizationName(evening.OrganizationId);
            var night=MatchDate(evening.EventDate);
            return evening.SchedulingHistoryId==entry.Id ? $"{name} · Вечер историй · {night} · уплачено {Money(evening.Cost)}" :
                $"{name} · В музей передали программку вечера историй от {night}.";
        }
        if (_russian && entry.Type=="CommunityEventScheduled" &&
            _world.CommunityEvents.FirstOrDefault(e=>e.SchedulingHistoryId==entry.Id) is {Kind:CommunityEventKind.Tournament} tournament &&
            _world.StandDebates.Any(d=>d.Entries.Any(e=>e.Cup==tournament.Id)))
            return $"{OrganizationName(tournament.OrganizationId)} · {CommunityEventName(tournament.Kind)} · {MatchDate(tournament.EventDate)}\nВзнос уплачен из кассы группы · {Money(tournament.Cost)}. Участников в заявке — {tournament.RequiredParticipants}.";
        if (_russian && entry.Type=="CommunityCollectibleAcquired" &&
            _world.Collectibles.FirstOrDefault(c=>c.HistoryId==entry.Id) is { } trophy &&
            _world.CommunityEvents.FirstOrDefault(e=>e.Id==trophy.SourceEventId) is {Kind:CommunityEventKind.Tournament} played)
            return $"{OrganizationName(trophy.OwnerId)} · {CommunityEventName(played.Kind)} · {MatchDate(played.EventDate)}\nВ музей передали памятный предмет с турнира."+
                (played.Outcome?.TournamentPlace is { } rank ? " "+CommunityUi("place",rank) : "");
        if (entry.Type == StandBallot.Record && _world.Career?.StandBallots?.Find(b => b.Evidence().Id == entry.Id) is { } ballot)
            return StandSignature(ballot);
        if(entry.Type==StandMinute.Record && _world.StandMinutes.FirstOrDefault(m=>m.Evidence().Id==entry.Id) is { } compact)
            return compact.Motion == StandMotion.Opening ? StandMinuteText(compact) : HearingSummary(compact);
        if (StandRelief.IsRecord(entry.Type) && _world.StandBreaks.FirstOrDefault(b=>
            b.Notice==entry.Id || b.Move?.Record==entry.Id || b.Review==entry.Id || b.Closed==entry.Id) is { } duty)
            return DutyText(duty,entry.Type);
        if (_russian && entry.Type=="CommunityEventScheduled" &&
            _world.CommunityEvents.FirstOrDefault(e=>e.SchedulingHistoryId==entry.Id) is {Kind:CommunityEventKind.Charity} drive &&
            drive.Name==CommunityEventCatalog.Find(drive.Kind).Name &&
            !(_world.History.Find(h=>h.Id==entry.Id) is {} jointNotice && CommunityHosting.TryPair(jointNotice,out _,out _)))
            return $"{OrganizationName(drive.OrganizationId)} · {CommunityEventName(drive.Kind)} · {MatchDate(drive.EventDate)}\nУплачено {Money(drive.Cost)}. Минимум участников — {drive.RequiredParticipants}.";
        if (_russian && entry.Type=="CommunityCollectibleAcquired" &&
            _world.Collectibles.FirstOrDefault(c=>c.HistoryId==entry.Id) is { } thanks &&
            _world.CommunityEvents.FirstOrDefault(e=>e.Id==thanks.SourceEventId) is {Kind:CommunityEventKind.Charity} charity &&
            thanks.Name==CommunityEventCatalog.Find(charity.Kind).CollectibleName)
            return $"{OrganizationName(thanks.OwnerId)} · Благодарность за сбор продуктов · {MatchDate(charity.EventDate)}\nВыдали продуктовых наборов · {charity.Outcome?.Impact}.";
        if (entry.Type is CupRuling.Issued or CupRuling.Restored or CupRuling.Elapsed &&
            _world.StandDebates.Find(d=>d.Ruling?.Notice==entry.Id || d.Ruling?.Return?.Record==entry.Id) is { } ruling)
            return CupNoticeText(ruling,entry.Type!=CupRuling.Issued);
        if (entry.Type is DebateEntry.Kind or DebateEntry.Depot)
        {
            foreach (var debate in _world.StandDebates)
                if (debate.Entries.FirstOrDefault(e=>e.Record==entry.Id) is { } reply)
                    return DebateNote(reply,debate.Column)+"\n"+OrganizationName(debate.Owner)+"  /  "+OrganizationName(debate.Other);
        }
        if (entry.Type=="FundraiserHeld")
        {
            foreach (var fund in _world.RestrictedFunds)
            {
                if (fund.Movements.FirstOrDefault(m=>m.HistoryId==entry.Id && m.Kind==FundMovementKind.Credit) is not { } gift)
                    continue;
                var purpose=LedgerPurpose(gift.FundingPurposeId ?? fund.PurposeId);
                return OrganizationName(fund.HolderId)+"   /   "+Money(gift.Amount)+"   /   "+purpose+"\n"+
                    BiographyText("These donations are restricted to their original purpose.",
                        "Пожертвования можно потратить только на указанную цель.");
            }
        }
        if (_russian && entry.Type.StartsWith("Depot", System.StringComparison.Ordinal) &&
            _world.EconomicCrises.FirstOrDefault(c => c.AnnouncementId == entry.Id || c.DisruptionId == entry.Id ||
                c.Response?.RecordId == entry.Id || c.RecoveryId == entry.Id || c.StabilizationId == entry.Id) is { } dispute)
        {
            var initiator = OrganizationName(dispute.OrganizerId);
            return entry.Type switch
            {
                "DepotCrisisAnnounced" => $"Из-за спора о финансировании депо приостановит работу {MatchDate(dispute.StartsOn)}. Слушания назначены на {MatchDate(dispute.HearingOn)}.",
                "DepotServiceDisrupted" => "Депо приостановило работу. Проезд и материалы подорожали, доходы и взносы снизились.",
                "DepotHearingRequested" => $"Группа «{initiator}» попросила ускорить восстановление движения. Слушания пройдут {MatchDate(dispute.HearingOn)}.",
                "DepotMutualAidAgreed" when dispute.Response?.PartnerId is { } otherGroup =>
                    $"Группа «{initiator}» заплатила {Money(EconomicCrisis.MutualAidCost)} за совместный проезд с «{OrganizationName(otherGroup)}». Обеим группам доступны обычные тарифы.",
                "DepotRecoveryStarted" => "Движение частично восстановлено. Цены снижаются, доходы постепенно растут.",
                "DepotServiceStabilized" => "Депо вернулось к полному расписанию. Цены, доходы и взносы вернулись к обычному уровню.",
                _ => entry.Text
            };
        }
        if (entry.Type == "DepotHearingHeld" &&
            _world.EconomicCrises.FirstOrDefault(c => c.Hearing?.RecordId == entry.Id) is { Hearing: { } depotMinutes } depot)
            return DepotRuling(depot, depotMinutes);
        if (entry.Type is DepotPantry.Booked or DepotPantry.Delivered) return PantryText(entry.Type);
        if (entry.Type==GateCollection.Record &&
            _world.History.FirstOrDefault(h=>h.Id==entry.Id) is { } collectionRecord &&
            _world.CommunityEvents.FirstOrDefault(e=>e.Id.Value==collectionRecord.RelatedEntityIds.FirstOrDefault()) is { } collectionDrive &&
            GateCollection.At(_world,collectionDrive) is { } sheet)
            return CollectionLine(sheet);
        if (entry.Type==HomeMandate.Evidence && _world.HomeMandates.FirstOrDefault(m=>m.Paper().Id==entry.Id) is {} mandate)
            return HomeMinutes(mandate);
        if (entry.Type==LetterVote.Evidence && _world.LetterVotes.FirstOrDefault(v=>v.Paper().Id==entry.Id) is {} letterVote)
            return LetterCaption(letterVote,true);
        if (entry.Type is TwinEdition.Opened or TwinEdition.Done &&
            _world.TwinEditions.FirstOrDefault(e=>e.Agreement==entry.Id || e.Receipt==entry.Id) is { } reading)
            return EditionArchive(reading,reading.Receipt==entry.Id);
        if (entry.Type==PrintLesson.Type && _world.PrintLessons.FirstOrDefault(l=>l.Credit==entry.Id) is { } printEdition)
            return PrintCredit(printEdition);
        if (entry.Type==GroupMark.Evidence && _world.GroupMarks.FirstOrDefault(m=>m.Record==entry.Id) is { } markDecision)
            return MarkReport(markDecision);
        if (entry.Type is GuestShow.Permit or GuestShow.Published or GuestShow.Missed &&
            _world.GuestShows.FirstOrDefault(e=>e.Permission==entry.Id || e.Outcome?.Record==entry.Id) is { } exhibit)
            return GuestPrintNote(exhibit,entry.Type);
        if (PrintResidency.IsRecord(entry.Type)) return PrintStayNote(entry.Type);
        if (DepotPlacement.IsRecord(entry.Type)) return PlacementText(entry.Type);
        if(ProgrammeReturn.IsRecord(entry.Type))
        {
            var voices=_world.History.FirstOrDefault(e=>e.Id==entry.Id);
            return voices?.RestrictedTo is { Count:1 } && voices.RestrictedTo.Single()==GetSelectedOrganization().Id
                ? ProgrammeFeedback(voices) : string.Empty;
        }
        if(entry.Type==LeavingContact.Thanks)
        {
            var groupCredit=_world.History.FirstOrDefault(e=>e.Id==entry.Id);
            if(groupCredit?.RestrictedTo is not {Count:1} || groupCredit.RestrictedTo.Single()!=GetSelectedOrganization().Id) return string.Empty;
            return CharacterName(new CharacterId(groupCredit.RelatedEntityIds.ElementAt(1)))+
                BiographyText(" acknowledged the workshop shift by "," · благодарность за смену в мастерской · ")+
                CharacterName(new CharacterId(groupCredit.RelatedEntityIds.First()));
        }
        if (entry.Type==PracticeConversation.Evidence)
        {
            var reply=_world.History.FirstOrDefault(e=>e.Id==entry.Id);
            return reply?.RestrictedTo is { Count:1 } && reply.RestrictedTo.Single()==GetSelectedOrganization().Id
                ? PracticeAnswer(reply.Description,reply.RelatedEntityIds) : string.Empty;
        }
        if (IndependentRole.IsRecord(entry.Type)) return IndependentRoleText(entry);
        if (PrintedLetter(entry) is { } letter) return OfficialCopy(letter);
        if (entry.Type==NorhavenRegister.Evidence && _world.NorthernFile is {} north)
            return NorthportRecord(north,entry);
        if (entry.Type==NationsCup.Evidence && _world.Nations is {} draw && draw.Record==entry.Id)
            return string.Join("\n",draw.Season().FixtureIds.Select(id=>
            {
                var fixture=_world.Fixtures.Single(f=>f.Id==id);
                return MatchDate(fixture.Date)+"   /   "+FixtureLabel(fixture)+"   ·   "+AtlasCityLabel(_world.VenueOf(fixture).City);
            }));
        if (entry.Type==InvitationShield.Evidence &&
            _world.InternationalPrograms.Find(p=>p.Shield?.Entry==entry.Id) is {} registered &&
            _world.Fixtures.FirstOrDefault(f=>f.Id==registered.FixtureId) is {} finalGame)
            return FixtureLabel(finalGame)+"   /   "+LongDate(finalGame.Date)+"\n"+
                BiographyText("League champion against the invited side. A draw shares the shield.",
                    "Чемпион лиги против приглашённого клуба. При ничьей команды разделят трофей.");
        if (entry.Type is "InternationalProgramAgreed" or "InternationalProgramResolved" &&
            _world.InternationalPrograms.FirstOrDefault(p=>p.AgreementHistoryId==entry.Id || p.Outcome?.HistoryId==entry.Id) is {} itinerary &&
            _world.Fixtures.FirstOrDefault(g=>g.Id==itinerary.FixtureId) is {} exchangeGame)
        {
            var line=FixtureLabel(exchangeGame)+" · "+MatchDate(exchangeGame.Date)+"\n"+_world.Organizations[itinerary.OrganizerId].Name+" · ";
            if(itinerary.AgreementHistoryId==entry.Id)
                return line+BiographyText("Invitation agreed. Attendance needs a separate booking.","Приглашение принято. Участие оформляют отдельно.");
            var participants=itinerary.Outcome.Participants.Count;
            var transportPlan=_world.MatchdayPlans.FirstOrDefault(p=>p.OrganizationId==itinerary.OrganizerId && p.FixtureId==itinerary.FixtureId);
            if(transportPlan?.Cancellation is {} cancelled)
                return line+BiographyText("Journey cancelled on ","Поездка отменена · ")+MatchDate(cancelled.CancelledOn);
            if(participants==0 && transportPlan!=null && exchangeGame.Kind==FootballFixtureKind.InternationalClubFriendly &&
                _world.ClubCompetitionSuspended(_world.Organizations[itinerary.OrganizerId].ClubId,exchangeGame.Date))
                return line+BiographyText("No delegation. The club was ineligible on matchday.",
                    "Группа не участвовала. В день матча у клуба не было допуска.");
            return line+BiographyText("Attended · ","Участников · ")+participants;
        }
        if (entry.Type is "ClubTransferAnnounced" or "ClubOwnershipChanged" &&
            _world.ClubTransitions.FirstOrDefault(t=>t.AnnouncementId==entry.Id || t.TransferId==entry.Id)
                is {Regional:null} acquisition)
        {
            var when=MatchDate(acquisition.TransferOn);
            return BiographyText("Fictional transfer · ","Игровая смена владельца · ")+_world.Clubs[acquisition.ClubId].Name+" · "+TrialVenueName(acquisition)+"\n"+
                (acquisition.AnnouncementId==entry.Id
                    ? BiographyText($"Transfer scheduled for {when}. A trial of Fan ID and a club licence review are planned.",
                        $"Смена владельца назначена на {when}. Запланированы проверка лицензии и пробный режим паспортов болельщика.")
                    : BiographyText($"From {when} international club eligibility is suspended pending review. National friendlies continue.",
                        $"С {when} допуск клубов к международным матчам приостановлен до проверки. Матчи сборных продолжаются."));
        }
        if (entry.Type is "FederationReviewSubmitted" or "FederationClearanceGranted" &&
            _world.ClubTransitions.FirstOrDefault(t=>t.Federation?.SubmissionId==entry.Id || t.Federation?.ClearanceId==entry.Id)
                is {Federation:{} filing} licence)
        {
            var decisionDate=MatchDate(filing.DecisionOn);
            var name=_world.Clubs[licence.ClubId].Name;
            return BiographyText("Fictional federation · ","Игровая федерация · ")+name+"\n"+
                (filing.SubmissionId==entry.Id
                    ? BiographyText($"Licence application paid. Decision due {decisionDate}. National friendlies continue.",
                        $"Заявка на лицензию оплачена. Решение комиссии · {decisionDate}. Матчи сборных продолжаются.")
                    : BiographyText($"International club eligibility restored on {decisionDate}. Stadium admission is separate.",
                        $"С {decisionDate} международные клубные матчи снова разрешены. Правила прохода на стадион действуют отдельно."));
        }
        if (entry.Type is "ClubTransferAnnounced" or "ClubOwnershipChanged" &&
            _world.ClubTransitions.FirstOrDefault(t => t.AnnouncementId == entry.Id || t.TransferId == entry.Id)
                is { Regional: { } file } change)
            return BiographyText("Fictional club file · ", "Игровой сценарий · ") + _world.Clubs[change.ClubId].Name +
                "\n" + RegionalEvidence(change, file) + "\n" + BiographyText(
                    "A stadium trial starts on transfer. The association rules on access separately.",
                    "Со сменой владельца на стадионе начинается пробный режим. Решение о проходе принимает ассоциация.");

        if(entry.Type is HomeAppeal.FiledKind or HomeAppeal.LetterKind or TicketMeeting.Kind &&
           _world.History.Find(e=>e.Id==entry.Id)?.RelatedEntityIds.ElementAtOrDefault(1) is { } homeKey &&
           _world.PriceOrder(new FixtureId(homeKey))?.AdmissionVote is { } homeRequest)
        {
            var match=_world.Fixtures.First(f=>f.Id.Value==homeKey);
            return entry.Type==TicketMeeting.Kind && homeRequest.Meeting is {} visit ?
                MeetingText(visit,match,true) : HomePriceText(homeRequest,match,entry.Type==HomeAppeal.LetterKind)+
                    (homeRequest.Partnership is {} proof ? "\n"+PriceEvidenceText(proof) : "");
        }
        if (entry.Type is GuestPetition.FiledType or GuestPetition.DecisionType &&
            _world.History.Find(e=>e.Id==entry.Id)?.RelatedEntityIds.ElementAtOrDefault(1) is { } matchKey &&
            _world.GuestSectors.TryGetValue(new FixtureId(matchKey),out var block) && block.Petition is { } petition)
            return entry.Type==GuestPetition.DecisionType && petition.Answer is { } decision
                ? GuestLetter(decision) : GuestVoteLine(petition);
        if(entry.Type==GuestReissue.EvidenceType &&
           _world.History.Find(e=>e.Id==entry.Id)?.RelatedEntityIds is {Count:6} changes &&
           _world.GuestSectors.TryGetValue(new FixtureId(changes.ElementAt(1)),out var changedPool) &&
           changedPool.Orders.Find(o=>o.Payment==changes.ElementAt(2))?.Change is { } substitution)
            return NameChangeLine(substitution)+BiographyText(" · guest list change, no extra charge"," · замена в списке гостей без доплаты");
        if(entry.Type is StepFreePlace.Assigned or StepFreePlace.Surrendered &&
           _world.History.Find(e=>e.Id==entry.Id)?.RelatedEntityIds is {Count:4} links &&
           _world.GuestSectors.TryGetValue(new FixtureId(links.First()),out var guestPool) &&
           guestPool.Orders.Find(o=>o.Payment==links.ElementAt(2))?.Platform is { } place)
            return entry.Type==StepFreePlace.Assigned
                ? BiographyText($"Step-free place {place.Number} within the paid order. No extra charge.",
                    $"Место без ступеней № {place.Number} в оплаченной брони. Без доплаты.")
                : BiographyText($"Place {place.Number} released. The original guest ticket remains valid.",
                    $"Место № {place.Number} освобождено. Исходный гостевой билет остаётся в силе.");
        if (entry.Type == GuestOrder.Evidence
            && _world.History.FirstOrDefault(e => e.Id == entry.Id)?.RelatedEntityIds.ToArray() is [_, var game, _, var payment]
            && _world.GuestSectors.TryGetValue(new FixtureId(game), out var pool)
            && pool.Orders.FirstOrDefault(order => order.Payment == payment) is { } admission)
            return BiographyText($"Guests · {admission.Guaranteed} of {admission.Requested} issued at purchase.",
                $"Гостевая квота · при покупке выдано {admission.Guaranteed} из {admission.Requested}.");
        if (entry.Type == CoastAgreement.Source && _world.CoastAgreements.FirstOrDefault(e => e.Record == entry.Id) is { } coast)
            return CoastArchive(coast);
        if (entry.Type == NationalInstitutionalProfile.Source && _world.CivicLife.FirstOrDefault(e => e.Record == entry.Id) is { } paper)
            return CivicArchive(paper);
        if (entry.Type==GateDiscussion.Type && _world.History.Find(e=>e.Id==entry.Id)?.RelatedEntityIds.ToArray()
                is [_,_,var meetingForGate,_,_,_] && _world.CommunityEvents.FirstOrDefault(e=>e.Id.Value==meetingForGate) is {} gatheringForGate)
            return BiographyText("Stadium ruling · group reading booked for ","Решение о проходе на стадион · обсуждение назначено на ")+
                MatchDate(gatheringForGate.EventDate)+" · "+Money(gatheringForGate.Cost);
        if (entry.Type is AccessInquiry.Opened or AccessInquiry.Submission or AccessInquiry.Adopted or AccessInquiry.Applied)
            return AccessRecord(entry.Id);
        if (entry.Type==MotifReview.Issued && _world.History.Find(h=>h.Id==entry.Id)?.RelatedEntityIds.ElementAtOrDefault(3) is { } acceptance &&
            _world.MotifReviews.Find(r=>r.Entry().Id.Value==acceptance) is { } motifIssue)
        {
            var art=_simulator.GetStandDesign(motifIssue.Design).Revisions.Single(r=>r.Number==motifIssue.Revision);
            return HearingLine(motifIssue)+(motifIssue.Caption ? "   /   "+LocalCaption(art) : "");
        }
        if (entry.Type==MotifReview.Evidence && _world.MotifReviews.Find(r=>r.Entry().Id==entry.Id) is { } printVote)
            return HearingLine(printVote)+"   /   "+FixtureLabel(_world.Fixtures.Single(f=>f.Id==printVote.Fixture));
        if (entry.Type is SectionPrint.OrderedType or SectionPrint.SettledType &&
            SectionHistory(GetSelectedOrganization().Id,entry.Id) is { } section)
            return SectionDescription(section,entry.Type==SectionPrint.SettledType);
        if (entry.Type is GoodsRun.Paid or GoodsRun.Final or GoodsRun.Deferred or GoodsRun.Delivered or GoodsRun.Cancelled or GoodsRun.Sold or GoodsConsignment.Placed or GoodsConsignment.Closed or GoodsConsignment.Cut &&
            GoodsHistory(GetSelectedOrganization().Id, entry.Id) is { } goods)
            return GoodsWording(goods,entry.Id);
        if(entry.Type==DisplayRevision.EvidenceType && _world.Choreographies.Find(c=>
            c.OrganizationId==GetSelectedOrganization().Id && c.FollowUp?.Evidence(c).Id==entry.Id) is { } nextOrder)
            return RevisionLine(nextOrder);
        if (entry.Type is SecondSectorPrint.Ordered or SecondSectorPrint.Played &&
            StandRecord(GetSelectedOrganization().Id, entry.Id)?.SecondSector is { } side)
            return SectorRecord(side, entry.Type == SecondSectorPrint.Played);
        if (entry.Type == StandEdition.Ordered && StandRecord(GetSelectedOrganization().Id, entry.Id) is { Edition: { } edition })
        {
            var name = EditionName(edition.Programme);
            var amount = Money(edition.Cost);
            var editionNumber = PaperNumber(edition.Payment);
            return BiographyText($"{name} · {amount} paid separately from the print. Non-refundable. Receipt {editionNumber}.",
                $"{name} · оплачено {amount} отдельно от эскиза. Без возврата. Чек {editionNumber}.");
        }
        if (LifeChapter.IsRecord(entry.Type)) return ChapterText(entry.Type);
        if (!_russian && entry.Type == "MatchdayOutcome")
            return entry.Text.Replace(", 1 paid places went unconfirmed,", ", 1 paid place went unconfirmed,", StringComparison.Ordinal);
        if (entry.Type is CommunityHosting.Learned or "CommunityEventScheduled"
            && _world.History.FirstOrDefault(h => h.Id == entry.Id) is { } gathering
            && _simulator.IsHistoryVisibleTo(gathering, GetSelectedOrganization().Id)
            && (entry.Type == CommunityHosting.Learned || CommunityHosting.TryPair(gathering, out _, out _)))
        {
            var ids = gathering.RelatedEntityIds.ToArray();
            var learned = entry.Type == CommunityHosting.Learned;
            if (_world.CommunityEvents.FirstOrDefault(e => e.Id.Value == ids[learned ? 1 : 0]) is not { } communityEvent)
                return gathering.Description;
            var title = CommunityEventName(communityEvent.Kind);
            var learner = CharacterName(new CharacterId(ids[4]));
            var teacher = CharacterName(new CharacterId(ids[5]));
            if (!learned && CommunityHosting.WithHomeVisit(gathering) &&
                _world.MatchdayPlans.FirstOrDefault(p => p.Outcome?.HistoryId.Value == ids[10])?.Outcome is { } home &&
                _world.MatchdayPlans.FirstOrDefault(p => p.Outcome?.HistoryId.Value == ids[11])?.Outcome is { } again)
                return BiographyText($"{title} · {communityEvent.EventDate:dd.MM.yyyy} · Paid {communityEvent.Cost:0.##}. No story evening in {home.ResolvedOn.Year}. {learner} and {teacher} attended home games together on {home.ResolvedOn:dd.MM} and {again.ResolvedOn:dd.MM.yyyy} and proposed a change on a later trip. Minimum crew · {communityEvent.RequiredParticipants}.",
                    $"{title} · {communityEvent.EventDate:dd.MM.yyyy} · Оплачено {communityEvent.Cost:0.##}. В {home.ResolvedOn.Year} году вечера историй не было. {learner} и {teacher} побывали вместе на домашних матчах {home.ResolvedOn:dd.MM} и {again.ResolvedOn:dd.MM.yyyy} и позже на выезде предложили сменить программу. Минимум участников — {communityEvent.RequiredParticipants}.");
            return learned
                ? BiographyText($"{title} · {learner} helped {teacher}. Next time {learner} can lead the event.",
                    $"{title} · {learner} и {teacher} провели встречу вместе. Теперь {learner} может провести её самостоятельно.")
                : BiographyText($"{title} · {communityEvent.EventDate:dd.MM.yyyy} · Paid {communityEvent.Cost:0.##}. After three story evenings, {learner} and {teacher} proposed a change on the road.",
                    $"{title} · {communityEvent.EventDate:dd.MM.yyyy} · Оплачено {communityEvent.Cost:0.##}. После трёх вечеров историй {learner} и {teacher} на выезде предложили сменить программу.");
        }
        if (entry.Type is TravelMandate.Renewal or TravelMandate.Exits or TravelMandate.Kept or TravelMandate.Missed
            && _world.History.FirstOrDefault(h => h.Id == entry.Id) is { } receipt
            && _simulator.IsHistoryVisibleTo(receipt, GetSelectedOrganization().Id))
            return TravelMandateText(receipt);
        if (_russian && entry.Type is CampaignSimulator.NpcContactFaded or "NpcReturningContingent"
            && _world.History.FirstOrDefault(item => item.Id == entry.Id) is { } meeting
            && _simulator.IsHistoryVisibleTo(meeting, GetSelectedOrganization().Id)
            && meeting.RelatedEntityIds.ToArray() is [_, var rival, _, var person, ..]
            && _world.Organizations.TryGetValue(new OrganizationId(rival), out var other)
            && _world.Characters.TryGetValue(new CharacterId(person), out var traveler))
            return entry.Type == CampaignSimulator.NpcContactFaded
                ? $"Два сезона подряд на выездах у {traveler.Name} не было встреч с {other.Name}. Связь между группами ослабла."
                : $"{traveler.Name} узнаёт болельщиков {other.Name} после двух встреч на матчах в этом сезоне.";
        if (_russian && entry.Type == PeerTravel.Evidence
            && _world.History.FirstOrDefault(item => item.Id == entry.Id) is { } peerReceipt
            && _simulator.IsHistoryVisibleTo(peerReceipt, GetSelectedOrganization().Id)
            && peerReceipt.RelatedEntityIds.ToArray() is [_, _, var rider, var waiting, _, _]
            && _world.Characters.TryGetValue(new CharacterId(rider), out var travellingPeer)
            && _world.Characters.TryGetValue(new CharacterId(waiting), out var waitingPeer))
            return $"После двух отказов из-за нехватки мест едет {travellingPeer.Name}. {waitingPeer.Name} после двух поездок остаётся дома.";
        if (_russian && entry.Type is CampaignSimulator.NpcSeatGiven or CampaignSimulator.NpcSeatKept
            && _world.History.FirstOrDefault(item => item.Id == entry.Id) is { } choice
            && _simulator.IsHistoryVisibleTo(choice, GetSelectedOrganization().Id)
            && choice.RelatedEntityIds.ToArray() is [_, _, _, var organizer, var recipient, ..]
            && _world.Characters.TryGetValue(new CharacterId(organizer), out var witness)
            && _world.Characters.TryGetValue(new CharacterId(recipient), out var member))
            return entry.Type == CampaignSimulator.NpcSeatGiven
                ? $"Даже после ухода одного из участников мест снова не хватало. {member.Name} едет за счёт места, которое уступает {witness.Name}."
                : $"Раньше и для {witness.Name} места не хватило. На этот раз {witness.Name} едет, а {member.Name} остаётся дома.";
        if (entry.Type == MatchChronicle.Link && _world.History.FirstOrDefault(h => h.Id == entry.Id &&
            h.RestrictedTo?.Contains(GetSelectedOrganization().Id) == true) is { } attendance &&
            MatchChronicle.At(_world,GetSelectedOrganization().Id,attendance.Date) is { } paired)
            return AcrossGenerations(paired);
        if (entry.Type == ArchiveReturn.Signed && _world.History.FirstOrDefault(h => h.Id == entry.Id &&
            h.RestrictedTo?.Contains(GetSelectedOrganization().Id) == true) is { } coSigned)
            return ReturnCredit(coSigned);
        if (_russian && RussianOutcomeText(entry) is { } outcome) return outcome;
        if (entry.Type is SupporterFestival.Reserved or SupporterFestival.Answered or SupporterFestival.Finished &&
            _world.InternationalPrograms.FirstOrDefault(p=>p.Festival is { } f &&
                (f.Invitation==entry.Id || f.Reply?.Record==entry.Id || f.Result?.Record==entry.Id)) is { } date &&
            date.Festival is { } fest)
        {
            var title=FestivalTitle(fest.Kind);
            var venue=_world.VenueOf(_world.Fixtures.Single(f=>f.Id==date.FixtureId));
            var where=title+" · "+venue.Item1+" · "+venue.Item2+" · "+MatchDate(entry.Date);
            if (entry.Type==SupporterFestival.Reserved)
                return where+" · "+OrganizationName(date.OrganizerId)+" → "+OrganizationName(date.PartnerId!.Value);
            if (entry.Type==SupporterFestival.Answered)
                return where+ (fest.Reply!.Accepted ? BiographyText(" · accepted"," · участие подтверждено")
                    : BiographyText(" · declined"," · отказ"));
            var result=fest.Result!;
            return where+" · "+(result.State switch
            {
                FestivalState.Withdrawn=>BiographyText("Travel cancelled","Поездка отменена"),
                FestivalState.Declined=>BiographyText("Invitation declined","Приглашение отклонено"),
                FestivalState.ShortTeam=>BiographyText("Incomplete team","Неполная команда"),
                FestivalState.Empty=>BiographyText("Missing delegation","Делегация не приехала"),
                _ when fest.Kind==FestivalKind.PrintDuel=>FestivalCut(fest.Cut!.Value)+$" {result.Home} – {result.Away} "+FestivalCut(fest.GuestCut(date)),
                _ when fest.Kind==FestivalKind.TargetCup=>$"{result.Home} – {result.Away}",
                _=>BiographyText($"Stories shared · {result.Home+result.Away}",$"Рассказано историй · {result.Home+result.Away}")
            });
        }
        if (entry.Type == CampaignSimulator.ExchangeTravelWithdrawalHistoryType
            && _world.History.FirstOrDefault(item => item.Id == entry.Id) is { } notice
            && _world.Organizations.TryGetValue(new OrganizationId(notice.RelatedEntityIds.FirstOrDefault()), out var withdrawing))
            return ExchangeUi("response-withdrew", withdrawing.Name, MatchDate(entry.Date));
        if (entry.Type == MatchdayPlanCancellation.HistoryType
            && _world.MatchdayPlans.FirstOrDefault(item => item.Cancellation?.HistoryId == entry.Id
                && item.OrganizationId == GetSelectedOrganization().Id)?.Cancellation is { } cancellation)
            return CancelledTravelText(cancellation);
        if (entry.Type == "PolicyQuestionRaised" && _world.PolicyDisputes.FirstOrDefault(item =>
                item.RaisedHistoryId == entry.Id && item.OrganizationId == GetSelectedOrganization().Id) is { } motion)
            return PolicyTitle(motion.PolicyId, motion.Title) + " · " +
                PolicyPositionTitle(motion.PolicyId, PolicyPosition.For, motion.ForLabel) + " / " +
                PolicyPositionTitle(motion.PolicyId, PolicyPosition.Against, motion.AgainstLabel)+
                (motion.Petition is { } requestPair ? " · "+PetitionText(requestPair) : "");
        if (entry.Type == "PolicySettled" && _world.PolicyDisputes.FirstOrDefault(item => item.SettledHistoryId == entry.Id
                && item.OrganizationId == GetSelectedOrganization().Id && item.SettledPosition is not null && item.SettledOn is not null) is { } policy)
            return PolicySettlementText(policy);
        if (_russian && entry.Type == "CampaignStarted" && entry.Text == "A new campaign began with fictional pilot organizations, characters, and clubs.")
            return Ui("archive-start-record");
        if (entry.Type == "MatchdayPlanConfirmed" && _world.MatchdayPlans.FirstOrDefault(item => item.ConfirmationHistoryId == entry.Id) is { } plan
            && _world.Fixtures.FirstOrDefault(item => item.Id == plan.FixtureId) is { } booked)
            return Ui("archive-booking-record", OrganizationName(plan.OrganizationId), OptionLabel(plan.OptionId),
                FixtureLabel(booked), MatchDate(booked.Date), Money(plan.Cost));
        if (_russian && entry.Type == HeadquartersCatalog.RoomRentedHistoryType
            && _world.HeadquartersDecisions.FirstOrDefault(item => item.HistoryId == entry.Id && item.OrganizationId == GetSelectedOrganization().Id) is { } lease)
            return $"Группа {OrganizationName(lease.OrganizationId)} арендует помещение с {MatchDate(lease.EffectiveOn)}. "
                + $"Внесён залог {Money(lease.Deposit)} и плата за первую неделю {Money(lease.WeeklyRent)}. Далее аренда оплачивается каждые {HeadquartersCatalog.RentPeriodDays} дней.";
        if (_russian && entry.Type == HeadquartersCatalog.FitOutStartedHistoryType
            && _world.HeadquartersImprovements.FirstOrDefault(item =>
                item.HistoryId == entry.Id && item.OrganizationId == GetSelectedOrganization().Id) is { } improvement)
            return $"Из кассы оплачено {Money(improvement.Cost)} за обустройство комнаты. Работы закончатся "
                + $"{MatchDate(improvement.ReadyOn)}. Вместимость вырастет на {improvement.IndoorCapacityBonus} до конца аренды.";
        if (entry.Type == FanzineCatalog.DistributionHistory) return FanzineDistributionText(entry);
        if (_russian && ArchivedFanzine(entry) is { } issue)
            return $"Отпечатано {issue.Copies} экз. «{issue.Title}» за {Money(issue.Cost)}.";
        if (entry.Type == ChoreographyCancellation.HistoryType &&
            StandRecord(GetSelectedOrganization().Id, entry.Id) is { SecondSector: { } kept, Cancellation: { } sectorNotice } pair)
        {
            var paid = Money(FullDisplayCost(pair));
            var reason = WithdrawalReason(sectorNotice);
            return DisplayCalledOff(sectorNotice) + " · " + PriorityPrintLabel(pair)
                + "\n" + BiographyText("Second sector", "Второй сектор") + "   /   " + SectorPrintLabel(kept)
                + "\n" + BiographyText($"Total paid {paid}. No refund.", $"За весь показ уплачено {paid}. Без возврата.") + " " + reason;
        }
        if (entry.Type == ChoreographyCancellation.HistoryType &&
            StandRecord(GetSelectedOrganization().Id, entry.Id) is { Edition: { } withdrawn, Cancellation: { } withdrawalNotice } closed)
        {
            var print = Money(closed.Cost);
            var programme = Money(withdrawn.Cost);
            var total = Money(closed.Cost + withdrawn.Cost);
            var reason = WithdrawalReason(withdrawalNotice);
            return DisplayCalledOff(withdrawalNotice) + " · " + PaidPrintSubject(closed) + " · " + EditionName(withdrawn.Programme)
                + "\n" + BiographyText($"Print {print} + programme {programme} = {total} paid. No refund.",
                    $"Эскиз {print} + оформление {programme} = {total} оплачено. Без возврата.") + " " + reason;
        }
        if (entry.Type == "ChoreographyCancelled" &&
            _world.Choreographies.FirstOrDefault(x => x.Cancellation?.HistoryId == entry.Id) is { } stopped)
            return DisplayCalledOff(stopped.Cancellation) + " · " + LayoutName(stopped.LayoutId,stopped.LayoutLabel) +
                BiographyText($" · Paid {Money(stopped.Cost)}. No refund. ",$" · Материалы оплачены, возврата нет ({Money(stopped.Cost)}). ")+
                WithdrawalReason(stopped.Cancellation);
        if (entry.Type != "ChoreographyConfirmed") return entry.Text;
        var display = _world.Choreographies.FirstOrDefault(item => item.ConfirmationHistoryId == entry.Id);
        if (display is null) return entry.Text;
        var summary = entry.Text;
        if (_russian && display.Partner is null && _world.Fixtures.FirstOrDefault(item => item.Id == display.FixtureId) is { } fixture)
            summary = Ui("archive-display-record", OrganizationName(display.OrganizationId), LayoutName(display.LayoutId, display.LayoutLabel),
                FixtureLabel(fixture), MatchDate(fixture.Date), Money(display.Cost), display.MinimumParticipants);
        if (display.OrganizationId == _world.SelectedOrganizationId && display.Design is { } design &&
            _world.MotifReviews.LastOrDefault(r => r.Owner == display.OrganizationId && r.Fixture == display.FixtureId &&
                r.Design == design.DesignId && r.Revision == design.Revision) is { Caption:true, Verdict:MotifVerdict.Accepted } approved)
        {
            var revision = _simulator.GetStandDesign(design.DesignId).Revisions.Single(r => r.Number == design.Revision);
            summary += "\n" + BiographyText("Programme", "Программка") + " · " + SignedCaption(revision, approved);
            if (_world.Harbour?.Covers(_world,approved,display.ConfirmedOn)==true)
                summary += "\n" + BiographyText("Local filing · no extra day", "Местная регистрация · без лишнего дня");
        }
        return summary;
    }

    private FanzineIssue ArchivedFanzine(VisibleHistoryEntry entry) => entry?.Type == FanzineCatalog.HistoryType
        ? _world.FanzineIssues.FirstOrDefault(issue => issue.HistoryId == entry.Id && issue.OrganizationId == GetSelectedOrganization().Id)
        : null;

    private async void OpenArchiveRecord(EventId record, Guid? museumObject = null, Guid? transaction = null)
    {
        RefreshHistory();
        if (!_archiveEntries.Any(item => item.Id == record)) return;
        _archiveSource = museumObject is not null || transaction is not null
            ? new ArchiveSource(GetSelectedOrganization().Id, record, museumObject, transaction,
                _transactionList.GetVScrollBar().Value, _campaignScroll.ScrollVertical)
            : null;
        var insideSelection = _archiveMatches.Any(index => _archiveEntries[index].Id == record);
        if (_paymentBookmark is { } origin && origin.Owner == GetSelectedOrganization().Id && origin.Record != record)
            _archiveReturnPlace = origin;
        if (!insideSelection)
        {
            _archiveReturnPlace = _paymentBookmark ?? CaptureArchivePlace();
            _pinnedOnly = false;
            _archivePreferredYear = 0;
            _archiveYear.Select(0);
            RestoreChronicle(new());
            _archiveSearch.Text = string.Empty;
        }
        _archiveEntryId = record;
        ApplyArchiveFilter();
        ShowWorkspace(Workspace.Records);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (IsInsideTree() && _archiveEntryId == record && _archiveFile.IsVisibleInTree())
        {
            _archiveFile.GrabFocus();
            _campaignScroll.EnsureControlVisible(_archiveFile);
            // Old careers can shift the desk as transaction totals finish laying out.
            // Anchor the document once the scroll container has applied its focus move.
            for (var frame = 0; frame < 4; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (!IsInsideTree() || _archiveEntryId != record || !_archiveFile.HasFocus()) return;
            }
            if (!_campaignScroll.GetGlobalRect().Encloses(_archiveDetail.GetGlobalRect()))
                _campaignScroll.ScrollVertical += Mathf.RoundToInt(_archiveFile.GlobalPosition.Y - _campaignScroll.GlobalPosition.Y);
        }
    }

    private void ShowArchiveEntry(int index, bool remember = true)
    {
        var entry = index < _archiveEntries.Count ? _archiveEntries[index] : null;
        if (remember) _archiveEntryId = entry?.Id;
        _archiveShownId = entry?.Id;
        UpdateArchiveButtons();
        RefreshChronicleLinks(_archiveShownId);
        _archiveFile.SetMeta("history_id", entry?.Id.Value.ToString("N") ?? string.Empty);
        _archiveFile.Visible = entry is not null;
        _archiveKind.Text = entry is null ? string.Empty : ArchiveKind(entry.Type).ToUpperInvariant();
        _archiveDate.Text = entry is null ? string.Empty : FormatDate(entry.Date);
        ShowStandAccounts(entry);
        ShowLoan(entry);
        ShowArchiveLineage(entry);
        ShowGateProofs(entry);
        ShowBoundAlbum(entry);
        _archiveDetail.Text = entry is null ? string.Empty : ArchiveText(entry) + ServiceArchiveTrail(entry) + HandoverTrail(entry);
        _archivePrint.Visible=false;
        if (entry?.Type is GuestShow.Published or GuestShow.Permit &&
            _world.GuestShows.FirstOrDefault(e=>e.Permission==entry.Id || e.Outcome?.Record==entry.Id) is { } show)
        {
            DrawExhibitionPrint(_archivePrint,show.Offer);
            _archivePrint.Visible=true;
        }
        RefreshOriginalWording(entry);
        ShowArchivePaper(entry);
        _archiveFixtureId = null;
        if (entry is not null && _world.History.FirstOrDefault(item => item.Id == entry.Id) is { } record)
        {
            var group = GetSelectedOrganization().Id;
            if (record.Type == PeerTravel.Evidence && _simulator.IsHistoryVisibleTo(record, group)
                && record.RelatedEntityIds.ToArray() is [_, var trip, _, _, var recent, var earlier])
            {
                _archiveFixtureId = _world.MatchdayPlans.FirstOrDefault(p => p.OrganizationId == group
                    && p.Outcome?.HistoryId.Value == trip)?.FixtureId;
                if (_world.History.FirstOrDefault(h => h.Id.Value == earlier) is { } first
                    && _world.History.FirstOrDefault(h => h.Id.Value == recent) is { } second)
                    _archiveDetail.Text += "\n" + BiographyText("Earlier trips without a seat", "Выезды без свободных мест")
                        + $" · {MatchDate(first.Date)}  /  {MatchDate(second.Date)}";
            }
            else
                _archiveFixtureId = _world.Fixtures.FirstOrDefault(fixture => record.RelatedEntityIds.Contains(fixture.Id.Value)
                    && _simulator.MatchdayVenueFor(group, fixture.Id) is not null)?.Id;
        }
        _archiveMatchday.Visible = _archiveFixtureId is not null && entry?.Type!=GateRefit.Open;
        _archiveMandateId = entry?.Type == "ChoreographyConfirmed"
            ? _world.RuleAtReceipt(GetSelectedOrganization().Id, entry.Id) : null;
        _archiveMandate.Visible = _archiveMandateId is not null;
        _archiveFanzineId = ArchivedFanzine(entry)?.Id;
        _archiveFanzine.Visible = _archiveFanzineId is not null;
        _archiveNews.Visible = entry is not null && _simulator.PublishedNewsItem(GetSelectedOrganization().Id, entry.Id) is not null;
        ListArchivePaymentSources(entry);
    }
}
