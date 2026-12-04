using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>
/// Recruitment, authority and factions, and the leadership decision. Every line, option, availability reason, and projection
/// comes from the simulation's views of the selected organization (ViewCandidacy, ViewGovernance, ViewLeadership and the two
/// previews); this file holds no rules and never reads beliefs, motives, or unknown ties.
/// </summary>
public partial class MainScene
{
    private ItemList _candidateList = null!;
    private Label _candidateProfile = null!;
    private HFlowContainer _recruitButtons = null!;
    private Label _recruitError = null!;
    private CharacterId? _selectedSupporterId;

    private Label _authorityLabel = null!;
    private Label _factionLabel = null!;
    private VBoxContainer _assemblyQuestion = null!;
    private FoldableContainer _assemblyStatements = null!;
    private Label _assemblyStanceText = null!;
    private Label _consultReason = null!;
    private HFlowContainer _policyButtons = null!;
    private Label _governanceError = null!;

    private Label _leadershipLabel = null!;
    private Control _leadershipSheet = null!;
    private VBoxContainer _leadershipCandidates = null!;
    private Button _reviewButton = null!;
    private VBoxContainer _leadershipControls = null!;
    private OptionButton _termsLeaderSelector = null!;
    private OptionButton _termsPolicySelector = null!;
    private OptionButton _termsRoleSelector = null!;
    private Label _settlementPreview = null!;
    private Button _decideButton = null!;
    private Button _negotiateButton = null!;
    private HFlowContainer _ballotBoxes = null!;
    private Label _votePreview = null!;
    private Button _voteButton = null!;
    private Label _leadershipError = null!;
    private CharacterId? _termsLeaderId;
    private PolicyPosition? _termsPolicy;
    private CharacterId? _termsRoleId;
    private readonly HashSet<CharacterId> _ballot = new();
    private LeadershipDecisionId? _shownDecisionId;

    // ----------------------------------------------------------------------------------------------------------------------
    // Recruitment
    // ----------------------------------------------------------------------------------------------------------------------

