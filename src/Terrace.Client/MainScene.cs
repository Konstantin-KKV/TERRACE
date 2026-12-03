using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Terrace.Application;
using Terrace.Core;
using Terrace.Persistence;
using Terrace.Simulation;

[GlobalClass]
public partial class MainScene : Control
{
    private const string SavePath = "user://campaign-save.json";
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
    private ItemList _calendarList = null!;
    private ItemList _transactionList = null!;
    private ItemList _historyList = null!;
    private Label _dateLabel = null!;
    private Label _statusLabel = null!;
    private Label _organizationDetails = null!;
    private Label _memberProfile = null!;
    private Label _balanceLabel = null!;
    private SpinBox _spendingAmount = null!;
    private LineEdit _spendingPurpose = null!;
    private ItemList _pendingEventList = null!;
    private Label _pendingEventDetails = null!;
    private HFlowContainer _choiceButtons = null!;
    private Label _decisionError = null!;
    private TriggeredEventId? _selectedPendingEventId;
    private ItemList _matchdayList = null!;
    private Label _matchdayDetails = null!;
    private HFlowContainer _matchdayButtons = null!;
    private Label _matchdayError = null!;
    private Label _matchdayOutcomes = null!;
    private FixtureId? _selectedMatchdayFixtureId;
    private Label _choreoDetails = null!;
    private HFlowContainer _choreoChoiceRow = null!;
    private OptionButton _choreoLayoutSelector = null!;
    private OptionButton _choreoPartnerSelector = null!;
    private GridContainer _choreoGrid = null!;
    private Label _choreoPreview = null!;
    private Button _choreoCommit = null!;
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
    private ItemList _standingsList = null!;

    public override void _Ready()
    {
        _world = CampaignFactory.CreateNewCampaign();
        _simulator = new CampaignSimulator(_world);
        BuildInterface();
        RefreshAll();
        GD.Print($"TERRACE interactive client ready: {_world.CurrentDate:yyyy-MM-dd}");
    }

    private void BuildInterface()
    {
        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 20);
        margin.AddThemeConstantOverride("margin_top", 16);
        margin.AddThemeConstantOverride("margin_right", 20);
        margin.AddThemeConstantOverride("margin_bottom", 16);
        AddChild(margin);

        var page = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        margin.AddChild(page);

        var header = new HBoxContainer();
        page.AddChild(header);
        var title = new Label { Text = "TERRACE  /  CAMPAIGN" };
        title.AddThemeFontSizeOverride("font_size", 24);
        header.AddChild(title);
        _dateLabel = new Label();
        header.AddChild(_dateLabel);
        _organizationHeader = new Label { Text = "Organization" };
        header.AddChild(_organizationHeader);
        _organizationSelector = new OptionButton { CustomMinimumSize = new Vector2(260, 0) };
        _organizationSelector.ItemSelected += OnOrganizationSelected;
        header.AddChild(_organizationSelector);
        _careerModeButton = AddButton(header, "Personal career", ToggleCareerMode);
        AddButton(header, "+1 day", () => AdvanceTime(1));
        AddButton(header, "+7 days", () => AdvanceTime(7));
        _nextFixtureButton = AddButton(header, "To next fixture", AdvanceToNextFixture);
        AddButton(header, "Save", SaveCampaign);
        AddButton(header, "Load", LoadCampaign);

        _statusLabel = new Label { Text = "Pilot dataset: all clubs, organizations, and characters are fictional placeholders." };
        page.AddChild(_statusLabel);

