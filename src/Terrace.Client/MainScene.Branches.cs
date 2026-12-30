using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>
/// Regional branches (founding, autonomy, allocations, a branch's requests and its decision to break away) and budget oversight
/// (restricted funds, expenses, fundraising, internal review). Every line, option, availability reason, and projection comes from
/// the simulation's views of the selected organization (ViewBranches, ViewFinances and the previews); this file holds no rules.
/// </summary>
public partial class MainScene
{
    private Label _budgetProjection = null!;
    private VBoxContainer _fundPosition;
    private Label _branchLocation;
    private Label _branchLabel = null!;
    private Label _foundingRoll;
    private Button _branchAdmissions;
    private VBoxContainer _foundingControls = null!;
    private OptionButton _siteSelector = null!;
    private string LocalSupporterLine(string line, CharacterId id)
    {
        if (!_russian) return line;
        const string none = " (in no group)";
        if (line.EndsWith(none, StringComparison.Ordinal)) return CharacterName(id) + " (вне групп)";
        const string prefix = " (our ";
        var start = line.LastIndexOf(prefix, StringComparison.Ordinal);
        return start >= 0 && line.EndsWith(')') && Enum.TryParse<MembershipStatus>(line[(start + prefix.Length)..^1], out var status)
            ? $"{CharacterName(id)} ({MembershipStatusLabel(status)})" : line;
    }

    private OptionButton _localLeaderSelector = null!;
    private OptionButton _foundingAutonomySelector = null!;
    private Label _foundingPreview = null!;
    private Button _foundButton = null!;
    private VBoxContainer _parentControls = null!;
    private OptionButton _branchTargetSelector = null!;
    private Button _autonomyButton = null!;
    private SpinBox _allocationAmount = null!;
    private OptionButton _allocationKindSelector = null!;
    private Button _allocateButton = null!;
    private VBoxContainer _affiliationControls = null!;
    private HFlowContainer _redesignationButtons = null!;
    private OptionButton _settlementSelector = null!;
    private Label _independencePreview = null!;
    private Button _independenceButton = null!;
    private Label _branchError = null!;
    private string _siteId = string.Empty;
    private CharacterId? _localLeaderId;
    private BranchAutonomy _foundingAutonomy = BranchAutonomy.Supervised;
    private OrganizationId? _branchTargetId;
    private string _allocationKind = string.Empty;
    private AllocationSettlement _settlement = AllocationSettlement.ReturnUnspent;

    private Label _budgetLabel = null!;
    private HFlowContainer _expenseButtons = null!;
    private HFlowContainer _fundraiserButtons = null!;
    private Button _reviewBooksButton = null!;
    private VBoxContainer _reviewDelegate = null!;
    private Label _budgetError = null!;

    // ----------------------------------------------------------------------------------------------------------------------
    // Regional branches
    // ----------------------------------------------------------------------------------------------------------------------

