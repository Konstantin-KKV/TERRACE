using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using Space = TerraceDesign.Space;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

[GlobalClass]
public partial class MainScene : Control
{
    internal const string SavePath = "user://campaign-save.json";
    internal const int SaveSlotCount = 3;
    private const int BackgroundLoadThresholdBytes = 1024 * 1024;
    private Task<PreparedCampaign> _pendingCampaign;
    private ColorRect _loadOverlay;
    private Label _loadCaption;
    private enum RestoreStep { Read, Bind, Index, Journal }
    private RestoreStep _restoreStep;
    private SlotEdition _manualEdition;
    private sealed record PreparedCampaign(WorldState World, CampaignSimulator Simulator, string ExchangeWarning, double PrepareMs,
        SlotEdition Source);

    private static readonly GovernanceKind[] GovernanceChoices =
    {
        GovernanceKind.SingleLeader,
        GovernanceKind.CollectiveCouncil,
        GovernanceKind.Democratic
    };

    private readonly JsonCampaignStore _campaignStore = new();
    private WorldState _world = null!;
    private CampaignSimulator _simulator = null!;
    private OptionButton _organizationSelector = null!;
    private OptionButton _governanceSelector = null!;
    private ItemList _memberList = null!;
    private LineEdit _memberNameFilter = null!;
    private OptionButton _memberStatusFilter = null!;
    private CharacterId? _shownMember;
    private ItemList _calendarList = null!;
    private ItemList _transactionList = null!;
    private ItemList _historyList = null!;
    private Label _dateLabel = null!;
    private CampaignFeedback _statusLabel = null!;
    private Label _organizationDetails = null!;
    private Label _memberProfile = null!;
    private Label _balanceLabel = null!;
    private SpinBox _spendingAmount = null!;
    private Button _spendingSubmit = null!;
    private Label _spendingForecast = null!;
    private LineEdit _spendingPurpose = null!;
    private ItemList _pendingEventList = null!;
    private Control _assemblyAgenda = null!;
    private Label _pendingEventDetails = null!;
    private HFlowContainer _choiceButtons = null!;
    private Label _decisionError = null!;
    private TriggeredEventId? _selectedPendingEventId;
    private OptionButton _matchdayPicker = null!;
    private Label _matchdayDetails = null!;
    private HFlowContainer _matchdayButtons = null!;
    private Label _matchdayError = null!;
    private Label _matchdayOutcomes = null!;
    private VBoxContainer _choreographySection = null!;
    private Label _choreoDetails = null!;
    private HFlowContainer _choreoChoiceRow = null!;
    private OptionButton _choreoLayoutSelector = null!;
    private OptionButton _choreoPartnerSelector = null!;
    private GridContainer _choreoGrid = null!;
    private Label _choreoPreview = null!;
    private Button _choreoCommit = null!;
    private Button _footballOption = null!;
    private Label _choreoError = null!;
    private Label _choreoRecord = null!;
    private OptionButton _icebergSubjectSelector = null!;
    private Label _icebergTier = null!;
    private Label _icebergUncertainty = null!;
    private Label _icebergAbove = null!;
    private Label _icebergBelow = null!;
    private Label _icebergTheirView = null!;
    private ItemList _icebergClaimList = null!;
    private Label _icebergClaimDetails = null!;
    private HFlowContainer _icebergClaimButtons = null!;
    private Button _inquiryButton = null!;
    private Button _meetingButton = null!;
    private Label _icebergError = null!;
    private OrganizationId? _icebergSubjectId;
    private KnowledgeClaimId? _selectedClaimId;
    private string _choreoLayoutId = ChoreographyCatalog.PilotLayouts[0].Id;
    private OrganizationId? _choreoPartnerId;
    private Button _nextFixtureButton = null!;
    private Control _seasonPanel = null!;
    private Label _seasonStatus = null!;
    private VBoxContainer _standingsList = null!;
    private OptionButton _competitionPicker = null!;
    private OptionButton _seasonPicker = null!;
    private CompetitionId? _tableCompetition;
    private SeasonId? _tableSeason;
    private WorldState _sandboxStart;
    internal void UseSandbox(WorldState candidate)
    {
        if (_launchResume || candidate.Sandbox == null) throw new InvalidOperationException("Invalid sandbox launch");
        _sandboxStart = candidate;
    }

    private int? _launchSeed;
    private bool? _launchRussian;
    private bool _launchResume;
    internal OpeningKind StartingStory { private get; set; }
    private CampaignFormat _launchFormat;
    private AccessClimate _launchCivicPace;
    internal AccessClimate? RegionalCivicPace { get; set; }
    private CoastStart _launchCoasts;
    private CivicRate _launchReforms,_launchSwings;
    private OrganizationId? _launchGroup;
    private int _saveSlot = 1;
    private bool _confirmBeforeReplacingSave;
    private ConfirmationDialog _replaceSaveDialog;
    private ConfirmationDialog _leaveCampaignDialog;

    internal static string SavePathFor(int slot) => slot switch
    {
        1 => SavePath,
        2 => "user://campaign-save-2.json",
        3 => "user://campaign-save-3.json",
        _ => throw new ArgumentOutOfRangeException(nameof(slot))
    };

    internal void ConfigureLaunch(int? seed, bool resume, bool russian, CampaignFormat format, int saveSlot = 1,
        OrganizationId? group = null,AccessClimate civicPace = AccessClimate.Standard, CoastStart coasts = CoastStart.None,
        CivicRate reviews=CivicRate.Preset,CivicRate swings=CivicRate.Preset)
    {
        _launchSeed = seed;
        _launchRussian = russian;
        _launchResume = resume;
        _launchFormat = format;
        _launchCivicPace = civicPace;
        _launchCoasts = coasts;
        _launchReforms=reviews;
        _launchSwings=swings;
        _launchGroup = group;
        _saveSlot = Math.Clamp(saveSlot, 1, SaveSlotCount);
    }

    internal bool StartWithSupporter { get; set; }

    // A cold contract build takes longer than the actual write. Run once while
    // building a fresh campaign. This worker never touches a node or live state.
    private static readonly Lazy<Task> FirstSaveContracts = new(() => Task.Run(() =>
    {
        try { JsonCampaignStore.PrepareSerialization(); }
        catch (Exception error) when (error is JsonException or NotSupportedException or InvalidOperationException)
        {
            // The real save must still run through the usual localized error path.
            System.Diagnostics.Trace.TraceWarning($"Save contract preparation failed ({error.GetType().Name}).");
        }
    }));

    public override void _Ready()
    {
        if (!_launchResume && _study == null) _ = FirstSaveContracts.Value;
        // Deserialize large resumes while the main thread builds the UI. PrepareCampaign uses only
        // the independent save and simulation data. Scene nodes and Godot paths stay on this thread.
        if (_launchResume)
        {
            var path = CampaignReadPath();
            try
            {
                var file = new FileInfo(path);
                if (file.Exists && file.Length >= BackgroundLoadThresholdBytes)
                {
                    _pendingCampaign = Task.Run(() => PrepareCampaign(path));
                }
            }
            catch (Exception exception) when (IsCampaignLoadFailure(exception))
            {
                // LoadCampaign below retries through the ordinary localized failure path.
            }
        }
        var seed = _launchSeed ?? CampaignFactory.PilotRandomSeed;
        _world = _sandboxStart ?? _launchFormat switch
        {
            CampaignFormat.Stories => CampaignStories.Create(seed,StartingStory),
            CampaignFormat.CivicPilot => CivicPilot.Create(seed,_launchCivicPace,_launchCoasts,_launchReforms,_launchSwings),
            CampaignFormat.Linked => CircuitStarts.CreateLinked(seed, _launchGroup),
            var regional when CampaignRegions.Singles.TryGetValue(regional, out var pack) =>
                CircuitStarts.CreateCountry(pack, seed, _launchGroup),
            CampaignFormat.RegionalCircuit or CampaignFormat.SerrandiaPyramid when _launchGroup is { } group =>
                CircuitStarts.Create(seed, _launchFormat == CampaignFormat.SerrandiaPyramid, group),
            CampaignFormat.Veyland => VeylandCampaign.Create(seed),
            CampaignFormat.NorthernCircuit => NorthernCircuitCampaign.Create(seed),
            CampaignFormat.NorhavenRegister => NorthernCircuitCampaign.Charter(seed),
            CampaignFormat.RegionalCircuit => RegionalCircuitCampaign.Create(seed),
            CampaignFormat.SerrandiaPyramid => RegionalCircuitCampaign.Create(seed, includeSerrandiaPyramid: true),
            CampaignFormat.TwoDivisions => CampaignFactory.CreateTwoDivisionCampaign(seed),
            _ => CampaignFactory.CreateNewCampaign(seed)
        };
        if (RegionalCivicPace is { } pace && _world.CircuitOrigin != null)
            CivicPilot.EnableRegional(_world,pace);
        _sandboxStart = null;
        _simulator = CampaignSimulator.ForLivePilot(_world);
        StartStudy();
        ReadLanguage();
        if (_launchRussian is bool russian) _russian = russian;
        BuildInterface();
        RefreshAll();
        _confirmBeforeReplacingSave = _study == null && _launchRussian.HasValue;
        // The throwaway start world has finished binding. Only prepare the
        // saved club's preview, even when it uses a different palette.
        var resume = _launchResume;
        _launchResume = false;
        ArmCheckpoints(resume);
        if (_pendingCampaign is not null) ShowLoadingOverlay();
        else if (resume) LoadCampaign();
        else if (StartWithSupporter && _study == null && _world.Career == null) ToggleCareerMode();
        // The temporary campaign does not own the controls during a large restore.
        if (_pendingCampaign == null) ReportReady();
    }

    private void ReportReady()
    {
        GD.Print($"TERRACE interactive client ready: {_world.CurrentDate:yyyy-MM-dd}");
    }