    private void BuildRecruitmentSection(VBoxContainer section)
    {
        section.AddChild(new Label
        {
            Text = Ui("assembly-bid-help"),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        _candidateList = NewList(120);
        _candidateList.ItemSelected += OnSupporterSelected;
        section.AddChild(_candidateList);
        _candidateProfile = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        section.AddChild(_candidateProfile);
        _recruitButtons = new HFlowContainer();
        section.AddChild(_recruitButtons);
        _recruitError = NewErrorLabel(section);
    }

    private void RefreshRecruitment()
    {
        _candidateList.Clear();
        var organization = GetSelectedOrganization();
        var listed = _simulator.PendingCandidates(organization.Id).Select(character => (Character: character, Candidate: true))
            .Concat(_simulator.RecruitmentProspects(organization.Id).Select(character => (Character: character, Candidate: false)))
            .ToList();
        if (listed.Count == 0)
        {
            _selectedSupporterId = null;
            var empty = _candidateList.AddItem(Ui("assembly-no-bids"));
            _candidateList.SetItemSelectable(empty, false);
            _candidateProfile.Text = string.Empty;
            ClearChildren(_recruitButtons);
            return;
        }

        var selectedIndex = 0;
        for (var index = 0; index < listed.Count; index++)
        {
            var (character, candidate) = listed[index];
            _candidateList.AddItem(candidate ? $"[{Ui("member-candidate")}] {character.Name}" : character.Name);
            _candidateList.SetItemMetadata(index, character.Id.Value.ToString());
            if (character.Id == _selectedSupporterId)
                selectedIndex = index;
        }

        _candidateList.Select(selectedIndex);
        ShowSupporter(listed[selectedIndex].Character.Id);
    }

    private void OnSupporterSelected(long index)
    {
        ShowError(_recruitError, string.Empty);
        ShowSupporter(new CharacterId(Guid.Parse(_candidateList.GetItemMetadata((int)index).AsString())));
    }

    private void ShowSupporter(CharacterId characterId)
    {
        _selectedSupporterId = characterId;
        ClearChildren(_recruitButtons);
        var organization = GetSelectedOrganization();
        var view = _simulator.ViewCandidacy(organization.Id, characterId);
        var character = _world.Characters[characterId];
        var lines = new List<string>
        {
            $"{view.Name}  ·  {BiographyText("age", "возраст")} {character.Age(_world.CurrentDate)}  ·  {view.Stage}",
            BiographyText($"Rule: {view.Rule}", $"Правило приёма: {view.Rule}"),
            BiographyText("What the group knows", "Что известно группе")
        };
        lines.AddRange(view.Grounds.Select(line => $"- {line}"));
        if (view.Routes.Count > 0)
        {
            lines.Add(BiographyText("Application status", "Состояние заявки"));
            lines.AddRange(view.Routes.Select(route => $"- {(route.Satisfied ? BiographyText("[met]", "[выполнено]") : BiographyText("[not met]", "[не выполнено]"))} {route.Label}: {route.Status}"));
        }
        _candidateProfile.Text = string.Join("\n", lines);

        if (view.NominateUnavailableReason is null)
            AddButton(_recruitButtons, "Nominate as candidate", () => RunRecruitment(
                () => _simulator.Execute(new NominateCandidateCommand(organization.Id, characterId)),
                $"{view.Name} is now a candidate. The bid must qualify before it can be admitted."));
        foreach (var option in view.Recommenders)
        {
            var memberId = option.MemberId;
            SetAvailability(AddButton(_recruitButtons, $"Ask {option.Name} to vouch ({option.KnownTie})", () => AskToVouch(characterId, memberId)),
                option.UnavailableReason);
        }
        if (view.Routes.Count > 0)
            SetAvailability(AddButton(_recruitButtons, $"Set the rule aside (-{GovernancePolicy.WaiverConfidenceCost} confidence)", () => RunRecruitment(
                    () => _simulator.Execute(new WaiveAdmissionRuleCommand(organization.Id, characterId)),
                    $"The leader set the admission rule aside for {view.Name}. Leadership confidence fell.")),
                view.WaiverUnavailableReason);
        if (view.DeclineUnavailableReason is null)
        {
            SetAvailability(AddButton(_recruitButtons, "Admit", () => RunRecruitment(
                    () => _simulator.Execute(new AdmitCandidateCommand(organization.Id, characterId)),
                    $"{view.Name} was admitted to {organization.Name}.")),
                view.AdmitUnavailableReason);
            AddButton(_recruitButtons, "Decline the bid", () => RunRecruitment(
                () => _simulator.Execute(new DeclineCandidateCommand(organization.Id, characterId)),
                $"{organization.Name} declined {view.Name}'s bid. It is kept on record."));
        }
    }

    private void AskToVouch(CharacterId characterId, CharacterId memberId)
    {
        var organization = GetSelectedOrganization();
        var vouched = false;
        RunRecruitment(() => vouched = _simulator.SeekRecommendation(organization.Id, characterId, memberId), null);
        if (_recruitError.Visible) return;
        _statusLabel.Text = vouched
            ? $"{CharacterName(memberId)} vouched for {CharacterName(characterId)}. The bid now qualifies; if admitted, the recruit will owe them."
            : $"{CharacterName(memberId)} was not prepared to vouch for {CharacterName(characterId)}. The refusal is on record.";
    }

    /// <summary>Recruitment commands validate before mutating, so a rejection changes nothing and only shows the reason.</summary>
    private void RunRecruitment(Action action, string message)
    {
        try
        {
            action();
            RefreshAll();
            if (message is not null) _statusLabel.Text = message;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            RefreshRecruitment();
            ShowError(_recruitError, $"Not done: {exception.Message}");
            _statusLabel.Text = "Recruitment action rejected. Nothing was recorded.";
        }
    }

    // ----------------------------------------------------------------------------------------------------------------------
    // Authority and factions
    // ----------------------------------------------------------------------------------------------------------------------

    private void BuildGovernanceSection(VBoxContainer section)
    {
        // The open question is kept as a protocol: a ruled paper sheet with a margin line.
        TerracePresentation.UseStyle((Control)section.GetParent(), "panel", ProtocolStyle());
        _assemblyQuestion = new VBoxContainer();
        _assemblyQuestion.AddThemeConstantOverride("separation", 8);
        section.AddChild(_assemblyQuestion);
        _assemblyStatements = new FoldableContainer { Title = Ui("assembly-statements"), Folded = true };
        section.AddChild(_assemblyStatements);
        _assemblyStanceText = OverviewLabel(_assemblyStatements, string.Empty, 20, Ink);
        _factionLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        section.AddChild(_factionLabel);
        _policyButtons = new HFlowContainer();
        section.AddChild(_policyButtons);
        _consultReason = OverviewLabel(section, string.Empty, 19, MutedInk);
        var authority = new FoldableContainer { Title = Ui("assembly-who-has-a-say"), Folded = true };
        section.AddChild(authority);
        _authorityLabel = OverviewLabel(authority, string.Empty, 20, Ink);
        _governanceError = NewErrorLabel(section);
    }

    private static StyleBoxFlat ProtocolStyle()
    {
        var paper = PaperStyle(Sheet, RuleInk, 18, 14);
        paper.SetBorderWidthAll(0);
        paper.BorderWidthLeft = 4;
        paper.BorderColor = Burgundy;
        return paper;
    }

    private void BuildDeclaredPositions(VBoxContainer sheet, GovernanceView view, PolicyDispute policy, PolicyDisputeView dispute)
    {
        EditorialLabel(sheet, PolicyTitle(policy?.PolicyId, dispute.Title), 29, Ink);
        OverviewLabel(sheet, Ui("assembly-raised", OverviewDate(dispute.RaisedOn)), 17, MutedInk);
        foreach (var bloc in view.Factions)
        {
            Rule(sheet, RuleInk, 1);
            BoldLabel(sheet, PolicyPositionTitle(policy?.PolicyId, bloc.Position, bloc.Label), 21, Ink);
            var people = new HFlowContainer();
            sheet.AddChild(people);
            foreach (var member in bloc.Members)
                PersonButton(people, member, CharacterName(member), dark: false);
            OverviewLabel(sheet, BiographyText($"Authority weight {bloc.AuthorityWeight}", $"Вес голосов: {bloc.AuthorityWeight}"), 17, MutedInk);
        }
    }

    private void RefreshGovernance()
    {
        var organization = GetSelectedOrganization();
        var view = _simulator.ViewGovernance(organization.Id);
        _authorityLabel.Text = view.Authority.Count == 0
            ? BiographyText("No voting members.", "У группы нет голосующих участников.")
            : string.Join("\n", view.Authority.Select(item =>
                $"{item.Name} ({MembershipStatusLabel(item.Status)}{(item.HoldsOffice ? BiographyText(", holds office", ", занимает должность") : string.Empty)}) · "
                + BiographyText($"authority {item.Total}", $"авторитет {item.Total}")
                + (item.Components.Count > 0
                    ? $"  [{string.Join("; ", item.Components.Select(component => $"{component.Label} {component.Points:+0;-0} - {component.Basis}"))}]"
                    : string.Empty)));

        ClearChildren(_assemblyQuestion);
        _assemblyStatements.Visible = view.Dispute is not null;
        if (view.Dispute is null) _assemblyStatements.Folded = true;
        var lines = new List<string>();
        if (view.Dispute is { } dispute)
        {
            var policy = _simulator.OpenDispute(organization.Id);
            BuildDeclaredPositions(_assemblyQuestion, view, policy, dispute);
            _assemblyStanceText.Text = string.Join("\n", dispute.Stances);
        }
        if (view.Dispute is not null && view.Factions.Count == 0) lines.Add(view.FactionSummary);
        if (view.WorkingGroups.Count > 0)
        {
            _authorityLabel.Text += "\n\n" + BiographyText("Working groups", "Рабочие группы") + "\n" + string.Join("\n",
                view.WorkingGroups.Select(group => $"{group.Label}: {string.Join(", ", group.Members.Select(CharacterName))}. {group.PoliticalNote}"));
        }
        var settled = _world.PolicyDisputes.Where(item => item.OrganizationId == organization.Id
                && item.Status == PolicyDisputeStatus.Settled && item.SettledPosition is not null && item.SettledOn is not null)
            .OrderByDescending(item => item.SettledOn).ToList();
        foreach (var policy in settled.Take(4))
        {
            OverviewLabel(_assemblyQuestion, PolicySettlementText(policy), 20, Ink);
            if (policy.SettledHistoryId is { } history && _simulator.HistoryTextFor(history, organization.Id) is not null)
            {
                var links = new HFlowContainer();
                _assemblyQuestion.AddChild(links);
                RoomLink(links, Ui("assembly-open-minutes"), () => OpenArchiveRecord(history))
                    .Name = $"assembly-minutes-{policy.PolicyId}";
                RoomLink(links, Ui("relationship-internal-policy"), () => OpenPolicyRelationships(policy.PolicyId))
                    .Name = $"assembly-relations-{policy.PolicyId}";
                if (policy.PolicyId == GovernancePolicy.ClubFundedMaterials
                    && _simulator.UpcomingMatchdays(organization.Id).FirstOrDefault(item =>
                        item.HomeClubId == organization.ClubId && item.Kind != FootballFixtureKind.NationalFriendly) is { } home)
                    RoomLink(links, Ui("matchday-plan-link"), () => OpenMatchday(home.Id)).Name = "assembly-next-home-plan";
            }
        }
        if (settled.Count > 4)
            RoomLink(_assemblyQuestion, BiographyText("Earlier decisions in the archive", "Предыдущие решения в архиве"),
                () =>
                {
                    if (settled[4].SettledHistoryId is { } id) OpenArchiveRecord(id);
                }).Name = "assembly-earlier-decisions";
        if (view.Dispute is null && settled.Count == 0) lines.Add(Ui("assembly-no-dispute"));
        _factionLabel.Text = string.Join("\n", lines);
        _factionLabel.Visible = lines.Count > 0;

        ClearChildren(_policyButtons);
        foreach (var policy in view.Policies)
        {
            var policyId = policy.PolicyId;
            var title = PolicyTitle(policyId, policy.Title);
            var button = AddButton(_policyButtons, Ui("assembly-raise", title), () => RunGovernance(() =>
            {
                _simulator.Execute(new RaisePolicyQuestionCommand(organization.Id, policyId));
                return BiographyText("The assembly has the question. Members' declared positions are on record.",
                    "Вопрос вынесен на собрание. Заявленные позиции участников записаны.");
            }));
            SetAvailability(button, policy.UnavailableReason);
            if (policy.UnavailableReason is null) button.TooltipText = policy.Summary;
        }
        SetAvailability(AddButton(_policyButtons, Ui("assembly-consult"), () => RunGovernance(() =>
        {
            var spoke = _simulator.ConsultMembers(organization.Id);
            return spoke.Count == 0
                ? BiographyText("Members were consulted. Nobody added anything.", "Участников выслушали. Новых заявлений нет.")
                : BiographyText($"New positions recorded: {string.Join(", ", spoke.Select(CharacterName))}.",
                    $"Записаны новые позиции участников: {string.Join(", ", spoke.Select(CharacterName))}.");
        })), view.ConsultUnavailableReason);
        _consultReason.Text = view.Dispute is null ? string.Empty : view.ConsultUnavailableReason ?? string.Empty;
        _consultReason.Visible = _consultReason.Text.Length > 0;
    }

    private string PolicyTitle(string policy, string fallback) => policy switch
    {
        GovernancePolicy.ClubFundedMaterials => Ui("assembly-club-materials"),
        GovernancePolicy.OpenTerraceAdmission => Ui("assembly-open-admission"),
        _ => fallback
    };

    private string PolicyPositionTitle(string policy, PolicyPosition position, string fallback) => (policy, position) switch
    {
        (GovernancePolicy.ClubFundedMaterials, PolicyPosition.For) => Ui("assembly-accept-funding"),
        (GovernancePolicy.ClubFundedMaterials, PolicyPosition.Against) => Ui("assembly-self-funded"),
        (GovernancePolicy.OpenTerraceAdmission, PolicyPosition.For) => Ui("assembly-open-doors"),
        (GovernancePolicy.OpenTerraceAdmission, PolicyPosition.Against) => Ui("assembly-member-word"),
        _ => fallback
    };

    private string PolicySettlementText(PolicyDispute policy)
    {
        var position = policy.SettledPosition!.Value;
        var lines = new List<string>
        {
            Ui("assembly-settled", OverviewDate(policy.SettledOn!.Value), PolicyTitle(policy.PolicyId, policy.Title),
                PolicyPositionTitle(policy.PolicyId, position, policy.Label(position)))
        };
        var record = _world.History.FirstOrDefault(item => item.Id == policy.SettledHistoryId);
        var outcome = _world.LeadershipDecisions.FirstOrDefault(item => item.OrganizationId == policy.OrganizationId
            && record?.RelatedEntityIds.Contains(item.Id.Value) == true)?.Outcome;
        if (outcome is not null)
        {
            if (outcome.Terms?.RoleOfferedTo is { } organizer) lines.Add(Ui("assembly-settled-promoted", CharacterName(organizer)));
        }
        var opposed = policy.DeclaredStances.Where(item => item.Position != position)
            .Select(item => CharacterName(item.CharacterId)).Distinct().ToList();
        if (opposed.Count > 0) lines.Add(Ui("assembly-settled-opposition", string.Join(", ", opposed)));
        if (policy.PolicyId == GovernancePolicy.ClubFundedMaterials) lines.Add(Ui("assembly-funding-cash"));
        return string.Join("\n", lines);
    }

    private void RunGovernance(Func<string> action)
    {
        try
        {
            var message = action();
            RefreshAll();
            _statusLabel.Text = message;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            RefreshGovernance();
            ShowError(_governanceError, $"Not done: {exception.Message}");
            _statusLabel.Text = "Action rejected. Nothing was recorded.";
        }
    }

    // ----------------------------------------------------------------------------------------------------------------------
    // Leadership decision
    // ----------------------------------------------------------------------------------------------------------------------

    private void BuildLeadershipSection(VBoxContainer section)
    {
        _leadershipSheet = (Control)section.GetParent();
        TerracePresentation.UseStyle(_leadershipSheet, "panel", ProtocolStyle());
        _leadershipLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        section.AddChild(_leadershipLabel);
        _leadershipCandidates = new VBoxContainer();
        section.AddChild(_leadershipCandidates);
        _reviewButton = AddButton(section, Ui("assembly-open-review"), () => RunLeadership(() =>
        {
            _simulator.Execute(new CallLeadershipReviewCommand(GetSelectedOrganization().Id));
            return "A leadership decision is open. Choose how to settle it: by office, by negotiation, or by a vote.";
        }));
        _reviewButton.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;

        _leadershipControls = new VBoxContainer();
        section.AddChild(_leadershipControls);
        _leadershipControls.AddChild(new HSeparator());
        _leadershipControls.AddChild(new Label { Text = "Settle it by office, or negotiate: name the leader and the concessions" });
        var terms = new HFlowContainer();
        _leadershipControls.AddChild(terms);
        terms.AddChild(new Label { Text = "Leader" });
        _termsLeaderSelector = new OptionButton();
        _termsLeaderSelector.ItemSelected += index =>
        {
            _termsLeaderId = new CharacterId(Guid.Parse(_termsLeaderSelector.GetItemMetadata((int)index).AsString()));
            RefreshLeadershipPreviews();
        };
        terms.AddChild(_termsLeaderSelector);
        terms.AddChild(new Label { Text = "Policy commitment" });
        _termsPolicySelector = new OptionButton { Name = "assembly-policy-commitment" };
        _termsPolicySelector.ItemSelected += index =>
        {
            var value = _termsPolicySelector.GetItemMetadata((int)index).AsString();
            _termsPolicy = value.Length == 0 ? null : Enum.Parse<PolicyPosition>(value);
            RefreshLeadershipPreviews();
        };
        terms.AddChild(_termsPolicySelector);
        terms.AddChild(new Label { Text = "Organizer's role for" });
        _termsRoleSelector = new OptionButton();
        _termsRoleSelector.ItemSelected += index =>
        {
            var value = _termsRoleSelector.GetItemMetadata((int)index).AsString();
            _termsRoleId = value.Length == 0 ? null : new CharacterId(Guid.Parse(value));
            RefreshLeadershipPreviews();
        };
        terms.AddChild(_termsRoleSelector);
        _settlementPreview = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _leadershipControls.AddChild(_settlementPreview);
        var settle = new HFlowContainer();
        _leadershipControls.AddChild(settle);
        _decideButton = AddButton(settle, "Settle it by office", DecideLeadership);
        _negotiateButton = AddButton(settle, Ui("assembly-negotiate"), NegotiateLeadership);

        _leadershipControls.AddChild(new HSeparator());
        _leadershipControls.AddChild(new Label { Text = "Or put candidates to a vote (tick at least two)" });
        _ballotBoxes = new HFlowContainer();
        _leadershipControls.AddChild(_ballotBoxes);
        _votePreview = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _leadershipControls.AddChild(_votePreview);
        _voteButton = AddButton(_leadershipControls, "Hold the vote", HoldLeadershipVote);
        _voteButton.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _leadershipError = NewErrorLabel(section);
    }

    private void RefreshLeadership()
    {
        var organization = GetSelectedOrganization();
        var view = _simulator.ViewLeadership(organization.Id);
        var lines = new List<string> { organization.LeaderId is { } leaderId
            ? Ui("assembly-office", CharacterName(leaderId), organization.LeadershipConfidence) : Ui("assembly-vacant") };
        if (view.Open?.Summary.Contains(view.Deciders, StringComparison.Ordinal) != true)
            lines.Add(Ui("assembly-who-decides", _russian ? Ui(organization.Governance switch
            {
                GovernanceKind.SingleLeader => organization.LeaderId is null ? "assembly-decider-vacant" : "assembly-decider-leader",
                GovernanceKind.CollectiveCouncil => "assembly-decider-council",
                _ => "assembly-decider-democratic"
            }) : view.Deciders));
        SetAvailability(_reviewButton, view.CallUnavailableReason);
        _reviewButton.Visible = view.Open is null;
        _leadershipControls.Visible = view.Open is not null;
        var minutes = _leadershipSheet.GetParent();
        var place = view.Open is null ? 2 : 1;
        if (_leadershipSheet.GetIndex() != place) minutes.MoveChild(_leadershipSheet, place);
        ClearChildren(_leadershipCandidates);

        if (view.Open is { } open)
        {
            OverviewLabel(_leadershipCandidates, open.Summary, 21, Ink);
            var candidatesRow = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _leadershipCandidates.AddChild(candidatesRow);
            foreach (var candidate in open.Candidates)
            {
                var candidateSheet = new VBoxContainer { CustomMinimumSize = new Vector2(280, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill };
                candidatesRow.AddChild(candidateSheet);
                EditorialLabel(candidateSheet, candidate.Name, 23, candidate.IsIncumbent ? Burgundy : Ink);
                OverviewLabel(candidateSheet, $"Authority {candidate.Authority}{(candidate.IsIncumbent ? " · in office" : string.Empty)}", 19, MutedInk);
                OverviewLabel(candidateSheet, $"{candidate.Platform} {string.Join(" ", candidate.Grounds)}", 20, Ink);
            }
            foreach (var approach in open.Approaches)
                OverviewLabel(_leadershipCandidates, $"{approach.Label} · {approach.UnavailableReason ?? approach.Tradeoff}", 20, Ink);
            foreach (var refused in open.FailedAttempts)
                OverviewLabel(_leadershipCandidates, refused, 20, Burgundy);

            // A different decision starts from its own defaults; the same one keeps what was being composed.
            if (_shownDecisionId != open.Id)
            {
                _shownDecisionId = open.Id;
                _termsLeaderId = null;
                _termsPolicy = null;
                _termsRoleId = null;
                _ballot.Clear();
            }
            var candidates = open.Candidates.Select(candidate => candidate.Id).ToList();
            if (_termsLeaderId is not { } leader || !candidates.Contains(leader))
                _termsLeaderId = candidates.Count > 0 ? candidates[0] : null;
            if (!open.PolicyCommitmentAvailable) _termsPolicy = null;
            if (_termsRoleId is { } role && !open.RoleOfferCandidates.Contains(role)) _termsRoleId = null;
            _ballot.IntersectWith(candidates);

            Fill(_termsLeaderSelector, open.Candidates.Select(candidate => (candidate.Name, candidate.Id.Value.ToString())), _termsLeaderId?.Value.ToString());
            var dispute = _simulator.OpenDispute(organization.Id);
            var positions = new List<(string, string)> { ("None", string.Empty) };
            if (open.PolicyCommitmentAvailable && dispute is not null)
            {
                positions.Add((PolicyPositionTitle(dispute.PolicyId, PolicyPosition.For, dispute.ForLabel), PolicyPosition.For.ToString()));
                positions.Add((PolicyPositionTitle(dispute.PolicyId, PolicyPosition.Against, dispute.AgainstLabel), PolicyPosition.Against.ToString()));
            }
            Fill(_termsPolicySelector, positions, _termsPolicy?.ToString() ?? string.Empty);
            Fill(_termsRoleSelector, new[] { ("Nobody", string.Empty) }.Concat(open.RoleOfferCandidates.Select(id => (CharacterName(id), id.Value.ToString()))),
                _termsRoleId?.Value.ToString() ?? string.Empty);

            ClearChildren(_ballotBoxes);
            foreach (var candidate in open.Candidates)
            {
                var id = candidate.Id;
                var box = new CheckBox { Text = candidate.Name, ButtonPressed = _ballot.Contains(id) };
                box.Toggled += pressed =>
                {
                    if (pressed) _ballot.Add(id); else _ballot.Remove(id);
                    RefreshLeadershipPreviews();
                };
                _ballotBoxes.AddChild(box);
            }
            RefreshLeadershipPreviews();
        }
        else
        {
            _shownDecisionId = null;
            lines.Add(Ui("assembly-no-leadership-decision"));
        }

        if (view.Record.Count > 0)
        {
            lines.Add("Record of leadership decisions:");
            lines.AddRange(view.Record.Select(line => $"- {line}"));
        }
        _leadershipLabel.Text = string.Join("\n", lines);
    }

    private LeadershipSettlementTerms CurrentTerms() => new(_termsLeaderId ?? default, _termsPolicy, _termsRoleId);

    private IReadOnlyList<CharacterId> CurrentBallot() => _ballot.OrderBy(id => id.Value).ToList();

    /// <summary>Projections come from the simulation and use only declared positions and known ties.</summary>
    private void RefreshLeadershipPreviews()
    {
        var organization = GetSelectedOrganization();
        if (_simulator.OpenLeadershipDecision(organization.Id) is null || _termsLeaderId is null) return;
        var terms = CurrentTerms();
        var byOffice = _simulator.PreviewLeadershipSettlement(organization.Id, LeadershipApproach.DecideByOffice, terms);
        var negotiated = _simulator.PreviewLeadershipSettlement(organization.Id, LeadershipApproach.Negotiate, terms);
        SetAvailability(_decideButton, byOffice.UnavailableReason);
        SetAvailability(_negotiateButton, negotiated.UnavailableReason);
        var lines = new List<string>();
        if (byOffice.UnavailableReason is null)
        {
            lines.Add($"By office (concessions do not apply): {byOffice.Summary}");
            lines.AddRange(byOffice.Lines.Select(line => $"  {line}"));
        }
        lines.Add(negotiated.UnavailableReason is { } reason ? $"Negotiation: {reason}" : $"Negotiation: {negotiated.Summary}");
        lines.AddRange(negotiated.Lines.Select(line => $"  {line}"));
        _settlementPreview.Text = string.Join("\n", lines);

        var vote = _simulator.PreviewLeadershipVote(organization.Id, CurrentBallot());
        SetAvailability(_voteButton, vote.UnavailableReason);
        _votePreview.Text = vote.UnavailableReason is { } blocked
            ? blocked
            : vote.Summary + "\n" + string.Join("\n", vote.Lines.Select(line => $"  {line}"));
    }

    private void DecideLeadership() => RunLeadership(() =>
    {
        var organization = GetSelectedOrganization();
        _simulator.Execute(new DecideLeadershipByOfficeCommand(organization.Id, CurrentTerms().CandidateId));
        return $"Settled by office. {LastLeadershipRecord(organization.Id)}";
    });

    private void NegotiateLeadership() => RunLeadership(() =>
    {
        var organization = GetSelectedOrganization();
        return _simulator.NegotiateLeadership(organization.Id, CurrentTerms())
            ? Ui("assembly-agreement-accepted")
            : Ui("assembly-agreement-refused");
    });

    private void HoldLeadershipVote() => RunLeadership(() =>
    {
        var organization = GetSelectedOrganization();
        _simulator.Execute(new HoldLeadershipVoteCommand(organization.Id, CurrentBallot()));
        return $"The vote was held. {LastLeadershipRecord(organization.Id)}";
    });

    private string LastLeadershipRecord(OrganizationId organizationId) =>
        _simulator.ViewLeadership(organizationId).Record.FirstOrDefault() ?? string.Empty;

    private void RunLeadership(Func<string> action)
    {
        try
        {
            var message = action();
            RefreshAll();
            _statusLabel.Text = message;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            RefreshLeadership();
            ShowError(_leadershipError, $"Not done: {exception.Message}");
            _statusLabel.Text = "Action rejected. Nothing was recorded and the leadership is unchanged.";
        }
    }

    private static void Fill(OptionButton selector, IEnumerable<(string Label, string Value)> options, string selected)
    {
        selector.Clear();
        var index = 0;
        foreach (var (label, value) in options)
        {
            selector.AddItem(label);
            selector.SetItemMetadata(index, value);
            if (value == selected) selector.Select(index);
            index++;
        }
    }

    private static Label NewErrorLabel(Container parent)
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
        label.AddThemeColorOverride("font_color", new Color(0.9f, 0.35f, 0.3f));
        parent.AddChild(label);
        return label;
    }

    private static void ShowError(Label label, string message)
    {
        label.Text = message;
        label.Visible = message.Length > 0;
    }
}