        var campaignScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            FollowFocus = true
        };
        page.AddChild(campaignScroll);
        var columns = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        var campaignBody = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        campaignScroll.AddChild(campaignBody);
        campaignBody.AddChild(columns);
        _organizationMode = columns;
        var personalSection = AddSection(campaignBody, "Personal career");
        _careerPanel = (Control)personalSection.GetParent();
        _careerMode = new VBoxContainer();
        personalSection.AddChild(_careerMode);
        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddChild(left);
        columns.AddChild(right);

        var organizationSection = AddSection(left, "Organization & governance");
        _organizationDetails = new Label();
        organizationSection.AddChild(_organizationDetails);
        organizationSection.AddChild(new Label { Text = "Governance decision" });
        _governanceSelector = new OptionButton();
        _governanceSelector.AddItem("Single leader");
        _governanceSelector.AddItem("Collective council");
        _governanceSelector.AddItem("Democratic");
        organizationSection.AddChild(_governanceSelector);
        AddButton(organizationSection, "Adopt governance", DecideGovernance);

        var membersSection = AddSection(left, "Members");
        _memberList = NewList(140);
        _memberList.ItemSelected += OnMemberSelected;
        membersSection.AddChild(_memberList);
        _memberProfile = new Label { Text = "Select a member to inspect their profile." };
        membersSection.AddChild(_memberProfile);

        BuildRecruitmentSection(AddSection(left, "Recruitment"));
        BuildGovernanceSection(AddSection(left, "Authority & factions"));
        BuildLeadershipSection(AddSection(left, "Leadership decision"));
        BuildBranchSection(AddSection(left, "Regional branches"));

        var decisionsSection = AddSection(right, "Pending decisions");
        _pendingEventList = NewList(80);
        _pendingEventList.ItemSelected += OnPendingEventSelected;
        decisionsSection.AddChild(_pendingEventList);
        _pendingEventDetails = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        decisionsSection.AddChild(_pendingEventDetails);
        _choiceButtons = new HFlowContainer();
        decisionsSection.AddChild(_choiceButtons);
        _decisionError = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        _decisionError.AddThemeColorOverride("font_color", new Color(0.9f, 0.35f, 0.3f));
        decisionsSection.AddChild(_decisionError);

        var calendarSection = AddSection(right, "Football calendar");
        _calendarList = NewList(120);
        calendarSection.AddChild(_calendarList);

        // Shown only when the campaign has a league season; older saves have none.
        var seasonSection = AddSection(right, "League season");
        _seasonPanel = (Control)seasonSection.GetParent();
        _seasonStatus = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        seasonSection.AddChild(_seasonStatus);
        _standingsList = NewList(100);
        seasonSection.AddChild(_standingsList);

        var matchdaySection = AddSection(right, "Matchday planning");
        _matchdayList = NewList(70);
        _matchdayList.ItemSelected += OnMatchdaySelected;
        matchdaySection.AddChild(_matchdayList);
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
        matchdaySection.AddChild(new HSeparator());
        matchdaySection.AddChild(new Label { Text = "Home-stand choreography (for the fixture selected above)" });
        _choreoDetails = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        matchdaySection.AddChild(_choreoDetails);
        _choreoChoiceRow = new HFlowContainer();
        matchdaySection.AddChild(_choreoChoiceRow);
        _choreoChoiceRow.AddChild(new Label { Text = "Layout" });
        _choreoLayoutSelector = new OptionButton();
        _choreoLayoutSelector.ItemSelected += OnChoreographyLayoutSelected;
        _choreoChoiceRow.AddChild(_choreoLayoutSelector);
        _choreoChoiceRow.AddChild(new Label { Text = "Prepared" });
        _choreoPartnerSelector = new OptionButton();
        _choreoPartnerSelector.ItemSelected += OnChoreographyPartnerSelected;
        _choreoChoiceRow.AddChild(_choreoPartnerSelector);
        _choreoGrid = new GridContainer();
        _choreoGrid.AddThemeConstantOverride("h_separation", 2);
        _choreoGrid.AddThemeConstantOverride("v_separation", 2);
        matchdaySection.AddChild(_choreoGrid);
        _choreoPreview = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        matchdaySection.AddChild(_choreoPreview);
        _choreoCommit = AddButton(matchdaySection, "Confirm choreography", CommitChoreography);
        _choreoCommit.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _choreoError = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        _choreoError.AddThemeColorOverride("font_color", new Color(0.9f, 0.35f, 0.3f));
        matchdaySection.AddChild(_choreoError);
        _choreoRecord = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        matchdaySection.AddChild(_choreoRecord);

        BuildTerraceCulture(right);
        BuildChantSection(AddSection(right, "Chants & atmosphere"));
        BuildCommunitySections(right);
        BuildInternationalSection(AddSection(right, "World geography & supporter exchange"));
        BuildInstitutions(AddSection(right, "Club ownership and regulations"));
        BuildRegionalEconomy(AddSection(right, "Regional economy and depot crisis"));
        BuildIcebergSection(AddSection(right, "Relationship Iceberg"));

        var financeSection = AddSection(right, "Organization finances");
        _balanceLabel = new Label();
        financeSection.AddChild(_balanceLabel);
        var spendingRow = new HBoxContainer();
        financeSection.AddChild(spendingRow);
        _spendingAmount = new SpinBox { MinValue = 1, MaxValue = 1000, Step = 10, Value = 100, CustomMinimumSize = new Vector2(120, 0) };
        spendingRow.AddChild(_spendingAmount);
        _spendingPurpose = new LineEdit { PlaceholderText = "Spending purpose", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spendingRow.AddChild(_spendingPurpose);
        AddButton(spendingRow, "Spend", SpendFunds);
        _transactionList = NewList(120);
        financeSection.AddChild(_transactionList);
        BuildBudgetSection(AddSection(right, "Budget & oversight"));

        var historySection = AddSection(right, "Historical records");
        _historyList = NewList(180);
        historySection.AddChild(_historyList);
    }

    private void RefreshAll()
    {
        RefreshOrganizationSelector();
        RefreshOrganization();
        RefreshMembers();
        ShowError(_recruitError, string.Empty);
        RefreshRecruitment();
        ShowError(_governanceError, string.Empty);
        RefreshGovernance();
        ShowError(_leadershipError, string.Empty);
        RefreshLeadership();
        ShowError(_branchError, string.Empty);
        RefreshBranches();
        RefreshCalendar();
        RefreshSeason();
        RefreshFinance();
        ShowError(_budgetError, string.Empty);
        RefreshBudget();
        RefreshHistory();
        ClearDecisionError();
        RefreshPendingEvents();
        ShowMatchdayError(string.Empty);
        ShowChoreographyError(string.Empty);
        RefreshMatchdays();
        RefreshTerraceCulture();
        RefreshChants();
        RefreshCommunitySections();
        RefreshInternationalSection();
        RefreshInstitutions();
        RefreshRegionalEconomy();
        RefreshPersonalCareer();
        ShowIcebergError(string.Empty);
        RefreshIceberg();
    }

    /// <param name="fixture">The fixture selected in the matchday list, or null when there is none.</param>
    private void ShowChoreography(Fixture fixture)
    {
        var organization = GetSelectedOrganization();
        var isHome = fixture is not null && fixture.Kind != FootballFixtureKind.NationalFriendly
            && _simulator.MatchdayVenueFor(organization.Id, fixture.Id) == MatchdayVenue.Home;
        var confirmed = isHome ? _simulator.ChoreographyFor(organization.Id, fixture!.Id) : null;
        _choreoChoiceRow.Visible = isHome && confirmed is null;
        _choreoCommit.Visible = isHome && confirmed is null;
        _choreoGrid.Visible = isHome;
        _choreoPreview.Visible = isHome;
        if (!isHome)
        {
            _choreoDetails.Text = fixture?.Kind == FootballFixtureKind.NationalFriendly
                ? "The national fixture uses its own supporters' allocation."
                : fixture is null
                ? "No upcoming home fixture to prepare a choreography for."
                : "A choreography can only be prepared for a home fixture. Select a home fixture in the list above.";
            return;
        }

        // Proposals already exchanged for this fixture stay visible, including refusals.
        var exchanged = _simulator.ChoreographyProposalsFor(organization.Id, fixture!.Id)
            .Select(proposal => $"{FormatDate(proposal.ProposedOn)}: {HistoryText(proposal.HistoryId)}")
            .ToList();
        if (confirmed is not null)
        {
            var who = confirmed.Partner is { } partner
                ? $"jointly by {OrganizationName(confirmed.OrganizationId)} ({confirmed.Cost:0.00} units) and {OrganizationName(partner.OrganizationId)} ({partner.Cost:0.00} units)"
                : $"on our own, paid {confirmed.Cost:0.00} units";
            _choreoDetails.Text = $"Confirmed {FormatDate(confirmed.ConfirmedOn)}: {confirmed.LayoutLabel}, prepared {who}. "
                + $"At least {confirmed.MinimumParticipants} participants are needed. It cannot be changed or refunded; "
                + "how it is carried out is decided on matchday by the members who are actually available.";
            RenderChoreographyPattern(confirmed.Pattern, 1f, confirmed.Design);
            _choreoPreview.Text = string.Join("\n", exchanged);
            return;
        }

        var partners = _simulator.ChoreographyPartnerCandidates(organization.Id, fixture.Id);
        if (_choreoPartnerId is { } remembered && partners.All(item => item.Id != remembered))
            _choreoPartnerId = null;
        _choreoPartnerSelector.Clear();
        _choreoPartnerSelector.AddItem("On our own");
        _choreoPartnerSelector.SetItemMetadata(0, string.Empty);
        _choreoPartnerSelector.Select(0);
        for (var index = 0; index < partners.Count; index++)
        {
            _choreoPartnerSelector.AddItem($"Jointly with {partners[index].Name}");
            _choreoPartnerSelector.SetItemMetadata(index + 1, partners[index].Id.Value.ToString());
            if (partners[index].Id == _choreoPartnerId)
                _choreoPartnerSelector.Select(index + 1);
        }
        // Every way of preparing the chosen layout is listed so independent and joint terms can be compared before committing.
        var options = _simulator.PreviewChoreographyOptions(organization.Id, fixture.Id);
        var layouts = options.Select(preview => preview.Layout).DistinctBy(layout => layout.Id).ToList();
        if (layouts.All(layout => layout.Id != _choreoLayoutId))
            _choreoLayoutId = ChoreographyCatalog.CoordinatedFlags;
        Fill(_choreoLayoutSelector, layouts.Select(layout => (layout.Label, layout.Id)), _choreoLayoutId);
        var previews = options.Where(preview => preview.Layout.Id == _choreoLayoutId);
        var selected = previews.FirstOrDefault(preview => preview.PartnerId == _choreoPartnerId);
        if (selected is null)
        {
            _choreoDetails.Text = "This layout is not available.";
            _choreoPreview.Text = string.Empty;
            _choreoCommit.Disabled = true;
            return;
        }

        _choreoDetails.Text = $"{selected.Layout.Label}: {selected.Layout.Summary} Paid on confirmation; cannot be changed or refunded. "
            + "Projections use today's members; the result is decided by who is available on matchday.";
        var lines = new List<string>();
        foreach (var preview in previews)
        {
            var marker = preview == selected ? "> " : "   ";
            var terms = preview.PartnerId is { } partnerId
                ? $"Jointly with {OrganizationName(partnerId)}: our share {preview.OrganizerCost:0.00}, their share {preview.PartnerCost:0.00}; "
                  + $"{preview.OrganizerParticipants} of ours + {preview.PartnerParticipants} of theirs"
                : $"On our own: {preview.OrganizerCost:0.00} units; {preview.OrganizerParticipants} of ours";
            lines.Add($"{marker}{terms} = {preview.ProjectedParticipants} participants (at least {preview.Layout.MinimumParticipants} needed): "
                + $"{ResultLabel(preview.ProjectedResult)}; balance after {preview.BalanceAfter:0.00}."
                + (preview.ProjectedQuality is { } quality ? $" Projected quality {quality}/100." : string.Empty));
        }
        if (selected.PartnerId is not null)
            lines.Add(ChoreographyCatalog.PartnerPolicySummary);
        lines.AddRange(exchanged);
        _choreoPreview.Text = string.Join("\n", lines);
        RenderChoreographyPattern(selected.Layout.Pattern, selected.ProjectedResult == ChoreographyResult.Complete ? 1f : 0.45f, selected.Layout.Design);

        _choreoCommit.Text = selected.PartnerId is { } proposeTo
            ? $"Propose to {OrganizationName(proposeTo)} (our share {selected.OrganizerCost:0.00})"
            : $"Confirm on our own ({selected.OrganizerCost:0.00})";
        _choreoCommit.Disabled = selected.UnavailableReason is not null;
        _choreoCommit.TooltipText = selected.UnavailableReason ?? string.Empty;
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
            ? null : StandDesignGeometry.Letter(revision.Layers[top[row, column]], row, column));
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

    private Fixture SelectedMatchdayFixture() =>
        _selectedMatchdayFixtureId is { } id ? _world.Fixtures.SingleOrDefault(fixture => fixture.Id == id) : null;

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
                if (answer.Response == ProposalResponse.Accepted)
                {
                    _statusLabel.Text = $"{OrganizationName(partnerId)} accepted. Joint {layoutLabel} confirmed; each organization's share was recorded in its ledger.";
                }
                else
                {
                    ShowChoreographyError($"{OrganizationName(partnerId)} declined: {answer.DeclineReason}");
                    _statusLabel.Text = "Proposal declined and kept on record. No funds were spent; you can still prepare on your own.";
                }
            }
            else
            {
                _simulator.Execute(new ConfirmChoreographyCommand(organization.Id, fixture.Id, _choreoLayoutId));
                RefreshAll();
                _statusLabel.Text = $"{organization.Name} confirmed {layoutLabel}. The cost was recorded in the ledger.";
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            // Validation happens before any mutation, so only the planning view needs refreshing.
            RefreshMatchdays();
            ShowChoreographyError($"Choreography rejected: {exception.Message}");
            _statusLabel.Text = "Choreography rejected. No funds were spent and nothing was recorded.";
        }
    }

    private void ShowChoreographyError(string message)
    {
        _choreoError.Text = message;
        _choreoError.Visible = message.Length > 0;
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
            var detail = item.Outcome is { } outcome
                ? $"{ResultLabel(outcome.Result)}. {HistoryText(outcome.HistoryId)}"
                : "awaiting matchday";
            lines.Add($"{FormatDate(fixture.Date)}  {FixtureLabel(fixture)}{score}  |  {item.LayoutLabel} (paid {paid:0.00})  |  {detail}");
        }
        foreach (var proposal in _world.ChoreographyProposals
                     .Where(item => item.Response == ProposalResponse.Declined && (item.ProposerId == organization.Id || item.PartnerId == organization.Id))
                     .OrderByDescending(item => item.ProposedOn))
            lines.Add($"{FormatDate(proposal.ProposedOn)}  |  {HistoryText(proposal.HistoryId)}");

        _choreoRecord.Text = lines.Count == 0
            ? "Choreography record: none confirmed or proposed yet."
            : "Choreography record:\n" + string.Join("\n", lines);
    }

    /// <summary>
    /// The iceberg panel. Every line comes from <see cref="CampaignSimulator.ViewIceberg"/>, the selected organization's own
    /// projection; the client never reads another organization's relationship values, motives, leads, or claims.
    /// </summary>
    private void BuildIcebergSection(VBoxContainer section)
    {
        section.AddChild(new Label
        {
            Text = "What your organization has grounds to believe about another. Organization ties are separate from members' "
                + "personal relationships, and each direction is separate: their view of you is not visible.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        var subjectRow = new HBoxContainer();
        section.AddChild(subjectRow);
        subjectRow.AddChild(new Label { Text = "Organization" });
        _icebergSubjectSelector = new OptionButton { CustomMinimumSize = new Vector2(240, 0) };
        _icebergSubjectSelector.ItemSelected += OnIcebergSubjectSelected;
        subjectRow.AddChild(_icebergSubjectSelector);

        _icebergTier = new Label();
        _icebergTier.AddThemeFontSizeOverride("font_size", 18);
        section.AddChild(_icebergTier);
        _icebergUncertainty = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        section.AddChild(_icebergUncertainty);

        section.AddChild(new Label { Text = "Above the surface (public)" });
        _icebergAbove = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        section.AddChild(_icebergAbove);
        section.AddChild(new HSeparator());
        section.AddChild(new Label { Text = "Below the surface (what only we know or have heard)" });
        _icebergBelow = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        section.AddChild(_icebergBelow);
        _icebergTheirView = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        section.AddChild(_icebergTheirView);

        section.AddChild(new Label { Text = "Claims we hold" });
        _icebergClaimList = NewList(70);
        _icebergClaimList.ItemSelected += OnIcebergClaimSelected;
        section.AddChild(_icebergClaimList);
        _icebergClaimDetails = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        section.AddChild(_icebergClaimDetails);
        _icebergClaimButtons = new HFlowContainer();
        section.AddChild(_icebergClaimButtons);

        var actions = new HFlowContainer();
        section.AddChild(actions);
        _inquiryButton = AddButton(actions, $"Make discreet inquiries ({RelationshipIcebergPolicy.InquiryCost:0} units)", MakeInquiry);
        _meetingButton = AddButton(actions, $"Hold an open meeting ({RelationshipIcebergPolicy.MeetingCost:0} units)", HoldMeeting);
        section.AddChild(new Label { Text = RelationshipIcebergPolicy.ActionSummary, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        _icebergError = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        _icebergError.AddThemeColorOverride("font_color", new Color(0.9f, 0.35f, 0.3f));
        section.AddChild(_icebergError);
    }

    private void RefreshIceberg()
    {
        var observer = GetSelectedOrganization();
        var subjects = _world.Organizations.Values.Where(item => item.Id != observer.Id).OrderBy(item => item.Name).ToList();
        _icebergSubjectSelector.Clear();
        ClearChildren(_icebergClaimButtons);
        _icebergClaimList.Clear();
        if (subjects.Count == 0)
        {
            _icebergSubjectId = null;
            _icebergTier.Text = "No other organization to assess.";
            _icebergUncertainty.Text = _icebergAbove.Text = _icebergBelow.Text = _icebergTheirView.Text = _icebergClaimDetails.Text = string.Empty;
            _inquiryButton.Disabled = _meetingButton.Disabled = true;
            return;
        }

        if (_icebergSubjectId is not { } remembered || subjects.All(item => item.Id != remembered))
            _icebergSubjectId = subjects[0].Id;
        for (var index = 0; index < subjects.Count; index++)
        {
            _icebergSubjectSelector.AddItem(subjects[index].Name);
            _icebergSubjectSelector.SetItemMetadata(index, subjects[index].Id.Value.ToString());
            if (subjects[index].Id == _icebergSubjectId)
                _icebergSubjectSelector.Select(index);
        }

        var view = _simulator.ViewIceberg(observer.Id, _icebergSubjectId!.Value);
        _icebergTier.Text = $"Tier: {RelationshipTierPolicy.Label(view.Tier.Visible)}"
            + (view.Tier.Visible == RelationshipTier.Unknown ? string.Empty : $"  |  confidence {view.Tier.Confidence.ToString().ToLowerInvariant()}")
            + (view.Tier.IfOpenClaimsHold is { } possible ? $"  |  possibly {RelationshipTierPolicy.Label(possible)}" : string.Empty);
        _icebergUncertainty.Text = view.Tier.Uncertainty
            + (view.Tier.Reasons.Count > 0 ? "\n" + string.Join("\n", view.Tier.Reasons.Select(reason => $"- {reason}")) : string.Empty);
        _icebergAbove.Text = Lines(view.AboveSurface, "Nothing public is known yet.");
        _icebergBelow.Text = Lines(view.BelowSurface, "No dealings, obligations, or grievances of our own are recorded.");
        _icebergTheirView.Text = view.TheirView;

        SetAvailability(_inquiryButton, view.InquiryUnavailableReason);
        SetAvailability(_meetingButton, view.MeetingUnavailableReason);

        if (view.Claims.Count == 0)
        {
            _selectedClaimId = null;
            var empty = _icebergClaimList.AddItem("No claims yet. Discreet inquiries may surface something.");
            _icebergClaimList.SetItemSelectable(empty, false);
            _icebergClaimDetails.Text = string.Empty;
            return;
        }

        var selectedIndex = view.Claims.Count - 1;
        for (var index = 0; index < view.Claims.Count; index++)
        {
            var claim = view.Claims[index];
            _icebergClaimList.AddItem($"[{CampaignSimulator.StatusLabel(claim.Status)}] {claim.Statement}");
            _icebergClaimList.SetItemMetadata(index, claim.Id.Value.ToString());
            if (claim.Id == _selectedClaimId)
                selectedIndex = index;
        }
        _icebergClaimList.Select(selectedIndex);
        ShowClaim(view.Claims[selectedIndex]);

        static string Lines(IReadOnlyList<IcebergEntry> entries, string empty) =>
            entries.Count == 0
                ? empty
                : string.Join("\n", entries.Select(entry => $"- {(entry.Date is { } date ? FormatDate(date) + "  " : string.Empty)}{entry.Text}  ({entry.Basis})"));
    }

    private void ShowClaim(IcebergClaimView claim)
    {
        _selectedClaimId = claim.Id;
        ClearChildren(_icebergClaimButtons);
        _icebergClaimDetails.Text = $"{CampaignSimulator.StatusLabel(claim.Status)}: {claim.StatusExplanation}\n"
            + string.Join("\n", claim.Evidence.Select(line => $"  {line}"));
        foreach (var check in claim.Checks)
        {
            var claimId = claim.Id;
            var method = check.Method;
            SetAvailability(AddButton(_icebergClaimButtons, check.Label, () => CheckClaim(claimId, method)), check.UnavailableReason);
        }
    }

    private static void SetAvailability(Button button, string reason)
    {
        button.Disabled = reason is not null;
        button.TooltipText = reason ?? string.Empty;
    }

    private void OnIcebergSubjectSelected(long index)
    {
        _icebergSubjectId = new OrganizationId(Guid.Parse(_icebergSubjectSelector.GetItemMetadata((int)index).AsString()));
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
        return $"Inquiries paid ({RelationshipIcebergPolicy.InquiryCost:0.00} units, kept private). New unconfirmed claim: \"{claim.Statement}\"";
    });

    private void HoldMeeting() => RunIcebergAction(() =>
    {
        var observer = GetSelectedOrganization();
        var pendingBefore = _simulator.PendingPlayerEvents().Count;
        _simulator.Execute(new HoldOpenMeetingCommand(observer.Id, _icebergSubjectId!.Value));
        var request = _simulator.PendingPlayerEvents().Count > pendingBefore ? " They made a request: see Pending decisions." : string.Empty;
        return $"Open meeting held with {OrganizationName(_icebergSubjectId!.Value)} ({RelationshipIcebergPolicy.MeetingCost:0.00} units, public).{request}";
    });

    private void CheckClaim(KnowledgeClaimId claimId, EvidenceMethod method) => RunIcebergAction(() =>
    {
        var updated = _simulator.CorroborateClaim(GetSelectedOrganization().Id, claimId, method);
        return $"Claim checked: {CampaignSimulator.StatusLabel(updated.Status)}. {updated.Evidence[^1].Summary}";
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
            ShowIcebergError($"Not done: {exception.Message}");
            _statusLabel.Text = "Action rejected. No funds were spent and nothing was recorded.";
        }
    }

    private void ShowIcebergError(string message)
    {
        _icebergError.Text = message;
        _icebergError.Visible = message.Length > 0;
    }

    private static string ResultLabel(ChoreographyResult result) => result switch
    {
        ChoreographyResult.Complete => "complete display",
        ChoreographyResult.Partial => "incomplete display",
        _ => "not shown"
    };

    /// <summary>The record as the selected organization may see it; never the raw description of a record it cannot see.</summary>
    private string HistoryText(EventId id) =>
        _simulator.HistoryTextFor(id, GetSelectedOrganization().Id) ?? "(not visible to this organization)";

    private string OrganizationName(OrganizationId id) =>
        _world.Organizations.TryGetValue(id, out var organization) ? organization.Name : id.Value.ToString();

    private void RefreshMatchdays()
    {
        _matchdayList.Clear();
        ClearChildren(_matchdayButtons);
        var organization = GetSelectedOrganization();
        var upcoming = _simulator.UpcomingMatchdays(organization.Id);
        if (upcoming.Count == 0)
        {
            _selectedMatchdayFixtureId = null;
            var emptyIndex = _matchdayList.AddItem("No upcoming fixtures for this organization's club.");
            _matchdayList.SetItemSelectable(emptyIndex, false);
            _matchdayDetails.Text = string.Empty;
            ShowChoreography(null);
        }
        else
        {
            var selectedIndex = 0;
            for (var index = 0; index < upcoming.Count; index++)
            {
                var fixture = upcoming[index];
                var venue = _simulator.MatchdayVenueFor(organization.Id, fixture.Id);
                var plan = _simulator.MatchdayPlanFor(organization.Id, fixture.Id);
                var status = plan is null ? "no plan" : $"planned: {OptionLabel(plan.OptionId)}";
                _matchdayList.AddItem($"{FormatDate(fixture.Date)}  |  {FixtureLabel(fixture)}  |  {venue}  |  {status}");
                _matchdayList.SetItemMetadata(index, fixture.Id.Value.ToString());
                if (fixture.Id == _selectedMatchdayFixtureId)
                    selectedIndex = index;
            }

            _matchdayList.Select(selectedIndex);
            ShowMatchday(upcoming[selectedIndex]);
            ShowChoreography(upcoming[selectedIndex]);
        }

        RefreshMatchdayOutcomes(organization);
        RefreshChoreographyRecord(organization);
    }

    private void ShowMatchday(Fixture fixture)
    {
        _selectedMatchdayFixtureId = fixture.Id;
        ClearChildren(_matchdayButtons);
        var organization = GetSelectedOrganization();
        var lines = new List<string>
        {
            $"{FixtureLabel(fixture)} on {FormatDate(fixture.Date)} ({_simulator.MatchdayVenueFor(organization.Id, fixture.Id)}). "
                + "Plans are paid on confirmation, cannot be changed, and must be confirmed before matchday."
        };
        if (_simulator.MatchdayPlanFor(organization.Id, fixture.Id) is { } plan)
        {
            // Already paid and binding: option prices and balance-after would be counterfactual, and no action remains.
            lines.Add($"Confirmed {FormatDate(plan.ConfirmedOn)}: {OptionLabel(plan.OptionId)}, paid {plan.Cost:0.00} units. Outcome is simulated on matchday.");
            _matchdayDetails.Text = string.Join("\n", lines);
            return;
        }

        // Costs, seat limits, projected attendance, and availability all come from the simulation.
        foreach (var preview in _simulator.PreviewMatchdayOptions(organization.Id, fixture.Id))
        {
            var seats = preview.Option.Capacity is { } capacity ? $"{capacity} seats" : "no seat limit";
            lines.Add($"- {preview.Option.Label}: {preview.Option.Cost:0.00} units, {seats}; expected attendance "
                + $"{preview.ProjectedAttendance} of {preview.EligibleRoster} eligible members; balance after {preview.BalanceAfter:0.00}. "
                + preview.Option.Summary);
            var fixtureId = fixture.Id;
            var optionId = preview.Option.Id;
            var button = AddButton(_matchdayButtons, $"Confirm: {preview.Option.Label}", () => ConfirmMatchdayPlan(fixtureId, optionId));
            if (preview.UnavailableReason is { } reason)
            {
                button.Disabled = true;
                button.TooltipText = reason;
            }
        }

        _matchdayDetails.Text = string.Join("\n", lines);
    }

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
            _matchdayOutcomes.Text = "Matchday record: no plans confirmed yet.";
            return;
        }

        var lines = new List<string> { "Matchday record:" };
        foreach (var (plan, fixture) in plans)
        {
            var score = fixture.Result is { } result ? $" {result.HomeGoals}-{result.AwayGoals}" : string.Empty;
            var detail = plan.Outcome is not { } outcome
                ? "awaiting matchday"
                : $"{outcome.Attendance} of {outcome.EligibleRoster} eligible members attended"
                  + (outcome.LeftBehind.Count > 0
                      ? $"; left behind: {string.Join(", ", outcome.LeftBehind.Select(CharacterName))}"
                      : string.Empty);
            lines.Add($"{FormatDate(fixture.Date)}  {FixtureLabel(fixture)}{score}  |  {OptionLabel(plan.OptionId)} ({plan.Cost:0.00})  |  {detail}");
        }

        _matchdayOutcomes.Text = string.Join("\n", lines);
    }

    private void OnMatchdaySelected(long index)
    {
        var id = new FixtureId(Guid.Parse(_matchdayList.GetItemMetadata((int)index).AsString()));
        var fixture = _world.Fixtures.SingleOrDefault(item => item.Id == id);
        if (fixture is null) return;
        ShowMatchdayError(string.Empty);
        ShowChoreographyError(string.Empty);
        ShowMatchday(fixture);
        ShowChoreography(fixture);
    }

    private void ConfirmMatchdayPlan(FixtureId fixtureId, string optionId)
    {
        var organization = GetSelectedOrganization();
        try
        {
            _simulator.Execute(new ConfirmMatchdayPlanCommand(organization.Id, fixtureId, optionId));
            RefreshAll();
            _statusLabel.Text = $"{organization.Name} confirmed {OptionLabel(optionId)}. The cost was recorded in the ledger.";
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            // Validation happens before any mutation, so only the planning view needs refreshing.
            RefreshMatchdays();
            ShowMatchdayError($"Plan rejected: {exception.Message}");
            _statusLabel.Text = "Matchday plan rejected. No funds were spent.";
        }
    }

    private void ShowMatchdayError(string message)
    {
        _matchdayError.Text = message;
        _matchdayError.Visible = message.Length > 0;
    }

    private string FixtureLabel(Fixture fixture) =>
        $"{_world.Clubs[fixture.HomeClubId].Name} v {_world.Clubs[fixture.AwayClubId].Name}";

    private string CharacterName(CharacterId id) =>
        _world.Characters.TryGetValue(id, out var character) ? character.Name : id.Value.ToString();

    private static string OptionLabel(string optionId) => MatchdayPlanCatalog.Find(optionId)?.Label ?? optionId;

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
        if (pending.Count == 0)
        {
            _selectedPendingEventId = null;
            var emptyIndex = _pendingEventList.AddItem("No decisions are waiting for this organization.");
            _pendingEventList.SetItemSelectable(emptyIndex, false);
            _pendingEventDetails.Text = "Events for other organizations are decided automatically when time advances.";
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

    private void ShowPendingEvent(TriggeredEvent triggered)
    {
        _selectedPendingEventId = triggered.Id;
        var participants = triggered.EligibleCharacters
            .Select(id => _world.Characters.TryGetValue(id, out var character) ? character.Name : id.Value.ToString());
        var details = $"{EventTitle(triggered)}\nTriggered {FormatDate(triggered.TriggeredOn)}  |  Involves: {string.Join(", ", participants)}";
        if (triggered.CounterpartOrganizationId is { } counterpart)
        {
            // The request itself and this organization's own grounds; nothing about the requester's private situation.
            details += $"\nRequested by {OrganizationName(counterpart)}: {HistoryText(triggered.TriggeringHistoryId)}"
                + "\nWhat we have grounds to believe:\n" + string.Join("\n", _simulator.DecisionGrounds(triggered.Id).Select(line => $"- {line}"));
        }
        _pendingEventDetails.Text = details;

        ClearChoiceButtons();
        // Only offered choices are listed: an option that needs corroborated knowledge appears once that knowledge is held.
        foreach (var choice in _simulator.OfferedChoices(triggered.Id))
        {
            var eventId = triggered.Id;
            var choiceId = choice.Id;
            AddButton(_choiceButtons, choice.Label, () => SubmitEventChoice(eventId, choiceId));
            // Availability comes from the simulation; an unavailable choice stays visible but cannot be submitted.
            if (_simulator.ChoiceUnavailableReason(eventId, choiceId) is { } reason
                && _choiceButtons.GetChild(_choiceButtons.GetChildCount() - 1) is Button button)
            {
                button.Disabled = true;
                button.TooltipText = reason;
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
    }

    private void SubmitEventChoice(TriggeredEventId eventId, string choiceId)
    {
        var triggered = _world.TriggeredEvents.SingleOrDefault(item => item.Id == eventId);
        var title = triggered is null ? "Event" : EventTitle(triggered);
        var choiceLabel = triggered is not null && _world.EventDefinitions.TryGetValue(triggered.DefinitionId, out var definition)
            ? definition.Choices.FirstOrDefault(choice => choice.Id == choiceId)?.Label ?? choiceId
            : choiceId;
        try
        {
            _simulator.Execute(new ResolveEventCommand(eventId, choiceId));
            RefreshAll();
            _statusLabel.Text = $"Decision recorded: {title} - {choiceLabel}.";
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException
                                              or KeyNotFoundException or InvalidDataException)
        {
            // The simulation validates before mutating, so the event remains pending; refresh only the decision view.
            RefreshPendingEvents();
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

    private string EventTitle(TriggeredEvent triggered) =>
        _world.EventDefinitions.TryGetValue(triggered.DefinitionId, out var definition) ? definition.Title : triggered.DefinitionId.Value;

    private void RefreshOrganizationSelector()
    {
        _organizationSelector.Clear();
        var organizations = _world.Organizations.Values.OrderBy(organization => organization.Name).ToList();
        for (var index = 0; index < organizations.Count; index++)
        {
            var organization = organizations[index];
            _organizationSelector.AddItem(organization.Name);
            _organizationSelector.SetItemMetadata(index, organization.Id.Value.ToString());
            if (_world.SelectedOrganizationId == organization.Id)
                _organizationSelector.Select(index);
        }
    }

    private void RefreshOrganization()
    {
        var organization = GetSelectedOrganization();
        var club = _world.Clubs[organization.ClubId];
        _organizationDetails.Text =
            $"{organization.Name}\n{club.Name} - {club.City}\nMembers: {organization.Members.Count}    Governance: {GovernanceLabel(organization.Governance)}";
        var selectedGovernance = Array.IndexOf(GovernanceChoices, organization.Governance);
        _governanceSelector.Select(selectedGovernance);
        _dateLabel.Text = $"  {FormatDate(_world.CurrentDate)}";
    }

    private void RefreshMembers()
    {
        _memberList.Clear();
        var organization = GetSelectedOrganization();
        var members = organization.Members
            .Select(pair => (Character: _world.Characters[pair.Key], Status: pair.Value))
            .OrderBy(item => item.Character.Name)
            .ToList();

        foreach (var member in members)
        {
            var index = _memberList.AddItem($"{member.Character.Name} - {member.Status}");
            _memberList.SetItemMetadata(index, member.Character.Id.Value.ToString());
        }

        _memberProfile.Text = "Select a member to inspect their profile.";
    }

    private void RefreshCalendar()
    {
        _calendarList.Clear();
        var upcoming = _world.Fixtures
            .Where(fixture => fixture.Date >= _world.CurrentDate)
            .OrderBy(fixture => fixture.Date);
        foreach (var fixture in upcoming)
        {
            var home = _world.Clubs[fixture.HomeClubId].Name;
            var away = _world.Clubs[fixture.AwayClubId].Name;
            var result = fixture.Result is { } score ? $"  {score.HomeGoals}-{score.AwayGoals}" : string.Empty;
            var round = _simulator.SeasonRoundOf(fixture.Id) is { } placement
                ? $"{placement.Season.CompetitionName} R{placement.Round}  |  "
                : string.Empty;
            var international = fixture.Kind == FootballFixtureKind.Club ? string.Empty
                : $"  |  {(fixture.Kind == FootballFixtureKind.NationalFriendly ? "National friendly" : "Club exchange")} in {_world.VenueOf(fixture).City}";
            _calendarList.AddItem($"{FormatDate(fixture.Date)}  |  {round}{home} v {away}{result}{international}");
        }
        if (_calendarList.ItemCount == 0)
            _calendarList.AddItem("No scheduled fixtures in the pilot calendar.");

        var next = _simulator.NextFixtureDate();
        _nextFixtureButton.Disabled = next is null;
        _nextFixtureButton.TooltipText = next is { } date
            ? $"Advance to {FormatDate(date)}, processing every day on the way."
            : "No unplayed fixtures remain in the calendar.";
    }

    private void RefreshSeason()
    {
        _standingsList.Clear();
        var season = _world.Seasons.LastOrDefault();
        _seasonPanel.Visible = season is not null;
        if (season is null)
        {
            _seasonStatus.Text = string.Empty;
            return;
        }

        // Standings, rounds, and the champion are projected by the simulation; the client only formats them.
        var status = _simulator.SeasonStatus(season.Id);
        if (season.IsComplete)
        {
            var record = _world.History.SingleOrDefault(item => item.Id == season.CompletionHistoryId);
            _seasonStatus.Text = $"FINAL RESULT ({FormatDate(season.CompletedOn!.Value)})\n"
                + (record?.Description ?? $"{season.DisplayName} completed.")
                + "\nSeason complete. No further league rounds are scheduled in this pilot; the calendar continues.";
        }
        else
        {
            _seasonStatus.Text = $"{season.DisplayName} ({ProvenanceLabel(season.Provenance)}): {status.RoundsPlayed} of {status.RoundsTotal} rounds played, "
                + $"{status.FixturesPlayed} of {status.FixturesTotal} fixtures.\n"
                + $"Next round: {(status.NextRoundDate is { } next ? FormatDate(next) : "-")}  |  Final round: {FormatDate(status.FinalRoundDate)}\n"
                + "Ranking: points (3 win, 1 draw), goal difference, goals scored, then head-to-head among level clubs.";
        }

        var playerClub = GetSelectedOrganization().ClubId;
        foreach (var row in status.Standings)
        {
            var position = row.SharedPosition ? $"={row.Position}" : $"{row.Position}.";
            var marker = status.Champions.Contains(row.ClubId)
                ? (status.Champions.Count > 1 ? "  |  Co-champion" : "  |  Champion")
                : string.Empty;
            var own = row.ClubId == playerClub ? "  (your club)" : string.Empty;
            _standingsList.AddItem($"{position} {_world.Clubs[row.ClubId].Name}{own}  |  P{row.Played} W{row.Won} D{row.Drawn} L{row.Lost}  |  "
                + $"{row.GoalsFor}-{row.GoalsAgainst} ({row.GoalDifference:+0;-0;0})  |  {row.Points} pts{marker}");
        }
    }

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
        _balanceLabel.Text = $"Ordinary cash: {organization.Cash:0.00} units (restricted funds: see Budget & oversight)  |  Membership dues: 10 units per eligible member / month";
        _spendingAmount.MaxValue = Math.Max(1, (double)organization.Cash);
        _spendingAmount.Editable = organization.Cash >= 1;
        _transactionList.Clear();

        var organizationId = organization.Id.Value.ToString();
        var transactions = _world.Transactions
            .Where(transaction => transaction.Source == organizationId || transaction.Destination == organizationId)
            .OrderByDescending(transaction => transaction.Date)
            .ThenByDescending(transaction => transaction.Id)
            .Take(8);
        foreach (var transaction in transactions)
        {
            var direction = transaction.Amount >= 0 ? "+" : "-";
            var counterparty = transaction.Source == organizationId ? transaction.Destination : transaction.Source;
            _transactionList.AddItem($"{FormatDate(transaction.Date)}  {direction}{Math.Abs(transaction.Amount):0.00}  |  {transaction.Category} ({counterparty})");
        }
        if (_transactionList.ItemCount == 0)
            _transactionList.AddItem("No transactions recorded yet.");
    }

    private void RefreshHistory()
    {
        // Only the records the selected organization may see, in their observer-safe wording.
        _historyList.Clear();
        foreach (var entry in _simulator.VisibleHistory(GetSelectedOrganization().Id).Take(12))
            _historyList.AddItem($"{FormatDate(entry.Date)}  |  {entry.Text}");
    }

    private void OnOrganizationSelected(long index)
    {
        var id = Guid.Parse(_organizationSelector.GetItemMetadata((int)index).AsString());
        _world.SelectOrganization(new OrganizationId(id));
        // Knowledge belongs to the organization: the iceberg restarts from the new organization's own view.
        _icebergSubjectId = null;
        _selectedClaimId = null;
        ResetCultureDraft();
        _chantAudio.Stop();
        _rankingTarget = string.Empty;
        RefreshAll();
        _statusLabel.Text = $"Selected {GetSelectedOrganization().Name}. Decisions waiting: {_simulator.PendingPlayerEvents().Count}. "
            + "Other organizations' pending events are decided automatically on the next advance.";
    }

    private void OnMemberSelected(long index)
    {
        var memberId = new CharacterId(Guid.Parse(_memberList.GetItemMetadata((int)index).AsString()));
        var organization = GetSelectedOrganization();
        var character = _world.Characters[memberId];
        _memberProfile.Text = FormatProfile(character, organization.Members[memberId]);
    }

    private void AdvanceTime(int days) => AdvanceTo(_world.CurrentDate.AddDays(days));

    private void AdvanceToNextFixture()
    {
        if (_simulator.NextFixtureDate() is { } next)
            AdvanceTo(next);
        else
            _statusLabel.Text = "No unplayed fixtures remain in the calendar. Use +1 day or +7 days to continue.";
    }

    private void AdvanceTo(DateOnly target)
    {
        var previousDate = _world.CurrentDate;
        var settledBefore = _world.MatchdayPlans.Count(plan => plan.Outcome is not null);
        var displaysBefore = _world.Choreographies.Count(item => item.Outcome is not null);
        var observer = GetSelectedOrganization().Id;
        int RelationRecords() => _world.History.Count(item => item.Type is "OrganizationRelationshipChanged" or "ObligationSettled" or "ObligationMissed"
            && _simulator.IsHistoryVisibleTo(item, observer));
        var relationChangesBefore = RelationRecords();
        var result = _simulator.AdvanceTo(target);
        var settled = _world.MatchdayPlans.Count(plan => plan.Outcome is not null) - settledBefore;
        var displays = _world.Choreographies.Count(item => item.Outcome is not null) - displaysBefore;
        var relationChanges = RelationRecords() - relationChangesBefore;
        RefreshAll();
        PlayLatestNewChant(previousDate);
        if (_world.Career is { IsPersonalMode: true } career)
        {
            _statusLabel.Text = $"Advanced {result.DaysAdvanced} day(s). Fixtures played: {result.FixturesResolved}. "
                + $"Personal funds: {_world.PersonalBalance(career.CharacterId):0.00} units.";
            return;
        }
        _statusLabel.Text = $"Advanced {result.DaysAdvanced} day(s). Fixtures played: {result.FixturesResolved}. "
            + $"Membership income received: {result.TotalMembershipIncome:0.00} units. "
            + $"Decisions waiting: {_simulator.PendingPlayerEvents().Count}."
            + (settled > 0 ? $" Matchday outcomes recorded: {settled} (see Matchday planning)." : string.Empty)
            + (displays > 0 ? $" Choreography outcomes recorded: {displays} (see Choreography record)." : string.Empty)
            + (relationChanges > 0 ? " Relations with another organization changed (see Relationship Iceberg and Historical records)." : string.Empty)
            + (result.SeasonsCompleted > 0 ? " The league season is complete: see League season for the final result." : string.Empty);
    }

    private void DecideGovernance()
    {
        var organization = GetSelectedOrganization();
        var decision = GovernanceChoices[_governanceSelector.Selected];
        try
        {
            _simulator.Execute(new DecideGovernanceCommand(organization.Id, decision));
            RefreshAll();
            _statusLabel.Text = $"{organization.Name} adopted {GovernanceLabel(decision)} governance.";
        }
        catch (InvalidOperationException exception)
        {
            _statusLabel.Text = $"Decision not applied: {exception.Message}";
        }
    }

    private void SpendFunds()
    {
        var organization = GetSelectedOrganization();
        try
        {
            _simulator.Execute(new SpendCommand(organization.Id, (decimal)_spendingAmount.Value, _spendingPurpose.Text));
            RefreshAll();
            _statusLabel.Text = $"Recorded expense for {organization.Name}.";
        }
        catch (ArgumentException exception)
        {
            _statusLabel.Text = $"Expense not recorded: {exception.Message}";
        }
        catch (InvalidOperationException exception)
        {
            _statusLabel.Text = $"Expense not recorded: {exception.Message}";
        }
    }

    private void SaveCampaign()
    {
        try
        {
            _campaignStore.Save(_world, ProjectSettings.GlobalizePath(SavePath));
            _statusLabel.Text = $"Campaign saved to {SavePath}.";
        }
        catch (IOException exception)
        {
            _statusLabel.Text = $"Save failed: {exception.Message}";
        }
        catch (UnauthorizedAccessException exception)
        {
            _statusLabel.Text = $"Save failed: {exception.Message}";
        }
    }

    private void LoadCampaign()
    {
        var path = ProjectSettings.GlobalizePath(SavePath);
        if (!File.Exists(path))
        {
            _statusLabel.Text = "No campaign save exists yet. Use Save to create one.";
            return;
        }

        try
        {
            var restoredWorld = _campaignStore.Load(path);
            if (restoredWorld.Organizations.Count == 0)
                throw new InvalidDataException("The save contains no selectable organization.");
            if (restoredWorld.SelectedOrganizationId is null)
                restoredWorld.SelectOrganization(restoredWorld.Organizations.Values.OrderBy(item => item.Name).First().Id);

            _choosingCareer = false;
            _personalFixture = null;
            _careerGroup = null;
            _world = restoredWorld;
            _simulator = new CampaignSimulator(_world);
            ResetCultureDraft();
            _chantAudio.Stop();
            _rankingTarget = string.Empty;
            RefreshAll();
            _statusLabel.Text = $"Campaign loaded from {SavePath}.";
        }
        catch (IOException exception)
        {
            _statusLabel.Text = $"Load failed: {exception.Message}";
        }
        catch (UnauthorizedAccessException exception)
        {
            _statusLabel.Text = $"Load failed: {exception.Message}";
        }
        catch (JsonException exception)
        {
            _statusLabel.Text = $"Load failed: {exception.Message}";
        }
        catch (InvalidDataException exception)
        {
            _statusLabel.Text = $"Load failed: {exception.Message}";
        }
        catch (KeyNotFoundException exception)
        {
            _statusLabel.Text = $"Load failed: {exception.Message}";
        }
    }

    private Organization GetSelectedOrganization()
    {
        if (_world.SelectedOrganizationId is not { } organizationId)
            throw new InvalidOperationException("Select an organization to continue.");
        return _world.Organizations[organizationId];
    }

    private string FormatProfile(Character character, MembershipStatus? status)
    {
        var membership = status is null ? "Prospective member" : $"Member status: {status}";
        var club = _world.Clubs.TryGetValue(character.ClubAffinity, out var foundClub) ? foundClub.Name : character.ClubAffinity.Value.ToString();
        return $"{character.Name}  |  age {character.Age(_world.CurrentDate)}\nClub affinity: {club}\n{membership}";
    }

    private static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd");

    private static string GovernanceLabel(GovernanceKind governance) => governance switch
    {
        GovernanceKind.SingleLeader => "Single leader",
        GovernanceKind.CollectiveCouncil => "Collective council",
        GovernanceKind.Democratic => "Democratic",
        _ => governance.ToString()
    };

    private static ItemList NewList(float minimumHeight) =>
        new() { CustomMinimumSize = new Vector2(0, minimumHeight), SizeFlagsHorizontal = SizeFlags.ExpandFill };

    private static VBoxContainer AddSection(VBoxContainer parent, string title)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        parent.AddChild(panel);
        var content = new VBoxContainer();
        panel.AddChild(content);
        var heading = new Label { Text = title };
        heading.AddThemeFontSizeOverride("font_size", 18);
        content.AddChild(heading);
        return content;
    }

    private static Button AddButton(Container parent, string text, Action action)
    {
        var button = new Button { Text = text };
        button.Pressed += action;
        parent.AddChild(button);
        return button;
    }
}