    private void BuildInterface()
    {
        _pendingWorkspaceRedraw.Clear();
        if (Theme is null)
        {
            using var theme = BuildCampaignTheme();
            Theme = theme;
        }
        var background = new ColorRect { Color = TerraceDesign.Base, MouseFilter = MouseFilterEnum.Ignore };
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(background);
        var margin = new MarginContainer { ThemeTypeVariation = Space.Frame };
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(margin);

        var page = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        Space.Stack(page, Space.Fact);
        margin.AddChild(page);
        BuildCampaignHeader(page);
        BuildWorkspaceNavigation(page);
        BuildStudyBar(page);

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        Space.Row(body, Space.Spread);
        page.AddChild(body);

        _paperSurface = null;
        _campaignScroll = new ScrollContainer
        {
            Name = "campaign-scroll",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            // A proportional stadium can otherwise cross the height threshold twice:
            // a bar narrows the plan, the shorter plan hides the bar, and layout never settles.
            VerticalScrollMode = ScrollContainer.ScrollMode.Reserve,
            FollowFocus = true
        };
        body.AddChild(_campaignScroll);

        var campaignBody = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _campaignScroll.AddChild(campaignBody);
        _organizationMode = new VBoxContainer();
        campaignBody.AddChild(_organizationMode);
        BuildCampaignOverview(CreateWorkspace(Workspace.Overview));
        var group = CreateWorkspace(Workspace.Group);
        var matchday = CreateWorkspace(Workspace.Matchday);
        var contacts = NewDesk(CreateWorkspace(Workspace.Relationships), "evidence", Ui("nav-relationships"));
        var culture = CreateWorkspace(Workspace.Culture);
        var museum = CreateWorkspace(Workspace.Museum);
        var world = BuildWorldPages(CreateWorkspace(Workspace.World));
        var records = CreateWorkspace(Workspace.Records);

        _careerMode = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _careerPanel = _careerMode;
        campaignBody.AddChild(_careerMode);

        BuildAssemblyFront(group);
        BuildOrganizationRegister(group);
        var assemblySpread = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        Space.Row(assemblySpread, Space.Column);
        var assemblyFiles = BuildAssemblyAdministration(group);
        assemblyFiles.AddChild(assemblySpread);
        var minutes = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.65f };
        var roster = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        assemblySpread.AddChild(minutes);
        assemblySpread.AddChild(roster);
        var organizationSection = AddSection(roster, Ui("assembly-constitution"));
        _organizationDetails = new Label { Name = "assembly-group-summary", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        organizationSection.AddChild(_organizationDetails);
        organizationSection.AddChild(new Label { Text = Ui("assembly-governance") });
        _governanceSelector = new OptionButton { Name = "assembly-governance-kind" };
        foreach (var governance in GovernanceChoices) _governanceSelector.AddItem(GovernanceLabel(governance));
        organizationSection.AddChild(_governanceSelector);
        _charterFile = new VBoxContainer { Name="assembly-charter-roll" };
        organizationSection.AddChild(_charterFile);
        _charterSubmit = AddButton(organizationSection, Ui("assembly-adopt-governance"), DecideGovernance);
        _charterSubmit.Name = "charter-submit";
        _governanceSelector.ItemSelected += _=>RefreshCharter();

        var membersSection = AddSection(roster, Ui("assembly-members"));
        var rosterFilters = new HFlowContainer();
        membersSection.AddChild(rosterFilters);
        _memberNameFilter = new LineEdit
        {
            Name = "assembly-member-search", PlaceholderText = Ui("profile-search"),
            ClearButtonEnabled = true, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(145, 0)
        };
        rosterFilters.AddChild(_memberNameFilter);
        _memberStatusFilter = new OptionButton { Name = "assembly-member-status" };
        _memberStatusFilter.AddItem(Ui("profile-all-roles"), 0);
        foreach (var status in Enum.GetValues<MembershipStatus>())
            _memberStatusFilter.AddItem(MembershipStatusLabel(status), (int)status + 1);
        rosterFilters.AddChild(_memberStatusFilter);
        _memberNameFilter.TextChanged += _ => RefreshMembers();
        _memberStatusFilter.ItemSelected += _ => RefreshMembers();
        _memberList = NewList(140);
        _memberList.FixedIconSize = new Vector2I(38, 38);
        _memberList.Name = "assembly-member-list";
        _memberList.ItemSelected += OnMemberSelected;
        membersSection.AddChild(_memberList);
        _memberProfile = new Label { Name = "assembly-member-profile", Text = "Select a member to inspect their profile.", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        membersSection.AddChild(_memberProfile);

        var admissions = AddSection(assemblyFiles, Ui("assembly-recruitment"));
        var votes = AddSection(minutes, Ui("assembly-authority"));
        var branches = AddSection(assemblyFiles, Ui("assembly-branches"));
        BuildRecruitmentSection(admissions);
        BuildGovernanceSection(votes);
        BuildLeadershipSection(AddSection(minutes, Ui("assembly-leadership")));
        BuildBranchSection(branches);

        var decisionsSection = AddSection(minutes, Ui("assembly-agenda"));
        _assemblyAgenda = (Control)decisionsSection.GetParent();
        minutes.MoveChild(decisionsSection.GetParent(), 0);
        _pendingEventList = NewList(80);
        _pendingEventList.Name = "assembly-agenda-list";
        _pendingEventList.ItemSelected += OnPendingEventSelected;
        _pendingEventList.FocusEntered += RevealAgendaChoices;
        decisionsSection.AddChild(_pendingEventList);
        _pendingEventDetails = new Label { Name="council-request-details", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        decisionsSection.AddChild(_pendingEventDetails);
        _choiceButtons = new HFlowContainer();
        decisionsSection.AddChild(_choiceButtons);
        _decisionError = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        _decisionError.AddThemeColorOverride("font_color", new Color(0.9f, 0.35f, 0.3f));
        decisionsSection.AddChild(_decisionError);

        BuildWorldAtlas(world);
        BuildVerifiedGroundDirectory(world);
        BuildDatedCalendar(world);
        RoomLink(world, ExchangeUi("open-dossier"), () => OpenWorldPage(1)).Name = "calendar-open-exchange";
        var calendarSection = BuildWorldFixtureSheet(world);
        _calendarList = NewList(168);
        _calendarList.Name = "world-fixture-calendar";
        _calendarList.ItemSelected += index => ShowWorldFixture((int)index);
        calendarSection.AddChild(_calendarList);
        var worldDetails = _worldPapers;
        var seasonSection = AddDetailTab(worldDetails, Ui("calendar-table"));
        // Older saves can have no league season.
        _seasonPanel = seasonSection;
        var seasonNavigation = new HFlowContainer();
        seasonSection.AddChild(seasonNavigation);
        _competitionPicker = new OptionButton { Name = "table-competition" };
        _competitionPicker.ItemSelected += _ =>
        {
            _tableCompetition = Guid.TryParse(DraftField(_competitionPicker), out var id) ? new CompetitionId(id) : null;
            _tableSeason = null;
            RefreshSeason();
        };
        seasonNavigation.AddChild(_competitionPicker);
        _seasonPicker = new OptionButton { Name = "table-season" };
        _seasonPicker.ItemSelected += _ =>
        {
            _tableSeason = Guid.TryParse(DraftField(_seasonPicker), out var id) ? new SeasonId(id) : null;
            RefreshSeason();
        };
        seasonNavigation.AddChild(_seasonPicker);
        _seasonStatus = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _seasonStatus.Name = "table-season-report";
        var league = Columns(seasonSection, 10);
        _leaguePrint = ColumnBody(league, 1.65f);
        var report = DocumentSurface(league, "fanzine", Sheet);
        BoldLabel(report, BiographyText("SEASON REPORT", "СВОДКА СЕЗОНА"), 17, Burgundy);
        Rule(report, Ink, 2);
        report.AddChild(_seasonStatus);
        _divisionLinks = ColumnBody(report);
        _divisionLinks.Visible = false;
        _standingsList = new VBoxContainer { Name = "season-results-table" };
        _standingsList.AddThemeConstantOverride("separation", 1);
        seasonSection.AddChild(_standingsList);
        _leagueFixtures = ColumnBody(seasonSection);

        var matchdaySection = AddSection(matchday, Ui("matchday-bookings-title"));
        matchday.MoveChild(matchdaySection.GetParent(), 0);
        _legacyMatchday = (Control)matchdaySection.GetParent();
        _legacyMatchday.Visible = false;
        _bookingTitle = matchdaySection.GetChild<Label>(0);
        var orderNav = new HFlowContainer();
        matchdaySection.AddChild(orderNav);
        RoomLink(orderNav, Ui("matchday-back"), LeaveLegacyMatchday).Name = "matchday-return-ground";
        _allBookingTerms = RoomLink(orderNav, BiographyText("All bookings for this match", "Все заявки на этот матч"), () =>
        {
            _reviewedStandFixture = null;
            SetRevisionReview(false);
            _matchdayPicker.GrabFocus();
        });
        _allBookingTerms.Name = "order-all-bookings";
        _allBookingTerms.Visible = false;
        _matchdayPicker = new OptionButton { Name = "matchday-fixture-picker", ClipText = true, FitToLongestItem = false };
        _matchdayPicker.ItemSelected += OnMatchdaySelected;
        matchdaySection.AddChild(_matchdayPicker);
        _matchdayDetails = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        matchdaySection.AddChild(_matchdayDetails);
        _matchdayButtons = new HFlowContainer();
        matchdaySection.AddChild(_matchdayButtons);
        _matchdayError = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        _matchdayError.AddThemeColorOverride("font_color", new Color(0.9f, 0.35f, 0.3f));
        matchdaySection.AddChild(_matchdayError);
        _matchdayOutcomes = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        matchdaySection.AddChild(_matchdayOutcomes);

        // Choreography for the home fixture selected above. Costs, participants, availability, and the partner's answer all
        // come from the simulation; the coloured grid only draws the layout's stored pattern.
        _choreographySection = new VBoxContainer();
        matchdaySection.AddChild(_choreographySection);
        _choreographySection.AddChild(new HSeparator());
        _choreographySection.AddChild(new Label { Text = Ui("matchday-choreography") });
        _choreoDetails = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };

        _choreoChoiceRow = new HFlowContainer();
        _choreographySection.AddChild(_choreoChoiceRow);
        _choreoChoiceRow.AddChild(new Label { Text = Ui("matchday-layout") });
        _choreoLayoutSelector = new OptionButton { Name = "matchday-layout-picker" };
        _choreoLayoutSelector.ItemSelected += OnChoreographyLayoutSelected;
        _choreoChoiceRow.AddChild(_choreoLayoutSelector);
        _choreoChoiceRow.AddChild(new Label { Text = Ui("matchday-prepared-with") });
        _choreoPartnerSelector = new OptionButton { Name = "matchday-display-partner-picker" };
        _choreoPartnerSelector.ItemSelected += OnChoreographyPartnerSelected;
        _choreoChoiceRow.AddChild(_choreoPartnerSelector);
        _quoteStudy = RoomLink(_choreoChoiceRow, BiographyText("Preview in the stand", "Примерить на трибуне"), OpenQuotedRun);
        _quoteStudy.Name = "order-crew-preview";
        _quoteStudy.Hide();
        _choreoGrid = new GridContainer();
        _choreoGrid.AddThemeConstantOverride("h_separation", 2);
        _choreoGrid.AddThemeConstantOverride("v_separation", 2);
        BuildOrderBench();
        _choreoPreview = new Label { Name = "joint-display-terms", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _choreographySection.AddChild(_choreoPreview);
        BuildHomeOrder(_choreographySection);
        _choreoCommit = AddButton(_homeOrderActions, Ui("matchday-choreography"), CommitChoreography);
        _homeOrderActions.MoveChild(_choreoCommit, 0);
        _choreoCommit.ThemeTypeVariation = TerraceDesign.Payment;
        _choreoCommit.Name = "matchday-choreography-commit";
        _footballOption = RoomLink(_homeOrderActions, BiographyText("Price the flags together", "Рассчитать совместный показ флагов"), () =>
        {
            if (_choreoPartnerId == null || SelectedMatchdayFixture() is not { } fixture) return;
            _choreoLayoutId = ChoreographyCatalog.CoordinatedFlags;
            ShowChoreographyError(string.Empty);
            ShowChoreography(fixture);
            if (!_choreoCommit.Disabled) _choreoCommit.GrabFocus();
            else _choreoLayoutSelector.GrabFocus();
        });
        _footballOption.Name = "joint-display-flags";
        _footballOption.Visible = false;
        _homeOrderActions.MoveChild(_footballOption, 1);
        _choreoCommit.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _choreoError = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        _choreoError.AddThemeColorOverride("font_color", new Color(0.9f, 0.35f, 0.3f));
        _choreographySection.AddChild(_choreoError);
        _choreoRecord = new Label { Name = "stand-display-record", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        matchdaySection.AddChild(_choreoRecord);
        // The plan of the day sits above the booking controls; see MainScene.MatchdayPlan.cs.
        BuildMatchdayGround(matchday);

        BuildWorkshopReturn(culture);
        BuildTerraceCulture(culture);
        BuildCommunitySections(culture);
        BuildMuseum(museum);
        BuildInternationalSection(AddDetailTab(worldDetails, Ui("calendar-supporter-exchange")));
        BuildInstitutions(AddDetailTab(worldDetails, Ui("calendar-club-rules")));
        BuildRegionalEconomy(AddDetailTab(worldDetails, Ui("calendar-regional-economy")));
        AddDetailTab(worldDetails, _weekBook.Title);
        AddDetailTab(worldDetails, _groundBook.Title);
        _civicDesk = AddDetailTab(worldDetails,BiographyText("World chronicle","Хроника мира"));
        BuildRelationshipEdition(contacts);

        var financeSection = BuildLedgerSheet(records);
        var spendingRow = new HBoxContainer();
        financeSection.AddChild(spendingRow);
        // A step of ten also rounds typed entries (20 became 21 with a minimum
        // of one). Keep the arrows fast without changing the amount submitted.
        _spendingAmount = new SpinBox { Name = "cashbook-expense-amount", MinValue = .01, MaxValue = 1000,
            Step = .01, CustomArrowStep = 10, CustomArrowRound = false, AllowGreater = true, AllowLesser = true,
            Value = 100, CustomMinimumSize = new Vector2(150, 0),
            AccessibilityName = BiographyText("Expense amount", "Сумма расхода") };
        spendingRow.AddChild(_spendingAmount);
        _spendingPurpose = new LineEdit { PlaceholderText = Ui("expense-purpose"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spendingRow.AddChild(_spendingPurpose);
        _spendingSubmit = AddButton(spendingRow, Ui("spend"), SpendFunds);
        _spendingSubmit.Name = "cashbook-spend";
        _spendingForecast = OverviewLabel(financeSection, "", 18, Ink);
        _spendingForecast.Name = "cashbook-expense-preview";
        BindExpenseAmount();
        _spendingSubmit.FocusEntered += RevealExpenseTerms;
        _spendingPurpose.FocusEntered += RevealExpenseTerms;
        var budget = AddSection(records, Ui("budget"));
        BuildBudgetSection(budget);
        CouncilPages(group, SectionFrame(organizationSection), SectionFrame(membersSection),
            SectionFrame(admissions), SectionFrame(votes), SectionFrame(branches));
        RecordPages(records, SectionFrame(financeSection), SectionFrame(budget));

        _statusLabel = new CampaignFeedback(this, page);
        _saveElsewhere = AddButton(page, string.Empty, SaveElsewhere);
        _saveElsewhere.Name = "campaign-save-elsewhere";
        _saveElsewhere.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _saveElsewhere.Hide();
        _stepWarning = new Label { Name = "clock-step-warning", Visible = false, ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        _stepWarning.AddThemeColorOverride("font_color",TerracePresentation.Focus);
        page.AddChild(_stepWarning);
        ShowWorkspace(Workspace.Overview);
    }

    private void RefreshAll()
    {
        _preparedJournal = false;
        _groupBoundAsObserver = _world.Career?.IsPersonalMode == true;
        RefreshOrganizationSelector();
        RefreshOrganization();
        RefreshMembers();
        ShowError(_recruitError, string.Empty);
        RefreshRecruitment();
        ShowError(_governanceError, string.Empty);
        RefreshGovernance();
        RefreshOrganizationRegister();
        ShowError(_leadershipError, string.Empty);
        RefreshLeadership();
        ShowError(_branchError, string.Empty);
        RefreshBranches();
        RefreshCalendar();
        RefreshSeason();
        RefreshFinance();
        ShowError(_budgetError, string.Empty);
        RefreshBudget();
        _archiveNeedsRefresh = true;
        if (_workspaces[Workspace.Records].Visible) RefreshHistory();
        ClearDecisionError();
        RefreshPendingEvents();
        ShowMatchdayError(string.Empty);
        ShowChoreographyError(string.Empty);
        RefreshMatchdays();
        RefreshTerraceCulture();
        RefreshFanzines();
        RefreshWorkshopReturn();
        RefreshChants();
        RefreshCommunitySections();
        RefreshMuseum();
        RefreshInternationalSection();
        RefreshInstitutions();
        RefreshCivicDesk();
        RefreshRegionalEconomy();
        RefreshPersonalCareer();
        ShowIcebergError(string.Empty);
        RefreshIceberg();
        _refreshFront?.Invoke();
        _pendingWorkspaceRedraw.UnionWith(new[] { Workspace.Overview, Workspace.Matchday, Workspace.World });
        if (_organizationMode.Visible)
            foreach (var (workspace, panel) in _workspaces)
                if (panel.Visible) RefreshVisibleWorkspace(workspace);
    }

    private readonly HashSet<Workspace> _pendingWorkspaceRedraw = new();

    // Map, stand and room rebuild their object trees. Coalesce changes made while their page is closed.
    private void RefreshVisibleWorkspace(Workspace workspace)
    {
        if (!_pendingWorkspaceRedraw.Remove(workspace)) return;
        switch (workspace)
        {
            case Workspace.Overview: RefreshCampaignOverview(); break;
            case Workspace.Matchday: RefreshMatchdayGround(); break;
            case Workspace.World:
                RefreshWorldAtlas();
                RefreshDatedCalendar();
                break;
        }
    }

    /// <param name="fixture">The fixture selected in the matchday list, or null when there is none.</param>
    private void ShowChoreography(Fixture fixture)
    {
        var organization = GetSelectedOrganization();
        var isHome = fixture is not null && fixture.Kind != FootballFixtureKind.NationalFriendly
            && _simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Home;
        var confirmed = isHome ? _simulator.ChoreographyFor(organization.Id, fixture!.Id) : null;
        RefreshHomeOrder(organization, fixture, null);
        _footballOption.Visible = false;
        _quoteStudy.Hide();
        SetRevisionReview(isHome && confirmed == null && _reviewedStandFixture == fixture.Id);
        _choreographySection.Visible = isHome;
        if (!isHome) return;
        _choreoChoiceRow.Visible = confirmed is null;
        _choreoCommit.Visible = confirmed is null;

        // Proposals already exchanged for this fixture stay visible, including refusals.
        var exchanged = _simulator.ChoreographyProposalsFor(organization.Id, fixture!.Id)
            .Select(proposal => $"{MatchDate(proposal.ProposedOn)} · {DisplayProposalLine(proposal,fixture)}")
            .ToList();
        if (confirmed is not null)
        {
            var who = confirmed.Partner is { } partner
                ? Ui("matchday-display-shares", OrganizationName(confirmed.OrganizationId), Money(confirmed.Cost), OrganizationName(partner.OrganizationId), Money(partner.Cost))
                : Ui("matchday-display-self-paid", Money(confirmed.Cost));
            _choreoDetails.Text = Ui("matchday-display-receipt", LayoutName(confirmed.LayoutId, confirmed.LayoutLabel),
                MatchDate(confirmed.ConfirmedOn), confirmed.MinimumParticipants, who);
            if (confirmed.Cancellation != null)
                _choreoDetails.Text += "\n" + DisplayCalledOff(confirmed.Cancellation);
            RenderChoreographyPattern(confirmed.Pattern, confirmed.Cancellation == null ? 1f : 0.4f, confirmed.Design);
            if (confirmed.Design is { } printed)
            {
                var source=_simulator.GetStandDesign(printed.DesignId).Revisions.Single(r=>r.Number==printed.Revision);
                if (_world.LastReview(confirmed.OrganizationId,fixture.Id,source.HistoryId) is
                    {Caption:true,Verdict:MotifVerdict.Accepted} approval && confirmed.Cancellation==null)
                    exchanged.Add(BiographyText("Programme","Программка")+"   /   "+SignedCaption(source,approval));
            }
            _choreoPreview.Text = string.Join("\n", exchanged);
            BindOrderBench(organization, fixture, null, confirmed);
            return;
        }

        var partners = _simulator.ChoreographyPartnerCandidates(organization.Id, fixture.Id);
        if (_choreoPartnerId is { } remembered && partners.All(item => item.Id != remembered))
            _choreoPartnerId = null;
        _choreoPartnerSelector.Clear();
        _choreoPartnerSelector.AddItem(Ui("matchday-display-solo"));
        _choreoPartnerSelector.SetItemMetadata(0, string.Empty);
        _choreoPartnerSelector.Select(0);
        for (var index = 0; index < partners.Count; index++)
        {
            _choreoPartnerSelector.AddItem(Ui("matchday-display-joint", OrganizationName(partners[index].Id)));
            _choreoPartnerSelector.SetItemMetadata(index + 1, partners[index].Id.Value.ToString());
            if (partners[index].Id == _choreoPartnerId)
                _choreoPartnerSelector.Select(index + 1);
        }
        // Switching the payer or layout refreshes the same dated payment slip before anything is booked.
        var options = _simulator.PreviewChoreographyOptions(organization.Id, fixture.Id, _choreoLayoutId);
        var layouts = options.Select(preview => preview.Layout).DistinctBy(layout => layout.Id).ToList();
        if (layouts.All(layout => layout.Id != _choreoLayoutId))
            _choreoLayoutId = ChoreographyCatalog.CoordinatedFlags;
        Fill(_choreoLayoutSelector, layouts.Select(layout => (LayoutName(layout.Id, layout.Label), layout.Id)), _choreoLayoutId);
        var previews = options.Where(preview => preview.Layout.Id == _choreoLayoutId);
        var selected = previews.FirstOrDefault(preview => preview.PartnerId == _choreoPartnerId);
        if (selected is null)
        {
            _choreoDetails.Text = Ui("matchday-display-unavailable");
            _choreoPreview.Text = string.Empty;
            _choreoCommit.Disabled = true;
            BindOrderBench(organization, fixture, null, null);
            return;
        }

        _choreoDetails.Text = Ui("matchday-display-preview", LayoutName(selected.Layout.Id, selected.Layout.Label), MatchDate(fixture.Date));
        RefreshHomeOrder(organization, fixture, selected);
        _quoteStudy.Visible = selected.Layout.Design != null && selected.UnavailableReason == null;
        var notes = new List<string>(exchanged);
        if (selected.PartnerId is { } guest)
        {
            var work=StandWork.Before(_world,organization.Id,guest,_world.CurrentDate);
            bool flags=selected.Layout.Id==StandWork.Flags;
            bool quick=flags && work.Reference!=null;
            int window=quick ? StandWork.Notice : ChoreographyCatalog.PartnerNoticeDays;
            notes.Add(Ui("matchday-display-partner-policy",window,Money(ChoreographyCatalog.PartnerReserve)));
            if(flags)
            {
                if(work.PaidDates!=0) notes.Add(StandWorkLine(work));
                notes.Add(FlagNotice(work));
            }
            var scope = _simulator.DisplayScope(organization.Id, guest, fixture.Id, selected.Layout.Id);
            if (scope.HasTerms) notes.Add(DisplayTerms(organization.Id, guest, scope, true));
            if (scope.GuestDeclinesAppeal)
            {
                _footballOption.Visible = true;
                bool refused = _simulator.ChoreographyProposalsFor(organization.Id, fixture.Id).Any(p =>
                    p.PartnerId == guest && p.LayoutId == selected.Layout.Id && p.ProposedOn == _world.CurrentDate &&
                    p.DeclineReason == CampaignSimulator.NeutralDisplayRefusal);
                if (refused) _choreoCommit.Visible = false;
            }
        }
        _choreoPreview.Text = string.Join("\n", notes);
        RenderChoreographyPattern(selected.Layout.Pattern, selected.ProjectedResult == ChoreographyResult.Complete ? 1f : 0.85f, selected.Layout.Design);

        _choreoCommit.Text = selected.PartnerId is { } proposeTo
            ? Ui("matchday-display-propose", OrganizationName(proposeTo), MatchDate(fixture.Date), Money(selected.OrganizerCost))
            : Ui("matchday-book-dated", Money(selected.OrganizerCost), LayoutName(selected.Layout.Id, selected.Layout.Label), MatchDate(fixture.Date));
        _choreoCommit.Disabled = selected.UnavailableReason is not null;
        _choreoCommit.AccessibilityDescription = _choreoCommit.TooltipText = DisplayBlock(organization, fixture, selected) ?? string.Empty;
        BindOrderBench(organization, fixture, selected, null);
    }

    /// <summary>Draws a stored pattern as coloured cells. A dimmed grid means the projected display would be incomplete.</summary>
    private void RenderChoreographyPattern(IReadOnlyList<string> pattern, float opacity, ChoreographyDesignTerms design = null)
    {
        _choreoGrid.Modulate = new Color(1f, 1f, 1f, opacity);
        if (design is null)
        {
            DrawCultureGrid(_choreoGrid, pattern);
            return;
        }
        var revision = _simulator.GetStandDesign(design.DesignId).Revisions.Single(item => item.Number == design.Revision);
        var top = StandDesignGeometry.Compose(revision.Rows, revision.Columns, revision.Layers);
        DrawCultureGrid(_choreoGrid, pattern, (row, column) => row >= revision.Rows || column >= revision.Columns || top[row, column] < 0
            ? null : StandLetter.At(revision.Layers[top[row, column]], row, column));
    }

    private void OnChoreographyLayoutSelected(long index)
    {
        _choreoLayoutId = _choreoLayoutSelector.GetItemMetadata((int)index).AsString();
        ShowChoreographyError(string.Empty);
        ShowChoreography(SelectedMatchdayFixture());
    }

    private void OnChoreographyPartnerSelected(long index)
    {
        var value = _choreoPartnerSelector.GetItemMetadata((int)index).AsString();
        _choreoPartnerId = value.Length == 0 ? null : new OrganizationId(Guid.Parse(value));
        ShowChoreographyError(string.Empty);
        ShowChoreography(SelectedMatchdayFixture());
    }

    private Fixture SelectedMatchdayFixture()
    {
        var organization = GetSelectedOrganization();
        return PlanFixture(organization, MatchdayFixtures(organization)) is { Result: null } fixture ? fixture : null;
    }

    private void CommitChoreography()
    {
        var organization = GetSelectedOrganization();
        if (SelectedMatchdayFixture() is not { } fixture) return;
        var layoutLabel = _choreoLayoutSelector.Selected < 0 ? _choreoLayoutId
            : _choreoLayoutSelector.GetItemText(_choreoLayoutSelector.Selected);
        try
        {
            if (_choreoPartnerId is { } partnerId)
            {
                _simulator.Execute(new ProposeJointChoreographyCommand(organization.Id, fixture.Id, _choreoLayoutId, partnerId));
                var answer = _simulator.ChoreographyProposalsFor(organization.Id, fixture.Id).Last();
                RefreshAll();
                if (answer.DeclineReason == CampaignSimulator.NeutralDisplayRefusal)
                {
                    ShowChoreographyError(string.Empty);
                    _statusLabel.Text = BiographyText("The partner declined the appeal. No charge.",
                        "Партнёр отказался от обращения. Списаний нет.");
                    if (_footballOption.Visible) _footballOption.GrabFocus();
                }
                else if (answer.Response == ProposalResponse.Accepted)
                {
                    _statusLabel.Text = BiographyText(
                        $"{OrganizationName(partnerId)} accepted. Joint {layoutLabel} confirmed. Both shares are in the ledgers.",
                        $"{OrganizationName(partnerId)} принимает предложение. Совместный показ «{layoutLabel}» подтверждён. Доли внесены в обе кассовые книги.");
                }
                else
                {
                    var why = RussianDisplayRefusal(answer,fixture);
                    ShowChoreographyError(BiographyText($"{OrganizationName(partnerId)} declined: {answer.DeclineReason}",
                        $"{OrganizationName(partnerId)} отклоняет предложение. Причина — {why}."));
                    _statusLabel.Text = BiographyText("Refusal recorded. Nothing charged. You can still prepare on your own.",
                        "Отказ записан. Списаний нет. Можно подготовить показ своими силами.");
                }
            }
            else
            {
                _simulator.Execute(new ConfirmChoreographyCommand(organization.Id, fixture.Id, _choreoLayoutId));
                RefreshAll();
                _statusLabel.Text = RoomText("status.confirmed", OrganizationName(organization.Id), layoutLabel);
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            // Validation happens before any mutation, so only the planning view needs refreshing.
            RefreshMatchdays();
            ShowChoreographyError(BiographyText($"Choreography rejected: {exception.Message}",
                "Проверьте доступность показа, состав и кассу перед подтверждением."));
            _statusLabel.Text = BiographyText("Choreography rejected. No funds were spent and nothing was recorded.",
                "Показ не подтверждён. Списаний и новых заказов нет.");
        }
    }

    private void ShowChoreographyError(string message)
    {
        _choreoError.Text = message;
        _choreoError.Visible = message.Length > 0;
    }

    private string RussianDisplayRefusal(ChoreographyProposal answer, Fixture fixture) => answer.DeclineReason switch
    {
        CampaignSimulator.NeutralDisplayRefusal => "по правилу нейтралитета группа не оплачивает обращения. Можно предложить футбольный показ",
        { } s when s.StartsWith("it is already", StringComparison.Ordinal) => "на этот матч уже запланирован другой показ",
        { } s when s.StartsWith("it needs", StringComparison.Ordinal) =>
            $"до игры осталось {fixture.Date.DayNumber - answer.ProposedOn.DayNumber} дн., нужно хотя бы {ChoreographyCatalog.PartnerNoticeDays}",
        { } s when s.StartsWith("paying", StringComparison.Ordinal) =>
            $"после взноса {Money(answer.PartnerCost)} в кассе останется меньше резерва {Money(ChoreographyCatalog.PartnerReserve)}",
        { } s when s.StartsWith("it has no", StringComparison.Ordinal) => "некому участвовать в показе",
        _ => "условия не подошли"
    };

    private string DisplayTerms(OrganizationId host, OrganizationId guest, JointDisplayScope scope, bool preview)
    {
        string Rule(PolicyPosition? rule) => rule switch
        {
            PolicyPosition.For => BiographyText("neutral", "нейтралитет"),
            PolicyPosition.Against => BiographyText("appeals by vote", "обращения по решению группы"),
            _ => BiographyText("no rule adopted", "нет принятого правила")
        };
        string purpose = !scope.Appeal
            ? BiographyText("Shared materials and crew only. Each group keeps its own position.",
                "Вместе готовим материалы и выход на трибуну. Каждая группа сохраняет свою позицию.")
            : preview && scope.GuestDeclinesAppeal
                ? BiographyText("The partner cannot fund this appeal. Offer flags or cards instead.",
                    "Партнёр не может оплатить обращение. Предложите флаги или карточки.")
                : BiographyText("The host signs the appeal. The partner provides materials and crew.",
                    "Обращение подписывают организаторы. Вклад партнёра — материалы и помощь на трибуне.");
        return $"{OrganizationName(host)} · {Rule(scope.Host)}    /    {OrganizationName(guest)} · {Rule(scope.Guest)}\n{purpose}";
    }

    private string StandWorkLine(StandWork work)
    {
        var quality=work.BestQuality?.ToString() ?? "—";
        return BiographyText(
            $"Year · completed {work.Completed}/{work.PaidDates} · largest crew {work.LargestCrew} · design {quality} · partners {work.Partners} · parcels {work.Parcels} · years on the stand {work.ActiveYears}",
            $"За год · показов {work.Completed}/{work.PaidDates} · самая большая команда {work.LargestCrew} · эскиз {quality} · партнёров {work.Partners} · наборов {work.Parcels} · лет с показами {work.ActiveYears}");
    }

    private string FlagNotice(StandWork work)
    {
        if(work.RecentSetback)
            return BiographyText("A display fell short in the last 90 days. Allow the full three days.",
                "За последние 90 дней был неполный показ. Понадобятся все три дня.");
        if(work.Reference==null || work.Performed is not {} day)
            return BiographyText("Two days for flags after a full joint display with this partner or your own design scoring 70+ in the last year.",
                "Для флагов хватит двух дней после полного показа с этим партнёром или своего эскиза на 70+ за последний год.");
        return (work.Shared ? BiographyText("Two days for flags · joint display ","Флаги за два дня · общий показ ") :
            BiographyText("Two days for flags · original artwork ","Флаги за два дня · авторский эскиз "))+MatchDate(day);
    }

    private string DisplayProposalLine(ChoreographyProposal offer,Fixture fixture)
    {
        var line = DisplayAnswer(offer, fixture);
        if(offer.Reference!=null && _simulator.HistoryTextFor(offer.HistoryId, GetSelectedOrganization().Id)!=null)
            line+="\n"+FlagNotice(StandWork.Before(_world,offer.ProposerId,offer.PartnerId,offer.ProposedOn));
        if (offer.Response != ProposalResponse.Accepted ||
            _simulator.HistoryTextFor(offer.HistoryId, GetSelectedOrganization().Id) == null ||
            _simulator.DisplayScopeAt(offer) is not { HasTerms:true } scope) return line;
        return line + "\n" + DisplayTerms(offer.ProposerId, offer.PartnerId, scope, false);
    }

    private string DisplayAnswer(ChoreographyProposal offer,Fixture fixture)
    {
        if (_simulator.HistoryTextFor(offer.HistoryId, GetSelectedOrganization().Id) is not { } entry)
            return BiographyText("This record is private.","Запись закрыта.");
        if (!_russian) return entry;
        var layout = LayoutName(offer.LayoutId,ChoreographyCatalog.Find(offer.LayoutId)?.Label ?? "Совместный показ");
        var plan = $"{OrganizationName(offer.ProposerId)} → {OrganizationName(offer.PartnerId)} · {layout} · " +
            $"{FixtureLabel(fixture)}, {MatchDate(fixture.Date)} · доли {Money(offer.ProposerCost)} / {Money(offer.PartnerCost)}";
        return offer.Response == ProposalResponse.Accepted ? plan + " · Принято."
            : plan + $" · Отказ — {RussianDisplayRefusal(offer,fixture)}. Списаний нет.";
    }

    private string DisplayResultLine(OrganizationId observer, Choreography item, ChoreographyOutcome result)
    {
        if (_simulator.HistoryTextFor(result.HistoryId,observer) == null)
            return BiographyText("This record is private.","Запись закрыта.");
        var hands = BiographyText($"{result.Participants} took part · minimum {item.MinimumParticipants}",
            $"Участвовали {result.Participants} · минимум {item.MinimumParticipants}");
        var split = item.Partner is { } partner ? " · " +
            $"{OrganizationName(item.OrganizationId)} {result.OrganizerParticipants.Count} / " +
            $"{OrganizationName(partner.OrganizationId)} {result.PartnerParticipants.Count}" : "";
        var score = result is {Participants:>0,Quality:{ } rating}
            ? BiographyText($" · Score {rating}/100",$" · Оценка {rating}/100") : "";
        return $"{ResultLabel(result.Result)} · {hands}{split}{score}";
    }

    /// <summary>Persisted choreography outcomes and refused proposals for the selected organization, newest fixture first.</summary>
    private void RefreshChoreographyRecord(Organization organization)
    {
        var lines = new List<string>();
        var involved = _world.Choreographies
            .Where(item => item.Involves(organization.Id))
            .Select(item => (Item: item, Fixture: _world.Fixtures.SingleOrDefault(fixture => fixture.Id == item.FixtureId)))
            .Where(entry => entry.Fixture is not null)
            .OrderByDescending(entry => entry.Fixture!.Date);
        foreach (var (item, fixture) in involved)
        {
            var score = fixture!.Result is { } result ? $" {result.HomeGoals}-{result.AwayGoals}" : string.Empty;
            var paid = item.OrganizationId == organization.Id ? item.Cost : item.Partner!.Cost;
            var detail = item.Cancellation is { } stopped ? DisplayCalledOff(stopped) : item.Outcome is { } outcome
                ? DisplayResultLine(organization.Id,item,outcome)
                : Ui("matchday-record-awaiting");
            lines.Add($"{MatchDate(fixture.Date)}  {FixtureLabel(fixture)}{score}  |  {LayoutName(item.LayoutId, item.LayoutLabel)} ({Money(paid)})  |  {detail}");
        }
        foreach (var proposal in _world.ChoreographyProposals
                     .Where(item => item.Response == ProposalResponse.Declined && (item.ProposerId == organization.Id || item.PartnerId == organization.Id))
                     .OrderByDescending(item => item.ProposedOn))
            if (_world.Fixtures.FirstOrDefault(f => f.Id == proposal.FixtureId) is { } proposedFixture)
                lines.Add($"{MatchDate(proposal.ProposedOn)}  |  {DisplayProposalLine(proposal,proposedFixture)}");

        _choreoRecord.Text = lines.Count == 0
            ? Ui("matchday-display-record-empty")
            : Ui("matchday-display-record-title") + "\n" + string.Join("\n", lines);
    }

    // Use the observer-specific projection for public facts, private evidence and inquiry availability.
    private void RefreshIceberg()
    {
        // RefreshAll, a meeting, a new lead and a changed dossier all enter here.
        // Invalidate even while the chart is folded or its workspace is hidden.
        _contactProjectionSource = null;
        var observer = GetSelectedOrganization();
        RefreshPolicyRelationships(observer);
        var subjects = _world.Organizations.Values.Where(item => item.Id != observer.Id).OrderBy(item => item.Name).ToList();
        _icebergSubjectSelector.Clear();
        if (subjects.Count == 0)
        {
            _icebergSubjectId = null;
            _relationshipDossier = null;
            RefreshDossierClaims();
            RefreshRelationshipTimeline(null);
            RefreshRelationshipNetwork();
            MarkRelationshipTier(null);
            _icebergTier.Text = Ui("iceberg-no-other-group");
            _relationshipConfidence.Text = string.Empty;
            _relationshipConfidence.Hide();
            _relationshipTierReasonsPanel.Hide();
            _relationshipTierReasons.Text = string.Empty;
            RefreshRelationshipRequest(null);
            _icebergUncertainty.Text = _icebergAbove.Text = _icebergBelow.Text = _icebergTheirView.Text = _icebergClaimDetails.Text = string.Empty;
            _inquiryButton.Disabled = _meetingButton.Disabled = true;
            ShowRelationshipActionReason(null, null);
            return;
        }

        if (_icebergSubjectId is not { } remembered || subjects.All(item => item.Id != remembered))
            _icebergSubjectId = subjects[0].Id;
        for (var index = 0; index < subjects.Count; index++)
        {
            _icebergSubjectSelector.AddItem(OrganizationName(subjects[index].Id));
            _icebergSubjectSelector.SetItemMetadata(index, subjects[index].Id.Value.ToString());
            if (subjects[index].Id == _icebergSubjectId)
                _icebergSubjectSelector.Select(index);
        }

        _icebergSubjectSelector.TooltipText = _icebergSubjectSelector.Text;
        var view = _simulator.ViewIceberg(observer.Id, _icebergSubjectId!.Value);
        _icebergTier.Text = TierName(view.Tier.Visible);
        MarkRelationshipTier(view.Tier.Visible);
        _relationshipConfidence.Text = view.Tier.IfOpenClaimsHold is { } possible
            ? Ui("iceberg-if-claims-hold", TierName(possible))
            : string.Empty;
        _relationshipConfidence.Visible = view.Tier.IfOpenClaimsHold is not null;
        RefreshRelationshipRequest(view.SubjectId);
        _icebergUncertainty.Text = view.Tier.Visible == RelationshipTier.Unknown
            ? Ui("iceberg-insufficient", view.Tier.Inputs.Evidence, _simulator.TierPolicy.MinimumEvidence)
            : Ui("iceberg-confidence", Ui(view.Tier.Confidence switch
            {
                TierConfidence.Low => "iceberg-confidence-low",
                TierConfidence.Moderate => "iceberg-confidence-moderate",
                _ => "iceberg-confidence-high"
            }), view.Tier.Inputs.Evidence);
        _relationshipTierReasonsPanel.Visible = view.Tier.Reasons.Count > 0;
        _relationshipTierReasons.Text = string.Join("\n", view.Tier.Reasons.Select(reason => $"— {EvidenceReason(reason)}"));
        _icebergAbove.Text = Lines(view.AboveSurface, Ui("iceberg-no-public-records"));
        _icebergBelow.Text = Lines(view.BelowSurface, Ui("iceberg-no-own-records"));
        _icebergTheirView.Text = ObservedRelationshipText(view);

        SetAvailability(_meetingButton, view.MeetingUnavailableReason);
        var noLead = view.InquiryUnavailableReason == $"Your contacts have nothing new to say about {view.SubjectName}.";
        var inquiryReason = noLead ? RelationshipUi("action.no-new-lead") : view.InquiryUnavailableReason;
        SetAvailability(_inquiryButton, inquiryReason);
        ShowRelationshipActionReason(inquiryReason, view.MeetingUnavailableReason);

        _relationshipDossier = view;
        RefreshDossierClaims();
        RefreshRelationshipTimeline(view);
        RefreshRelationshipNetwork();

        string Lines(IReadOnlyList<IcebergEntry> entries, string empty) =>
            entries.Count == 0
                ? empty
                : string.Join("\n", entries.Select(entry => IcebergEvidenceLine(entry)));
    }

    private void ShowClaim(IcebergClaimView claim)
    {
        _selectedClaimId = claim.Id;
        ClearChildren(_icebergClaimButtons);
        var explanation = _russian ? Ui(claim.Status switch
        {
            ClaimStatus.Unconfirmed => "iceberg-one-source",
            ClaimStatus.Credible => "iceberg-independent-source",
            ClaimStatus.Confirmed => "iceberg-direct-confirmation",
            ClaimStatus.Disputed => "iceberg-contradiction",
            _ => "iceberg-no-longer-applies"
        }) : claim.StatusExplanation;
        var lastCheck = claim.EvidenceDetails.Where(item => item.Method != EvidenceMethod.Inquiry)
            .Select(item => (DateOnly?)item.Date).Max();
        var dated = RelationshipUi("claims.learned", MatchDate(claim.LearnedOn)) + " · "
            + (lastCheck is { } recent ? RelationshipUi("claims.checked", MatchDate(recent)) : RelationshipUi("claims.unchecked"));
        _icebergClaimDetails.Text = $"{IcebergClaimStatement(claim.LeadId, claim.Statement)}\n{IcebergClaimLabel(claim.Status)} · {explanation}\n{dated}\n"
            + string.Join("\n", claim.EvidenceDetails.Select(ClaimEvidenceCaption));
        foreach (var check in claim.Checks)
        {
            var claimId = claim.Id;
            var method = check.Method;
            var label = method == EvidenceMethod.SecondSource
                ? Ui("iceberg-second-source", Money(RelationshipIcebergPolicy.SecondSourceCost)) : Ui("iceberg-direct-question");
            var button = AddButton(_icebergClaimButtons, label, () => CheckClaim(claimId, method));
            button.Name="claim-check-"+method;
            SetAvailability(button, check.UnavailableReason);
            if (method == EvidenceMethod.DirectQuestion && !button.Disabled)
                button.TooltipText = Ui("iceberg-direct-caution");
        }
    }

    private string IcebergClaimLabel(ClaimStatus status) => Ui(status switch
    {
        ClaimStatus.Unconfirmed => "iceberg-unconfirmed",
        ClaimStatus.Credible => "iceberg-credible",
        ClaimStatus.Confirmed => "iceberg-confirmed",
        ClaimStatus.Disputed => "iceberg-disputed",
        _ => "iceberg-outdated"
    });

    private string IcebergClaimStatement(InformationLeadId? leadId, string recorded)
    {
        if (!_russian) return recorded;
        if (leadId == CampaignFactory.PilotFinancesLeadId) return Ui("iceberg-pilot-finances");
        if (leadId == CampaignFactory.PilotMergerRumorLeadId) return Ui("iceberg-pilot-merger");
        if (leadId == CampaignFactory.PilotStandRumorLeadId) return Ui("iceberg-pilot-stand");
        return recorded;
    }

    private static void SetAvailability(Button button, string reason)
    {
        button.Disabled = reason is not null;
        button.TooltipText = reason ?? string.Empty;
    }

    private void OnIcebergSubjectSelected(long index)
    {
        _icebergSubjectId = new OrganizationId(Guid.Parse(_icebergSubjectSelector.GetItemMetadata((int)index).AsString()));
        _mapCursor = _icebergSubjectId.Value.Value.ToString();
        _mapLayer = null;
        _disclosedNetworkSubject = null;
        _selectedClaimId = null;
        ShowIcebergError(string.Empty);
        RefreshIceberg();
    }

    private void OnIcebergClaimSelected(long index)
    {
        _selectedClaimId = new KnowledgeClaimId(Guid.Parse(_icebergClaimList.GetItemMetadata((int)index).AsString()));
        ShowIcebergError(string.Empty);
        RefreshIceberg();
    }

    private void MakeInquiry() => RunIcebergAction(() =>
    {
        var observer = GetSelectedOrganization();
        var before = _world.KnowledgeClaims.Count;
        _simulator.Execute(new InquireAboutOrganizationCommand(observer.Id, _icebergSubjectId!.Value));
        var claim = _world.KnowledgeClaims[before];
        _selectedClaimId = claim.Id;
        return Ui("iceberg-inquiry-recorded", RelationshipIcebergPolicy.InquiryCost, IcebergClaimStatement(claim.LeadId, claim.Statement));
    });

    private void HoldMeeting() => RunIcebergAction(() =>
    {
        var observer = GetSelectedOrganization();
        var pendingBefore = _simulator.PendingPlayerEvents().Count;
        _simulator.Execute(new HoldOpenMeetingCommand(observer.Id, _icebergSubjectId!.Value));
        var request = _simulator.PendingPlayerEvents().Count > pendingBefore ? Ui("iceberg-meeting-request") : string.Empty;
        return Ui("iceberg-meeting-recorded", OrganizationName(_icebergSubjectId!.Value), RelationshipIcebergPolicy.MeetingCost, request);
    });

    private void CheckClaim(KnowledgeClaimId claimId, EvidenceMethod method) => RunIcebergAction(() =>
    {
        var updated = _simulator.CorroborateClaim(GetSelectedOrganization().Id, claimId, method);
        var response=updated.Evidence[^1];
        return Ui("iceberg-claim-checked", IcebergClaimLabel(updated.Status),
            _russian ? EvidenceResult(response.Method,response.Finding) : response.Summary);
    });

    /// <summary>All iceberg commands validate before mutating, so a rejection only needs the panel refreshed.</summary>
    private void RunIcebergAction(Func<string> action)
    {
        try
        {
            var message = action();
            RefreshAll();
            _statusLabel.Text = message;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            RefreshIceberg();
            ShowIcebergError(Ui("iceberg-action-failed", exception.Message));
            _statusLabel.Text = Ui("iceberg-no-payment");
        }
    }

    private void ShowIcebergError(string message)
    {
        _icebergError.Text = message;
        _icebergError.Visible = message.Length > 0;
    }

    private string ResultLabel(ChoreographyResult result) => result switch
    {
        ChoreographyResult.Complete => Ui("display-complete"),
        ChoreographyResult.Partial => Ui("display-partial"),
        _ => Ui("display-missed")
    };

    /// <summary>The record as the selected organization may see it; never the raw description of a record it cannot see.</summary>
    private string HistoryText(EventId id) =>
        _simulator.HistoryTextFor(id, GetSelectedOrganization().Id) ?? "(not visible to this organization)";

    private string OrganizationName(OrganizationId id) =>
        _world.Organizations.TryGetValue(id, out var organization) ? Terrace.Application.PilotNames.Of(organization).In(_russian) : id.Value.ToString();

    private void RefreshMatchdays()
    {
        _matchdayPicker.Clear();
        ClearChildren(_matchdayButtons);
        var organization = GetSelectedOrganization();
        var active = PlanFixture(organization, MatchdayFixtures(organization));
        _matchdayPicker.Visible = active is not null;
        if (active is null)
        {
            _matchdayDetails.Text = Ui("matchday-no-calendar");
            ShowChoreography(null);
        }
        else
        {
            var choices = _simulator.UpcomingMatchdays(organization.Id).Append(active).DistinctBy(item => item.Id)
                .OrderBy(item => item.Date).ThenBy(item => item.Id.Value);
            var selected = 0;
            foreach (var fixture in choices)
            {
                var heading = $"{MatchDate(fixture.Date)} · {FixtureLabel(fixture)}";
                if (fixture.Result is not null) heading += " · " + Ui("matchday-played-picker");
                _matchdayPicker.AddItem(heading);
                _matchdayPicker.SetItemTooltip(_matchdayPicker.ItemCount - 1, heading);
                _matchdayPicker.SetItemMetadata(_matchdayPicker.ItemCount - 1, fixture.Id.Value.ToString());
                if (fixture.Id == active.Id) selected = _matchdayPicker.ItemCount - 1;
            }
            _matchdayPicker.Select(selected);
            _matchdayPicker.TooltipText = _matchdayPicker.Text;
            ShowMatchday(active);
            ShowChoreography(active.Result is null ? active : null);
        }

        RefreshMatchdayOutcomes(organization);
        RefreshChoreographyRecord(organization);
    }

    private void ShowMatchday(Fixture fixture)
    {
        ClearChildren(_matchdayButtons);
        var organization = GetSelectedOrganization();
        var lines = new List<string>();
        if (_simulator.CancelledMatchdayPlanFor(organization.Id, fixture.Id)?.Cancellation is { } cancellation)
        {
            _matchdayDetails.Text = CancelledTravelText(cancellation);
            return;
        }
        if (fixture.Result is not null)
        {
            _matchdayDetails.Text = Ui("matchday-played-lock", MatchDate(fixture.Date));
            return;
        }
        if (_simulator.MatchdayPlanFor(organization.Id, fixture.Id) is { } plan)
        {
            _matchdayDetails.Text = Ui("matchday-booking-confirmed", TravelContract(plan.OptionId, plan.Capacity), MatchDate(plan.ConfirmedOn));
            return;
        }

        lines.Add(Ui("matchday-booking-binding"));
        var quotes = _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id);
        foreach (var preview in quotes)
        {
            var seats = preview.Option.Capacity is { } capacity ? Ui("matchday-seats", capacity) : Ui("matchday-no-limit");
            lines.Add(Ui("matchday-booking-estimate", TravelContract(preview.Option.Id, preview.Option.Capacity), Money(preview.Option.Cost), seats,
                preview.ProjectedAttendance, preview.EligibleRoster, Money(preview.BalanceAfter), MatchDate(fixture.Date.AddDays(-preview.BookingDays))));
            if (preview.UnavailableReason is { } reason) lines.Add(MatchdayBookingReason(reason, fixture, preview));
            AddMatchdayBookingButton(_matchdayButtons, fixture, preview, "matchday-book-in-details");
        }

        if (quotes.Any(q => q.FundingGap > 0))
        {
            if (quotes.Where(q => q.UnavailableReason == null).MinBy(q => q.Option.Cost) is { } alternative)
                lines.Add(BiographyText("Available today", "Сегодня доступно") + "   /   "
                    + OptionLabel(alternative.Option.Id) + " · " + Money(alternative.Option.Cost));
            var review = RoomLink(_matchdayButtons, BiographyText("Review the budget", "Проверить бюджет"), () =>
            {
                OpenAccounts("audit");
                Callable.From(() =>
                {
                    if (_cashbookOpening.IsVisibleInTree())
                    {
                        _cashbookOpening.GrabFocus();
                        _campaignScroll.EnsureControlVisible(_cashbookOpening);
                    }
                }).CallDeferred();
            });
            review.Name = "matchday-review-shortfall";
        }
        _matchdayDetails.Text = string.Join("\n", lines);
    }

    private Button AddMatchdayBookingButton(Container parent, Fixture fixture, MatchdayPlanPreview preview, string name)
    {
        var option = preview.Option;
        var owner = GetSelectedOrganization();
        var button = AddButton(parent, Ui("matchday-book-dated", Money(option.Cost), OptionLabel(option.Id), MatchDate(fixture.Date)),
            () => ConfirmMatchdayPlan(owner.Id, fixture.Id, option.Id));
        button.Name = name + "-" + option.Id;
        button.ThemeTypeVariation = TerraceDesign.Payment;
        SetAvailability(button, MatchdayBookingReason(preview.UnavailableReason, fixture, preview));
        if (button.Disabled) button.AccessibilityDescription = button.TooltipText;
        if (!button.Disabled) button.TooltipText = BiographyText("Charged today · ", "Спишется сегодня · ") + MatchDate(_world.CurrentDate)
            + "   /   " + BiographyText("Match · ", "Матч · ") + MatchDate(fixture.Date)
            + "   /   " + BiographyText("Cash left · ", "Останется · ") + Money(preview.BalanceAfter);
        return button;
    }

    private string MatchdayBookingReason(string reason, Fixture fixture = null, MatchdayPlanPreview preview = null) => reason switch
    {
        HomeMandate.Block => BiographyText(reason,"Группа приостановила новые заявки на домашние матчи. Личные билеты доступны отдельно."),
        StandCompact.Blocked => BiographyText(reason,"Совет приостановил общие заказы. Личные билеты оформляются отдельно."),
        CampaignSimulator.SoldOut => BiographyText("Guest allocation sold out", "Гостевая квота исчерпана"),
        CampaignSimulator.OpenSaleOnly => BiographyText("Last ticket held for an individual", "Последний билет пока доступен только для личной покупки"),
        CoastAgreement.Notice or CoastAgreement.Closed or CoastAgreement.TooLate => PassageText(reason),
        "Plans must be confirmed before matchday." => Ui("matchday-booking-too-late"),
        "No available attendees can enter under Fan ID or the group's boycott." => Ui("matchday-booking-access-block"),
        "The club's international competition licence is suspended until the federation clears it." => Ui("matchday-booking-licence"),
        _ when preview is not null && reason == $"{preview.Option.Label} requires a booking at least {preview.BookingDays} days before the fixture." =>
            ExchangeUi("ticket-deadline", MatchDate(fixture.Date.AddDays(-preview.BookingDays))),
        _ when preview is { FundingGap: > 0 } =>
            Ui("matchday-booking-short", Money(preview.Option.Cost), Money(GetSelectedOrganization().Cash), Money(preview.FundingGap)),
        _ => reason
    };

    private void RefreshMatchdayOutcomes(Organization organization)
    {
        var plans = _world.MatchdayPlans
            .Where(plan => plan.OrganizationId == organization.Id)
            .Select(plan => (Plan: plan, Fixture: _world.Fixtures.SingleOrDefault(fixture => fixture.Id == plan.FixtureId)))
            .Where(entry => entry.Fixture is not null)
            .Select(entry => (entry.Plan, Fixture: entry.Fixture!))
            .OrderByDescending(entry => entry.Fixture.Date)
            .ToList();
        if (plans.Count == 0)
        {
            _matchdayOutcomes.Text = Ui("matchday-record-empty");
            return;
        }

        var lines = new List<string> { Ui("matchday-record-title") };
        foreach (var (plan, fixture) in plans)
        {
            var score = fixture.Result is { } result ? $" {result.HomeGoals}-{result.AwayGoals}" : string.Empty;
            var detail = plan.Cancellation is { } cancellation ? CancelledTravelText(cancellation)
                : plan.Outcome is not { } outcome ? Ui("matchday-record-awaiting")
                : Ui("matchday-record-attendance", outcome.Attendance, outcome.EligibleRoster)
                  + (outcome.LeftBehind.Count > 0
                      ? Ui("matchday-left", Names(outcome.LeftBehind))
                      : string.Empty);
            lines.Add($"{MatchDate(fixture.Date)}  {FixtureLabel(fixture)}{score}  |  {TravelContract(plan.OptionId, plan.Capacity)} ({plan.Cost:0.00})  |  {detail}");
        }

        _matchdayOutcomes.Text = string.Join("\n", lines);
    }

    private void OnMatchdaySelected(long index)
    {
        if (Guid.TryParse(_matchdayPicker.GetItemMetadata((int)index).AsString(), out var id))
            ChoosePlanFixture(new FixtureId(id));
    }

    private void ConfirmMatchdayPlan(OrganizationId owner, FixtureId fixtureId, string optionId)
    {
        var organization = GetSelectedOrganization();
        if (organization.Id != owner || SelectedMatchdayFixture()?.Id != fixtureId) return;
        try
        {
            _simulator.Execute(new ConfirmMatchdayPlanCommand(organization.Id, fixtureId, optionId));
            RefreshAll();
            if (_legacyMatchday.IsVisibleInTree()) _matchdayPicker.GrabFocus();
            else FocusPressedIn(_matchdayGround);
            _statusLabel.Text = Ui("matchday-booked-status", OrganizationName(organization.Id), OptionLabel(optionId));
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            // Validation happens before any mutation, so only the planning view needs refreshing.
            RefreshMatchdays();
            ShowMatchdayError(MatchdayBookingReason(exception.Message));
            _statusLabel.ShowMessage(Feedback.Changed, Ui("matchday-booking-rejected", MatchdayBookingReason(exception.Message)));
        }
    }

    private void ShowMatchdayError(string message)
    {
        _matchdayError.Text = message;
        _matchdayError.Visible = message.Length > 0;
    }

    private string FixtureLabel(Fixture fixture) =>
        Ui("v", ClubTableName(fixture.HomeClubId), ClubTableName(fixture.AwayClubId));

    private string CharacterName(CharacterId id) =>
        _world.Characters.TryGetValue(id, out var character) ? Terrace.Application.PilotNames.Of(character).In(_russian) : id.Value.ToString();

    private string OptionLabel(string optionId) => optionId switch
    {
        MatchdayPlanCatalog.HomeBanner => Ui("banner"),
        LeagueCalendar.PlayoffSeat => BiographyText("One bus seat for the stand","Одно место для представителя"),
        LeagueCalendar.LocalBus => BiographyText("Reserved bus seats","Места в рейсовом автобусе"),
        MatchdayPlanCatalog.AwayRail => Ui("rail"),
        RailPair.Id => BiographyText("Train for two", "Поезд на двоих"),
        MatchdayPlanCatalog.AwayCharter => Ui("coach"),
        MatchdayPlanCatalog.AwayFleet => BiographyText("Group charter", "На всю группу"),
        MatchdayPlanCatalog.InternationalFleet => BiographyText("International fleet", "Автоколонна"),
        CombinedTravel.Domestic => BiographyText("Combined fare", "Сборный тариф"),
        CombinedTravel.International => BiographyText("Combined international fare", "Сборный тариф за рубеж"),
        MatchdayPlanCatalog.InternationalRail => Ui("foreign-rail"),
        MatchdayPlanCatalog.InternationalCoach => Ui("foreign-coach"),
        MatchdayPlanCatalog.NationalStand => Ui("national"),
        _ => MatchdayPlanCatalog.Find(optionId)?.Label ?? optionId
    };

    private static void ClearChildren(Node container)
    {
        foreach (var child in container.GetChildren())
        {
            container.RemoveChild(child);
            child.QueueFree();
        }
    }

    private void RefreshPendingEvents()
    {
        _pendingEventList.Clear();
        var pending = _simulator.PendingPlayerEvents();
        _assemblyAgenda.Visible = pending.Count > 0;
        if (pending.Count == 0)
        {
            _selectedPendingEventId = null;
            var emptyIndex = _pendingEventList.AddItem(BiographyText("No decisions are waiting for this organization.", "У группы нет открытых вопросов."));
            _pendingEventList.SetItemSelectable(emptyIndex, false);
            _pendingEventDetails.Text = BiographyText("Other groups decide when time advances.", "Другие группы примут свои решения с ходом времени.");
            ClearChoiceButtons();
            return;
        }

        var selectedIndex = 0;
        for (var index = 0; index < pending.Count; index++)
        {
            var triggered = pending[index];
            _pendingEventList.AddItem($"{FormatDate(triggered.TriggeredOn)}  |  {EventTitle(triggered)}");
            _pendingEventList.SetItemMetadata(index, triggered.Id.Value.ToString());
            if (triggered.Id == _selectedPendingEventId)
                selectedIndex = index;
        }

        _pendingEventList.Select(selectedIndex);
        ShowPendingEvent(pending[selectedIndex]);
    }

    // The foldout has no final height when its link first takes focus. Keep
    // keyboard focus in the list while bringing the actual decision into view.
    private int _agendaReveal;
    private async void RevealAgendaChoices()
    {
        // Focus entry and the selected question can change in one frame.
        // Only the last request may move the campaign scroll.
        var request=++_agendaReveal;
        for (int i=0;i<4;i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (request!=_agendaReveal || !IsInstanceValid(this) || !IsInsideTree() || !_pendingEventList.HasFocus() ||
                !_choiceButtons.IsVisibleInTree() || !_campaignScroll.IsAncestorOf(_choiceButtons)) return;
        }
        var bounds=_campaignScroll.GetGlobalRect();
        _pendingEventList.EnsureCurrentIsVisible();
        var block=_pendingEventList.GetGlobalRect().Merge(_choiceButtons.GetGlobalRect());
        if (block.Size.Y>bounds.Size.Y-16)
            _campaignScroll.EnsureControlVisible(_pendingEventList);
        else if (block.Position.Y<bounds.Position.Y+8)
            _campaignScroll.ScrollVertical+=(int)Math.Floor(block.Position.Y-bounds.Position.Y-8);
        else if (block.End.Y>bounds.End.Y-8)
            _campaignScroll.ScrollVertical+=(int)Math.Ceiling(block.End.Y-bounds.End.Y+8);
    }

    private void ShowPendingEvent(TriggeredEvent triggered)
    {
        _selectedPendingEventId = triggered.Id;
        if (triggered.DefinitionId==MuseumCollaborationPolicy.Invitation)
        {
            ShowEveningProposal(triggered);
            return;
        }
        var participants = triggered.EligibleCharacters
            .Select(CharacterName);
        var leadership = triggered.DefinitionId.Value == "leadership-crisis";
        var advance = triggered.DefinitionId==RelationshipIcebergPolicy.AdvanceRequest;
        var details = _russian
            ? $"{EventTitle(triggered)} · {FormatDate(triggered.TriggeredOn)}\nУчаствуют — {string.Join(", ", participants)}"
            : $"{EventTitle(triggered)}\nTriggered {FormatDate(triggered.TriggeredOn)}  |  Involves: {string.Join(", ", participants)}";
        if (triggered.CounterpartOrganizationId is { } counterpart)
        {
            // The request itself and this organization's own grounds; nothing about the requester's private situation.
            if (advance && _russian)
            {
                var known=_simulator.ViewIceberg(triggered.OrganizationId,counterpart).Claims;
                details+="\n"+AdvanceRequestRu(counterpart)+"\n"+(known.Count==0
                    ? "Своих сведений об этой группе пока нет. Навести справки можно в разделе «Отношения»."
                    : string.Join("\n",known.Select(c=>$"{IcebergClaimLabel(c.Status)} · {IcebergClaimStatement(c.LeadId,c.Statement)} · Свидетельств — {c.Evidence.Count}")));
            }
            else details += $"\nRequested by {OrganizationName(counterpart)}: {HistoryText(triggered.TriggeringHistoryId)}"
                + "\nWhat we have grounds to believe:\n" + string.Join("\n", _simulator.DecisionGrounds(triggered.Id).Select(line => $"- {line}"));
        }
        var project = triggered.DefinitionId == TraditionProject.Key;
        var custody = triggered.DefinitionId == ArchiveCustody.Key;
        var returning = StandReturn.Applies(triggered.DefinitionId);
        var service = triggered.DefinitionId == GroupService.Key;
        var handover = StandHandover.Applies(triggered.DefinitionId);
        _pendingEventDetails.Text = handover ? HandoverBrief(triggered) : service ? ServiceBrief(triggered) : returning ? StandBrief(triggered) : custody ? CustodyBrief(triggered) : project ? ProjectBrief(triggered) : details;

        ClearChoiceButtons();
        // Only offered choices are listed: an option that needs corroborated knowledge appears once that knowledge is held.
        foreach (var choice in _simulator.OfferedChoices(triggered.Id))
        {
            var eventId = triggered.Id;
            var choiceId = choice.Id;
            var action = AddButton(_choiceButtons, handover ? HandoverLabel(choiceId) : service ? ServiceLabel(choiceId) : returning ? StandChoice(choice) : custody ? CustodyLabel(choiceId) : project ? ProjectLabel(choiceId) : RoutineDecision(choiceId,choice.Label),
                () => SubmitEventChoice(eventId, choiceId));
            if (leadership)
            {
                action.Name = "leadership-choice-" + choice.Id;
            }
            if (advance)
            {
                action.Name="advance-choice-"+choice.Id;
                if (_russian) action.Text=choiceId switch
                {
                    "decline-advance"=>"Отказать в авансе",
                    "advance-funds"=>$"Дать {Money(RelationshipIcebergPolicy.AdvanceAmount)} на {RelationshipIcebergPolicy.AdvanceRepaymentDays} дней",
                    "support-in-kind"=>$"Передать материалы на {Money(RelationshipIcebergPolicy.InKindSupportCost)} без возврата",
                    _=>choice.Label
                };
            }
            if (handover) action.Name = "handover-choice-" + choice.Id;
            if (service) action.Name = "service-choice-" + choice.Id;
            if (returning) action.Name = "return-choice-" + choice.Id;
            if (project) action.Name = "project-choice-" + choice.Id;
            if (custody) action.Name = "custody-choice-" + choice.Id;
            // Availability comes from the simulation; an unavailable choice stays visible but cannot be submitted.
            if (_simulator.ChoiceUnavailableReason(eventId, choiceId) is { } reason
                && _choiceButtons.GetChild(_choiceButtons.GetChildCount() - 1) is Button button)
            {
                button.Disabled = true;
                button.TooltipText = handover ? HandoverProblemLabel(reason) : project || custody || service || returning ? ProjectProblem(reason) : reason;
            }
        }
    }

    private void ClearChoiceButtons()
    {
        foreach (var child in _choiceButtons.GetChildren())
        {
            _choiceButtons.RemoveChild(child);
            child.QueueFree();
        }
    }

    private void OnPendingEventSelected(long index)
    {
        var id = new TriggeredEventId(Guid.Parse(_pendingEventList.GetItemMetadata((int)index).AsString()));
        var triggered = _simulator.PendingPlayerEvents().SingleOrDefault(item => item.Id == id);
        if (triggered is null) return;
        ClearDecisionError();
        ShowPendingEvent(triggered);
        RevealAgendaChoices();
    }

    private void SubmitEventChoice(TriggeredEventId eventId, string choiceId, MuseumEveningQuote quote=null)
    {
        var triggered = _world.TriggeredEvents.SingleOrDefault(item => item.Id == eventId);
        var title = triggered is null ? "Event" : EventTitle(triggered);
        var choiceLabel = triggered is not null && _world.EventDefinitions.TryGetValue(triggered.DefinitionId, out var definition)
            ? definition.Choices.FirstOrDefault(choice => choice.Id == choiceId)?.Label ?? choiceId
            : choiceId;
        try
        {
            if (triggered?.DefinitionId==MuseumCollaborationPolicy.Invitation && choiceId!=MuseumCollaborationPolicy.Decline)
                _simulator.ConfirmMuseumEvening(quote);
            else _simulator.Execute(new ResolveEventCommand(eventId, choiceId));
            var apprentice = triggered?.DefinitionId == StandHandover.Review && choiceId == StandHandover.Bid;
            if (apprentice) _selectedSupporterId = triggered.EligibleCharacters[1];
            RefreshAll();
            if (apprentice)
            {
                OpenAssemblyAdministration();
                _candidateList.GrabFocus();
                _candidateList.EnsureCurrentIsVisible();
                _campaignScroll.EnsureControlVisible(_candidateList);
            }
            _statusLabel.Text = triggered?.DefinitionId==MuseumCollaborationPolicy.Invitation ? EveningAnswer(quote)
                : _russian && triggered?.DefinitionId==RelationshipIcebergPolicy.AdvanceRequest
                ? "Решение по авансу записано"
                : triggered != null && StandHandover.Applies(triggered.DefinitionId)
                ? BiographyText("Decision recorded", "Решение принято") + " · " + HandoverLabel(choiceId)
                : triggered?.DefinitionId == GroupService.Key
                ? BiographyText("Decision recorded", "Решение принято") + " · " + ServiceLabel(choiceId)
                : triggered != null && StandReturn.Applies(triggered.DefinitionId)
                ? BiographyText("Decision recorded", "Решение принято") + " · " +
                    StandChoice(_world.EventDefinitions[triggered.DefinitionId].Choices.Single(c => c.Id == choiceId))
                : triggered?.DefinitionId == ArchiveCustody.Key
                ? BiographyText("Decision recorded", "Решение принято") + " · " + CustodyLabel(choiceId)
                : triggered?.DefinitionId == TraditionProject.Key
                ? BiographyText("Decision recorded", "Решение принято") + " · " + ProjectLabel(choiceId)
                : _russian ? $"Решение принято · {title} · {RoutineDecision(choiceId,choiceLabel)}"
                : $"Decision recorded: {title} - {choiceLabel}.";
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException
                                              or KeyNotFoundException or InvalidDataException)
        {
            // The simulation validates before mutating, so the event remains pending; refresh only the decision view.
            RefreshPendingEvents();
            if (triggered?.DefinitionId==MuseumCollaborationPolicy.Invitation)
            {
                _statusLabel.Text=BiographyText("Review the current invitation, date and budget.",
                    "Проверьте приглашение, дату и источник оплаты.");
                ShowDecisionError(_statusLabel.Text);
                return;
            }
            if (triggered != null && (StandHandover.Applies(triggered.DefinitionId) || triggered.DefinitionId == GroupService.Key || StandReturn.Applies(triggered.DefinitionId) || triggered.DefinitionId == TraditionProject.Key || triggered.DefinitionId == ArchiveCustody.Key))
            {
                _statusLabel.Text = StandHandover.Applies(triggered.DefinitionId) ? HandoverProblemLabel(exception.Message) : ProjectProblem(exception.Message);
                ShowDecisionError(_statusLabel.Text);
                return;
            }
            ShowDecisionError($"Decision rejected: {exception.Message}");
            _statusLabel.Text = $"Decision rejected for {title}. The event is still pending.";
        }
    }

    private void ShowDecisionError(string message)
    {
        _decisionError.Text = message;
        _decisionError.Visible = message.Length > 0;
    }

    private void ClearDecisionError() => ShowDecisionError(string.Empty);

    private string AdvanceRequestRu(OrganizationId id) =>
        $"Группа «{OrganizationName(id)}» просит {Money(RelationshipIcebergPolicy.AdvanceAmount)} на материалы для трибуны. Обещает вернуть деньги в течение {RelationshipIcebergPolicy.AdvanceRepaymentDays} дней.";

    private string RoutineDecision(string id,string label)=>!_russian ? label : id switch
    {
        "share-support"=>"Поделиться впечатлениями",
        "keep-distance"=>"Остаться в кругу знакомых",
        "keep-transparent"=>"Обсудить взносы открыто",
        "record-only"=>"Только записать платёж",
        "elect-successor"=>"Выбрать преемника",
        "renew-confidence"=>"Подтвердить доверие",
        _=>label
    };

    private string EventTitle(TriggeredEvent triggered) =>
        triggered.DefinitionId==MuseumCollaborationPolicy.Invitation && _russian ? EveningInvitationRu :
        triggered.DefinitionId.Value=="fixture-reflection" && _russian ? "Встреча после матча" :
        triggered.DefinitionId.Value=="dues-review" && _russian ? "Обсуждение ежемесячных взносов" :
        triggered.DefinitionId==RelationshipIcebergPolicy.AdvanceRequest && _russian ? "Просьба об авансе" :
        triggered.DefinitionId.Value == "leadership-crisis" && _russian ? "Вопрос о руководстве группы" :
        StandHandover.Applies(triggered.DefinitionId) && _russian ? HandoverTitleRu(triggered.DefinitionId) :
        triggered.DefinitionId == GroupService.Key && _russian ? ServiceTitleRu :
        StandReturn.Applies(triggered.DefinitionId) && _russian ? StandTitle(triggered.DefinitionId) :
        triggered.DefinitionId == ArchiveCustody.Key && _russian ? ArchiveCustody.Ru :
        triggered.DefinitionId == TraditionProject.Key && _russian ? TraditionProject.Current.Ru :
        _world.EventDefinitions.TryGetValue(triggered.DefinitionId, out var definition) ? definition.Title : triggered.DefinitionId.Value;

    private static string StandTitle(EventDefinitionId id) => id == StandReturn.Trip ? "Двое на выезде"
        : id == StandReturn.Home ? "Снова на домашней трибуне" : "Ещё один шанс поговорить";

    private string StandChoice(EventChoice choice) => _russian ? StandChoiceRu(choice.Id) : choice.Label;

    private static string StandChoiceRu(string id) => id switch
    {
        StandReturn.Route => "Спланировать следующий выезд",
        StandReturn.Programme => "Сделать программку вместе",
        StandReturn.Partners => "Оставить в паре",
        StandReturn.Reconcile => "Договориться о разговоре",
        _ => "Не вмешиваться"
    };

    private string StandBrief(TriggeredEvent e)
    {
        var proof = _world.History.First(h => h.Id == e.TriggeringHistoryId);
        var earlier = _world.TriggeredEvents.First(t => t.Id.Value == proof.RelatedEntityIds.ElementAt(1));
        var pair = CharacterName(e.EligibleCharacters[0]) + " · " + CharacterName(e.EligibleCharacters[1]);
        var end = MatchDate(e.TriggeredOn.AddDays(StandReturn.Window - 1));
        var match = MatchDate(earlier.TriggeredOn);
        var follow = MatchDate(_world.CurrentDate.AddDays(StandReturn.ConversationDays));
        var practice = MatchDate(_world.CurrentDate.AddDays(StandReturn.PracticeDays));
        var header = EventTitle(e) + " · " + pair + BiographyText($" · Decide by {end}", $" · Решить до {end}") + "\n";
        if (e.DefinitionId == StandReturn.Repair)
            return header + BiographyText($"They kept apart after {match}. A conversation on {follow} can restore trust if both stay.",
                $"После матча {match} они держались порознь. Разговор {follow} может вернуть доверие, если оба останутся в группе.");
        var role = e.DefinitionId == StandReturn.Home ? BiographyText("home game", "домашний матч") : BiographyText("away game", "выезд");
        var skill = e.DefinitionId == StandReturn.Home ? BiographyText("cultural work", "культурная работа") : BiographyText("logistics", "логистика");
        var learner = CharacterName(e.EligibleCharacters[1]);
        return header + BiographyText($"First discussion on {match}. Another paid {role} together by {practice} can teach {learner} {skill}. As partners they build trust on {follow}.",
            $"Первое обсуждение — {match}. Ещё один оплаченный {role} вместе до {practice} даст навык «{skill}» участнику {learner}. У пары вырастет доверие {follow}.");
    }

    private string CustodyLabel(string id) => id switch
    {
        ArchiveCustody.Copy => BiographyText("Print a facsimile", "Напечатать копию") + " · " + Money(ArchiveCustody.Cost),
        ArchiveCustody.Oral => BiographyText("Teach by word of mouth", "Передать устно"),
        _ => BiographyText("Leave it in the files", "Оставить в архиве")
    };

    private string CustodyBrief(TriggeredEvent item)
    {
        var origin = _world.History.First(h => h.Id == item.TriggeringHistoryId);
        var book = _world.Collectibles.First(b => b.Id.Value == origin.RelatedEntityIds.ElementAt(1));
        var witness = CharacterName(item.EligibleCharacters[0]);
        var learner = CharacterName(item.EligibleCharacters[1]);
        var close = MatchDate(item.TriggeredOn.AddDays(ArchiveCustody.Window-1));
        var day = MatchDate(_world.CurrentDate.AddDays(ArchiveCustody.Delay));
        var date = MatchDate(book.AcquiredOn);
        return BiographyText(
            $"{witness} remembers the story evening of {date}. Decide by {close}.\n{learner} can learn cultural work with a copy, or mentorship through an oral account.\nLesson on {day}. Both must stay active. Printing is non-refundable.",
            $"{witness} помнит вечер историй {date}. Решение до {close} включительно.\n{learner} освоит культурную работу с копией или наставничество по устным воспоминаниям.\nЗанятие {day}. Оба должны остаться в группе. Деньги за печать не вернутся.");
    }

    private string ProjectLabel(string id)
    {
        var choice = TraditionProject.Current.Choices.Single(c => c.Id == id);
        var label = BiographyText(choice.En,choice.Ru);
        return choice.Kind == null ? label : $"{label} · {Money(choice.Cost)}";
    }

    private string ProjectBrief(TriggeredEvent item)
    {
        var rule = TraditionProject.Current;
        var due = MatchDate(item.TriggeredOn.AddDays(rule.DecisionDays-1));
        var date = MatchDate(_world.CurrentDate.AddDays(rule.DeliveryDays));
        var cash = Money(_world.Organizations[item.OrganizationId].Cash);
        var summary = BiographyText(
            $"The story evenings have become a tradition. Decide by {due}. Cash {cash}. Pay today for {date}. No refund if the team falls short.",
            $"Вечера историй стали традицией. Решение до {due} включительно. В кассе {cash}. Оплата сегодня за {date}. При нехватке людей деньги не вернутся.");
        foreach (var choice in rule.Choices.Where(c => c.Kind != null))
        {
            var terms = _simulator.PreviewTraditionProject(item.Id,choice.Id);
            var host = terms.Host is { } id ? CharacterName(id) : "—";
            var forecast = BiographyText($"expected {terms.Expected}, need {choice.People}",$"ожидаем {terms.Expected}, нужно {choice.People}");
            summary += $"\n{BiographyText(choice.En,choice.Ru)} · {host} · {forecast}";
            if (terms.Reason != null) summary += " · " + ProjectProblem(terms.Reason);
        }
        return summary;
    }

    private string ProjectProblem(string reason) => !_russian ? reason : reason switch
    {
        "No matching fixture in the next six weeks." => "В ближайшие шесть недель нет подходящего матча.",
        "No eligible younger member is available." => "Сейчас некому передать дело.",
        "This service invitation is closed." => "Решение уже закрыто.",
        "The pair is no longer available." => "Один из участников выбыл.",
        "The learner already has this skill." => "Ученик уже владеет этим навыком.",
        "No qualified volunteer from that evening is available." => "Нет организатора из числа участников вечера.",
        "Too few active members for this project." => "Слишком мало активных участников.",
        "Not enough ordinary cash." => "Недостаточно денег в кассе.",
        "The club has a fixture that day." => "В этот день играет клуб.",
        "The reading room delegation is away." => "Делегация читальни в поездке.",
        "There is already an event on that date or a pending event of this kind." => "Дата занята или такое событие уже оплачено.",
        _ => "Предложение уже недоступно."
    };

    private void RefreshOrganizationSelector()
    {
        _chooserNames.Clear();
        _organizationSelector.Clear();
        var organizations = _world.Organizations.Values.OrderBy(organization => organization.Name).ToList();
        for (var index = 0; index < organizations.Count; index++)
        {
            var organization = organizations[index];
            var title = (_world.Sandbox!=null ? (_russian ? "Песочница   /   " : "Sandbox   /   ") : "") + OrganizationName(organization.Id);
            if (_world.LinkedCircuit != null && _world.RegisterFor(organization.ClubId) is { } register)
            {
                var country = register.Regions.Single();
                title += "   /   " + (_russian ? country.CountryRu : _world.Countries[new CountryId(country.Country)].Name);
            }
            _organizationSelector.AddItem(title);
            _organizationSelector.GetPopup().SetItemTooltip(index, organization.Name);
            _organizationSelector.SetItemMetadata(index, organization.Id.Value.ToString());
            if (_world.SelectedOrganizationId == organization.Id)
                _organizationSelector.Select(index);
        }
    }

    private void RefreshOrganization()
    {
        var organization = GetSelectedOrganization();
        _organizationSelector.TooltipText = organization.Name;
        var club = _world.Clubs[organization.ClubId];
        RefreshCampaignFrame(club);
        _organizationDetails.Text = Ui("assembly-group-details", OrganizationName(organization.Id), ClubTableName(club.Id), AtlasCityLabel(club.City),
            organization.Members.Values.Count(WorldState.IsCurrentMember), GovernanceLabel(organization.Governance));
        var selectedGovernance = Array.IndexOf(GovernanceChoices, organization.Governance);
        _governanceSelector.Select(selectedGovernance);
        RefreshCharter();
        _dateLabel.Text = $"  {FormatDate(_world.CurrentDate)}";
    }

    private void RefreshMembers()
    {
        _memberList.Clear();
        _memberProfile.Text = Ui("profile-select-member");
        if (_memberSignedMotion is not null) _memberSignedMotion.Visible = false;
        var status = _memberStatusFilter.GetSelectedId() - 1;
        var name = _memberNameFilter.Text.Trim();
        var organization = GetSelectedOrganization();
        var members = organization.Members
            .Where(item => status < 0 || (int)item.Value == status)
            .Select(pair => (Character: _world.Characters[pair.Key], Status: pair.Value))
            .Where(item => name.Length == 0 || Terrace.Application.PilotNames.Of(item.Character).Matches(name))
            .OrderBy(item => CharacterName(item.Character.Id), StringComparer.Create(UiCulture, ignoreCase: true))
            .ThenBy(item => item.Character.Id.Value).ToList();
        var duplicates = members.GroupBy(item => CharacterName(item.Character.Id), StringComparer.Create(UiCulture, ignoreCase: true))
            .Where(group => group.Count() > 1).SelectMany(group => group.Select((person, i) => (person.Character.Id, Index: i + 1)))
            .ToDictionary(item => item.Id, item => item.Index);
        foreach (var member in members)
        {
            var caption = CharacterName(member.Character.Id);
            if (duplicates.TryGetValue(member.Character.Id, out var ordinal)) caption += $" · №{ordinal}";
            var index = _memberList.AddItem($"{caption} - {MembershipStatusLabel(member.Status)}", SupporterMark(member.Character.Id));
            _memberList.SetItemMetadata(index, member.Character.Id.Value.ToString());
            _memberList.SetItemTooltip(index, member.Character.Name);
            if (member.Character.Id != _shownMember) continue;
            _memberList.Select(index);
            OnMemberSelected(index);
        }
        if (_memberList.ItemCount == 0)
            _memberList.SetItemSelectable(_memberList.AddItem(Ui("profile-no-match")), false);
    }

    private void RefreshCalendar()
    {
        var timing = System.Environment.GetEnvironmentVariable("TERRACE_LOAD_TIMINGS") == "1"
            ? System.Diagnostics.Stopwatch.StartNew() : null;
        _calendarList.Clear();
        _calendarFixtures = _world.Fixtures
            .Where(fixture => fixture.Date >= _world.CurrentDate)
            .OrderBy(fixture => fixture.Date)
            .ToList();
        var rounds = _simulator.SeasonRounds(_world.CurrentDate);
        foreach (var fixture in _calendarFixtures)
        {
            var result = fixture.Result is { } score ? $"  {score.HomeGoals}-{score.AwayGoals}" : string.Empty;
            var round = rounds.TryGetValue(fixture.Id, out var placement)
                ? Ui("calendar-round", CompetitionLabel(placement.Season), placement.Round)
                : string.Empty;
            var international = fixture.Kind == FootballFixtureKind.Club ? string.Empty
                : Ui(fixture.Kind == FootballFixtureKind.NationalFriendly ? "calendar-national" : "calendar-exchange", _world.VenueOf(fixture).City);
            _calendarList.AddItem($"{FormatDate(fixture.Date)}  |  {round}{FixtureLabel(fixture)}{result}{international}");
        }
        if (timing != null)
            GD.Print($"Calendar rows={_calendarFixtures.Count} ms={timing.Elapsed.TotalMilliseconds:F2}");
        if (_calendarList.ItemCount == 0)
            _calendarList.SetItemSelectable(_calendarList.AddItem(Ui("calendar-no-scheduled")), false);
        var selected = _calendarFixtures.FindIndex(fixture => fixture.Id == _calendarFixtureId);
        if (selected < 0 && _simulator.UpcomingMatchdays(GetSelectedOrganization().Id).FirstOrDefault() is { } ownFixture)
            selected = _calendarFixtures.FindIndex(fixture => fixture.Id == ownFixture.Id);
        if (_calendarFixtures.Count > 0) _calendarList.Select(Math.Max(0, selected));
        ShowWorldFixture(Math.Max(0, selected));

        var next = _simulator.NextFixtureDate();
        _nextFixtureButton.Disabled = next is null;
        _nextFixtureButton.TooltipText = _nextFixtureButton.AccessibilityDescription = StepDescription(_nextFixtureButton,next);
    }

    private void RefreshSeason()
    {
        ClearChildren(_standingsList);
        ClearChildren(_divisionLinks);
        _divisionLinks.Visible = false;
        var worldDetails = (TabContainer)_seasonPanel.GetParent();
        worldDetails.SetTabHidden(worldDetails.GetTabIdxFromControl(_seasonPanel), _world.Seasons.Count == 0);
        _worldLinks[0].Visible = _world.Seasons.Count > 0;
        if (_world.Seasons.Count == 0)
        {
            _seasonStatus.Text = string.Empty;
            return;
        }

        var competitions = _world.Seasons.GroupBy(item => item.CompetitionId).ToList();
        var club = GetSelectedOrganization().ClubId;
        var selectedCompetition = competitions.FirstOrDefault(group => group.Key == _tableCompetition)
            ?? competitions.FirstOrDefault(group => group.Last().Participants.Contains(club))
            ?? competitions[0];
        _competitionPicker.Visible = competitions.Count > 1;
        Fill(_competitionPicker, competitions.Select(group => (CompetitionLabel(group.Last()), group.Key.Value.ToString())),
            selectedCompetition.Key.Value.ToString());
        var seasons = selectedCompetition.ToList();
        var explicitSeason = seasons.FirstOrDefault(item => item.Id == _tableSeason);
        _tableSeason = explicitSeason?.Id;
        _seasonPicker.Visible = seasons.Count > 1;
        Fill(_seasonPicker, new[] { (Ui("table-latest"), string.Empty) }
            .Concat(seasons.AsEnumerable().Reverse().Select(item => (item.DisplayName, item.Id.Value.ToString()))),
            explicitSeason?.Id.Value.ToString() ?? string.Empty);

        var season = explicitSeason ?? seasons[^1];
        // Keep the latest final result on show until the next season starts playing.
        if (explicitSeason is null && season is { IsComplete: false } && seasons.Count > 1
            && seasons[^2] is { IsComplete: true } previous && _simulator.SeasonStatus(season.Id).FixturesPlayed == 0)
            season = previous;
        var seasonIndex = seasons.IndexOf(season);
        var scheduled = seasonIndex + 1 < seasons.Count ? seasons[seasonIndex + 1] : null;

        // Standings, rounds, and the champion are projected by the simulation; the client only formats them.
        var status = _simulator.SeasonStatus(season.Id);
        if (season.IsComplete)
        {
            var record = _world.History.SingleOrDefault(item => item.Id == season.CompletionHistoryId);
            var finished = _russian || record is null ? Ui("table-completed", LeagueEdition(season),
                string.Join(", ", status.Champions.Select(champion => ClubTableName(champion)))) : record.Description;
            _seasonStatus.Text = Ui("table-final", FormatDate(season.CompletedOn!.Value)) + "\n" + finished;
            if (scheduled is not null)
            {
                PrintDivisionFiling(season,club);
                if (!_divisionLinks.Visible && _simulator.SeasonStatus(scheduled.Id) is { FixturesPlayed: 0, NextRoundDate: { } opening })
                    _seasonStatus.Text += "\n" + Ui("table-upcoming-season", scheduled.DisplayName, FormatDate(opening));
            }
        }
        else
        {
            _seasonStatus.Text = Ui("table-progress", LeagueEdition(season), Ui($"table-provenance-{season.Provenance}"),
                status.RoundsPlayed, status.RoundsTotal, status.FixturesPlayed, status.FixturesTotal,
                status.NextRoundDate is { } next ? FormatDate(next) : "—", FormatDate(status.FinalRoundDate));
        }

        RefreshLeaguePrint(season);
        void TableLine(ClubId? id, string place, string name, string description, params string[] stats)
        {
            bool ours = id == club;
            var fill = id == null ? Ink : ours ? Burgundy : _standingsList.GetChildCount() % 2 == 0 ? Sheet : new Color("ddd3bd");
            var ink = id == null || ours ? Sheet : Ink;
            var box = new PanelContainer { TooltipText = description, AccessibilityName = description };
            TerracePresentation.UseStyle(box, "panel", PaperStyle(fill, fill, 10, 4));
            _standingsList.AddChild(box);
            var line = Columns(box, 5);
            void Stat(string text, int width, bool strong = false)
            {
                var cell = BoldLabel(line, text, strong ? 21 : 17, ink);
                cell.AutowrapMode = TextServer.AutowrapMode.Off;
                cell.AddThemeFontOverride("font", _figureFont);
                cell.HorizontalAlignment = HorizontalAlignment.Center;
                cell.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                cell.CustomMinimumSize = new Vector2(width,0);
            }
            Stat(place, 40);
            if (id is { } team) ClubPrint(line, _world.Clubs[team], 28);
            else line.AddChild(new Control { CustomMinimumSize = new Vector2(28,0) });
            var label = BoldLabel(line, name, 19, ink);
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            label.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            for (var i = 0; i < stats.Length; i++) Stat(stats[i], i < 4 ? 44 : 68, i == 6);
        }
        TableLine(null, "№", BiographyText("Club", "Клуб"), LeagueEdition(season),
            _russian ? new[] { "И", "В", "Н", "П", "Мячи", "+/−", "О" } : new[] { "P", "W", "D", "L", "GF:GA", "+/−", "Pts" });
        foreach (var row in status.Standings)
        {
            var position = row.SharedPosition ? $"={row.Position}" : $"{row.Position}.";
            var marker = status.Champions.Contains(row.ClubId)
                ? $"  |  {Ui(status.Champions.Count > 1 ? "table-shared-title" : "table-champion")}"
                : string.Empty;
            var own = row.ClubId == club ? $"  ({Ui("table-your-club")})" : string.Empty;
            TableLine(row.ClubId, position, ClubTableName(row.ClubId) + own + marker, Ui("table-row", position, ClubTableName(row.ClubId), own,
                row.Played, row.Won, row.Drawn, row.Lost, row.GoalsFor, row.GoalsAgainst, row.GoalDifference, row.Points) + marker,
                $"{row.Played}", $"{row.Won}", $"{row.Drawn}", $"{row.Lost}", $"{row.GoalsFor}:{row.GoalsAgainst}",
                $"{row.GoalDifference:+0;-0;0}", $"{row.Points}");
        }
    }

    private string CompetitionLabel(LeagueSeason season) =>
        Terrace.Application.PilotNames.Competition(season).In(_russian);

    private string LeagueEdition(LeagueSeason season) => CompetitionLabel(season) + " " + season.Name;

    private string ClubTableName(ClubId id) => Terrace.Application.PilotNames.Of(_world.Clubs[id]).In(_russian);

    private static string ProvenanceLabel(DataProvenance provenance) => provenance switch
    {
        DataProvenance.Fictional => "fictional",
        DataProvenance.Verified => "verified",
        DataProvenance.Simulated => "simulated",
        _ => "unverified"
    };

    private void RefreshFinance()
    {
        var organization = GetSelectedOrganization();
        _balanceLabel.Text = Money(organization.Cash);
        _balanceLabel.TooltipText = _balanceLabel.AccessibilityDescription = OrganizationName(organization.Id) +
            BiographyText(" · group balance in campaign units · ", " · касса группы в игровых единицах · ") + _balanceLabel.Text;
        _spendingAmount.MaxValue = Math.Max(.01, (double)organization.Cash);
        _spendingAmount.Editable = organization.Cash >= .01m && !_world.IsDissolved(organization.Id);
        PreviewExpense();
        _transactionList.Clear();

        var organizationId = organization.Id.Value.ToString();
        _ledgerEntries = _world.Transactions
            .Where(transaction => transaction.Source == organizationId || transaction.Destination == organizationId)
            .Reverse().OrderByDescending(transaction => transaction.Date).ToList();
        RefreshPostingIndex(organization);
    }

    private void RefreshHistory()
    {
        if (!_archiveNeedsRefresh) return;
        _archiveNeedsRefresh = false;
        // Only the records the selected organization may see, in their observer-safe wording.
        _archiveEntries = _simulator.VisibleHistory(GetSelectedOrganization().Id).ToList();
        RefreshArchivePins();
        IndexMemberWork();
        _filedPrints = _simulator.FiledPrints();
        RefreshArchiveYears();
        RefreshChronicle();
        ApplyArchiveFilter();
    }

    private void OnOrganizationSelected(long index)
    {
        CloseReading();
        var id = Guid.Parse(_organizationSelector.GetItemMetadata((int)index).AsString());
        var changed = _world.SelectedOrganizationId != new OrganizationId(id);
        _world.SelectOrganization(new OrganizationId(id));
        if (changed) ResetExpenseEntry();
        _workshopFixture = null;
        ResetDossierFilters();
        ResetMemberFilters();
        // Knowledge belongs to the organization: the iceberg restarts from the new organization's own view.
        _icebergSubjectId = null;
        _selectedClaimId = null;
        _calendarFixtureId = null;
        _ledgerEntryId = null;
        _archiveEntryId = null;
        ResetPlanSelection();
        ResetCultureDraft();
        ResetFanzineDraft();
        StopChantPlayback();
        _rankingTarget = string.Empty;
        RefreshAll();
        _statusLabel.Text = Ui("group-selected", OrganizationName(GetSelectedOrganization().Id), _simulator.PendingPlayerEvents().Count);
    }

    private void OnMemberSelected(long index)
    {
        var memberId = new CharacterId(Guid.Parse(_memberList.GetItemMetadata((int)index).AsString()));
        var organization = GetSelectedOrganization();
        if (!organization.Members.TryGetValue(memberId, out var status)) return;
        _shownMember = memberId;
        var character = _world.Characters[memberId];
        _memberProfile.Text = FormatProfile(character, status);
        if (MemberShift(organization.Id,memberId) is {} credit)
            _memberProfile.Text+="\n"+credit.Text;
        if (IndependentRole.Find(_world,organization.Id,memberId) is { } ownRole)
            _memberProfile.Text += "\n"+RoleProgress(ownRole);
        if (_world.Career?.CharacterId == memberId)
        {
            if (_world.Career.CurrentName is { Public: true } pen) _memberProfile.Text += "\n"+SignatureText(pen);
        }
        if (MemberIntroduction(memberId) is { Length: >0 } declared)
            _memberProfile.Text += "\n"+declared;
        ShowMemberSignedMotion(memberId, organization);
        if (organization.LeaderId == memberId)
            _memberProfile.Text += "\n" + Ui("profile-leads-group", OrganizationName(organization.Id));
        if (character.Skills.Count > 0)
            _memberProfile.Text += "\n" + Ui("profile-skills",
                string.Join(", ", character.Skills.OrderBy(skill => skill).Select(LocalizedSkill)));
        if (_world.SupporterBackgrounds.FirstOrDefault(background => background.CharacterId == memberId) is { } bio)
            _memberProfile.Text += "\n\n" + RecruitmentRecord(bio.PublicRecord);
        if (_world.History.LastOrDefault(item => item.Type == CampaignSimulator.NpcSupporterRoleType
                && item.RelatedEntityIds.FirstOrDefault() == memberId.Value && _simulator.IsHistoryVisibleTo(item, organization.Id)) is { } role)
            _memberProfile.Text += "\n" + Ui("profile-earned-role", MatchDate(role.Date));
    }

    private void ResetMemberFilters()
    {
        _shownMember = null;
        _memberStatusFilter.Select(0);
        _memberNameFilter.Text = string.Empty;
    }

    private void AdvanceTime(int days) => AdvanceTo(_world.CurrentDate.AddDays(days));

    private void AdvanceToNextFixture()
    {
        if (_simulator.NextFixtureDate() is { } next)
            AdvanceTo(next);
        else
            _statusLabel.Text = Ui("no-next-fixture");
    }

    private void AdvanceTo(DateOnly target, bool protectDecisions = false)
    {
        var previousDate = _world.CurrentDate;
        var selectedMatchday = _planFixtureId;
        var selectedRoomFixture = _roomFixtureId;
        var settledBefore = _world.MatchdayPlans.Count(plan => plan.Outcome is not null);
        var displaysBefore = _world.Choreographies.Count(item => item.Outcome is not null);
        var observer = GetSelectedOrganization().Id;
        int RelationRecords() => _world.History.Count(item => item.Type is "OrganizationRelationshipChanged" or "ObligationSettled" or "ObligationMissed"
            && _simulator.IsHistoryVisibleTo(item, observer));
        var relationChangesBefore = RelationRecords();
        var result = protectDecisions ? _simulator.AdvanceToDecision(target) : _simulator.AdvanceTo(target);
        if (result.DaysAdvanced > 0) SaveWeekIfDue();
        if (protectDecisions && result.DaysAdvanced == 0)
        {
            ShowDecisionStop(result);
            return;
        }
        // A match played during this advance is what the Matchday plan opens on next.
        _lastAdvanceFrom = previousDate;
        ResetPlanSelection();
        _roomFixtureId = selectedRoomFixture;
        if (selectedMatchday is not null || _matchdayGround.IsVisibleInTree())
        {
            var group = GetSelectedOrganization();
            if (PlanFixture(group, MatchdayFixtures(group)) is { Result: not null } played && played.Date > previousDate)
            {
                _legacyMatchday.Hide();
                if (_matchdayGround.IsVisibleInTree()) _campaignScroll.ScrollVertical = 0;
            }
            else _planFixtureId = selectedMatchday;
        }
        var settled = _world.MatchdayPlans.Count(plan => plan.Outcome is not null) - settledBefore;
        var displays = _world.Choreographies.Count(item => item.Outcome is not null) - displaysBefore;
        var relationChanges = RelationRecords() - relationChangesBefore;
        RefreshAll();
        PlayLatestNewChant(previousDate);
        if (protectDecisions)
        {
            ShowDecisionStop(result);
            return;
        }
        if (_world.Career is { IsPersonalMode: true } career)
        {
            var day = career.AwayDays?.Where(d => d.Day > previousDate && d.Day <= _world.CurrentDate && d.Result != null)
                .OrderByDescending(d => d.Day).FirstOrDefault();
            var update = day == null ? Ui("advance", result.DaysAdvanced, result.FixturesResolved)
                : OverviewDate(day.Day) + " · " + AwayDayLabel(day.Choice, day.Result);
            if (day?.Wage is { } id && _world.Transactions.FirstOrDefault(t => t.Id == id) is { } wage)
                update += " +" + Money(wage.Amount);
            _statusLabel.Text = update + Ui("advance-personal", Money(_world.PersonalBalance(career.CharacterId)));
            return;
        }
        _statusLabel.Text = Ui("advance", result.DaysAdvanced, result.FixturesResolved)
            + Ui("advance-group", Money(result.TotalMembershipIncome), _simulator.PendingPlayerEvents().Count)
            + (settled > 0 ? Ui("advance-matchday", settled) : string.Empty)
            + (displays > 0 ? Ui("advance-display", displays) : string.Empty)
            + (relationChanges > 0 ? Ui("advance-relations") : string.Empty)
            + (result.SeasonsCompleted > 0 ? Ui("advance-season") : string.Empty);
    }

    private void DecideGovernance()
    {
        if (_charterDraft==null) return;
        try
        {
            var outcome = _simulator.SubmitCharter(_charterDraft);
            RefreshAll();
            _statusLabel.Text = CharterNotice(outcome);
        }
        catch (InvalidOperationException)
        {
            RefreshOrganization();
            _statusLabel.ShowMessage(Feedback.Changed, BiographyText("The roll changed. Review the current terms.","Состав изменился. Проверьте новые условия."));
        }
    }

    // Null means the stepper owns the quote. Even an empty typed string
    // remains authoritative until the player supplies a valid amount.
    private string _expenseEdit;

    private void ResetExpenseEntry()
    {
        _expenseEdit = null;
        _spendingPurpose.Clear();
        _spendingAmount.Value = 100;
        // A rejected draft may have evaluated to the same numeric default.
        // In that case the range emits no change to repaint the text.
        _spendingAmount.GetLineEdit().Text = "100";
    }

    private void BindExpenseAmount()
    {
        var spin = _spendingAmount;
        var line = spin.GetLineEdit();
        line.FocusEntered += RevealExpenseTerms;
        line.TextChanged += entered =>
        {
            // Godot treats a comma as an expression delimiter.
            var numeric = entered.Replace(',', '.');
            if (numeric != entered && numeric.Count(c => c == '.') == 1)
            {
                var caret = line.CaretColumn;
                line.Text = numeric;
                line.CaretColumn = Math.Min(caret, numeric.Length);
            }
            _expenseEdit = line.Text;
            PreviewExpense();
        };
        spin.ValueChanged += _ =>
        {
            if (spin != _spendingAmount) return;
            PreviewExpense();
            if (_expenseEdit != null) Finish();
        };
        line.TextSubmitted += _ => Finish();
        line.FocusExited += Finish;

        // SpinBox runs its own evaluator on Enter and focus loss. Restore
        // invalid input after that pass, including when its value did not
        // change. Never apply a callback from a retired language tree.
        void Finish()
        {
            var pending = _expenseEdit;
            if (pending == null) return;
            Callable.From(() =>
            {
                if (spin != _spendingAmount || !IsInstanceValid(spin) || !spin.IsInsideTree() ||
                    _expenseEdit != pending) return;
                if (ExpenseAmount() is { } literal)
                {
                    _expenseEdit = null;
                    spin.Value = (double)literal;
                }
                else line.Text = pending;
                PreviewExpense();
            }).CallDeferred();
        }
    }

    private decimal? ExpenseAmount() => ExpenseEntry.Amount(_expenseEdit, _spendingAmount.Value);

    private void PreviewExpense()
    {
        var group = GetSelectedOrganization();
        var entered = ExpenseAmount();
        var amount = entered ?? 0m;
        var remaining = group.Cash - amount;
        var bills = _simulator.CashbookPaymentsOf(group.Id).Sum(p => p.Amount);
        var issue = _world.IsDissolved(group.Id) ? BiographyText("The association has dissolved.", "Объединение распущено.")
            : entered == null ? BiographyText("Enter a positive amount with up to two decimal places.",
                "Введите сумму больше нуля, до двух знаков после запятой.")
            : remaining < 0 ? CashbookRemainder(remaining) : null;
        var text = issue ?? BiographyText("After expense  ", "После расхода  ") + Money(remaining);
        if (issue == null && bills > 0)
            text += remaining < bills
                ? BiographyText("   /   Bills · ", "   /   Обязательства · ") + CashbookRemainder(remaining - bills)
                : BiographyText("   /   after bills  ", "   /   после обязательств  ") + Money(remaining - bills);
        _spendingForecast.Text = _spendingSubmit.AccessibilityDescription = text;
        _spendingForecast.AddThemeColorOverride("font_color", issue != null || remaining < bills ? Burgundy : Ink);
        SetAvailability(_spendingSubmit, issue);
    }

    private async void RevealExpenseTerms()
    {
        var sheet = _spendingForecast.GetParent<Control>();
        for (int i = 0; i < 3; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!IsInsideTree() || !IsInstanceValid(sheet) || !sheet.IsVisibleInTree() ||
                !_campaignScroll.IsAncestorOf(sheet) || GetViewport().GuiGetFocusOwner() is not { } focus ||
                !sheet.IsAncestorOf(focus)) return;
        }
        if (sheet.Size.Y <= _campaignScroll.Size.Y) _campaignScroll.EnsureControlVisible(sheet);
    }

    private void SpendFunds()
    {
        var organization = GetSelectedOrganization();
        if (ExpenseAmount() is not { } amount)
        {
            PreviewExpense();
            _spendingAmount.GetLineEdit().GrabFocus();
            return;
        }
        if (string.IsNullOrWhiteSpace(_spendingPurpose.Text))
        {
            _statusLabel.ShowMessage(Feedback.Changed, BiographyText("Enter the spending purpose first.", "Укажите назначение расхода."));
            _spendingPurpose.GrabFocus();
            return;
        }
        try
        {
            _simulator.Execute(new SpendCommand(organization.Id, amount, _spendingPurpose.Text));
            // Consume only the accepted instruction. A second key press or
            // queued click must not issue it again.
            _spendingPurpose.Clear();
            RefreshAll();
            _statusLabel.Text = Ui("expense-recorded", OrganizationName(organization.Id));
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            PreviewExpense();
            _statusLabel.ShowMessage(Feedback.Failed, BiographyText("Expense not recorded. Check the amount and available cash.",
                "Расход не проведён. Проверьте сумму и остаток в кассе."));
        }
    }

    private void SaveCampaign()
    {
        if (_study != null && !_studyReady) return;
        if (_saveConflict) { OfferEmptySlot(); return; }
        var path = SessionSavePath();
        if (_confirmBeforeReplacingSave && File.Exists(path))
        {
            if (_replaceSaveDialog is null || !IsInstanceValid(_replaceSaveDialog))
            {
                _replaceSaveDialog = new ConfirmationDialog { Name = "replace-campaign-save" };
                _replaceSaveDialog.Confirmed += () =>
                {
                    if (WriteCampaignSave(SessionSavePath())) _confirmBeforeReplacingSave = false;
                };
                AddChild(_replaceSaveDialog);
            }

            _replaceSaveDialog.Title = Ui("replace-save-title");
            _replaceSaveDialog.DialogText = Ui("replace-save-question");
            _replaceSaveDialog.OkButtonText = Ui("replace-save-accept");
            _replaceSaveDialog.CancelButtonText = Ui("replace-save-cancel");
            DecisionPaper(_replaceSaveDialog, BiographyText("Slot ", "Ячейка ") + _saveSlot + "   /   " + MatchDate(_world.CurrentDate)
                + "\n" + OrganizationName(GetSelectedOrganization().Id));
            _replaceSaveDialog.PopupCentered();
            _replaceSaveDialog.GetCancelButton().GrabFocus();
            return;
        }

        if (WriteCampaignSave(path)) _confirmBeforeReplacingSave = false;
    }

    private bool WriteCampaignSave(string path)
    {
        try
        {
            var compress = CompressCampaign();
            var previous = _manualEdition;
            if (_study != null) CommitStudy();
            else
            {
                _manualEdition = _campaignStore.SaveManual(_world, path, previous, compress);
                StartScene.RecordSlotCheck(_saveSlot, false);
                _suspendCheckpoints = false;
                _checkpointDate = _world.CurrentDate;
            }
            _statusLabel.ShowMessage(Feedback.Saved, previous != null && previous.Format != _manualEdition.Format
                ? BiographyText("Saved. The previous format is available under Name & copies.",
                    "Игра сохранена. Прошлый формат доступен в разделе «Имя и копии».")
                : Ui("saved"));
            return true;
        }
        catch (JsonCampaignStore.SlotChangedException)
        {
            OfferEmptySlot();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _statusLabel.ShowMessage(Feedback.Failed, BiographyText("Could not save. Check free space and write access.",
                "Не удалось сохранить. Проверьте свободное место и права на запись."));
            GD.PushWarning($"Campaign save failed ({exception.GetType().Name}).");
        }
        return false;
    }

    private void LoadCampaign()
    {
        if (_pendingCampaign is not null) return;
        var path = CampaignReadPath();
        PreparedCampaign prepared;
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists)
            {
                _statusLabel.ShowMessage(Feedback.Failed, Ui("load-missing"));
                return;
            }

            // Large compact campaigns also take time to decompress and validate.
            if (file.Length >= BackgroundLoadThresholdBytes)
            {
                ShowLoadingOverlay();
                _pendingCampaign = Task.Run(() => PrepareCampaign(path));
                return;
            }

            prepared = PrepareCampaign(path);
        }
        catch (Exception exception) when (IsCampaignLoadFailure(exception))
        {
            ReportCampaignLoadFailure(exception);
            return;
        }
        UsePreparedCampaign(prepared);
    }

    private PreparedCampaign PrepareCampaign(string path)
    {
        var world = _campaignStore.LoadForPlay(path, out var source);
        var timer = System.Diagnostics.Stopwatch.StartNew();
        if (world.Organizations.Count == 0)
            throw new InvalidDataException("The save contains no selectable organization.");
        if (world.SelectedOrganizationId is null)
            world.SelectOrganization(world.Organizations.Values.OrderBy(item => item.Name).First().Id);
        var warning = CampaignFactory.RestoreExchangeReferenceData(world);
        var simulator = CampaignSimulator.ForLivePilot(world);
        return new PreparedCampaign(world, simulator, warning, timer.Elapsed.TotalMilliseconds, source);
    }

    private void ShowLoadingOverlay()
    {
        _loadOverlay = new ColorRect
        {
            Name = "campaign-loading", Color = new Color(0.10f, 0.08f, 0.06f, 0.82f),
            MouseFilter = MouseFilterEnum.Stop, MouseForcePassScrollEvents = false
        };
        _loadOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_loadOverlay);
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _loadOverlay.AddChild(center);
        var loading = DocumentSurface(center, "archive_folder", Newsprint, 1, 27, 21);
        loading.CustomMinimumSize = new Vector2(420, 0);
        var file = BiographyText("SEASON BOOK   /   SLOT ", "КНИГА СЕЗОНОВ   /   ЯЧЕЙКА ");
        var spine = BoldLabel(loading, file + _saveSlot.ToString("00", UiCulture), 18, Burgundy);
        spine.Name = "loading-slot";
        Rule(loading, Ink, 3);
        _loadCaption = EditorialLabel(loading, Ui("loading-campaign"), 29, Ink);
        _loadCaption.Name = "loading-caption";
        _restoreStep = RestoreStep.Read;
        if (!PresentationSettingsDialog.ReducedMotion)
        {
            var progress = new ProgressBar { Indeterminate = true, ShowPercentage = false,
                CustomMinimumSize = new Vector2(0, 8), MouseFilter = MouseFilterEnum.Ignore };
            loading.AddChild(progress);
            TerracePresentation.UseStyle(progress, "background", PaperStyle(new Color("bdac90"), Ink, 0, 0));
            TerracePresentation.UseStyle(progress, "fill", PaperStyle(Burgundy, Burgundy, 0, 0));
        }
    }

    public override void _Input(InputEvent input)
    {
        _observation?.Input(input);
        if (input is InputEventMouse pointer) _layerPointer = pointer.Position;
        if (_clockThrough.HasValue && PauseForInput(input)) return;
        if (_pendingCampaign is not null) GetViewport().SetInputAsHandled();
        else if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F1 }
            && _world != null && _toolSwitch?.IsVisibleInTree() == true)
        {
            GetViewport().SetInputAsHandled();
            OpenHandbook();
        }
        else if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }
            && _clockDetail?.IsVisibleInTree() == true && _summaryToggle?.HasFocus() == true)
        {
            GetViewport().SetInputAsHandled();
            _summaryToggle.ButtonPressed = false;
        }
        else if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape } && _toolSwitch?.ButtonPressed == true)
        {
            GetViewport().SetInputAsHandled();
            CloseToolStrip();
        }
        else if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }
            && _worldPapers?.IsVisibleInTree() == true && GetViewport().GuiGetFocusOwner() is Button chapter
            && _worldLinks.Contains(chapter))
        {
            // Escape on the active chapter must reach the map even when the GUI consumes
            // the press before the ordinary unhandled-key callback.
            GetViewport().SetInputAsHandled();
            ReturnToWorldMap();
        }
        else if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }
            && _reading != null && ((GetViewport().GuiGetFocusOwner() is { } focused && _reading.Index.IsAncestorOf(focused))
                || (_readingKey == "archive" && _archiveSearch.HasFocus() && _archiveSearch.Text.Length == 0)))
        {
            // Chapter buttons and an empty LineEdit can consume Escape before unhandled input.
            GetViewport().SetInputAsHandled();
            CloseReading(true);
        }
    }

    public override void _Process(double delta)
    {
        if (_clockThrough.HasValue) TickClock(delta);
        if (_study != null && _pendingCampaign == null) TickStudy(delta);
        if (_pendingCampaign is not { IsCompleted: true } pending) return;
        if (pending.IsCompletedSuccessfully)
        {
            // Keep the overlay and input lock between main-thread layout passes. Never
            // signal "loaded" before every command targets the new campaign.
            var prepared = pending.Result;
            switch (_restoreStep)
            {
                case RestoreStep.Read:
                    _loadCaption.Text = BiographyText("Opening the group room…", "Открываем штаб группы…");
                    _restoreStep = RestoreStep.Bind;
                    return;
                case RestoreStep.Bind:
                    UsePreparedCampaign(prepared);
                    _loadCaption.Text = BiographyText("Indexing the archive…", "Разбираем архив…");
                    _restoreStep = RestoreStep.Index;
                    return;
                case RestoreStep.Index:
                    RefreshHistory();
                    RefreshVisibleWorkspace(Workspace.World);
                    if (_world.Career is { IsPersonalMode: false })
                    {
                        _loadCaption.Text = BiographyText("Opening the journal…", "Открываем дневник…");
                        _restoreStep = RestoreStep.Journal;
                        return;
                    }
                    break;
                case RestoreStep.Journal:
                    PrepareJournal();
                    break;
            }
            ReportCampaignLoaded(prepared);
        }
        else
        {
            try { pending.GetAwaiter().GetResult(); }
            catch (Exception exception) when (IsCampaignLoadFailure(exception)) { ReportCampaignLoadFailure(exception); }
        }
        _pendingCampaign = null;
        _loadOverlay.QueueFree();
        _loadOverlay = null;
        _loadCaption = null;
        if (pending.IsCompletedSuccessfully) ReportReady();
    }

    private static bool IsCampaignLoadFailure(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or KeyNotFoundException;

    private void ReportCampaignLoadFailure(Exception exception)
    {
        if (_restoreCopy != 0)
        {
            StartScene.RecordFailedCopy(_saveSlot, _restoreCopy);
            _restoreCopy = 0;
            _suspendCheckpoints = true;
            _statusLabel.ShowMessage(Feedback.Failed, BiographyText("Could not open this copy. Your manual save is unchanged.",
                "Не удалось открыть копию. Ручная запись сохранена."));
            // The startup world is temporary. Do not let a failed recovery
            // present a fresh campaign as the user's restored season.
            Callable.From(() =>
            {
                if (IsInsideTree() && GetTree().ChangeSceneToFile(ProjectSettings.GetSetting(
                    "application/run/main_scene").AsString()) != Error.Ok)
                    _statusLabel.Text = Ui("menu-open-failed");
            }).CallDeferred();
            return;
        }
        if (_study == null) StartScene.RecordSlotCheck(_saveSlot, true);
        var failureText = Ui("load-failed");
        if(JsonCampaignStore.FailedReference(exception) is {} reference)
        {
            _suspendCheckpoints=true;
            var section=reference switch
            {
                CampaignReference.Country=>BiographyText("Country","Страна"),
                CampaignReference.City=>BiographyText("City","Город"),
                CampaignReference.Venue=>BiographyText("Ground","Стадион"),
                CampaignReference.Association=>BiographyText("Region or association","Регион или ассоциация"),
                CampaignReference.Competition=>BiographyText("Competition entry","Заявка на турнир"),
                CampaignReference.Residence=>BiographyText("Residence history","История переездов"),
                CampaignReference.PersonalRecord=>BiographyText("Personal record","Личная запись"),
                _=>BiographyText("Symbol edition","Издание символа")
            };
            failureText += BiographyText($" Broken link in “{section}”. Try an earlier copy.",
                $" Нарушена связь в разделе «{section}». Откройте более раннюю копию.");
        }
        failureText += _study == null
            ? BiographyText(" Check slot ", " Проверьте ячейку ") + _saveSlot + "."
            : BiographyText(" Check the practice save.", " Проверьте учебное сохранение.");
        _statusLabel.ShowMessage(Feedback.Failed, failureText);
        GD.PushWarning($"Campaign load failed ({exception.GetType().Name}).");
    }

    private void UsePreparedCampaign(PreparedCampaign campaign)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        _choosingCareer = false;
        _personalFixture = null;
        _careerGroup = null;
        _careerCandidate = null;
        _careerCandidateClub = null;
        _startRoute=null;
        _careerRejection = null;
        _careerAllPeople = false;
        _careerRecordPage = 0;
        CloseReading();
        ResetWorldPages();
        if (_bannerBasedOn != null)
        {
            _bannerBasedOn = null;
            _bannerName.Text = _bannerSlogan.Text = string.Empty;
        }
        // The launch world can share character IDs with this slot. An old highlight
        // must not hide the first unresolved bid after a load.
        _selectedSupporterId = null;
        _programmeRecord = _programmePlanner = null;
        _world = campaign.World;
        _pinnedWeek = null;
        _newsPinned = null;
        _workshopFixture = null;
        ResetDossierFilters();
        ResetMemberFilters();
        _simulator = campaign.Simulator;
        ResetExpenseEntry();
        _lastAdvanceFrom = null;
        _calendarFixtureId = null;
        _ledgerEntryId = null;
        _archiveEntryId = null;
        ResetPlanSelection();
        ResetCultureDraft();
        ResetFanzineDraft();
        StopChantPlayback();
        _rankingTarget = string.Empty;
        ResetMuseumExhibitionDraft();
        var activationMs = timer.Elapsed.TotalMilliseconds;
        timer.Restart();
        RefreshAll();
        if (System.Environment.GetEnvironmentVariable("TERRACE_LOAD_TIMINGS") == "1")
            GD.Print(FormattableString.Invariant($"CAMPAIGN ACTIVATION prepare_ms={campaign.PrepareMs:F2} bind_ms={activationMs:F2} initial_refresh_ms={timer.Elapsed.TotalMilliseconds:F2}"));
        if (_pendingCampaign is null) ReportCampaignLoaded(campaign);
    }

    private void ReportCampaignLoaded(PreparedCampaign campaign)
    {
        _checkpointDate = _world.CurrentDate;
        ClearSaveConflict();
        _manualEdition = _study == null && _restoreCopy == 0 ? campaign.Source : null;
        if (_restoreCopy != 0)
        {
            var formatCopy = _restoreCopy == JsonCampaignStore.FormatCopy;
            _restoreCopy = 0;
            _suspendCheckpoints = true;
            _confirmBeforeReplacingSave = true;
            _statusLabel.ShowMessage(Feedback.Changed, formatCopy ? BiographyText(
                "Earlier format opened. Save manually to replace the current slot.",
                "Открыта копия до смены формата. Чтобы заменить текущую запись, сохраните игру вручную.")
                : BiographyText("Autosave opened. Save manually to resume weekly copies.",
                "Открыта автокопия. Сохраните вручную, чтобы возобновить еженедельные копии."));
            return;
        }
        if (_study == null)
        {
            StartScene.RecordSlotCheck(_saveSlot, false);
            _suspendCheckpoints = false;
        }
        else RestoreStudy();
        _statusLabel.ShowMessage(campaign.ExchangeWarning is null ? Feedback.Loaded : Feedback.Changed,
            Ui(campaign.ExchangeWarning is null ? "loaded" : "loaded-with-exchange-warning"));
        if (campaign.ExchangeWarning is not null) GD.PushWarning(campaign.ExchangeWarning);
        _confirmBeforeReplacingSave = false;
    }

    private void ReturnToMainMenu()
    {
        if (_leaveCampaignDialog is null || !IsInstanceValid(_leaveCampaignDialog))
        {
            _leaveCampaignDialog = new ConfirmationDialog { Name = "leave-campaign" };
            _leaveCampaignDialog.Confirmed += () =>
            {
                var menu = ProjectSettings.GetSetting("application/run/main_scene").AsString();
                if (GetTree().ChangeSceneToFile(menu) != Error.Ok) _statusLabel.Text = Ui("menu-open-failed");
            };
            AddChild(_leaveCampaignDialog);
        }
        _leaveCampaignDialog.Title = Ui("main-menu");
        _leaveCampaignDialog.DialogText = Ui("leave-campaign-question");
        _leaveCampaignDialog.OkButtonText = Ui("leave-campaign-accept");
        _leaveCampaignDialog.CancelButtonText = Ui("replace-save-cancel");
        DecisionPaper(_leaveCampaignDialog, GetSelectedOrganization().Name + "   /   " + MatchDate(_world.CurrentDate));
        _leaveCampaignDialog.PopupCentered();
        _leaveCampaignDialog.GetCancelButton().GrabFocus();
    }

    private Organization GetSelectedOrganization()
    {
        if (_world.SelectedOrganizationId is not { } organizationId)
            throw new InvalidOperationException("Select an organization to continue.");
        return _world.Organizations[organizationId];
    }

    private string FormatProfile(Character character, MembershipStatus? status)
    {
        var membership = status is { } held ? Ui("profile-status", MembershipStatusLabel(held)) : Ui("profile-prospect");
        var team = status is { } member && WorldState.IsCurrentMember(member) ? _world.PrimaryClub(character.Id) : character.ClubAffinity;
        var club = _world.Clubs.TryGetValue(team, out var foundClub) ? ClubTableName(foundClub.Id) : team.Value.ToString();
        var profile = Ui("profile-identity", CharacterName(character.Id), character.Age(_world.CurrentDate), club, membership);
        return character.SteppedBackOn is { } steppedBack ? profile + "\n" + Ui("profile-stepped-back", FormatDate(steppedBack)) : profile;
    }

    private static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd");

    private string GovernanceLabel(GovernanceKind governance) => governance switch
    {
        GovernanceKind.SingleLeader => Ui("assembly-single-leader"),
        GovernanceKind.CollectiveCouncil => Ui("assembly-collective-council"),
        GovernanceKind.Democratic => Ui("assembly-democratic"),
        _ => governance.ToString()
    };

    private static ItemList NewList(float minimumHeight) =>
        new() { CustomMinimumSize = new Vector2(0, minimumHeight), SizeFlagsHorizontal = SizeFlags.ExpandFill };

    private VBoxContainer AddSection(VBoxContainer parent, string title)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        parent.AddChild(panel);
        var content = new VBoxContainer();
        panel.AddChild(content);
        content.AddThemeConstantOverride("separation", 10);
        EditorialLabel(content, title, 26, Ink);
        return content;
    }

    private static Button AddButton(Container parent, string text, Action action)
    {
        var button = new Button { Text = text, MouseDefaultCursorShape = CursorShape.PointingHand };
        button.Pressed += action;
        parent.AddChild(button);
        return button;
    }
}