    private void BuildBranchSection(VBoxContainer section)
    {
        section.Name = "branch-office";
        _branchLocation = InnerMast(section, "branch-location", "world_station_hall",
            BiographyText("Local branches", "Отделения"), "", 144);
        OverviewLabel(section, BiographyText("A branch supports the same club with its own local members, leader and accounts.",
            "Отделение поддерживает тот же клуб, ведёт свою кассу и выбирает местного руководителя."), 18, MutedInk);
        _branchLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        section.AddChild(_branchLabel);
        _branchOrigins = new VBoxContainer();
        section.AddChild(_branchOrigins);

        _foundingControls = new VBoxContainer();
        section.AddChild(_foundingControls);
        var form = DocumentSurface(_foundingControls, "document", Sheet);
        EditorialLabel(form, BiographyText("Found a branch", "Открытие отделения"), 24, Burgundy);
        _foundingRoll = BoldLabel(form, "", 18, Ink);
        _foundingRoll.Name = "branch-founder-requirements";
        Rule(form, Burgundy, 2);
        var founding = new HFlowContainer();
        founding.AddThemeConstantOverride("h_separation", 20);
        form.AddChild(founding);
        VBoxContainer Field(string title)
        {
            var field = new VBoxContainer();
            founding.AddChild(field);
            BoldLabel(field, title, 17, MutedInk).AutowrapMode = TextServer.AutowrapMode.Off;
            return field;
        }
        var site = Field(BiographyText("Site", "Место"));
        _siteSelector = new OptionButton { Name = "branch-place", FitToLongestItem = false, CustomMinimumSize = new Vector2(260,0) };
        _siteSelector.ItemSelected += index =>
        {
            _siteId = _siteSelector.GetItemMetadata((int)index).AsString();
            _localLeaderId = null;
            RefreshBranches();
        };
        site.AddChild(_siteSelector);
        _localLeaderSelector = new OptionButton { Name = "branch-leader" };
        _localLeaderSelector.ItemSelected += index =>
        {
            var value = _localLeaderSelector.GetItemMetadata((int)index).AsString();
            _localLeaderId = value.Length == 0 ? null : new CharacterId(Guid.Parse(value));
            RefreshFoundingPreview();
        };
        Field(BiographyText("Local leader", "Руководитель")).AddChild(_localLeaderSelector);
        _foundingAutonomySelector = NewAutonomySelector(autonomy =>
        {
            _foundingAutonomy = autonomy;
            RefreshFoundingPreview();
        });
        Field(BiographyText("Autonomy", "Самостоятельность")).AddChild(_foundingAutonomySelector);
        _foundingPreview = OverviewLabel(form, "", 19, Ink);
        var commands = new HFlowContainer();
        form.AddChild(commands);
        _foundButton = AddButton(commands, BiographyText("Propose the branch", "Предложить открытие"), FoundBranch);
        _branchAdmissions = RoomLink(commands, BiographyText("Review prospective members", "Посмотреть кандидатов"),
            () => ReadPaper(_councilDesk, "admissions"));
        _branchAdmissions.Name = "branch-open-admissions";
        _foundButton.Name = "branch-propose";
        _foundButton.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;

        _parentControls = new VBoxContainer();
        section.AddChild(_parentControls);
        _parentControls.AddChild(new HSeparator());
        _parentControls.AddChild(new Label { Text = BiographyText("Our branches: autonomy and money", "Управление и финансы отделений") });
        var target = new HFlowContainer();
        _parentControls.AddChild(target);
        target.AddChild(new Label { Text = BiographyText("Branch", "Отделение") });
        _branchTargetSelector = new OptionButton();
        _branchTargetSelector.ItemSelected += index =>
        {
            _branchTargetId = new OrganizationId(Guid.Parse(_branchTargetSelector.GetItemMetadata((int)index).AsString()));
            RefreshBranches();
        };
        target.AddChild(_branchTargetSelector);
        _autonomyButton = AddButton(target, BiographyText("Change autonomy", "Изменить полномочия"), ChangeAutonomy);
        var allocation = new HFlowContainer();
        _parentControls.AddChild(allocation);
        allocation.AddChild(new Label { Text = BiographyText("Give", "Передать") });
        _allocationAmount = new SpinBox { MinValue = 10, MaxValue = (double)BranchPolicy.MaximumAllocation, Step = 10, Value = 200, CustomMinimumSize = new Vector2(110, 0) };
        _allocationAmount.ValueChanged += _ => RefreshAllocationAvailability();
        allocation.AddChild(_allocationAmount);
        allocation.AddChild(new Label { Text = BiographyText("as", "на") });
        _allocationKindSelector = new OptionButton();
        _allocationKindSelector.AddItem(BiographyText("Ordinary cash (no strings, not reclaimable)","Безвозмездно · без ограничений"));
        _allocationKindSelector.SetItemMetadata(0, string.Empty);
        foreach (var purpose in BranchPolicy.Purposes)
        {
            _allocationKindSelector.AddItem(BiographyText($"Restricted budget for {purpose.Label}",LedgerPurpose(purpose.Id)));
            _allocationKindSelector.SetItemMetadata(_allocationKindSelector.ItemCount - 1, purpose.Id);
        }
        _allocationKindSelector.ItemSelected += index =>
        {
            _allocationKind = _allocationKindSelector.GetItemMetadata((int)index).AsString();
            RefreshAllocationAvailability();
        };
        allocation.AddChild(_allocationKindSelector);
        _allocateButton = AddButton(allocation, BiographyText("Allocate", "Выделить средства"), AllocateBudget);

        _affiliationControls = new VBoxContainer();
        section.AddChild(_affiliationControls);
        _affiliationControls.AddChild(new HSeparator());
        _affiliationControls.AddChild(new Label { Text = BiographyText("Ask headquarters to re-designate allocated money", "Запросить смену назначения средств") });
        _redesignationButtons = new HFlowContainer();
        _affiliationControls.AddChild(_redesignationButtons);
        _affiliationControls.AddChild(new Label { Text = BiographyText("Break away from headquarters", "Выйти из объединения") });
        var independence = new HFlowContainer();
        _affiliationControls.AddChild(independence);
        independence.AddChild(new Label { Text = BiographyText("Unspent allocations", "Остаток выделенных средств") });
        _settlementSelector = new OptionButton{Name="split-terms-selector"};
        foreach (var settlement in Enum.GetValues<AllocationSettlement>())
        {
            _settlementSelector.AddItem(BranchPolicy.SettlementLabel(settlement));
            _settlementSelector.SetItemMetadata(_settlementSelector.ItemCount - 1, settlement.ToString());
        }
        _settlementSelector.ItemSelected += index =>
        {
            _settlement = Enum.Parse<AllocationSettlement>(_settlementSelector.GetItemMetadata((int)index).AsString());
            RefreshBranches();
        };
        independence.AddChild(_settlementSelector);
        _independencePreview = new Label { Name="split-preview", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _affiliationControls.AddChild(_independencePreview);
        _independenceButton = AddButton(_affiliationControls, BiographyText("Propose to break away", "Предложить отделение"), ProposeIndependence);
        _independenceButton.Name="split-vote";
        _independenceButton.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _branchError = NewErrorLabel(section);
    }

    private static OptionButton NewAutonomySelector(Action<BranchAutonomy> selected)
    {
        var selector = new OptionButton();
        foreach (var autonomy in Enum.GetValues<BranchAutonomy>())
        {
            selector.AddItem(BranchPolicy.AutonomyLabel(autonomy));
            selector.SetItemMetadata(selector.ItemCount - 1, autonomy.ToString());
        }
        selector.ItemSelected += index => selected(Enum.Parse<BranchAutonomy>(selector.GetItemMetadata((int)index).AsString()));
        return selector;
    }

    private void RefreshBranches()
    {
        var organization = GetSelectedOrganization();
        var view = _simulator.ViewBranches(organization.Id);
        // Do not propose founding the group's own seat or a duplicate branch.
        view=view with {Sites=view.Sites.Where(s=>s.Locality!=organization.Locality &&
            !_world.RegionalBranches.Any(b=>b.ParentId==organization.Id && b.SiteId==s.SiteId)).ToArray()};
        _branchLocation.Text = OrganizationName(organization.Id);
        var lines = new List<string> { _russian ? view.Seat.Replace("Based in Moscow", "Москва")
            .Replace(", meeting at the supporters' room under the north stand.", " · комната под северной трибуной.") : view.Seat };

        BranchOrigins(organization.Id);
        if (_russian && _simulator.BranchLinkOf(organization.Id) is { } location)
            lines[0]=location.SiteId switch
            {
                BranchPolicy.Kalinovka=>"Калиновка · клуб депо",
                MillhavenLetter.Site=>"Миллхейвен · читальня",
                ArchiveLetter.Site=>"Берлин · читальня на Шпрее",
                _=>location.Locality+" · "+location.Venue
            };

        // Founding: only for an organization that is not itself an affiliated branch.
        var canFoundAnywhere = view.Affiliation is not { Status: BranchStatus.Affiliated };
        _foundingControls.Visible = canFoundAnywhere && view.Sites.Count > 0;
        if (_foundingControls.Visible)
        {
            if (_siteId.Length == 0 || view.Sites.All(site => site.SiteId != _siteId)) _siteId = view.Sites[0].SiteId;
            var site = view.Sites.Single(item => item.SiteId == _siteId);
            var leaders = site.Leaders.Count(option => option.UnavailableReason is null);
            _branchAdmissions.Visible = leaders == 0 && _candidateList.ItemCount > 0;
            _foundingRoll.Text = BiographyText(
                $"Founders required  {BranchPolicy.MinimumFounders}    /    Known locals  {site.KnownLocals.Count}    /    Eligible leaders  {leaders}",
                $"Нужно учредителей  {BranchPolicy.MinimumFounders}    /    Знакомых в городе  {site.KnownLocals.Count}    /    Подходящих руководителей  {leaders}");
            Fill(_siteSelector, view.Sites.Select(item => (_russian && item.SiteId==ArchiveLetter.Site
                ? "Берлин · читальня на Шпрее" : _russian && item.SiteId==MillhavenLetter.Site
                ? "Миллхейвен · читальня" : _russian && item.SiteId == BranchPolicy.Kalinovka
                ? "Калиновка · клуб депо" : $"{item.Locality} ({item.Venue})", item.SiteId)), _siteId);
            lines.Add(_russian && site.SiteId==ArchiveLetter.Site
                ? "Три читателя хранят в Берлине программки из Новополоцка. На выборах выдвинули местного хранителя архива."
                : _russian && site.SiteId==MillhavenLetter.Site
                ? "Читатели двух программ познакомились с Эриком на вечерах историй в Миллхейвене."
                : _russian && site.SiteId == BranchPolicy.Kalinovka
                ? "Калиновка · два часа до стадиона. Отсюда вместе ездят на каждый домашний матч."
                : $"Site {site.Locality}: {site.Summary}");
            lines.Add(site.KnownLocals.Count > 0
                ? BiographyText("Local supporters", "Местные болельщики") + " · " + string.Join(", ", site.KnownLocals.Select((line, i) => i < site.LocalIds.Count ? LocalSupporterLine(line, site.LocalIds[i]) : line))
                : BiographyText("No supporters of our club are known to live there.", "Здесь пока нет знакомых болельщиков клуба."));
            if (site.UnavailableReason is { } siteReason)
                lines.Add(_russian && siteReason.StartsWith("None of our members who live in ", StringComparison.Ordinal)
                    ? $"Руководить может местный житель со статусом постоянного участника группы «{OrganizationName(organization.Id)}» или выше."
                    : BiographyText("Founding unavailable · ", "Открытие недоступно · ") + siteReason);
            if (_localLeaderId is { } chosen && site.Leaders.All(option => option.Id != chosen)) _localLeaderId = null;
            _localLeaderId ??= site.Leaders.FirstOrDefault(option => option.UnavailableReason is null)?.Id ?? site.Leaders.FirstOrDefault()?.Id;
            Fill(_localLeaderSelector, site.Leaders.Count == 0 ? new[] { (BiographyText("Nobody eligible", "Нет кандидатов"), string.Empty) } : site.Leaders.Select(option => (CharacterName(option.Id), option.Id.Value.ToString())),
                _localLeaderId?.Value.ToString() ?? string.Empty);
            Fill(_foundingAutonomySelector, Enum.GetValues<BranchAutonomy>().Select(autonomy => (_russian ? autonomy == BranchAutonomy.Supervised ? "Под контролем" : "Самоуправление"
                : BranchPolicy.AutonomyLabel(autonomy), autonomy.ToString())), _foundingAutonomy.ToString());
            RefreshFoundingPreview();
        }

        // Headquarters' branches.
        if (view.Branches.Count > 0)
        {
            lines.Add(BiographyText("Branches we founded:", "Наши отделения"));
            foreach (var branch in view.Branches)
            {
                if(_russian)
                {
                    lines.AddRange(BranchLedger(_simulator.BranchLinkOf(branch.BranchId)!));
                    continue;
                }
                lines.Add($"- {branch.Name} [{(branch.Status == BranchStatus.Affiliated ? BranchPolicy.AutonomyLabel(branch.Autonomy) : "independent")}]");
                lines.AddRange(branch.Lines.Select(line => $"    {line}"));
            }
        }
        var affiliated = view.Branches.Where(branch => branch.Status == BranchStatus.Affiliated).ToList();
        _parentControls.Visible = affiliated.Count > 0;
        if (affiliated.Count > 0)
        {
            if (_branchTargetId is not { } targetId || affiliated.All(branch => branch.BranchId != targetId)) _branchTargetId = affiliated[0].BranchId;
            Fill(_branchTargetSelector, affiliated.Select(branch => (branch.Name, branch.BranchId.Value.ToString())), _branchTargetId!.Value.Value.ToString());
            var target = affiliated.Single(branch => branch.BranchId == _branchTargetId);
            var next = target.Autonomy == BranchAutonomy.Supervised ? BranchAutonomy.SelfGoverning : BranchAutonomy.Supervised;
            _autonomyButton.Text = _russian ?
                (next==BranchAutonomy.Supervised?"Взять под контроль":"Дать самоуправление") : $"Make it {BranchPolicy.AutonomyLabel(next).ToLowerInvariant()}";
            SetAvailability(_autonomyButton, target.AutonomyUnavailableReason);
            if (target.AutonomyUnavailableReason is null) _autonomyButton.TooltipText = BranchPolicy.AutonomyRule(next);
            RefreshAllocationAvailability();
        }

        // The selected organization's own affiliation, if it was founded as a branch.
        _affiliationControls.Visible = view.Affiliation is { Status: BranchStatus.Affiliated };
        if (view.Affiliation is { } own)
        {
            if(_russian)
            {
                lines.Add((own.Status==BranchStatus.Affiliated?"Головная группа":"Основано группой")+"   /   "+own.ParentName);
                lines.AddRange(BranchLedger(_simulator.BranchLinkOf(organization.Id)!));
            }
            else
            {
                lines.Add(own.Status == BranchStatus.Affiliated ? $"Our affiliation with {own.ParentName}:" : "Our history as a branch:");
                lines.AddRange(own.Lines.Select(line => $"- {line}"));
            }
            ClearChildren(_redesignationButtons);
            foreach (var option in own.Redesignations)
            {
                var fundId = option.FundId;
                var purposeId = option.ToPurposeId;
                var fund=_world.RestrictedFunds.Single(f=>f.Id==fundId);
                var caption=_russian?$"{Money(fund.Balance)}   /   {LedgerPurpose(fund.PurposeId)} → {LedgerPurpose(purposeId)}":option.Label;
                var button = AddButton(_redesignationButtons, caption, () => RequestRedesignation(fundId, purposeId));
                SetAvailability(button, option.Preview.UnavailableReason);
                if (option.Preview.UnavailableReason is null)
                    button.TooltipText = option.Preview.Summary + "\n" + string.Join("\n", option.Preview.Lines);
            }
            if (own.Redesignations.Count == 0)
                _redesignationButtons.AddChild(new Label { Text = BiographyText("We hold no allocated money from headquarters.", "Нет средств, выделенных штабом.") });
            if (own.Independence.FirstOrDefault(option => option.Settlement == _settlement) is { } chosen)
            {
                Fill(_settlementSelector, own.Independence.Select(option => (SettlementLabel(option.Settlement), option.Settlement.ToString())), _settlement.ToString());
                var blocked=chosen.Preview.UnavailableReason;
                if (_russian && blocked!=null)
                    blocked=blocked.StartsWith("The members did not back")?"Сегодня участники уже отклонили эти условия. Измените их или вернитесь завтра.":
                        organization.LeaderId==null?"Сначала выберите руководителя.":"Сначала завершите открытое решение руководства.";
                SetAvailability(_independenceButton,blocked);
                _independencePreview.Text=blocked??BranchTermsText(chosen.Preview.Ballot!,_settlement);
                if (blocked==null) _independenceButton.TooltipText=_russian?_independencePreview.Text:string.Join("\n",chosen.Preview.Lines);
            }
        }
        _branchLabel.Text = string.Join("\n", lines);
    }

    private void RefreshFoundingPreview()
    {
        var organization = GetSelectedOrganization();
        if (_siteId.Length == 0) return;
        var preview = _simulator.PreviewFounding(organization.Id, _siteId, _localLeaderId ?? default, _foundingAutonomy);
        var rule = !_russian ? BranchPolicy.AutonomyRule(_foundingAutonomy) : _foundingAutonomy == BranchAutonomy.Supervised
            ? $"Штабу перечисляют {BranchPolicy.SupervisedRemittancePercent}% взносов. Менять назначение выделенных средств может только штаб."
            : $"Штабу перечисляют {BranchPolicy.SelfGoverningRemittancePercent}% взносов. Отделение может менять назначение средств под свою ответственность.";
        var unavailable = _russian && preview.UnavailableReason == "The proposed local leader does not exist."
            ? "Сначала нужен местный руководитель." : preview.UnavailableReason;
        SetAvailability(_foundButton, unavailable);
        _foundingPreview.Text = unavailable is { } reason
            ? rule + "\n" + BiographyText("Not possible now · ", "Пока недоступно · ") + reason
            : preview.Summary + "\n" + string.Join("\n", preview.Lines.Select(line => $"  {line}"));
    }

    private void RefreshAllocationAvailability()
    {
        if (_branchTargetId is not { } branchId) return;
        var reason = _simulator.AllocationUnavailableReason(GetSelectedOrganization().Id, branchId, (decimal)_allocationAmount.Value,
            _allocationKind.Length == 0 ? null : _allocationKind);
        SetAvailability(_allocateButton, reason);
        if (reason is null)
            _allocateButton.TooltipText = _allocationKind.Length == 0
                ? "Becomes the branch's ordinary cash: it can spend it as it likes, and it is not returned if the branch breaks away."
                : "Held apart in a restricted fund the branch answers to us for; unspent money is settled if the branch breaks away.";
    }

    private void FoundBranch() => RunBranchAction(() =>
    {
        var organization = GetSelectedOrganization();
        var before = _world.RegionalBranches.Count;
        _simulator.Execute(new FoundBranchCommand(organization.Id, _siteId, _localLeaderId ?? default, _foundingAutonomy));
        if (_world.RegionalBranches.Count == before)
            return $"The branch did not go ahead: {_simulator.HistoryTextFor(_world.BranchFoundingAttempts[^1].HistoryId, organization.Id)}";
        var branch = _world.Organizations[_world.RegionalBranches[^1].BranchOrganizationId];
        _branchTargetId = branch.Id;
        return $"{branch.Name} was founded. Select it in the Organization list to act as the branch.";
    });

    private void ChangeAutonomy() => RunBranchAction(() =>
    {
        var organization = GetSelectedOrganization();
        var link = _simulator.BranchLinkOf(_branchTargetId!.Value)!;
        var next = link.Autonomy == BranchAutonomy.Supervised ? BranchAutonomy.SelfGoverning : BranchAutonomy.Supervised;
        _simulator.Execute(new SetBranchAutonomyCommand(organization.Id, link.BranchOrganizationId, next));
        return $"{OrganizationName(link.BranchOrganizationId)} is now {BranchPolicy.AutonomyLabel(next).ToLowerInvariant()}.";
    });

    private void AllocateBudget() => RunBranchAction(() =>
    {
        var organization = GetSelectedOrganization();
        var amount = (decimal)_allocationAmount.Value;
        _simulator.Execute(new AllocateBranchBudgetCommand(organization.Id, _branchTargetId!.Value, amount, _allocationKind.Length == 0 ? null : _allocationKind));
        return _allocationKind.Length == 0
            ? $"Granted {amount:0.00} units of ordinary cash to {OrganizationName(_branchTargetId!.Value)}."
            : $"Allocated {amount:0.00} units to {OrganizationName(_branchTargetId!.Value)}, restricted to {BranchPolicy.PurposeLabel(_allocationKind)}.";
    });

    private void RequestRedesignation(RestrictedFundId fundId, string purposeId) => RunBranchAction(() =>
    {
        var organization = GetSelectedOrganization();
        var granted = _simulator.RequestFundRedesignation(organization.Id, fundId, purposeId);
        if(_russian) return granted?$"Штаб согласился на новое назначение средств — {LedgerPurpose(purposeId)}.":"Штаб отказал. Решение есть в записях обеих групп.";
        return granted
            ? $"Headquarters agreed: the money can now be spent on {BranchPolicy.PurposeLabel(purposeId)}."
            : "Headquarters refused. The refusal is on record for both organizations.";
    });

    private void ProposeIndependence() => RunBranchAction(() =>
    {
        var organization = GetSelectedOrganization();
        var left = _simulator.ProposeBranchIndependence(organization.Id, _settlement);
        var link = _simulator.BranchLinkOf(organization.Id)!;
        if (_russian) return left
            ? $"{link.Split!.FormerName} вышло из объединения {(link.Split.Kind==SplitKind.Negotiated?"по соглашению":"при возражении штаба")}. Новое название — {GetSelectedOrganization().Name}."
            : "Участники отклонили выход. Доверие к руководству снизилось.";
        return left
            ? $"{link.Split!.FormerName} broke away {(link.Split.Kind == SplitKind.Negotiated ? "by agreement" : "over headquarters' objection")} and continues as {GetSelectedOrganization().Name}."
            : "Our members did not back breaking away. The attempt is on record and leadership confidence fell.";
    });

    private void RunBranchAction(Func<string> action)
    {
        try
        {
            var message = action();
            RefreshAll();
            _statusLabel.Text = message;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            RefreshBranches();
            ShowError(_branchError, $"Not done: {exception.Message}");
            _statusLabel.Text = "Branch action rejected. Nothing was recorded.";
        }
    }

    // ----------------------------------------------------------------------------------------------------------------------
    // Budget and oversight
    // ----------------------------------------------------------------------------------------------------------------------

    private void BuildBudgetSection(VBoxContainer section)
    {
        section.AddChild(new Label
        {
            Text = Ui("budget-rules"),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        section.Name = "budget-desk";
        var ledger = Columns(section);
        var left = DocumentSurface(ledger, "receipt", Sheet);
        _fundPosition = new VBoxContainer { Name = "budget-position" };
        left.AddChild(_fundPosition);
        var right = DocumentSurface(ledger, "document", Sheet, 1.5f);
        _budgetProjection = OverviewLabel(left, string.Empty, 19, Ink);
        _budgetProjection.Name = "budget-projection";
        var book = RoomLink(right, BiographyText("Check the receipts", "Сверить с квитанциями"), () => OpenAccounts("receipts"));
        book.Name = "budget-open-receipts";
        _budgetLabel = new Label { Name = "budget-oversight-report", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _budgetLabel.AddThemeFontSizeOverride("font_size", 19);
        _budgetLabel.AddThemeConstantOverride("line_spacing", 3);
        _budgetLabel.AddThemeColorOverride("font_color", Ink);
        right.AddChild(_budgetLabel);
        _budgetReviewFile = RoomLink(left, BiographyText("Open the latest financial review", "Открыть акт последней ревизии"), () =>
        {
            if (_lastBudgetReview is { } id) OpenArchiveRecord(id);
        });
        _budgetReviewFile.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _budgetReviewFile.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _budgetReviewFile.Name = "budget-review-file";
        Rule(section, RuleInk, 1);
        BoldLabel(section, BiographyText("Budget expenses", "Расходы по бюджету"), 21, Burgundy);
        _matchGrants = new VBoxContainer { Name="match-grant-book" };
        section.AddChild(_matchGrants);
        _expenseButtons = new HFlowContainer { Name="budget-expense-options" };
        section.AddChild(_expenseButtons);
        Rule(section, RuleInk, 1);
        BoldLabel(section, BiographyText("Restricted fundraising", "Целевые сборы"), 21, Burgundy);
        _fundraiserButtons = new HFlowContainer();
        section.AddChild(_fundraiserButtons);
        _reviewDelegate = new VBoxContainer { Name = "budget-audit-mandate" };
        section.AddChild(_reviewDelegate);
        _reviewBooksButton = AddButton(section, BiographyText("Hold an internal financial review", "Провести внутреннюю ревизию"), () => RunBudgetAction(() =>
        {
            var review = _simulator.ConductFinancialReview(GetSelectedOrganization().Id);
            return review.Findings.Count == 0 ? BiographyText("Review held: no irregularities found.", "Ревизия завершена. Нарушений не обнаружено.")
                : review.TreasurerId is null ? BiographyText("Review held: irregularities are indicated but could not be established.", "Ревизия выявила признаки нарушений. Подтвердить их не удалось.")
                : BiographyText($"Review held: {review.Findings.Count} irregular spend(s) established.", $"Ревизия подтвердила нарушения. Число проводок: {review.Findings.Count}.");
        }));
        _reviewBooksButton.Name = "budget-review-books";
        _reviewBooksButton.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _budgetError = NewErrorLabel(section);
    }

    private void RefreshBudget()
    {
        var organization = GetSelectedOrganization();
        var view = _simulator.ViewFinances(organization.Id);
        ClearChildren(_fundPosition);
        MemberPrint(_fundPosition, "budget-owner", TerraceKitArt.Photo("hq_native"),
            MatchDate(_world.CurrentDate), OrganizationName(organization.Id), 125, 31);
        Rule(_fundPosition, Ink, 2);
        PrintLine(_fundPosition, BiographyText("Spendable", "Свободно"), Money(view.OrdinaryCash));
        PrintLine(_fundPosition, BiographyText("Restricted", "Целевые средства"), Money(view.RestrictedTotal));
        Rule(_fundPosition, Ink, 1);
        PrintLine(_fundPosition, BiographyText("Total", "Итого"), Money(view.OrdinaryCash + view.RestrictedTotal));
        var lines = new List<string>();
        var nextCall = new DateOnly(_world.CurrentDate.Year, _world.CurrentDate.Month, 1).AddMonths(1);
        var covered = _simulator.DuesCovered(organization.Id, nextCall);
        var register = _simulator.MonthlyOperatingCost(organization.Id, nextCall);
        _budgetProjection.Visible = PilotPyramid.IsEnrolled(_world) || covered || register > 0
            || _simulator.RegionalDuesReview(organization.Id) || _simulator.HarbourDuesReview(organization.Id,nextCall);
        if (_budgetProjection.Visible)
        {
            var dues = _world.MonthlyDues(organization, _world.CurrentDate);
            var operations = _simulator.MonthlyOperatingCost(organization.Id, _world.CurrentDate);
            _budgetProjection.Text = Ui("budget-recurring-breakdown", dues, operations, dues - operations);
            _budgetProjection.TooltipText = Ui("budget-operations-policy");
            if (!PilotPyramid.IsEnrolled(_world) || _simulator.RegionalDuesReview(organization.Id))
            {
                var income = covered ? 0m : _world.MonthlyDues(organization, nextCall);
                _budgetProjection.Text = BiographyText(
                    $"{nextCall:dd.MM.yyyy} · Dues {income:0.##} · Member cards {register:0.##} · Net {income-register:0.##}",
                    $"{nextCall:dd.MM.yyyy} · Взносы {income:0.##} · Членские билеты {register:0.##} · Итого {income-register:0.##}");
                if (covered) _budgetProjection.Text += BiographyText(" · Collection paused", " · Сбор приостановлен");
                var plan = _simulator.DuesPlan(organization.Id, nextCall);
                _budgetProjection.TooltipText = BiographyText(
                    $"After three seasons, pause at {plan.PauseAt:0.##} and resume below {plan.Floor:0.##}. "
                    + $"Allow for bills and cards ({plan.Bills:0.##}) plus last year's activity ({plan.AnnualWork:0.##}) or a year of dues, whichever is higher. Rent and branches keep collections open.",
                    $"После трёх сезонов при запасе {plan.PauseAt:0.##} сбор остановится, ниже {plan.Floor:0.##} возобновится. "
                    + $"Резерв включает долги и билеты ({plan.Bills:0.##}) и бо́льшую из двух сумм — расходы на работу группы за год ({plan.AnnualWork:0.##}) или год взносов. При аренде и филиалах сбор продолжается.");
            }
        }
        if (_simulator.StoryDuesReview(organization.Id))
        {
            var gross=covered ? 0m : _world.MonthlyDues(organization,nextCall);
            var plan=_simulator.DuesPlan(organization.Id,nextCall);
            var paused=BiographyText("Dues paused","Сбор приостановлен");
            var income=covered ? paused : BiographyText($"Dues {gross:0.##}",$"Взносы {gross:0.##}");
            _budgetProjection.Text=BiographyText(
                $"{nextCall:dd.MM.yyyy} · {income} · Running costs {register:0.##} · Net {gross-register:0.##}",
                $"{nextCall:dd.MM.yyyy} · {income} · Расходы {register:0.##} · Итого {gross-register:0.##}")+
                BiographyText($"\nPause at {plan.PauseAt:0.##} · Resume below {plan.Floor:0.##}",
                    $"\nПауза при {plan.PauseAt:0.##} · Возобновление ниже {plan.Floor:0.##}");
            _budgetProjection.TooltipText=BiographyText(
                $"Allow {plan.Bills:0.##} for twelve monthly bills and open commitments. Last year's work cost {plan.AnnualWork:0.##}. Rent and affiliated branches keep collections open.",
                $"Расходы на двенадцать месяцев и открытые обязательства — {plan.Bills:0.##}. За прошлый год на проекты ушло {plan.AnnualWork:0.##}. При аренде и зависимых филиалах сбор продолжается.");
        }
        if (_simulator.HarbourDuesReview(organization.Id,nextCall))
        {
            var gross=covered ? 0m : _world.MonthlyDues(organization,nextCall);
            var remit=_simulator.ScheduledRemittance(organization.Id,gross);
            var plan=_simulator.DuesPlan(organization.Id,nextCall);
            _budgetProjection.Text=BiographyText(
                $"{nextCall:dd.MM.yyyy} · Dues {gross:0.##} · To parent {remit:0.##} · Retained {gross-remit:0.##}",
                $"{nextCall:dd.MM.yyyy} · Взносы {gross:0.##} · В штаб {remit:0.##} · Останется {gross-remit:0.##}");
            if (covered) _budgetProjection.Text+=BiographyText(" · Collection paused"," · Сбор приостановлен");
            _budgetProjection.TooltipText=BiographyText(
                $"After 18 months, pause at {plan.PauseAt:0.##} and resume below {plan.Floor:0.##}. Rent keeps dues open. A share is sent only on dues collected.",
                $"Через 18 месяцев при запасе {plan.PauseAt:0.##} сбор остановится, ниже {plan.Floor:0.##} возобновится. При аренде сбор продолжается. Переводят только долю собранных взносов.");
            PrintLine(_fundPosition,BiographyText("Pause at","Порог паузы"),Money(plan.PauseAt));
            PrintLine(_fundPosition,BiographyText("Resume below","Возобновить ниже"),Money(plan.Floor));
        }
        foreach (var fund in view.Funds)
        {
            lines.Add($"- {BudgetFundLabel(fund)}: {fund.Balance.ToString("0.00", UiCulture)}{(fund.IsOpen ? string.Empty : BiographyText(" (closed)", " (закрыт)"))}");
            lines.AddRange(BudgetFundMovements(fund).Select(movement => $"    {movement}"));
        }
        lines.AddRange((_russian
            ? _world.RestrictedFunds.Where(fund => fund.GrantorId == organization.Id && fund.IsOpen)
                .Select(fund => $"У группы {OrganizationName(fund.HolderId)} остаётся {Money(fund.Balance)} из нашего выделения на «{LedgerPurpose(fund.PurposeId)}».")
            : view.GrantedAllocations).Select(line => $"- {line}"));
        lines.Add(BiographyText("Report by category (ledger):", "Проводки по статьям"));
        lines.AddRange(view.Report.Count > 0 ? view.Report.Select(line => $"  {LocalBudgetReportLine(line)}") : new[] { BiographyText("  No entries yet.", "  Проводок пока нет.") });
        if (view.Commitments.Count > 0)
        {
            lines.Add(BiographyText("Commitments:", "Обязательства"));
            lines.AddRange(BudgetCommitments(view, organization.Id).Select(line => $"  {line}"));
        }
        lines.Add(string.Empty);
        var examiners = _simulator.AvailableReviewers(organization.Id);
        RefreshReviewDelegate(examiners);
        lines.Add(examiners.Count > 0
            ? BiographyText("Review restricted spending and branch grants. A volunteer can verify the entries once.",
                "Проверка целевых расходов и средств отделений. Волонтёр может разово подтвердить нарушения.")
            : _russian ? $"Ревизия. {LocalBudgetReviewScope(view.ReviewScope, view.TreasurerId)}" : $"Review: {view.ReviewScope}");
        lines.AddRange((_russian ? _world.FinancialReviews.Where(item => item.ReviewerId == organization.Id)
            .OrderByDescending(item => item.On).Select(item =>
                $"{MatchDate(item.On)} · {(item.TreasurerId is { } keeper ? CharacterName(keeper) + (item.Mandate != null ? " (разовая ревизия)" : "") : "без казначея")} · "
                + (item.Findings.Count == 0 ? "нарушений не обнаружено" : $"выявлено расходов не по назначению: {item.Findings.Count}; подтверждено: {item.Findings.Count(finding => finding.Established)}"))
            : view.Reviews).Select(line => $"  {line}"));
        _budgetLabel.Text = string.Join("\n", lines);
        _lastBudgetReview = _world.FinancialReviews.LastOrDefault(review => review.ReviewerId == organization.Id)?.HistoryId;
        _budgetReviewFile.Visible = _lastBudgetReview is { } record && _simulator.HistoryTextFor(record, organization.Id) is not null;
        _budgetReviewFile.SetMeta("history_id", _lastBudgetReview?.Value.ToString("N") ?? string.Empty);

        RefreshMatchGrants(organization);
        ClearChildren(_expenseButtons);
        foreach (var expense in view.Expenses)
        {
            if (expense.PaidText is { } paid)
            {
                _expenseButtons.AddChild(new Label { Text = $"{BudgetExpenseLabel(expense)}: {BudgetPaidLine(paid)}" });
                continue;
            }
            foreach (var option in expense.Options)
            {
                var expenseId = expense.ExpenseId;
                var fundId = option.FundId;
                var button = AddButton(_expenseButtons, $"{BudgetExpenseLabel(expense)} ({expense.Cost:0}) - {BudgetPaymentLabel(organization.Id, expense, option)}", () => RunBudgetAction(() =>
                {
                    var payment = _simulator.PayBudgetExpense(GetSelectedOrganization().Id, expenseId, fundId);
                    return payment.OffPurpose
                        ? BiographyText("Paid from allocated money, off purpose, on our own responsibility. A review by headquarters can find it.", "Выделенные средства потрачены не по назначению. Ответственность несёт группа. Ревизия штаба может выявить расход.")
                        : BiographyText($"Paid {payment.Amount:0.00} units from {(payment.Source == PaymentSource.OrdinaryCash ? "ordinary cash" : "a restricted fund")}.", $"Оплачено {Money(payment.Amount)} из {(payment.Source == PaymentSource.OrdinaryCash ? "кассы" : "целевого фонда")}.");
                }));
                SetAvailability(button, option.UnavailableReason);
                if (option.UnavailableReason is null) button.TooltipText = _russian && BranchPolicy.FindExpense(expense.ExpenseId) is { } knownExpense
                    ? $"{BudgetExpenseSummary(expense)} Назначение — {LedgerPurpose(knownExpense.PurposeId)}."
                    : $"{expense.Summary} Purpose: {expense.PurposeLabel}.";
            }
        }
        ClearChildren(_fundraiserButtons);
        foreach (var fundraiser in view.Fundraisers)
        {
            var purposeId = fundraiser.PurposeId;
            var collect=AddButton(_fundraiserButtons, BiographyText($"{fundraiser.Label} (about {fundraiser.ExpectedAmount:0})", $"Сбор: {LedgerPurpose(purposeId)} (около {Money(fundraiser.ExpectedAmount)})"), () => RunBudgetAction(() =>
            {
                var fund = _simulator.HoldFundraiser(GetSelectedOrganization().Id, purposeId);
                return BiographyText($"Members gave. The fund for {BranchPolicy.PurposeLabel(fund.PurposeId)} now holds {fund.Balance:0.00}; donors restricted it to that purpose.",
                    $"Участники внесли деньги. Баланс фонда «{LedgerPurpose(fund.PurposeId)}» — {Money(fund.Balance)}. Взносы можно потратить только на указанную цель.");
            }));
            collect.Name="budget-collect-"+purposeId;
            SetAvailability(collect, _russian && _world.FoodCalls.FindLast(c=>c.Owner==GetSelectedOrganization().Id) is {Answer:null}
                ? "До завтрашней сверки взносов новый сбор закрыт."
                : _russian && fundraiser.UnavailableReason == CampaignSimulator.FundCovered
                ? "В фонде уже есть деньги на год работы или на самый дорогой проект. Сначала используйте собранные средства."
                : fundraiser.UnavailableReason);
        }
        SetAvailability(_reviewBooksButton, view.ReviewUnavailableReason);
    }

    private void RefreshReviewDelegate(IReadOnlyList<ReviewMandate> examiners)
    {
        ClearChildren(_reviewDelegate);
        _reviewDelegate.Visible = examiners.Count > 0;
        _reviewBooksButton.Text = examiners.Count == 0
            ? BiographyText("Hold an internal financial review", "Провести внутреннюю ревизию")
            : BiographyText("Check without a signature · indications only", "Проверить без подписи · только признаки нарушений");
        if (examiners.Count == 0) return;

        BoldLabel(_reviewDelegate, BiographyText("Sign off the accounts", "Сверка счетов"), 21, Burgundy);
        var names = new OptionButton { Name = "budget-examiners", FitToLongestItem = false, ClipText = true };
        foreach (var m in examiners) names.AddItem(CharacterName(m.Clerk));
        _reviewDelegate.AddChild(names);
        names.Visible = examiners.Count > 1;
        var work = OverviewLabel(_reviewDelegate, string.Empty, 18, Ink);
        work.Name = "budget-experience";
        void Terms(long choice)
        {
            var m = examiners[(int)choice];
            work.Text = (examiners.Count == 1 ? CharacterName(m.Clerk) + " · " : "") +
                BiographyText("Tournament accounts", "Касса турнира") + $" · {MatchDate(m.Started)} / {MatchDate(m.Finished)}\n" +
                BiographyText($"One review · 1h · no spending rights. Either choice closes reviews for {FinancialReview.CooldownDays} days.",
                    $"Одна ревизия · 1 ч · без права расходовать деньги. При любом решении новая проверка через {FinancialReview.CooldownDays} дн.");
        }
        names.ItemSelected += Terms;
        Terms(0);
        var sign = AddButton(_reviewDelegate, BiographyText("Authorize one signed review", "Поручить ревизию с подписью"), () =>
        {
            var mandate = examiners[names.Selected];
            RunBudgetAction(() =>
            {
                var report = _simulator.ReviewWithClerk(mandate);
                var amount = Money(report.Findings.Sum(f => f.Amount));
                return CharacterName(mandate.Clerk) + " · " +
                    BiographyText("Confirmed off-purpose spending", "Подтверждённый нецелевой расход") + " · " + amount;
            });
        });
        sign.Name = "budget-authorize-examiner";
        sign.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
    }

    private void RunBudgetAction(Func<string> action)
    {
        try
        {
            var message = action();
            RefreshAll();
            _statusLabel.Text = message;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            RefreshBudget();
            ShowError(_budgetError, $"Not done: {exception.Message}");
            _statusLabel.Text = "Budget action rejected. Nothing was recorded.";
        }
    }
}
