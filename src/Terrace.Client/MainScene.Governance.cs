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
    private Label _candidateName;
    private Label _admissionStage;
    private Label _admissionNext;
    private ScrollContainer _applicationNotes;
    private VBoxContainer _admissionRecord;
    private HFlowContainer _admissionSources;
    private VBoxContainer _sponsorBook;
    private VBoxContainer _invitationNotice;
    private TextureRect _admissionPortrait;
    private Control _admissionSlip;
    private Label _recruitIntro = null!;
    private ItemList _candidateList = null!;
    private Label _candidateProfile = null!;
    private HFlowContainer _recruitButtons = null!;
    private Label _recruitError = null!;
    private CharacterId? _selectedSupporterId;

    private VBoxContainer _authorityRows;
    private Label _authorityLabel = null!;
    private Label _factionLabel = null!;
    private VBoxContainer _assemblyQuestion = null!;
    private FoldableContainer _assemblyStatements = null!;
    private Label _assemblyStanceText = null!;
    private Label _consultReason = null!;
    private VBoxContainer _policyButtons = null!;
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
        section.Name = "admissions-file";
        _recruitIntro = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _invitationNotice = new VBoxContainer { Visible = false };
        section.AddChild(_invitationNotice);
        var admissions = Columns(section);
        var register = ColumnBody(admissions, .7f);
        register.AddChild(_recruitIntro);
        _candidateList = NewList(120);
        _candidateList.Name = "assembly-recruitment-list";
        _candidateList.FixedIconSize = new Vector2I(52, 52);
        _candidateList.ItemSelected += OnSupporterSelected;
        _candidateList.FocusEntered += () => RevealAdmission(section);
        RegisterEndKeys(_candidateList);
        StyleRegisterIndex(_candidateList);
        register.AddChild(_candidateList);
        _sponsorBook = new VBoxContainer { Name = "assembly-sponsor-book", Visible = false };
        register.AddChild(_sponsorBook);
        _admissionRecord = new VBoxContainer { Name = "assembly-last-decision", Visible = false };
        register.AddChild(_admissionRecord);
        var slip = DocumentSurface(admissions, "membership_card", Sheet, 1.4f, 16);
        _admissionSlip = slip.GetParent<Control>();
        var file = Columns(slip, 14);
        var frame = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin };
        TerracePresentation.UseStyle(frame, "panel", (StyleBox)TerraceKitArt.Skin("photo_frame", 6)
            ?? PaperStyle(Ink, RuleInk, 5, 5));
        file.AddChild(frame);
        _admissionPortrait = new TextureRect
        {
            Name = "admission-portrait", CustomMinimumSize = new Vector2(115, 123),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered
        };
        frame.AddChild(_admissionPortrait);
        var facts = ColumnBody(file);
        _candidateName = EditorialLabel(facts, "", 27, Burgundy);
        _candidateName.Name = "admission-name";
        _admissionStage = OverviewLabel(facts, "", 18, Ink);
        _admissionStage.Name = "admission-stage";
        _admissionNext = BoldLabel(facts, "", 19, Burgundy);
        _admissionNext.Name = "admission-next";
        _admissionNext.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _admissionSources = new HFlowContainer { Name = "admission-sources" };
        facts.AddChild(_admissionSources);
        Rule(slip, Burgundy, 2);
        var heading = Columns(slip);
        var sectionTitle = BoldLabel(heading, BiographyText("What the group knows", "Что известно группе"), 19, Ink);
        sectionTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _applicationNotes = new ScrollContainer
        {
            Name = "application-notes", CustomMinimumSize = new Vector2(0, 222),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto, FocusMode = FocusModeEnum.All,
            SizeFlagsVertical = SizeFlags.ExpandFill, AccessibilityName = sectionTitle.Text
        };
        slip.AddChild(_applicationNotes);
        var notes = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _applicationNotes.AddChild(notes);
        _candidateProfile = OverviewLabel(notes, "", 19, Ink);
        _candidateProfile.Name = "assembly-candidate-grounds";
        _applicationNotes.GuiInput += input =>
        {
            if (input is not InputEventKey { Pressed: true } key || key.AltPressed || key.MetaPressed || key.CtrlPressed) return;
            int page = Mathf.Max(30, Mathf.FloorToInt(_applicationNotes.Size.Y) - 30);
            int top = _applicationNotes.ScrollVertical;
            int? to = key.Keycode switch
            {
                Key.Home => 0, Key.End => Mathf.CeilToInt(_candidateProfile.Size.Y),
                Key.Pageup => top - page, Key.Pagedown => top + page,
                Key.Up => top - 30, Key.Down => top + 30, _ => null
            };
            if (to == null) return;
            _applicationNotes.AcceptEvent();
            _applicationNotes.ScrollVertical = to.Value;
        };
        Rule(slip, RuleInk, 1);
        _recruitButtons = new HFlowContainer();
        slip.AddChild(_recruitButtons);
        _recruitError = NewErrorLabel(section);
    }

    // On a direct jump from the agenda, the register is shorter than the
    // application beside it. Wait for the settled row height before scrolling.
    private async void RevealAdmission(Control section)
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInsideTree() || !_candidateList.HasFocus() || !section.IsVisibleInTree()
            || !_admissionSlip.IsVisibleInTree() || !_campaignScroll.IsAncestorOf(section)) return;
        var viewport = _campaignScroll.Size.Y;
        var target = section.Size.Y <= viewport ? section : _admissionSlip.Size.Y <= viewport
            ? _admissionSlip : _admissionPortrait;
        _campaignScroll.EnsureControlVisible(target);
        _campaignScroll.EnsureControlVisible(_candidateList);
    }

    private string InvitationText(HistoricalEvent paper)
    {
        var answer = ClubInvitations.Read(paper);
        var name = CharacterName(answer.Applicant);
        var teams = string.Join(" / ", answer.Groups.Select(id => OrganizationName(id)));
        if (answer.Preferred is not { } group)
            return BiographyText($"{name} deferred the invitations from {teams}. No application was filed.",
                $"{name} · выбор отложен. Приглашения от групп {teams}. Заявки пока нет.");
        var selected = OrganizationName(group);
        var basis = answer.Answer switch
        {
            ClubInvitations.Contact => BiographyText("Personal choice", "Личный выбор"),
            ClubInvitations.FollowUp => BiographyText("The most recent meeting with a sponsor decided it",
                "Решающей стала последняя личная встреча с поручителем"),
            _ => BiographyText("Sponsor attended a more recent home match", "Поручитель недавно был на домашнем матче")
        };
        return BiographyText($"{name} accepted an invitation to apply to {selected}. {basis}. Admission is a separate decision.",
            $"{name} · принято приглашение от «{selected}». {basis}. Решение о приёме остаётся за группой.") +
            "\n" + BiographyText("Invitations from ", "Приглашения от групп ") + teams;
    }

    private void ShowClubInvitation(OrganizationId owner)
    {
        ClearChildren(_invitationNotice);
        _invitationNotice.Visible = false;
        if (!_simulator.IsPlayerControlled(owner)) return;
        var paper = _world.History.FindLast(h => ClubInvitations.IsAnswer(h.Type) &&
            h.RestrictedTo?.Contains(owner) == true);
        if (paper == null) return;
        _invitationNotice.Visible = true;
        var answer = ClubInvitations.Read(paper);
        OverviewLabel(_invitationNotice, LongDate(paper.Date) + " · " + InvitationText(paper), 18, Ink)
            .Name = "assembly-invitation-answer";
        var links = new HFlowContainer();
        _invitationNotice.AddChild(links);
        RoomLink(links, BiographyText("Reply","Ответ"), () => OpenArchiveRecord(paper.Id)).Name = "assembly-invitation-letter";
        var introductions = _world.History.Where(h => h.Type == CampaignSimulator.NpcIntroductionType &&
                h.Date < answer.On && h.RestrictedTo?.Contains(owner) == true &&
                h.RelatedEntityIds.ElementAtOrDefault(2) == answer.Applicant.Value)
            .Take(2).ToArray();
        for (int i = 0; i < introductions.Length; i++)
        {
            var meeting = introductions[i];
            var title = answer.Answer == ClubInvitations.FollowUp && answer.Preferred == owner && answer.Welcome == meeting.Id
                ? BiographyText("Deciding meeting ", "Решающая встреча ") : BiographyText("Meeting ", "Встреча ");
            RoomLink(links, title + meeting.Date.ToString("dd.MM.yyyy"),
                () => OpenArchiveRecord(meeting.Id)).Name = "assembly-invitation-meeting-" + i;
        }
        if (answer.Preferred == owner && answer.Nomination is { } source)
        {
            var bid = _world.MembershipCandidacies.Single(b => b.NominationHistoryId == source);
            RoomLink(links, BiographyText("Application","Заявка"), () => OpenArchiveRecord(source)).Name = "assembly-invitation-bid";
            if (bid.ResolutionHistoryId is { } decision)
                RoomLink(links, BiographyText("Decision","Решение"), () => OpenArchiveRecord(decision)).Name = "assembly-invitation-outcome";
            if (answer.Answer == ClubInvitations.Attendance && answer.Welcome is { } home)
                RoomLink(links, BiographyText("Home match","Домашний матч"), () => OpenArchiveRecord(home)).Name = "assembly-invitation-home";
        }
    }

    private void LastAdmissionRecord(OrganizationId owner)
    {
        ClearChildren(_admissionRecord);
        _admissionRecord.Visible = false;
        if (!_simulator.IsPlayerControlled(owner)) return;
        var latest = _world.History.FindLast(h => h.Type is "CandidateAdmitted" or "CandidateDeclined"
            && h.RestrictedTo?.Contains(owner) == true && h.RelatedEntityIds.ElementAtOrDefault(1) == owner.Value);
        if (latest == null || AdmissionReceipt.Read(latest.Type, latest.Description) is not { } entry) return;
        Rule(_admissionRecord, RuleInk, 1);
        var title = entry.Kind == AdmissionNote.Refused ? BiographyText("Declined", "Отказ") : BiographyText("Admitted", "Приём");
        var link = RoomLink(_admissionRecord, $"{title}   /   {ReceiptName(latest, 2, entry.Candidate)}   /   {MatchDate(latest.Date)}",
            () => OpenArchiveRecord(latest.Id));
        link.Name = "admission-last-record";
        link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        link.Alignment = HorizontalAlignment.Left;
        link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        link.TooltipText = _russian ? AdmissionArchive(entry, latest.Description) : latest.Description;
        _admissionRecord.Visible = true;
    }

    private void DescribeApplication(Organization group, CandidacyView view, MembershipCandidacy pending, Character person)
    {
        string T(string en, string ru) => BiographyText(en, ru);
        var role = pending != null || view.DeclineUnavailableReason == null
            ? MembershipStatusLabel(MembershipStatus.Candidate) : T("Supporter", "Болельщик");
        _candidateName.Text = $"{CharacterName(view.CharacterId)}    /    {person.Age(_world.CurrentDate)}    /    {role}";
        _admissionStage.Text = pending == null ? CouncilCopy(view.Stage)
            : MatchDate(pending.NominatedOn) + T("   /   Awaiting a decision", "   /   На рассмотрении");
        var next = T("Check the record before nominating. Admission needs a separate decision.",
            "Проверьте сведения перед выдвижением. Приём решается отдельно.");
        if (view.AdmitUnavailableReason == null)
        {
            var route = view.Routes.FirstOrDefault(r => r.Satisfied);
            next = route?.Route == AdmissionRoute.Recommendation
                ? T("Admitting this member leaves them in their sponsor’s debt.",
                    "Можно принять в основной состав. У новичка останется долг перед поручителем.")
                : (route == null ? T("Earlier registration", "По прежней записи") : CouncilCopy(route.Status))
                    + T("   Can join as a regular member.", "   Можно принять в основной состав.");
        }
        else if (pending != null)
        {
            bool trial = view.Routes.Any(r => r.Route == AdmissionRoute.TrialMatchday);
            bool sign = view.Recommenders.Any(r => r.UnavailableReason == null);
            next = (sign, trial) switch
            {
                (true, true) => T("Seek a recommendation or check the trial match below.", "Запросите поручительство или проверьте условия пробного матча."),
                (true, false) => T("Seek a recommendation. A match does not count.", "Нужен поручитель. Матч не засчитывается."),
                (false, true) => T("No signature available. Check the trial match below.", "Пока никто не может подписать. Проверьте условия пробного матча."),
                _ => T("No signature available. Review the rule below.", "Пока никто не может подписать. Проверьте правило приёма.")
            };
        }
        if (view.SponsorAffectedByRefusal != null)
            next += T(" Refusal weakens the sponsor’s trust in the leader.", " Отказ снизит доверие поручителя к руководителю.");
        _admissionNext.Text = next;
        ClearChildren(_admissionSources);
        _admissionSources.Visible = pending != null && _simulator.IsPlayerControlled(group.Id);
        if (!_admissionSources.Visible) return;
        RoomLink(_admissionSources, T("Nomination", "Выдвижение") + "   /   " + OverviewDate(pending.NominatedOn),
            () => OpenArchiveRecord(pending.NominationHistoryId)).Name = "admission-nomination-record";
        if (pending.Recommendation is { } word)
            RoomLink(_admissionSources, T("Signature", "Подпись") + "   /   " + CharacterName(word.RecommenderId),
                () => OpenArchiveRecord(word.HistoryId)).Name = "admission-signature-record";
    }

    private void RefreshRecruitment()
    {
        _candidateList.Clear();
        var organization = GetSelectedOrganization();
        ShowClubInvitation(organization.Id);
        var listed = _simulator.PendingCandidates(organization.Id).Select(character => (Character: character, Candidate: true))
            .Concat(_simulator.RecruitmentProspects(organization.Id).Select(character => (Character: character, Candidate: false)))
            .ToList();
        _candidateList.Visible = listed.Count > 0;
        _admissionSlip.Visible = listed.Count > 0;
        int open = listed.Count(x => x.Candidate);
        _recruitIntro.Text = listed.Count == 0 ? Ui("assembly-no-bids") : BiographyText(
            $"Applications {open}    /    Supporters {listed.Count-open}", $"Заявки {open}    /    Болельщики {listed.Count-open}");
        _recruitIntro.TooltipText = Ui("assembly-bid-help");
        LastAdmissionRecord(organization.Id);
        if (listed.Count == 0)
        {
            _selectedSupporterId = null;
            _sponsorBook.Visible = false;
            ClearChildren(_sponsorBook);
            _candidateProfile.Text = _candidateName.Text = _admissionStage.Text = _admissionNext.Text = "";
            ClearSupporterPrint(_admissionPortrait);
            ClearChildren(_admissionSources);
            ClearChildren(_recruitButtons);
            return;
        }

        var selectedIndex = 0;
        for (var index = 0; index < listed.Count; index++)
        {
            var (character, candidate) = listed[index];
            _candidateList.AddItem(candidate ? $"[{Ui("member-candidate")}] {CharacterName(character.Id)}" : CharacterName(character.Id), SupporterMark(character.Id));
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
        var pending = _simulator.OpenCandidacy(organization.Id, characterId);
        var article = pending == null ? _simulator.AdmissionAt(organization.Id) : pending.Article;
        var character = _world.Characters[characterId];
        BindSupporterPrint(_admissionPortrait, characterId);
        DescribeApplication(organization, view, pending, character);
        var links = view.PublicTies.ToHashSet(StringComparer.Ordinal);
        var lines = view.Grounds.Where(line => !links.Contains(line))
            .Select(line => "— " + CouncilCopy(line)).ToList();
        if (_simulator.PublicDifference(organization.Id, characterId))
            lines.Add(BiographyText("The applicant spoke against our approach to campaigning. A sponsor can still vouch.",
                "Позиция кандидата по обращениям расходится с практикой группы. Поручительство по-прежнему возможно."));
        lines.Add(AdmissionTerms(organization.Governance, article));
        if (view.Routes.Count > 0)
        {
            lines.Add(BiographyText("Application status", "Состояние заявки"));
            lines.AddRange(view.Routes.Select(route => $"- {(route.Satisfied ? BiographyText("[met]", "[выполнено]") : BiographyText("[not met]", "[не выполнено]"))} {(_russian ? route.Route switch { AdmissionRoute.Recommendation => "Рекомендация", AdmissionRoute.TrialMatchday => "Пробный матч", _ => "Исключение" } : route.Label)} · {CouncilCopy(route.Status)}"));
        }
        var hosting = pending is { } bid
            ? _simulator.HostingDuty(bid) : null;
        if (hosting != null)
        {
            lines.Insert(1, BiographyText("Each booked home day the group attends can host one trial.",
                "Один пробный приём на каждый оплаченный домашний матч с участием группы."));
            if (hosting.Claims.Length > 0)
            {
                var people = hosting.Claims.Where(c => c.Returned == null).Select(c => CharacterName(c.Member)).Take(3);
                var names = string.Join(", ", people) + (hosting.Waiting > 3 ? " …" : "");
                var count = $"{hosting.Claims.Length - hosting.Waiting}/{hosting.Claims.Length}";
                lines.Insert(2, BiographyText($"Twice left behind last season · travelled again {count}",
                    $"Дважды не уехали в прошлом сезоне · снова съездили {count}"));
                if (hosting.Waiting > 0)
                    lines.Insert(3, BiographyText($"Before a trial can count, arrange away places for {names}. A sponsor or waiver still works.",
                        $"Для зачёта пробы нужен выезд для {names}. Остаются поручительство и исключение."));
            }
        }
        lines.AddRange(view.PublicTies
            .Select(line => "— " + CouncilCopy(line)));
        _candidateProfile.Text = string.Join("\n", lines);
        _applicationNotes.ScrollVertical = 0;

        if (view.NominateUnavailableReason is null)
            AddButton(_recruitButtons, BiographyText("Nominate as candidate", "Выдвинуть в кандидаты"), () => RunRecruitment(
                () => _simulator.Execute(new NominateCandidateCommand(organization.Id, characterId)),
                BiographyText($"{CharacterName(view.CharacterId)} is now a candidate. The bid must qualify before it can be admitted.",
                    $"{CharacterName(view.CharacterId)} теперь кандидат. Для приёма в группу заявка должна отвечать её правилам."))).Name = "assembly-nominate-candidate";
        ClearChildren(_sponsorBook);
        _sponsorBook.Visible = false;
        if (view.Recommenders.Count > 4)
        {
            if (pending?.Recommendation == null)
                BuildSponsorBook(characterId, view.Recommenders);
        }
        else if (pending?.Recommendation == null) foreach (var option in view.Recommenders)
        {
            var memberId = option.MemberId;
            var busy=option.UnavailableReason==CampaignSimulator.BusySponsor;
            var title=busy ? BiographyText($"{CharacterName(option.MemberId)} · on volunteer duty",$"{CharacterName(option.MemberId)} · занят на сменах") :
                BiographyText($"Ask {CharacterName(option.MemberId)} to vouch", $"Запросить поручительство · {CharacterName(option.MemberId)}");
            var sponsor=AddButton(_recruitButtons,title,()=>AskToVouch(characterId,memberId));
            sponsor.Name="assembly-sponsor-"+memberId.Value;
            SetAvailability(sponsor, CouncilCopy(option.UnavailableReason));
            if (option.UnavailableReason == null)
                sponsor.TooltipText = sponsor.AccessibilityDescription = CouncilCopy(option.KnownTie);
        }
        if (view.Routes.Count > 0)
        {
            var trust = organization.LeadershipConfidence;
            var after = Math.Max(0, trust - GovernancePolicy.WaiverConfidenceCost);
            SetAvailability(AddButton(_recruitButtons, BiographyText($"Waive the rule · confidence {trust} → {after}", $"Исключение из правил · доверие {trust} → {after}"), () => RunRecruitment(
                    () => _simulator.Execute(new WaiveAdmissionRuleCommand(organization.Id, characterId)),
                    BiographyText($"The leader waived the rule for {CharacterName(view.CharacterId)}. Confidence is now {after}.",
                        $"Для {CharacterName(view.CharacterId)} сделали исключение. Доверие к руководству теперь {after}."))),
                view.WaiverUnavailableReason);
        }
        if (view.DeclineUnavailableReason is null)
        {
            var admit = AddButton(_recruitButtons, BiographyText("Admit", "Принять в группу"), () => RunRecruitment(
                    () => _simulator.Execute(new AdmitCandidateCommand(organization.Id, characterId)),
                    BiographyText($"{CharacterName(view.CharacterId)} was admitted to {OrganizationName(organization.Id)}.", $"{CharacterName(view.CharacterId)} теперь в составе «{OrganizationName(organization.Id)}».")));
            admit.Name = "assembly-admit-member";
            SetAvailability(admit, article != null && view.AdmitUnavailableReason != null
                ? AdmissionTerms(organization.Governance, article)
                : hosting != null && view.AdmitUnavailableReason != null
                ? BiographyText("Complete the trial, secure a recommendation or request a waiver.",
                    "Завершите пробу, получите рекомендацию или запросите исключение.")
                : view.AdmitUnavailableReason);
            AddButton(_recruitButtons, BiographyText("Decline the bid", "Отклонить заявку"), () => RunRecruitment(
                () => _simulator.Execute(new DeclineCandidateCommand(organization.Id, characterId)),
                BiographyText($"{OrganizationName(organization.Id)} declined {CharacterName(view.CharacterId)}'s bid. It is kept on record.", $"Группа «{OrganizationName(organization.Id)}» отклонила заявку {CharacterName(view.CharacterId)}. Решение записано."))).Name = "assembly-decline-member";
        }
    }

    // The left column already holds the short list of bids. Keep the people
    // who can sign this bid there too, leaving the decision beside the facts.
    private void BuildSponsorBook(CharacterId applicant, IReadOnlyList<RecommenderOptionView> options)
    {
        _sponsorBook.Visible = true;
        var search = new LineEdit
        {
            Name = "assembly-sponsor-search", PlaceholderText = BiographyText("Find a sponsor", "Поиск поручителя"),
            ClearButtonEnabled = true, SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        search.AccessibilityName = search.PlaceholderText;
        _sponsorBook.AddChild(search);
        var people = NewList(114);
        people.Name = "assembly-sponsor-list";
        people.AccessibilityName = BiographyText("Members who can be asked", "Поручители");
        StyleRegisterIndex(people);
        RegisterEndKeys(people);
        _sponsorBook.AddChild(people);
        var hint = OverviewLabel(_sponsorBook, "", 18, Ink);
        hint.Name = "assembly-sponsor-tie";
        RecommenderOptionView chosen = null;
        var ask = AddButton(_sponsorBook, BiographyText("Ask to vouch", "Запросить поручительство"), () =>
        {
            if (chosen is { UnavailableReason: null } person && _selectedSupporterId == applicant)
                AskToVouch(applicant, person.MemberId);
        });
        ask.Name = "assembly-vouch";
        void Choose(long row)
        {
            chosen = row < 0 ? null : options[people.GetItemMetadata((int)row).AsInt32()];
            ask.Disabled = chosen?.UnavailableReason != null || chosen == null;
            ask.TooltipText = chosen == null ? "" : CharacterName(chosen.MemberId) + " · " + CouncilCopy(chosen.UnavailableReason ?? chosen.KnownTie);
            ask.AccessibilityName = ask.Text + " " + (chosen == null ? "" : CharacterName(chosen.MemberId));
            hint.Text = chosen == null ? BiographyText("No matching names", "Совпадений нет")
                : CouncilCopy(chosen.UnavailableReason ?? chosen.KnownTie);
        }
        void Filter(string query)
        {
            var match = query.Trim();
            people.Clear();
            int first = -1;
            for (int i = 0; i < options.Count; i++)
            {
                var person = options[i];
                if (!Terrace.Application.PilotNames.Of(_world.Characters[person.MemberId]).Matches(match)) continue;
                var row = people.AddItem(CharacterName(person.MemberId) + (person.UnavailableReason == null ? "" :
                    BiographyText(" · unavailable", " · недоступно")));
                people.SetItemMetadata(row, i);
                people.SetItemTooltip(row, CharacterName(person.MemberId) + " · " + CouncilCopy(person.UnavailableReason ?? person.KnownTie));
                if (person.UnavailableReason == null && first == -1) first = row;
            }
            if (first < 0 && people.ItemCount > 0) first = 0;
            if (first >= 0)
            {
                people.Select(first);
                people.EnsureCurrentIsVisible();
            }
            Choose(first);
        }
        search.TextChanged += Filter;
        search.TextSubmitted += _ => people.GrabFocus();
        people.ItemSelected += Choose;
        Filter("");
    }

    private void AskToVouch(CharacterId characterId, CharacterId memberId)
    {
        var organization = GetSelectedOrganization();
        var vouched = false;
        RunRecruitment(() => vouched = _simulator.SeekRecommendation(organization.Id, characterId, memberId), null);
        if (_recruitError.Visible) return;
        _statusLabel.Text = vouched
            ? BiographyText($"{CharacterName(memberId)} vouched for {CharacterName(characterId)}. Admission would leave the recruit in their debt.",
                $"{CharacterName(memberId)} поручается за {CharacterName(characterId)}. После приёма новичок будет в долгу у поручителя.")
            : BiographyText($"{CharacterName(memberId)} was not prepared to vouch for {CharacterName(characterId)}. The refusal is on record.",
                $"{CharacterName(memberId)} не даёт поручительства за {CharacterName(characterId)}. Отказ записан.");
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
            _statusLabel.ShowMessage(Feedback.Changed, BiographyText("Recruitment action rejected. Nothing was recorded.", "Заявка не изменилась. Проверьте условия приёма."));
        }
    }

    // ----------------------------------------------------------------------------------------------------------------------
    // Authority and factions
    // ----------------------------------------------------------------------------------------------------------------------

    private void BuildGovernanceSection(VBoxContainer section)
    {
        // The council is kept as a protocol: a ruled paper sheet with a margin line, holding the agenda and the people at the table.
        TerracePresentation.UseStyle((Control)section.GetParent(), "panel", ProtocolStyle());
        MemberPrint(section, "assembly-discussion-print", PhaseSixArt.Environment("meeting-room"),
            Ui("assembly-leadership"), Ui("assembly-who-has-a-say"), 137, 29);
        _assemblyStatements = new FoldableContainer { Title = Ui("assembly-statements"), Folded = true };
        section.AddChild(_assemblyStatements);
        _assemblyStanceText = OverviewLabel(_assemblyStatements, string.Empty, 20, Ink);
        _assemblyStanceText.Name = "assembly-statements-body";
        _factionLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        section.AddChild(_factionLabel);

        var authority = new FoldableContainer { Title = Ui("assembly-who-has-a-say"), Folded = true };
        section.AddChild(authority);
        authority.Name = "assembly-franchise";
        var register = new VBoxContainer();
        authority.AddChild(register);
        var sheet = DocumentSurface(register, "document", Sheet, marginX: 12);
        _authorityLabel = OverviewLabel(sheet, string.Empty, 18, Ink);
        _authorityRows = new VBoxContainer();
        sheet.AddChild(_authorityRows);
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

    /// <summary>
    /// The council table: the agenda item with its dates and who decides, then every person with a voice, grouped by the position
    /// they have declared. Only the selected group's own records are read: declared stances, authority from its own records and
    /// membership status. Beliefs, motives and unknown ties are never consulted, so silence is shown as silence.
    /// </summary>
    private void BuildCouncilTable(Organization organization, GovernanceView view, PolicyDispute policy,
        PolicyDisputeView dispute)
    {
        var voting = view.Authority.Select(item => item.CharacterId).ToHashSet();
        var stances = policy?.DeclaredStances.Where(item => voting.Contains(item.CharacterId))
            .ToDictionary(item => item.CharacterId) ?? new Dictionary<CharacterId, DeclaredStance>();
        _assemblyStanceText.Text = policy is null ? string.Empty : string.Join("\n", view.Authority.Select(voter =>
            CharacterName(voter.CharacterId) + "  —  " + PublicStatement(policy, stances.GetValueOrDefault(voter.CharacterId))));
        RenderAssemblyDocket(organization, view, policy, dispute, stances);
        var table = _assemblyRoll;
        ClearChildren(table);
        BuildStandMinutes(table,organization);

        if (dispute is not null)
        {
            OverviewLabel(table, BiographyText("No fixed closing date. The minutes will record a decision adopted by ballot or leadership settlement.",
                "Срок не установлен. Решение заносят в протокол по итогам голосования или соглашения о руководстве."), 19, Ink);
            if (policy?.PolicyId == GovernancePolicy.ClubFundedMaterials && _simulator.UpcomingMatchdays(organization.Id)
                    .FirstOrDefault(fixture => fixture.HomeClubId == organization.ClubId && fixture.Kind != FootballFixtureKind.NationalFriendly) is { } home
                && _simulator.MatchdayPlanFor(organization.Id, home.Id) is null && _simulator.PreviewMatchdayOptions(organization.Id, home.Id).FirstOrDefault() is { } quote)
            {
                var by = OverviewDate(home.Date.AddDays(-Math.Max(1, quote.BookingDays)));
                OverviewLabel(table, BiographyText($"Next home booking: {OptionLabel(quote.Option.Id)} · {Money(quote.Option.Cost)} · book by {by}",
                    $"Ближайшая домашняя бронь: {OptionLabel(quote.Option.Id)} · {Money(quote.Option.Cost)} · до {by}"), 18, Ink);
            }
        }

        if (organization.Members.Count(entry => WorldState.IsCurrentMember(entry.Value)) > 6)
        {
            BuildAssemblyRegister(table, organization, view, stances, dispute is not null);
            return;
        }

        // One column per declared position while a question is open; otherwise the whole table in authority order.
        var groups = new List<(string Name, string Title, string Weight, Color Edge, List<AuthorityAssessment> People)>();
        if (dispute is not null)
        {
            string WeightOf(PolicyPosition position) => view.Factions.FirstOrDefault(item => item.Position == position) is { } bloc
                ? BiographyText($"Authority weight {bloc.AuthorityWeight}", $"Вес голосов: {bloc.AuthorityWeight}") : string.Empty;
            List<AuthorityAssessment> Holding(PolicyPosition? position) => view.Authority
                .Where(item => position is { } said
                    ? stances.TryGetValue(item.CharacterId, out var stance) && stance.Position == said
                    : !stances.ContainsKey(item.CharacterId))
                .ToList();
            groups.Add(("for", PolicyPositionTitle(policy?.PolicyId, PolicyPosition.For, dispute.ForLabel), WeightOf(PolicyPosition.For), Ink,
                Holding(PolicyPosition.For)));
            groups.Add(("against", PolicyPositionTitle(policy?.PolicyId, PolicyPosition.Against, dispute.AgainstLabel), WeightOf(PolicyPosition.Against),
                Burgundy, Holding(PolicyPosition.Against)));
            groups.Add(("uncommitted", BiographyText("Declared undecided", "Заявили, что не определились"), string.Empty, MutedInk,
                Holding(PolicyPosition.Uncommitted)));
            groups.Add(("silent", BiographyText("Have not said", "Ещё не высказались"), string.Empty, RuleInk, Holding(null)));
        }
        else
            groups.Add(("members", BiographyText("Formal ballot seats", "Участники с правом голоса"), string.Empty, Ink,
                view.Authority.Where(member => view.BallotSeats.Contains(member.CharacterId)).ToList()));

        foreach (var (name, title, weight, edge, people) in groups)
        {
            if (people.Count == 0 && (name is "uncommitted" || name=="members" &&
                organization.Governance==GovernanceKind.SingleLeader)) continue;
            var column = new VBoxContainer
            {
                Name = $"council-position-{name}", CustomMinimumSize = new Vector2(dispute is null ? 0 : 230, 0),
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            column.AddThemeConstantOverride("separation", 6);
            table.AddChild(column);
            if (dispute is not null)
            {
                BoldLabel(column, title, 19, edge == RuleInk ? MutedInk : edge);
                Rule(column, edge, 3);
            }
            if (weight.Length > 0) OverviewLabel(column, weight, 16, MutedInk);
            if (people.Count == 0)
                OverviewLabel(column, BiographyText("Nobody", "Никого"), 17, MutedInk);
            var seats = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            column.AddChild(seats);
            foreach (var seat in people)
                CouncilSeat(seats, seat, stances.TryGetValue(seat.CharacterId, out var said) ? said : null, policy, edge, view.BallotSeats.Contains(seat.CharacterId));
        }


        // Current members without a vote are named too, so eligibility is never implied by absence.
        var unvoiced = organization.Members.Where(entry => WorldState.IsCurrentMember(entry.Value) && !view.BallotSeats.Contains(entry.Key))
            .OrderBy(entry => CharacterName(entry.Key), StringComparer.CurrentCulture).ToList();
        if (unvoiced.Count > 0)
        {
            var row = new HFlowContainer { Name = "council-without-vote" };
            row.AddThemeConstantOverride("h_separation", 10);
            table.AddChild(row);
            var membership=organization.Governance==GovernanceKind.SingleLeader
                ? BiographyText("Group members", "Состав группы")
                : BiographyText("Without a ballot seat:", "Без места в голосовании:");
            var label = OverviewLabel(row, membership, 17, MutedInk);
            label.AutowrapMode = TextServer.AutowrapMode.Off;
            foreach (var (id, status) in unvoiced)
            {
                PersonButton(row, id, CharacterName(id), dark: false).TooltipText =
                    organization.Governance == GovernanceKind.SingleLeader && organization.LeaderId == id
                    ? BiographyText("Decides by office.", "Решает по должности.")
                    : BiographyText($"{MembershipStatusLabel(status)} · no formal ballot seat.", $"{MembershipStatusLabel(status)} · без места в голосовании.");
            }
        }
    }

    /// <summary>One person at the table: portrait and name (opens the profile), standing, authority, declared position, vote.</summary>
    private void CouncilSeat(Container parent, AuthorityAssessment seat, DeclaredStance stance, PolicyDispute policy, Color edge, bool ballotSeat)
    {
        var card = new PanelContainer
        {
            Name = $"council-seat-{seat.CharacterId.Value}", CustomMinimumSize = new Vector2(policy is null ? 340 : 225, 0),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        var style = PaperStyle(new Color("e9e1d1"), RuleInk, 9, 4);
        style.SetBorderWidthAll(0);
        style.BorderWidthBottom = 2;
        style.BorderColor = edge;
        TerracePresentation.UseStyle(card, "panel", style);
        parent.AddChild(card);
        var spread = new HBoxContainer();
        spread.AddThemeConstantOverride("separation", 12);
        card.AddChild(spread);
        AddCareerPortrait(spread, _world.Characters[seat.CharacterId], 49);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.3f };
        body.AddThemeConstantOverride("separation", 0);
        spread.AddChild(body);
        var current = _world.Career;
        var publicName = current?.CharacterId == seat.CharacterId && current.CurrentName is { Public: true } cardName
            ? $"{CharacterName(seat.CharacterId)} · «{cardName.Nickname}»" : CharacterName(seat.CharacterId);
        var name = AddButton(body, publicName, () => OpenCouncilMember(seat.CharacterId));
        name.Name = $"council-profile-member-{seat.CharacterId.Value}";
        name.Flat = true;
        name.AddThemeColorOverride("font_color", Burgundy);
        name.AddThemeColorOverride("font_focus_color", Burgundy);
        name.AddThemeColorOverride("font_hover_color", Colors.White);
        name.AddThemeColorOverride("font_pressed_color", Colors.White);
        name.AddThemeColorOverride("font_hover_pressed_color", Colors.White);
        name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        name.TooltipText = publicName;
        name.Alignment = HorizontalAlignment.Left;
        name.AddThemeFontOverride("font", _editorialFont);
        name.AddThemeFontSizeOverride("font_size", 20);
        name.AccessibilityDescription = BiographyText("Open supporter profile", "Открыть личное дело");
        OverviewLabel(body, MembershipStatusLabel(seat.Status)
            + (seat.HoldsOffice ? BiographyText(" · leader in office", " · действующий руководитель") : string.Empty), 16, MutedInk);
        var authority = OverviewLabel(spread, BiographyText($"Authority {seat.Total}", $"Авторитет {seat.Total}"), 17, Ink);
        authority.CustomMinimumSize = new Vector2(151, 0);
        authority.VerticalAlignment = VerticalAlignment.Center;
        authority.Name = "council-authority";
        authority.MouseFilter = MouseFilterEnum.Pass;
        authority.TooltipText = ExplainAuthority(seat);
        if (policy is not null)
        {
            var said = PublicStatement(policy, stance);
            var declaration = OverviewLabel(spread, said, 17, stance is null ? MutedInk : Ink);
            declaration.Name = "council-declared";
            declaration.VerticalAlignment = VerticalAlignment.Center;
            declaration.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
        var vote = BoldLabel(spread, ballotSeat ? BiographyText("VOTING SEAT", "С ПРАВОМ ГОЛОСА") : BiographyText("NO BALLOT SEAT", "БЕЗ ПРАВА ГОЛОСА"), 14, Ink);
        vote.Name = "council-vote";
        vote.VerticalAlignment = VerticalAlignment.Center;
        vote.AutowrapMode = TextServer.AutowrapMode.Off;
    }

    private string ConsultationLine(GovernanceView view, PolicyDispute policy, int declared)
    {
        if (view.ConsultUnavailableReason is null)
            return BiographyText("Members who have not said can be asked now.", "Тех, кто не высказался, можно спросить сейчас.");
        if (policy?.LastConsultedOn is { } last && last.AddDays(GovernancePolicy.ConsultationCooldownDays) > _world.CurrentDate)
            return BiographyText($"Asked on {MatchDate(last)}; they can be asked again from {MatchDate(last.AddDays(GovernancePolicy.ConsultationCooldownDays))}.",
                $"Спрашивали {MatchDate(last)}; снова можно спросить с {MatchDate(last.AddDays(GovernancePolicy.ConsultationCooldownDays))}.");
        if (declared >= view.Authority.Count)
            return BiographyText("Every full member has declared a position.", "Все полноправные участники уже заявили позицию.");
        return view.ConsultUnavailableReason;
    }

    /// <summary>The governance rule as the simulation states it; in Russian, the matching localized sentence.</summary>
    private string DecidersText(Organization organization, string deciders) => _russian
        ? Ui(organization.Governance switch
        {
            GovernanceKind.SingleLeader => organization.LeaderId is null ? "assembly-decider-vacant" : "assembly-decider-leader",
            GovernanceKind.CollectiveCouncil => "assembly-decider-council",
            _ => "assembly-decider-democratic"
        })
        : deciders;

    private string AuthorityCaption(string label) => !_russian ? label : label switch
    {
        "Standing" => "Статус в группе", "Participation" => "Участие в матчах",
        "Achievements" => "Проведённые перформансы", "Community contribution" => "Работа в сообществе",
        "Supporter duties" => "Поручения", "Regard of members" => "Доверие участников",
        "Mentorship" => "Наставничество", "Leadership ability" => "Стратегия",
        "Consistency with the rules" => "Соблюдение правил", _ => label
    };

    private string AuthorityEvidence(AuthorityAssessment voter, AuthorityComponent item)
    {
        var n = item.Count;
        var other = item.SecondaryCount;
        return item.Label switch
        {
            "Standing" => MembershipStatusLabel(voter.Status) + " · " + OrganizationName(GetSelectedOrganization().Id),
            "Participation" => BiographyText($"Matches attended with the group — {n}", $"Матчи вместе с группой — {n}"),
            "Achievements" => BiographyText($"Full displays — {n}, partial — {other}", $"Полностью раскрыты — {n}, частично — {other}"),
            "Community contribution" => BiographyText($"Group events attended — {n}", $"Участие в делах группы — {n}"),
            "Supporter duties" => BiographyText($"Workshop or mentoring sessions — {n}", $"Занятия в мастерской и с новичками — {n}"),
            "Regard of members" => BiographyText($"Known ties · trust — {n}, reservations — {other}",
                $"Известные связи · доверяют — {n}, насторожены — {other}"),
            "Mentorship" => (item.Mentor ? BiographyText("Mentor skill · ", "Навык наставника · ") : "")
                + BiographyText($"Sponsored recruits still in good standing — {n}, expelled — {other}",
                    $"По поручительству · остаются в группе — {n}, исключены — {other}"),
            "Leadership ability" => BiographyText("Strategy skill", "Навык стратега"),
            "Consistency with the rules" => BiographyText($"Admission exceptions — {n}", $"Исключения из правил приёма — {n}"),
            _ => item.Basis
        };
    }

    private string ExplainAuthority(AuthorityAssessment voter) => string.Join("\n", voter.Components.Select(item =>
        $"{AuthorityCaption(item.Label)} {item.Points:+0;-0}  ·  {AuthorityEvidence(voter, item)}"));

    private string PublicStatement(PolicyDispute policy, DeclaredStance stance)
    {
        if (stance is null) return BiographyText("No public statement", "Заявления нет");
        var position = stance.Position == PolicyPosition.Uncommitted
            ? BiographyText("Undecided", "Решение пока не принято")
            : PolicyPositionTitle(policy.PolicyId, stance.Position, policy.Label(stance.Position));
        return position + "  ·  " + MatchDate(stance.DeclaredOn);
    }

    private void RefreshGovernance()
    {
        var focus = GetViewport().GuiGetFocusOwner();
        var actionFocus = focus is Button && _policyButtons.IsAncestorOf(focus) ? focus.Name.ToString() : null;
        // Removing the focused motion emits FocusExited. Let the old preview
        // close before painting the terms for the newly opened question.
        ClearChildren(_policyButtons);
        var organization = GetSelectedOrganization();
        var view = _simulator.ViewGovernance(organization.Id);
        _authorityLabel.Text = BiographyText($"Full members  {view.Authority.Count}   /   Ballot seats  {view.BallotSeats.Count}",
            $"Полноправных участников  {view.Authority.Count}   /   С правом голоса  {view.BallotSeats.Count}");
        ClearChildren(_authorityRows);
        foreach (var voter in view.Authority)
        {
            Rule(_authorityRows, RuleInk, 1);
            var row = Columns(_authorityRows, 10);
            AddSupporterMark(row, voter.CharacterId, 48);
            var details = ColumnBody(row);
            var nameplate = Columns(details);
            var profile = RoomLink(nameplate, CharacterName(voter.CharacterId), () => OpenMemberProfile(voter.CharacterId));
            profile.Name = $"franchise-person-{voter.CharacterId.Value:N}";
            profile.Alignment = HorizontalAlignment.Left;
            profile.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var role = MembershipStatusLabel(voter.Status) + (voter.HoldsOffice ? BiographyText(" · in office", " · руководитель") : "");
            OverviewLabel(details, role, 16, MutedInk);
            var score = BoldLabel(nameplate, BiographyText("Authority ", "Авторитет ") + voter.Total, 18, Burgundy);
            score.AutowrapMode = TextServer.AutowrapMode.Off;
            score.TooltipText = BiographyText("Authority", "Авторитет");
            foreach (var component in voter.Components)
            {
                var metric = PrintLine(details, AuthorityCaption(component.Label), component.Points.ToString("+0;-0;0"));
                foreach (var child in metric.GetChildren().OfType<Label>())
                {
                    child.TooltipText = AuthorityEvidence(voter, component);
                    child.MouseFilter = MouseFilterEnum.Pass;
                }
            }
        }

        ClearChildren(_assemblyQuestion);
        _assemblyStatements.Visible = view.Dispute is not null;
        if (view.Dispute is null) _assemblyStatements.Folded = true;
        var lines = new List<string>();
        BuildCouncilTable(organization, view, view.Dispute is null ? null : _simulator.OpenDispute(organization.Id), view.Dispute);
        if (view.Dispute is not null && view.Factions.Count == 0)
            lines.Add(BiographyText(view.FactionSummary,"Для фракции нужны два участника с общей заявленной позицией или один с четвертью общего авторитета."));
        if (view.WorkingGroups.Count > 0)
        {
            _authorityLabel.Text += "\n\n" + BiographyText("Working groups", "Рабочие группы") + "\n" + string.Join("\n",
                view.WorkingGroups.Select(group=>CouncilWork(group,_simulator.OpenDispute(organization.Id))));
        }
        var settled = _world.PolicyDisputes.Where(item => item.OrganizationId == organization.Id
                && item.Status == PolicyDisputeStatus.Settled && item.SettledPosition is not null && item.SettledOn is not null)
            .OrderByDescending(item => item.SettledOn).ToList();
        _assemblySignedFile.Visible = settled.Count > 0;
        if (settled.Count > 0)
        {
            Rule(_assemblyQuestion, Ink, 2);
            BoldLabel(_assemblyQuestion, BiographyText("DECIDED", "РЕШЕНО"), 15, Burgundy).AutowrapMode = TextServer.AutowrapMode.Off;
        }
        foreach (var policy in settled.Take(4))
        {
            OverviewLabel(_assemblyQuestion, PolicySettlementText(policy), 20, Ink);
            if (policy.SettledHistoryId is { } history && _simulator.HistoryTextFor(history, organization.Id) is not null)
            {
                var links = new HFlowContainer();
                _assemblyQuestion.AddChild(links);
                RoomLink(links, Ui("assembly-open-minutes"), () => OpenArchiveRecord(history))
                    .Name = $"assembly-minutes-{policy.PolicyId}";
                var relations = RoomLink(links, Ui("relationship-internal-policy"), () => OpenPolicyRelationships(policy.Id));
                relations.Name = $"assembly-relations-{policy.PolicyId}";
                relations.SetMeta("dispute_id", policy.Id.Value.ToString("N"));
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
        _factionLabel.Text = string.Join("\n", lines);
        _factionLabel.Visible = lines.Count > 0;

        foreach (var policy in view.Policies.Where(item => item.UnavailableReason is null))
        {
            var policyId = policy.PolicyId;
            var title = PolicyTitle(policyId, policy.Title);
            var button = DocketAction(title, $"assembly-raise-{policyId}", () => RunGovernance(() =>
            {
                _simulator.Execute(new RaisePolicyQuestionCommand(organization.Id, policyId));
                return BiographyText("The assembly has the question. Members' declared positions are on record.",
                    "Вопрос вынесен на собрание. Заявленные позиции участников записаны.");
            }));
            PreviewMotion(button, policyId, organization, view);
        }
        if (view.Dispute is not null && view.ConsultUnavailableReason is null)
            DocketAction(Ui("assembly-consult"), "assembly-consult-action", () => RunGovernance(() =>
            {
                var spoke = _simulator.ConsultMembers(organization.Id);
                return spoke.Count == 0
                    ? BiographyText("Members were consulted. Nobody added anything.", "Участников выслушали. Новых заявлений нет.")
                    : BiographyText($"Members consulted. New declarations: {spoke.Count}.", $"Участников выслушали. Новых заявлений: {spoke.Count}.");
            }));
        if (view.Dispute is not null)
        {
            var leadership = _simulator.ViewLeadership(organization.Id);
            if (leadership.Open is not null || leadership.CallUnavailableReason is null)
                DocketAction(leadership.Open is not null ? BiographyText("Review the settlement terms", "Открыть условия соглашения") : Ui("assembly-open-review"),
                    "assembly-review-action", () =>
                    {
                        OpenAssemblyAdministration();
                        if (leadership.Open is null) _reviewButton.EmitSignal(BaseButton.SignalName.Pressed);
                        _termsLeaderSelector.GrabFocus();
                        _campaignScroll.EnsureControlVisible(_termsLeaderSelector);
                    });
        }
        if (_simulator.PendingPlayerEvents().Any(item => item.OrganizationId == organization.Id))
            DocketAction(Ui("assembly-agenda"), "assembly-open-pending-agenda", () =>
            {
                OpenAssemblyAdministration();
                _pendingEventList.GrabFocus();
                _campaignScroll.EnsureControlVisible(_pendingEventList);
            });
        if (_policyButtons.GetChildCount() == 0)
            DocketAction(view.Dispute is not null ? BiographyText("Read declared positions", "Открыть заявленные позиции")
                : BiographyText("Open the participant register", "Открыть список участников"), "assembly-read-positions", () =>
            {
                _assemblyParticipants.Folded = false;
                _assemblyParticipants.GrabFocus();
                _campaignScroll.EnsureControlVisible(_assemblyParticipants);
            });
        _consultReason.Visible = view.Dispute is not null && view.ConsultUnavailableReason is not null;
        _consultReason.Text = _consultReason.Visible ? ConsultationLine(view, _simulator.OpenDispute(organization.Id),
            _simulator.OpenDispute(organization.Id)?.DeclaredStances.Count ?? 0) : string.Empty;
        if (actionFocus is not null && _policyButtons.IsVisibleInTree())
        {
            var actions = _policyButtons.GetChildren().OfType<Button>().Where(button => !button.Disabled).ToList();
            (actions.FirstOrDefault(button => button.Name.ToString() == actionFocus) ?? actions.FirstOrDefault())?.GrabFocus();
        }
    }

    private string PolicyTitle(string policy, string fallback) => policy switch
    {
        GovernancePolicy.ClubFundedMaterials => Ui("assembly-club-materials"),
        GovernancePolicy.OpenTerraceAdmission => Ui("assembly-open-admission"),
        TerraceMandate.Id => BiographyText(TerraceMandate.Title, "Сохранять политический нейтралитет трибуны?"),
        _ => fallback
    };

    private string PolicyPositionTitle(string policy, PolicyPosition position, string fallback) => (policy, position) switch
    {
        (GovernancePolicy.ClubFundedMaterials, PolicyPosition.For) => Ui("assembly-accept-funding"),
        (GovernancePolicy.ClubFundedMaterials, PolicyPosition.Against) => Ui("assembly-self-funded"),
        (GovernancePolicy.OpenTerraceAdmission, PolicyPosition.For) => Ui("assembly-open-doors"),
        (GovernancePolicy.OpenTerraceAdmission, PolicyPosition.Against) => Ui("assembly-member-word"),
        (TerraceMandate.Id, PolicyPosition.For) => BiographyText(TerraceMandate.Neutral, "Без агитации от имени группы"),
        (TerraceMandate.Id, PolicyPosition.Against) => BiographyText(TerraceMandate.Open, "Обсуждать обращения по одному"),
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
        var opposed = PolicyObjections(policy, position);
        if (opposed.Length > 0) lines.Add(Ui("assembly-settled-opposition", opposed));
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
            _statusLabel.ShowMessage(Feedback.Changed, BiographyText("Action rejected. Nothing was recorded.", "Действие отклонено. Записей нет."));
        }
    }

    // ----------------------------------------------------------------------------------------------------------------------
    // Leadership decision
    // ----------------------------------------------------------------------------------------------------------------------

    private Button _charterSubmit;
    private VBoxContainer _charterFile;
    private CharterMotion _charterDraft;

    private string CharterRoll(CharterMotion m)
    {
        var lead = GovernanceLabel(m.From)+" → "+GovernanceLabel(m.To);
        var votes = BiographyText($"For {m.Support()} of {m.Seats.Length} · need {m.Required()}",
            $"За {m.Support()} из {m.Seats.Length} · нужно {m.Required()}");
        return lead+"\n"+votes;
    }

    private string CharterNotice(CharterMotion m)
    {
        if (!m.Approved()) return BiographyText("Rejected. Next hearing ","Отклонено. Повторное рассмотрение с ")+MatchDate(m.Due());
        var state = m.Closed?.Reason switch
        {
            null => BiographyText("Takes effect on ","Вступает в силу "),
            CharterEnd.Applied => BiographyText("In force from ","Утверждено с "),
            CharterEnd.NewChair => BiographyText("Lapsed after a handover · ","Отменено после смены руководителя · "),
            CharterEnd.Review => BiographyText("Lapsed during an election · ","Отменено из-за выборов · "),
            CharterEnd.LostQuorum => BiographyText("Lapsed after departures · ","После ухода участников не хватило голосов · "),
            _ => BiographyText("Group dissolved · ","Группа распущена · ")
        };
        return state+MatchDate(m.Due());
    }

    private string CharterReasons(CharterMotion m)
    {
        string Why(CharterVoice reason) => reason switch
        {
            CharterVoice.Sponsor => BiographyText("Proposer","Инициатор"),
            CharterVoice.WiderRoll => BiographyText("Wider vote","Голосуют все"),
            CharterVoice.KeepsSeat => BiographyText("Keeps a seat","Сохраняют место"),
            CharterVoice.Trust => BiographyText("Trust in the chair","Доверие руководителю"),
            CharterVoice.Service => BiographyText("Shared work","Работали вместе"),
            CharterVoice.Stand => BiographyText("Delivered display","Участвовали в показе"),
            CharterVoice.Confidence => BiographyText("Confidence in the office","Доверие к руководству"),
            CharterVoice.Objects => BiographyText("Distrust","Недоверие"),
            _ => BiographyText("Oppose losing a vote","Против потери голоса")
        };
        return string.Join("   ·   ",m.Seats.GroupBy(s=>s.Ground).Select(g=>Why(g.Key)+" — "+g.Count()));
    }

    private string ReturnHearing(CharterMotion motion)
    {
        if (motion.Reply is not {} response) return "";
        var text=BiographyText("Renewed proposal","Повторное предложение");
        if (response.Display!=null)
            text+=BiographyText($"   /   Cash {Money(response.Balance)} · next trip reserve {Money(response.Reserve)}",
                $"   /   Касса {Money(response.Balance)} · резерв на матч {Money(response.Reserve)}");
        if (response.Unanswered>=2)
            text+=BiographyText($"\nRepeated objections {response.Unanswered} · trust in the chair {GovernancePolicy.DissentTrustShift} each · confidence {response.Confidence} → {response.After()}",
                $"\nПовторных возражений — {response.Unanswered} · доверие к руководителю {GovernancePolicy.DissentTrustShift} у каждого · поддержка {response.Confidence} → {response.After()}");
        else if (response.Display!=null && !response.Covered())
            text+=BiographyText("   /   The crew needs the next fixture covered first.",
                "   /   Участники ждут, пока появятся средства на следующий матч.");
        else if (response.Display==null)
            text+=BiographyText("   /   No joint display since the previous vote.",
                "   /   После голосования ещё не было совместного показа.");
        return text;
    }

    private void PrintHearing(Container body,CharterMotion motion)
    {
        if (motion.Reply is not {} review) return;
        var line=OverviewLabel(body,ReturnHearing(motion),17,Burgundy);
        line.Name="repeat-hearing";
        line.SetMeta("objections",review.Unanswered);
        line.SetMeta("confidence",review.After());
        var links=new HFlowContainer();
        body.AddChild(links);
        SeasonLink(links,BiographyText("First vote","Прошлое решение"),"hearing-first",()=>OpenArchiveRecord(review.Previous));
        if (review.Display is {} display && review.Party is {} party)
        {
            SeasonLink(links,BiographyText("Display","Показ"),"hearing-display",()=>OpenArchiveRecord(display));
            SeasonLink(links,BiographyText("Attendance","Явка"),"hearing-party",()=>OpenArchiveRecord(party));
        }
    }

    private void RefreshCharter()
    {
        ClearChildren(_charterFile);
        var id=GetSelectedOrganization().Id;
        var last=_world.CharterMotions.LastOrDefault(m=>m.Owner==id);
        var target=GovernanceChoices[_governanceSelector.Selected];
        _charterDraft=_simulator.CharterProposal(id,target);
        _charterSubmit.Disabled=_charterDraft==null;
        _governanceSelector.Disabled=last?.Pending()==true;
        if (_charterDraft is {} option)
        {
            OverviewLabel(_charterFile,CharterRoll(option),18,Ink).Name="charter-vote";
            OverviewLabel(_charterFile,CharterReasons(option),17,MutedInk);
            var outcome=option.Approved() ? CharterNotice(option)
                : BiographyText("Insufficient votes. A refusal delays another motion for seven days.",
                    "Голосов не хватает. В случае отказа новое предложение можно внести через неделю.");
            OverviewLabel(_charterFile,outcome,17,Burgundy).Name="charter-date";
            PrintHearing(_charterFile,option);
            return;
        }
        else if (target!=GetSelectedOrganization().Governance && last?.Pending()!=true)
        {
            var reason=last is {} previous && !previous.Approved() && previous.Due()>_world.CurrentDate
                ? CharterNotice(previous) : BiographyText("A sitting chair and a closed leadership review are required.",
                    "Нужен действующий руководитель. Завершите рассмотрение вопроса о руководстве.");
            OverviewLabel(_charterFile,reason,17,Burgundy);
        }
        if (last==null) return;
        Rule(_charterFile,Ink,1);
        var record=new VBoxContainer();
        var papers=_world.CharterMotions.Where(m=>m.Owner==id).Reverse().ToArray();
        if (papers.Length>1)
        {
            var binder=new OptionButton { Name="charter-register", SizeFlagsHorizontal=SizeFlags.ExpandFill };
            foreach (var paper in papers)
            {
                binder.AddItem(MatchDate(paper.Submitted)+"   /   "+GovernanceLabel(paper.To));
                binder.SetItemMetadata(binder.ItemCount-1,paper.Paper().Id.Value.ToString());
            }
            _charterFile.AddChild(binder);
            binder.ItemSelected+=index=>ShowRecord(papers[(int)index]);
        }
        _charterFile.AddChild(record);
        void ShowRecord(CharterMotion motion)
        {
            ClearChildren(record);
            OverviewLabel(record,CharterRoll(motion)+"\n"+CharterNotice(motion),18,Ink).Name="charter-outcome";
            PrintHearing(record,motion);
            var links=new HFlowContainer();
            record.AddChild(links);
            SeasonLink(links,BiographyText("Minutes","Протокол"),"charter-paper",()=>OpenArchiveRecord(motion.Paper().Id));
            if (motion.Closed is {} end)
                SeasonLink(links,BiographyText("Decision","Решение"),"charter-effect",()=>OpenArchiveRecord(end.Record));
        }
        ShowRecord(last);
    }

    private void BuildLeadershipSection(VBoxContainer section)
    {
        section.Name = "leadership-file";
        _leadershipSheet = (Control)section.GetParent();
        TerracePresentation.UseStyle(_leadershipSheet, "panel", ProtocolStyle());
        _leadershipLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        section.AddChild(_leadershipLabel);
        _leadershipCandidates = new VBoxContainer();
        section.AddChild(_leadershipCandidates);
        _reviewButton = AddButton(section, Ui("assembly-open-review"), () => RunLeadership(() =>
        {
            _simulator.Execute(new CallLeadershipReviewCommand(GetSelectedOrganization().Id));
            return BiographyText("A leadership decision is open. Choose how to settle it: by office, by negotiation, or by a vote.", "Вопрос о руководстве открыт. Выберите способ принятия решения.");
        }));
        _reviewButton.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;

        _leadershipControls = new VBoxContainer();
        section.AddChild(_leadershipControls);
        _leadershipControls.AddChild(new HSeparator());
        _leadershipControls.AddChild(new Label { Text = BiographyText("01   /   Settlement terms", "01   /   Условия соглашения") });
        var terms = new HFlowContainer();
        terms.AddThemeConstantOverride("h_separation", 14);
        terms.AddThemeConstantOverride("v_separation", 8);
        _leadershipControls.AddChild(terms);

        // Wrap each caption with its selector as a unit at larger interface scales.
        void AddTerm(string caption, OptionButton selector)
        {
            var field = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            terms.AddChild(field);
            field.AddChild(new Label { Text = caption });
            selector.AccessibilityName = caption;
            field.AddChild(selector);
        }


        _termsLeaderSelector = new OptionButton();
        _termsLeaderSelector.ItemSelected += index =>
        {
            _termsLeaderId = new CharacterId(Guid.Parse(_termsLeaderSelector.GetItemMetadata((int)index).AsString()));
            RefreshLeadershipPreviews();
        };
        AddTerm(BiographyText("Leader", "Руководитель"), _termsLeaderSelector);
        _termsPolicySelector = new OptionButton { Name = "assembly-policy-commitment" };
        _termsPolicySelector.ItemSelected += index =>
        {
            var value = _termsPolicySelector.GetItemMetadata((int)index).AsString();
            _termsPolicy = value.Length == 0 ? null : Enum.Parse<PolicyPosition>(value);
            RefreshLeadershipPreviews();
        };
        AddTerm(BiographyText("Policy commitment", "Обязательство"), _termsPolicySelector);
        _termsRoleSelector = new OptionButton();
        _termsRoleSelector.ItemSelected += index =>
        {
            var value = _termsRoleSelector.GetItemMetadata((int)index).AsString();
            _termsRoleId = value.Length == 0 ? null : new CharacterId(Guid.Parse(value));
            RefreshLeadershipPreviews();
        };
        AddTerm(BiographyText("Organizer's role for", "Организатор"), _termsRoleSelector);
        _settlementPreview = new Label { Name = "settlement-preview", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _leadershipControls.AddChild(_settlementPreview);
        var settle = new HFlowContainer();
        _leadershipControls.AddChild(settle);
        _decideButton = AddButton(settle, BiographyText("Settle it by office", "Назначить решением руководителя"), DecideLeadership);
        _negotiateButton = AddButton(settle, Ui("assembly-negotiate"), NegotiateLeadership);

        _leadershipControls.AddChild(new HSeparator());
        _leadershipControls.AddChild(new Label { Text = BiographyText("02   /   Ballot · select at least two candidates", "02   /   Бюллетень · отметьте минимум двоих") });
        _ballotBoxes = new HFlowContainer();
        _leadershipControls.AddChild(_ballotBoxes);
        _votePreview = new Label { Name="election-preview", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _leadershipControls.AddChild(_votePreview);
        _voteButton = AddButton(_leadershipControls, BiographyText("Hold the vote", "Провести голосование"), HoldLeadershipVote);
        _voteButton.Name = "election-hold";
        _voteButton.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        _leadershipError = NewErrorLabel(section);
    }

    // A private register. Show the roll and aggregate count, never an
    // individual member's choice or today's influence in an old ballot.
    private string LetterText(ElectionLetter letter)
    {
        var question=_world.PolicyDisputes.First(d=>d.Id==letter.Question);
        var side=PolicyPositionTitle(question.PolicyId,letter.Side,question.Label(letter.Side));
        return CharacterName(letter.Speaker)+" → "+CharacterName(letter.Nominee)+"   /   "+side;
    }

    private void PrintElectionBook(Organization group)
    {
        var votes = _world.LeadershipDecisions.Where(d=>d.OrganizationId==group.Id && d.Outcome!=null)
            .OrderByDescending(d=>d.Outcome.ConcludedOn).ThenByDescending(d=>d.Id.Value).ToList();
        if (votes.Count==0) return;
        var body = _leadershipCandidates;
        var binder = new OptionButton { Name="election-register", SizeFlagsHorizontal=SizeFlags.ExpandFill };
        var spread = new VBoxContainer { Name="election-sheet" };
        body.AddChild(binder);
        body.AddChild(spread);
        foreach (var vote in votes)
        {
            var result = vote.Outcome;
            binder.AddItem(MatchDate(result.ConcludedOn)+"   /   "+GovernanceLabel(result.Governance)+"   ·   "+CharacterName(result.LeaderId));
            binder.SetItemMetadata(binder.ItemCount-1,vote.Id.Value.ToString());
        }
        void ShowCount(int index)
        {
            ClearChildren(spread);
            var choice = votes[index];
            var result = choice.Outcome;
            if (result.Election is {} sheet)
            {
                var rows = sheet.Rank(result.Ballots);
                var reason = sheet.Rule(rows) switch
                {
                    ElectionRule.Authority => BiographyText("Tied vote. Decided by the authority of the supporters at the vote.",
                        "Голоса поровну. Решил авторитет сторонников на день выборов."),
                    ElectionRule.Incumbent => BiographyText("Votes and authority tied. The incumbent stayed.",
                        "Равны голоса и авторитет. Полномочия сохранил действующий руководитель."),
                    ElectionRule.RegisterOrder => BiographyText("Votes and authority tied. Decided by register order.",
                        "Равны голоса и авторитет. Решил порядок в реестре."),
                    _ => BiographyText("Most votes","Больше всего голосов")
                };
                var ruling = BoldLabel(spread,CharacterName(result.LeaderId)+"   /   "+reason,20,Burgundy);
                ruling.Name="election-rule";
                ruling.SetMeta("criterion",sheet.Rule(rows).ToString());
                foreach (var row in rows)
                {
                    var summary = CharacterName(row.Candidate)+"   ·   "+BiographyText("Votes ","Голосов ")+row.Votes+
                        BiographyText("   /   Authority ","   /   Авторитет сторонников ")+row.Authority;
                    OverviewLabel(spread,summary,18,Ink).Name="election-count-"+row.Candidate.Value.ToString("N");
                }
                var electors = result.Ballots.Select(b=>CharacterName(b.VoterId)+(b.Weight==1 ? "" : " × "+b.Weight));
                OverviewLabel(spread,BiographyText("Voters   /   ","Голосовали   /   ")+string.Join(", ",electors),17,MutedInk)
                    .Name="election-roll";
                if (sheet.Letters is {} letters)
                {
                    BoldLabel(spread,BiographyText("Signed recommendations","Подписанные рекомендации"),18,Burgundy);
                    foreach(var l in letters)
                    {
                        var letter=OverviewLabel(spread,LetterText(l),17,Ink);
                        letter.Name="election-letter-"+l.Speaker.Value.ToString("N");
                        var proof=new HFlowContainer();
                        spread.AddChild(proof);
                        foreach(var report in new[]{l.First,l.Last})
                        {
                            var work=_world.CommunityEvents.First(e=>e.Outcome?.HistoryId==report);
                            SeasonLink(proof,LongDate(work.EventDate),"shift-"+l.Speaker.Value.ToString("N")+"-"+report.Value.ToString("N"),()=>OpenArchiveRecord(report));
                        }
                    }
                }
            }
            else
            {
                var receipt = OverviewLabel(spread, DecisionMinutes(choice), 18, Ink);
                receipt.Name = "leadership-minutes";
                receipt.SetMeta("record", result.HistoryId.Value.ToString());
            }
            foreach (var attempt in choice.FailedAttempts)
                OverviewLabel(spread, RefusedTerms(attempt), 17, Burgundy);
            var links = new HFlowContainer();
            spread.AddChild(links);
            void Source(EventId id,string name,string en,string ru)
            {
                var source = RoomLink(links,BiographyText(en,ru),()=>OpenArchiveRecord(id));
                source.Name="election-"+name;
                source.SetMeta("record",id.Value.ToString());
            }
            Source(choice.OpenedHistoryId,"opened","Opening","Открытие");
            Source(result.HistoryId,"minutes","Minutes","Протокол");
            if (result.SuccessionHistoryId is {} transfer) Source(transfer,"handover","Handover","Передача полномочий");
            if (_simulator.ReadAwayHandover(choice.Id) is {} terms)
            {
                var chair = terms.Previous is {} prior
                    ? CharacterName(prior)+" → "+CharacterName(terms.Leader)
                    : CharacterName(terms.Leader);
                if (terms.ReturnedList.HasValue)
                    chair+=BiographyText(" · the council took back the away list"," · список выезда вернулся совету");
                if (terms.Paid.Count>0)
                    chair+=BiographyText(" · paid away bookings "," · оплаченные выезды ")+terms.Paid.Count+
                        "   /   "+Money(terms.Paid.Sum(p=>p.Cost));
                OverviewLabel(spread,chair,18,Ink).Name="election-commitments";
                var orders=new HFlowContainer();
                spread.AddChild(orders);
                foreach (var booking in terms.Paid)
                {
                    var game=_world.Fixtures.FirstOrDefault(f=>f.Id==booking.Fixture);
                    var title=BiographyText("Paid","Оплачено")+" "+Money(booking.Cost);
                    if (game!=null) title+=" · "+MatchDate(game.Date);
                    var payment=RoomLink(orders,title,()=>OpenArchiveRecord(booking.Receipt));
                    payment.Name="election-paid-"+booking.Fixture.Value.ToString("N");
                }
                if (terms.ReturnedList is {} filed)
                    Source(filed,"return","List returned","Возврат списка");
                if (_world.Career == null && group.Members.Count >= 4)
                    RoomLink(orders,BiographyText("Who has the list today","У кого список сегодня"),OpenTravelOffice)
                        .Name="election-review-list";
            }
        }
        binder.ItemSelected+=index=>ShowCount((int)index);
        ShowCount(0);
    }

    private string CouncilWork(WorkingGroupView group, PolicyDispute dispute)
    {
        if (!_russian) return $"{group.Label}: {string.Join(", ",group.Members.Select(CharacterName))}. {group.PoliticalNote}";
        var heading = group.Skill is {} skill ? LocalizedSkill(skill) :
            group.Kind==OrganizationFactionKind.Organizers ? "Организаторы" : "Ветераны";
        var line = heading+"   /   "+string.Join(", ",group.Members.Select(CharacterName));
        if (dispute==null) return line;
        var positions = group.Members.Select(id=>dispute.DeclaredStances.FirstOrDefault(x=>x.CharacterId==id)?.Position).ToList();
        return line+"   ·   за "+positions.Count(x=>x==PolicyPosition.For)+", против "+positions.Count(x=>x==PolicyPosition.Against)+
            ", не определились "+positions.Count(x=>x==PolicyPosition.Uncommitted)+", без заявления "+positions.Count(x=>x==null);
    }

    private string CandidateStatement(LeadershipCandidateView candidate, PolicyDispute dispute)
    {
        if (!_russian) return candidate.Platform+" "+string.Join(" ",candidate.Grounds);
        var position = dispute?.DeclaredStances.FirstOrDefault(x=>x.CharacterId==candidate.Id)?.Position;
        var platform = position switch
        {
            null => CouncilCopy(candidate.Platform),
            PolicyPosition.Uncommitted => "Позиция ещё не определена.",
            _ => PolicyPositionTitle(dispute.PolicyId,position.Value,dispute.Label(position.Value))+"."
        };
        var grounds = candidate.Regard.Select(edge=>CharacterName(edge.From)+(edge.Trust switch
        {
            >=40 => " доверяет", >=20 => " относится положительно", >-20 => " — знакомство", _ => " относится настороженно"
        })).ToArray();
        return platform+" "+(grounds.Length==0 ? "Отношение других участников неизвестно." :
            "Известные связи   /   "+string.Join(", ",grounds)+".")+(candidate.Challenger ? " Инициатор пересмотра." : "");
    }

    private void RefreshLeadership()
    {
        var organization = GetSelectedOrganization();
        var view = _simulator.ViewLeadership(organization.Id);
        var lines = new List<string> { organization.LeaderId is { } leaderId
            ? Ui("assembly-office", CharacterName(leaderId), organization.LeadershipConfidence) : Ui("assembly-vacant") };
        if (view.Open?.Summary.Contains(view.Deciders, StringComparison.Ordinal) != true)
            lines.Add(Ui("assembly-who-decides", DecidersText(organization, view.Deciders)));
        if (_world.LeadershipDecisions.LastOrDefault(d => d.OrganizationId == organization.Id) is { Outcome: { } latest } vote
            && latest.LeaderId == organization.LeaderId && _world.CurrentDate.Year - latest.ConcludedOn.Year <= 1
            && _world.History.LastOrDefault(h => h.Type is TravelMandate.Renewal or TravelMandate.Exits
                && h.RelatedEntityIds.ElementAt(2) == vote.Id.Value) is { } promise)
        {
            var review = _world.History.LastOrDefault(h => h.Type is TravelMandate.Kept or TravelMandate.Missed
                && h.RelatedEntityIds.ElementAt(1) == promise.Id.Value);
            lines.Add(TravelMandateText(review ?? promise));
        }
        SetAvailability(_reviewButton, CouncilCopy(view.CallUnavailableReason));
        _reviewButton.Visible = view.Open is null && !_reviewButton.Disabled;
        _leadershipControls.Visible = view.Open is not null;
        var minutes = _leadershipSheet.GetParent();
        var place = view.Open is null ? 2 : 1;
        if (_leadershipSheet.GetIndex() != place) minutes.MoveChild(_leadershipSheet, place);
        ClearChildren(_leadershipCandidates);

        if (view.Open is { } open)
        {
            OpenAssemblyAdministration();
            var opening = OverviewLabel(_leadershipCandidates, _russian
                ? GovernanceLabel(organization.Governance) + "   /   " + DecidersText(organization, view.Deciders) : open.Summary, 21, Ink);
            opening.TooltipText = opening.Text;
            var candidatesRow = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _leadershipCandidates.AddChild(candidatesRow);
            var dispute = _simulator.OpenDispute(organization.Id);
            foreach (var candidate in open.Candidates)
            {
                var candidateSheet = new VBoxContainer { CustomMinimumSize = new Vector2(280, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill };
                candidatesRow.AddChild(candidateSheet);
                var head = Columns(candidateSheet);
                AddSupporterMark(head, candidate.Id, 58);
                var identity = ColumnBody(head);
                EditorialLabel(identity, CharacterName(candidate.Id), 23, candidate.IsIncumbent ? Burgundy : Ink);
                Rule(candidateSheet, RuleInk, 1);
                OverviewLabel(identity, BiographyText("Authority ", "Авторитет ") + candidate.Authority
                    + (candidate.IsIncumbent ? BiographyText(" · in office", " · руководитель") : ""), 18, MutedInk);
                OverviewLabel(candidateSheet, CandidateStatement(candidate,dispute), 19, Ink);
            }
            foreach (var approach in open.Approaches)
                OverviewLabel(_leadershipCandidates, ApproachCaption(approach), 18, Ink);
            if (_simulator.OpenLeadershipDecision(organization.Id) is { } pending && pending.Id == open.Id)
                foreach (var refused in pending.FailedAttempts)
                    OverviewLabel(_leadershipCandidates, RefusedTerms(refused), 20, Burgundy);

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

            Fill(_termsLeaderSelector, open.Candidates.Select(candidate => (CharacterName(candidate.Id), candidate.Id.Value.ToString())), _termsLeaderId?.Value.ToString());
            var positions = new List<(string, string)> { (BiographyText("None", "Без обязательств"), string.Empty) };
            if (open.PolicyCommitmentAvailable && dispute is not null)
            {
                positions.Add((PolicyPositionTitle(dispute.PolicyId, PolicyPosition.For, dispute.ForLabel), PolicyPosition.For.ToString()));
                positions.Add((PolicyPositionTitle(dispute.PolicyId, PolicyPosition.Against, dispute.AgainstLabel), PolicyPosition.Against.ToString()));
            }
            Fill(_termsPolicySelector, positions, _termsPolicy?.ToString() ?? string.Empty);
            Fill(_termsRoleSelector, new[] { (BiographyText("Nobody", "Никому"), string.Empty) }.Concat(open.RoleOfferCandidates.Select(id => (CharacterName(id), id.Value.ToString()))),
                _termsRoleId?.Value.ToString() ?? string.Empty);

            ClearChildren(_ballotBoxes);
            foreach (var candidate in open.Candidates)
            {
                var id = candidate.Id;
                var box = new CheckBox { Name="election-name-"+id.Value.ToString("N"), Text = CharacterName(candidate.Id), ButtonPressed = _ballot.Contains(id) };
                box.Toggled += pressed =>
                {
                    if (pressed) _ballot.Add(id); else _ballot.Remove(id);
                    RefreshLeadershipPreviews();
                };
                _ballotBoxes.AddChild(box);
            }
            RefreshLeadershipPreviews();
        }
        else _shownDecisionId = null;

        if (view.Open!=null && organization.LeaderId==null)
            lines.Add(BiographyText("Office vacant. Only this review can fill it. No unilateral appointment.",
                "Должность свободна. Пока идёт рассмотрение, единоличное назначение закрыто."));
        PrintElectionBook(organization);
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
        SetAvailability(_decideButton, CouncilCopy(byOffice.UnavailableReason));
        SetAvailability(_negotiateButton, CouncilCopy(negotiated.UnavailableReason));
        var lines = new List<string>();
        if (byOffice.UnavailableReason is null)
        {
            lines.Add(BiographyText($"By office (concessions do not apply): {byOffice.Summary}",
                $"Назначение без голосования · {CharacterName(terms.CandidateId)}. Вступает в силу сразу, без уступок."));
            lines.AddRange(PredictionLines(byOffice, LeadershipApproach.DecideByOffice));
        }
        lines.Add(BiographyText("Negotiation · ", "Переговоры · ") + (negotiated.UnavailableReason is { } reason ? CouncilCopy(reason) : SettlementForecast(organization, terms, negotiated)));
        lines.AddRange(PredictionLines(negotiated, LeadershipApproach.Negotiate));
        if (negotiated.UnavailableReason is null && organization.LeaderId is not null)
        {
            var trust = organization.LeadershipConfidence;
            var after = Math.Max(0, trust - GovernancePolicy.FailedNegotiationConfidenceCost);
            lines.Insert(0, BiographyText($"If rejected   /   leadership confidence {trust} → {after}",
                $"При отказе   /   доверие к руководству {trust} → {after}"));
        }
        _settlementPreview.Text = string.Join("\n", lines);

        var vote = _simulator.PreviewLeadershipVote(organization.Id, CurrentBallot());
        SetAvailability(_voteButton, CouncilCopy(vote.UnavailableReason));
        _votePreview.Text = vote.UnavailableReason is { } blocked
            ? CouncilCopy(blocked)
            : VoteForecast(organization, vote) + "\n" + string.Join("\n", PredictionLines(vote, LeadershipApproach.Vote));
        if (vote.Letters.Count>0)
            _votePreview.Text+="\n"+BiographyText("After two shared shifts · trusted colleagues can sway a close vote.",
                "После двух общих смен · доверие к коллеге может решить исход близкого голосования.")+
                "\n"+string.Join("\n",vote.Letters.Select(LetterText));
        _votePreview.SetMeta("letters",vote.Letters.Count);
        if (vote.UnavailableReason==null && _simulator.TravelDelegate(organization.Id) is {} agent &&
            CurrentBallot().Contains(agent) && _simulator.ReturnsTravelList(organization.Id,agent))
            _votePreview.Text+="\n"+BiographyText(
                $"If {CharacterName(agent)} takes office, the away list returns to council. Paid bookings stand.",
                $"Если победит {CharacterName(agent)}, список выезда вернётся совету. Бронь останется в силе.");
        if (vote.UnavailableReason == null && _simulator.OpenDispute(organization.Id) == null &&
            CurrentBallot().Any(id => _simulator.PublicDifference(organization.Id, id)))
            _votePreview.Text += "\n" + BiographyText(
                "Campaigning divides the ballot. A close vote can turn on a public position or a trusted colleague.",
                "В списке есть несогласные с группой по вопросу обращений. При близких шансах могут решить позиция кандидата или личное доверие.");
    }

    private void DecideLeadership() => RunLeadership(() =>
    {
        var organization = GetSelectedOrganization();
        _simulator.Execute(new DecideLeadershipByOfficeCommand(organization.Id, CurrentTerms().CandidateId));
        return BiographyText("Appointment recorded · ", "Назначение внесено в протокол · ") + CharacterName(CurrentTerms().CandidateId);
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
        return BiographyText("Votes counted. See the filed result.","Голоса подсчитаны. Итог внесён в протокол.");
    });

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
            var reason = CouncilCopy(exception.Message);
            var rejection = BiographyText("Action rejected. The leadership is unchanged.",
                "Решение отклонено. Руководство осталось прежним.");
            ShowError(_leadershipError, _russian && reason == exception.Message ? rejection : reason);
            _statusLabel.Text = rejection;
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
