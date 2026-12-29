using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private FoldableContainer _organizationRegister;
    private VBoxContainer _registerSheet;
    private int _registerPage;
    private CharacterId? _registerMember;
    private OrganizationId? _registerOwner;
    private bool _registerOpen;

    private async void OpenTravelOffice()
    {
        CloseReading();
        _organizationRegister.Folded = false;
        SelectRegisterPage(1);
        // Review the current duty without putting Enter on an appointment.
        var target = _registerSheet.FindChild("office-candidates",true,false) as Control ??
            _registerSheet.FindChild("office-contact",true,false) as Control ??
            _registerSheet.FindChild("office-mandate",true,false) as Control;
        if (target is null) return;
        target.FocusMode = Control.FocusModeEnum.All;
        target.GrabFocus();
        // The register is measured after the ballot page releases its space.
        // Leave the reader alone if they already chose a different control.
        for (var frame=0; frame<3; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!IsInstanceValid(target) || !target.HasFocus() || !target.IsVisibleInTree()) return;
        }
        _campaignScroll.ScrollVertical += Mathf.RoundToInt(target.GlobalPosition.Y-_campaignScroll.GlobalPosition.Y)-64;
    }

    private readonly List<Button> _registerTabs = new();

    private void SelectRegisterPage(int page)
    {
        _registerPage = page;
        for (var index = 0; index < _registerTabs.Count; index++)
            _registerTabs[index].SetPressedNoSignal(index == page);
        RefreshOrganizationRegister();
    }

    private void BuildOrganizationRegister(VBoxContainer room)
    {
        _organizationRegister = new FoldableContainer
        {
            Name = "group-register", Title = BiographyText("Group register", "Книга группы"), Folded = !_registerOpen
        };
        StyleRegisterCover(_organizationRegister);
        room.AddChild(_organizationRegister);
        var leaf = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _organizationRegister.AddChild(leaf);
        var tabs = new HFlowContainer();
        leaf.AddChild(tabs);
        var labels = new[] { BiographyText("Identity", "Устав"), BiographyText("Membership", "Состав"), BiographyText("Inventory", "Опись") };
        _registerTabs.Clear();
        for (var index = 0; index < labels.Length; index++)
        {
            var page = index;
            var tab = AddButton(tabs, labels[page], () => SelectRegisterPage(page));
            tab.Name = $"group-register-page-{index}";
            tab.ToggleMode = true;
            tab.SetPressedNoSignal(page == _registerPage);
            _registerTabs.Add(tab);
        }
        _registerSheet = DocumentSurface(leaf, "material_paper", new Color("e9e2d2"), 1f, 20, 15);
        _registerSheet.Name = "group-register-sheet";
        _organizationRegister.FoldingChanged += folded =>
        {
            _registerOpen = !folded;
            if (!folded) RefreshOrganizationRegister(opening: true);
        };
    }

    private void RefreshOrganizationRegister(bool opening = false)
    {
        if (_organizationRegister is null || _world.SelectedOrganizationId is null) return;
        var group = GetSelectedOrganization();
        if (!opening && _organizationRegister.Folded && _registerSheet.GetChildCount() > 0 && _registerOwner == group.Id) return;
        if (group.Id != _registerOwner)
        {
            _registerOwner = group.Id;
            _registerMember = null;
        }
        ClearChildren(_registerSheet);
        switch (_registerPage)
        {
            case 1: RegisterMembership(group); break;
            case 2: RegisterInventory(group); break;
            default:
                var club = _world.Clubs[group.ClubId];
                var spread = Columns(_registerSheet, 14);
                var jacket = MemberPrint(spread, "charter-print", PhaseSixArt.Environment("meeting-room"),
                    GovernanceLabel(group.Governance), group.Name, 254, 40, .9f);
                var crest = Columns(jacket, 12);
                ClubPrint(crest, club, 47);
                var clubName = BoldLabel(crest, club.Name, 22, Sheet);
                clubName.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                clubName.VerticalAlignment = VerticalAlignment.Center;
                var terms = DocumentSurface(spread, "document", Sheet, 1.4f);
                FieldLine(terms, BiographyText("Home", "Место"), AtlasCityLabel(group.Locality ?? club.City));
                if (!string.IsNullOrEmpty(group.Seat)) FieldLine(terms, BiographyText("Meeting place", "Место встреч"), MeetingPlaceText(group.Seat));
                if (group.LeaderId is { } leader) FieldLine(terms, BiographyText("Holds office", "Руководитель"), CharacterName(leader));
                StandAbout(terms, group, false);
                RegisterOrigins(terms,group);
                ShowAnniversary(terms,group);
                if(_simulator.LatestVacancyBallot(group.Id) is { } handover)
                {
                    var former=CharacterName(handover.Predecessor);
                    var count=handover.Candidates.Length;
                    var record=BiographyText($"Previous leader · {former}   /   {count} candidates",
                        $"Предыдущий руководитель · {former}   /   Кандидатов {count}");
                    var total=handover.Result.Governance==GovernanceKind.SingleLeader
                        ? BiographyText($"Weighted votes · {handover.Support} of {handover.Cast}",
                            $"С учётом веса голосов · {handover.Support} из {handover.Cast}")
                        : BiographyText($"Votes for · {handover.Support} of {handover.Cast}",
                            $"Голосов за · {handover.Support} из {handover.Cast}");
                    if(handover.Candidates.Any(candidate=>candidate!=handover.Result.LeaderId &&
                        handover.Result.Ballots.Where(b=>b.ChoiceId==candidate).Sum(b=>b.Weight)==handover.Support))
                        total+=BiographyText(" · tied vote"," · поровну");
                    var label=OverviewLabel(terms,record+"\n"+MatchDate(handover.Result.ConcludedOn)+"   /   "+total,17,Ink);
                    label.Name="office-handover";
                    label.TooltipText=string.Join("\n",handover.Candidates.Select(candidate=>
                        CharacterName(candidate)+"   /   "+handover.Result.Ballots.Where(b=>b.ChoiceId==candidate).Sum(b=>b.Weight)));
                    label.MouseFilter=Control.MouseFilterEnum.Pass;
                }
                foreach(var duty in _simulator.GroupRelief(group.Id))
                {
                    var title=duty.Stage switch
                    {
                        ResidentCover.Worked=>BiographyText("Shift completed","Смена отработана"),
                        ResidentCover.Released=>BiographyText("Shift cancelled","Смена отменена"),
                        _=>BiographyText("Booked for work","Назначена смена")
                    };
                    OverviewLabel(terms,MatchDate(duty.Due)+"   /   "+CharacterName(duty.Person)+" · "+title,17,Ink)
                        .Name="group-shift-"+duty.Person.Value.ToString("N");
                }
                Rule(terms, RuleInk, 1);
                foreach (var principle in group.Principles)
                {
                    var policy = GovernancePolicy.PilotPolicies.FirstOrDefault(p =>
                        p.ForPrinciple == principle || p.AgainstPrinciple == principle);
                    var text = policy == null ? RegionalPrinciples.Render(principle,_russian)
                        : PolicyPositionTitle(policy.Id, policy.ForPrinciple == principle
                            ? PolicyPosition.For : PolicyPosition.Against, principle);
                    OverviewLabel(terms, text, 19, Ink);
                }
                break;
        }
    }

    private void StandAbout(VBoxContainer sheet, Organization group, bool outside)
    {
        var row = _simulator.IntroduceStand(group.Id);
        string T(string en, string ru) => BiographyText(en, ru);
        var title = row.Form switch
        {
            StandForm.Overseas => T("Overseas branch", "Зарубежное отделение"),
            StandForm.Branch => T("Local branch", "Местное отделение"),
            StandForm.Independent => T("Independent group", "Самостоятельная группа"),
            StandForm.Registered => T("New association", "Новое объединение"),
            StandForm.Closed => T("Former group", "Бывшая группа"),
            _ => GovernanceLabel(group.Governance)
        };
        var facts = new List<string> { title };
        if (row.Form is StandForm.Branch or StandForm.Overseas or StandForm.Independent &&
            row.Parent is { } parent && _world.Organizations.TryGetValue(parent, out var from))
            facts.Add((row.Independent == null ? "" : T("formerly with ", "ранее в составе ")) + from.Name);
        if (row.Founded is { } birth)
            facts.Add(T("founded ", "основана ") + MatchDate(birth));
        else if (row.Charter is { } charter)
            facts.Add(T("charter of ", "устав от ") + MatchDate(charter));
        else facts.Add(T("founding year unrecorded", "год основания не указан"));
        if (row.Independent is { } split) facts.Add(T("independent since ", "отделение от ") + MatchDate(split));
        if (row.Activity is { } state && row.Form != StandForm.Overseas)
            facts.Add(TerracePresentation.StandTitle(state, _russian));
        if (outside && group.Seat is { Length: > 0 } place) facts.Add(MeetingPlaceText(place));
        OverviewLabel(sheet, string.Join("   /   ", facts), 18, Burgundy)
            .Name = outside ? "career-group-profile" : "register-group-profile";

        var work = new List<string>();
        if (_world.LocalCharterOf(group.Id) is { } charterText)
            work.Add(T("Founding purpose · ", "При основании · ") + T(charterText.English, charterText.Russian));
        if (outside && row.Principle != null) work.Add(RegionalPrinciples.Render(row.Principle, _russian));
        if (row.Home + row.Away + row.Completed > 0)
            work.Add(T($"Last 365 days · home {row.Home} · away {row.Away} · events {row.Completed}",
                $"За год · дома {row.Home} · выезды {row.Away} · встречи {row.Completed}"));
        if (row.Latest is { } latest && row.LatestOn is { } day)
            work.Add(OverviewDate(day) + " · " + CommunityEventName(latest));
        if (work.Count > 0) OverviewLabel(sheet, string.Join("   /   ", work), 18, Ink)
            .Name = outside ? "career-group-work" : "register-group-work";
        if (row.Form != StandForm.Closed && _world.LatestProgrammeOrder(group.Id) is { } order &&
            (order.Answer == null || order.Answer.Booking != null && order.Day >= _world.CurrentDate))
        {
            var goal = order.Answer == null ? T("Proposed", "Предложение") : T("On the programme", "В программе");
            OverviewLabel(sheet, goal + " · " + MatchDate(order.Day) + " · " + CommunityEventName(order.Kind), 18, Burgundy)
                .Name = outside ? "career-programme-goal" : "register-programme-goal";
        }
        if (row.Form != StandForm.Closed) StandingGoal(sheet, group, outside);
        if (!outside || row.Form == StandForm.Closed) return;
        var source = group.Governance switch
        {
            GovernanceKind.SingleLeader => T("the leader", "руководителя"),
            GovernanceKind.CollectiveCouncil => T("a council member", "члена совета"),
            _ => T("a full member", "полноправного участника")
        };
        var ask = row.Entry == null
            ? T($"Apply and ask {source} to vouch, or join a trial after applying.",
                $"Подайте заявку и попросите поручиться {source} или пройдите пробу после подачи.")
            : T("See the current terms below.", "Условия приёма ниже.");
        OverviewLabel(sheet, T("Meet a member before joining · 2h. ", "Можно познакомиться до вступления · 2 ч. ") + ask, 18, Ink)
            .Name = "career-group-contact";
    }

    private void StandingGoal(VBoxContainer sheet, Organization group, bool outside)
    {
        string T(string en, string ru) => BiographyText(en, ru);
        var today = _world.CurrentDate;
        var school = _world.SchoolAt(group.Id, today);
        if (school != null)
        {
            var next = school.FollowUp(_world, today);
            var project = CommunityEventName(school.Kind);
            var heading = next == null
                ? T("Year goal · train another organizer", "Цель на год · подготовить второго организатора")
                : T("Year goal met · second organizer trained", "Цель года выполнена · подготовлен второй организатор");
            var report = heading + "\n" + project + " · " + T("through ", "до ") + MatchDate(school.Until());
            if (!outside && _simulator.IsPlayerControlled(group.Id))
            {
                report += "\n" + CharacterName(school.Tutor) + " → " + CharacterName(school.Learner) +
                    " · " + CrewTitle(school.Task) + " · " + MatchDate(school.Started);
                if (next != null)
                    report += " / " + MatchDate(next.Meeting.EventDate) + "\n" +
                        T("The learner can now be considered for a booking in this programme.",
                            "Участнику можно поручить бронь для этой программы при наличии свободного времени.");
                else
                    report += "\n" + T("Repeat from ", "Повторить с ") + MatchDate(school.Earliest()) + " · " +
                        T("same duty for the tutor, learner attending without a shift.",
                            "наставник на той же смене, ученик присутствует без отдельного поручения.");
            }
            OverviewLabel(sheet, report, 18, Burgundy).Name = outside ? "career-school" : "register-school";
            return;
        }

        if (outside || !_simulator.IsPlayerControlled(group.Id)) return;
        var offers = _simulator.SchoolOffers(group.Id);
        if (offers.Count == 0) return;
        var choose = new OptionButton { Name = "school-pair", FitToLongestItem = false, ClipText = true };
        foreach (var o in offers)
            choose.AddItem($"{CharacterName(o.Tutor)} → {CharacterName(o.Learner)} · {CrewTitle(o.Task)}");
        sheet.AddChild(choose);
        choose.Visible = offers.Count > 1;
        var detail = OverviewLabel(sheet, string.Empty, 18, Ink);
        detail.Name = "school-terms";
        void Terms(long choice)
        {
            var o = offers[(int)choice];
            detail.Text = CommunityEventName(o.Kind) + " · " + MatchDate(o.Started) + "\n" +
                CharacterName(o.Tutor) + " → " + CharacterName(o.Learner) + " · " + CrewTitle(o.Task) + "\n" +
                T("Repeat from ", "Повторить с ") + MatchDate(o.Earliest()) + T(" through ", " до ") + MatchDate(o.Until()) +
                T(". Same tutor on duty, learner attending without a shift. The learner can then take booking requests for this programme until the deadline. No automatic charge.",
                    ". Наставник на той же смене, ученик присутствует без поручения. До конца срока ученику можно будет поручать бронь этой программы. Деньги не списываются.");
        }
        choose.ItemSelected += Terms;
        Terms(0);
        RoomLink(sheet, T("Adopt a year goal · train an organizer", "Цель на год · подготовить организатора"), () =>
        {
            var pair = offers[choose.Selected];
            RunCultureAction(() =>
            {
                _simulator.StartSchool(pair);
                return T("Goal entered in the register", "Цель внесена в книгу группы");
            });
        }).Name = "school-choose";
    }

    private void RegisterMembership(Organization group)
    {
        var current = group.Members.Where(member => WorldState.IsCurrentMember(member.Value))
            .OrderBy(member => _world.Characters[member.Key].Name, StringComparer.Ordinal).ToList();
        var retired = group.Members.Count - current.Count;
        GroupColours(_registerSheet, group, "register-members-knit", BiographyText("Membership register", "Книга состава"));
        OverviewLabel(_registerSheet, BiographyText($"{current.Count} current · {retired} other registrations",
            $"В составе: {current.Count} · прочих записей: {retired}"), 17, MutedInk);
        OfficeRegister(_registerSheet,group);
        if (current.Count == 0) return;
        var namesakes = current.GroupBy(entry => _world.Characters[entry.Key].Name, StringComparer.OrdinalIgnoreCase)
            .Where(same => same.Count() > 1).SelectMany(same => same).Select(entry => entry.Key).ToHashSet();
        var selected = Math.Max(0, current.FindIndex(member => member.Key == _registerMember));
        var member = _world.Characters[current[selected].Key];
        _registerMember = member.Id;
        var spread = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 20);
        _registerSheet.AddChild(spread);
        var index = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddChild(index);
        var search = new LineEdit
        {
            Name = "group-register-search", Visible = current.Count > 8, ClearButtonEnabled = true,
            PlaceholderText = BiographyText("Find a member", "Найти участника"),
            AccessibilityName = BiographyText("Filter register by name", "Фильтр состава по имени")
        };
        index.AddChild(search);
        var concerns = _world.History.Where(h => SeasonOffice.IsReview(h.Type) && h.RelatedEntityIds.First() == group.Id.Value
                && h.RestrictedTo?.Contains(group.Id) == true)
            .GroupBy(h => new CharacterId(h.RelatedEntityIds.ElementAt(1))).Select(g => g.Last())
            .Where(h => h.Type is SeasonOffice.Dispute or SeasonOffice.Leave)
            .ToDictionary(h => new CharacterId(h.RelatedEntityIds.ElementAt(1)));
        var cases = current.Where(m => concerns.ContainsKey(m.Key)).ToList();
        bool onlyConcerns = false;
        Button showCases = null;
        if (cases.Count > 0)
        {
            var paused = cases.Count(k => concerns[k.Key].Type == SeasonOffice.Leave);
            var active = cases.Count - paused;
            showCases = new Button
            {
                Name = "office-request-filter", ToggleMode = true,
                Text = BiographyText($"Away requests · {active}   /   On a break · {paused}",
                    $"Обращения по местам · {active}   /   Перерыв · {paused}"),
                TooltipText = BiographyText("Filter members with unresolved travel issues", "Показать участников с проблемами на выездах"),
                ThemeTypeVariation = TerraceDesign.PaperLink, SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
                MouseDefaultCursorShape = CursorShape.PointingHand
            };
            index.AddChild(showCases);
            showCases.SetMeta("requests", active);
            showCases.SetMeta("paused", paused);
        }
        var list = NewList(175);
        list.Name = "group-register-members";
        list.CustomMinimumSize = new Vector2(220, 175);
        list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        list.SizeFlagsVertical = SizeFlags.ExpandFill;
        index.AddChild(list);
        list.FixedIconSize = new Vector2I(56, 56);
        RegisterEndKeys(list);
        var matches = new List<int>();
        var dossier = new VBoxContainer { Name = "group-register-profile", SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 2 };
        spread.AddChild(dossier);
        void ShowMember(int row)
        {
            var chosen = current[row];
            var person = _world.Characters[chosen.Key];
            _registerMember = person.Id;
            ClearChildren(dossier);
            var head = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            dossier.AddChild(head);
            var file = DocumentSurface(head, "membership_card", new Color("e3d8c0"), .55f, 15, 12);
            var print = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
            file.AddChild(print);
            AddCareerPortrait(print, person, 160);
            var pictured = DesignKitPreview.Portrait(person.Id, _world) != null;
            if (ChosenIllustration(person.Id) is { } art && (SupporterRegister.Find(person.Id)?.Illustration!=null ||
                IllustrationPhoto(person.Id)!=null))
            {
                pictured=IllustrationPhoto(person.Id)!=null;
                var credit = OverviewLabel(file, pictured
                    ? BiographyText($"Illustration · P-{art.Number:D3}", $"Иллюстрация · P-{art.Number:D3}")
                    : BiographyText("Initials", "Инициалы"), 16, MutedInk);
                credit.Name = "member-portrait-credit";
                credit.HorizontalAlignment = HorizontalAlignment.Center;
                credit.TooltipText = pictured
                    ? BiographyText("TERRACE · Fictional portrait. It does not indicate citizenship or ancestry.",
                        "TERRACE · Вымышленный портрет. По нему нельзя судить о гражданстве или происхождении.")
                    : BiographyText($"Local illustration P-{art.Number:D3} unavailable.",
                        $"Локальная иллюстрация P-{art.Number:D3} недоступна.");
                credit.MouseFilter = MouseFilterEnum.Pass;
            }
            else if (pictured)
                OverviewLabel(file, SupporterRegister.IntakeYear(person.Id) is int intake
                    ? BiographyText($"Intake file · {intake}", $"Набор · {intake}")
                    : SupporterRegister.IsEarlierFile(person.Id)
                        ? BiographyText("Earlier portrait · undated", "Раннее фото без даты")
                        : BiographyText("File photograph", "Фото из личного дела"), 16, MutedInk)
                    .HorizontalAlignment = HorizontalAlignment.Center;
            var affinity = _world.Clubs[WorldState.IsCurrentMember(chosen.Value) ? _world.PrimaryClub(person.Id) : person.ClubAffinity];
            var home = BoldLabel(file, affinity.Name, 19, Ink);
            home.HorizontalAlignment = HorizontalAlignment.Center;
            OverviewLabel(file, AtlasCityLabel(person.Locality ?? affinity.City), 17, MutedInk).HorizontalAlignment = HorizontalAlignment.Center;
            var age = person.Age(_world.CurrentDate);
            var years = OverviewLabel(file, BiographyText($"Age  {age}", $"Возраст  {age}"), 17, Ink);
            years.AddThemeFontOverride("font", _figureFont);
            var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            head.AddChild(text);
            var stamp = new HBoxContainer();
            text.AddChild(stamp);
            ClubPrint(stamp, affinity, 48);
            var status = BoldLabel(stamp, MembershipStatusLabel(chosen.Value).ToUpper(UiCulture), 17, Burgundy);
            status.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            status.VerticalAlignment = VerticalAlignment.Center;
            Rule(text, RuleInk, 1);
            EditorialLabel(text, person.Name, 36, Ink);
            var office = group.LeaderId == person.Id;
            if (office) BoldLabel(text, BiographyText("Group leader", "Руководитель группы"), 19, Burgundy);
            OverviewLabel(text, LongDate(person.BirthDate), 17, MutedInk);
            if (person.Skills.Count > 0)
            {
                var work = person.Skills.OrderBy(skill => skill).Select(skill => skill switch
                {
                    CharacterSkill.Logistics => BiographyText("Logistics", "Логистика"),
                    CharacterSkill.Finance => BiographyText("Finance", "Финансы"),
                    CharacterSkill.Mentorship => BiographyText("Mentoring", "Наставничество"),
                    CharacterSkill.Strategy => BiographyText("Strategy", "Стратегия"),
                    CharacterSkill.CommunityWork => BiographyText("Community work", "Работа с людьми"),
                    _ => BiographyText("Culture", "Культура")
                });
                OverviewLabel(text, string.Join("  /  ", work), 18, Ink).Name = "member-skills";
            }
            if(MemberShift(group.Id,person.Id) is {} volunteer)
            {
                OverviewLabel(text,volunteer.Text,18,Ink).Name="member-shifts";
                RoomLink(text,BiographyText("Shift record","Запись о смене"),
                    ()=>OpenArchiveRecord(volunteer.Source)).Name="member-shift-entry";
            }
            if (MemberIntroduction(person.Id) is { Length: >0 } spoken)
                OverviewLabel(text,spoken,18,Burgundy).Name="member-introduction";
            else
                OverviewLabel(text,BiographyText("No public introduction","Нет открытых сведений о себе"),17,MutedInk).Name="member-unspecified";
            foreach (var statement in _simulator.DeclarationsOf(group.Id,person.Id))
            {
                string Label(PolicyPosition position)=>position==PolicyPosition.Uncommitted
                    ? BiographyText("Undecided","Пока не определился")
                    : PolicyPositionTitle(statement.Policy,position,string.Empty);
                Rule(text,RuleInk,1);
                var title=PolicyTitle(statement.Policy,string.Empty);
                BoldLabel(text,title,17,Ink);
                OverviewLabel(text,MatchDate(statement.DeclaredOn)+BiographyText(" · member · "," · участник · ")+
                    Label(statement.Said),17,Ink).Name="member-said-"+statement.Policy;
                OverviewLabel(text,MatchDate(statement.SettledOn)+BiographyText(" · decision · "," · решение · ")+
                    Label(statement.Decision),17,Burgundy).Name="member-rule-"+statement.Policy;
                RoomLink(text,Ui("assembly-open-minutes"),()=>OpenArchiveRecord(statement.Minutes))
                    .Name="member-minutes-"+statement.Policy;
            }
            if (IndependentRole.Find(_world,group.Id,person.Id) is { } role)
            {
                var days = role.Practice(_world);
                var proof = days.Length==2 ? role.Receipt(days) : role.Receipt();
                Rule(text,RuleInk,1);
                OverviewLabel(text,RoleProgress(role),18,Ink).Name="member-practice";
                RoomLink(text,days.Length==2 ? BiographyText("Both fixtures","Оба матча") :
                    BiographyText("The original choice","Запись о выборе"),()=>OpenArchiveRecord(proof.Id)).Name="member-practice-source";
                AddPracticeConversation(text,role);
            }
            if (_simulator.LatestService(group.Id,person.Id) is { } rotaEntry)
                FieldLine(dossier, MatchDate(rotaEntry.Date), OfficeText(rotaEntry));
            if (concerns.TryGetValue(person.Id, out var issue))
            {
                var season = new SeasonId(issue.RelatedEntityIds.ElementAt(2));
                var review = _simulator.TravelReviews(group.Id, season).GetValueOrDefault(person.Id);
                if (review.LastShort is { } proof)
                {
                    var detail = BiographyText(
                        $"Trips that season · {review.Visits}   /   Paid places missed · {review.Missed}   /   Seasons short in five · {review.UnservedSeasons}",
                        $"Выезды за сезон · {review.Visits}   /   Мест не подтвердили · {review.Missed}   /   Сезонов с нехваткой мест из пяти · {review.UnservedSeasons}");
                    var receipt = RoomLink(dossier, detail, () => OpenArchiveRecord(proof));
                    receipt.Name = "office-request-proof";
                    receipt.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                    receipt.Alignment = HorizontalAlignment.Left;
                    receipt.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                    receipt.SetMeta("member", person.Id.Value.ToString());
                    receipt.SetMeta("visits", review.Visits);
                    receipt.SetMeta("missed", review.Missed);
                    receipt.SetMeta("seasons", review.UnservedSeasons);
                    var recovery = issue.Type == SeasonOffice.Leave
                        ? BiographyText("A return needs group activity and a trusted friend, full attendance on two or more trips, or enough regulars able to share their turns.",
                            "Для возвращения нужны общие дела и поддержка друга, два или больше выездов полным составом либо возможность делить места по очереди.")
                        : BiographyText("Check the crew on the next two away trips. Another season with more missed places than journeys can lead to a break.",
                            "Проверьте состав дежурных на двух ближайших выездах. Если сорванных мест снова будет больше, чем поездок, участник может взять перерыв.");
                    OverviewLabel(dossier, recovery, 18, Ink).Name = "office-request-help";
                }
            }
            if (person.SteppedBackOn is { } retiredOn)
                FieldLine(dossier, BiographyText("Stepped back", "Оставил должности"), MatchDate(retiredOn));
            var admission = _world.MembershipCandidacies.LastOrDefault(bid => bid.OrganizationId == group.Id &&
                bid.CharacterId == person.Id && bid.AdmittedBy != null);
            if (admission?.ResolvedOn is { } joined)
                FieldLine(dossier, BiographyText("Admitted", "Принятие"), LongDate(joined));
            var appearances = _world.PassportStamps.Where(s => s.CharacterId == person.Id && s.OrganizationId == group.Id)
                .OrderByDescending(s => s.Date).ToArray();
            if (appearances.Length > 0)
            {
                var trips = appearances.Count(stamp => stamp.Venue == MatchdayVenue.Away);
                var first = appearances[^1].Date;
                var recent = appearances[0].Date;
                var line = BoldLabel(text, BiographyText($"Away trips  {trips} / {appearances.Length}",
                    $"Выезды  {trips} / {appearances.Length}"), 19, Burgundy);
                line.Name = "member-journeys";
                line.AddThemeFontOverride("font", _figureFont);
                OverviewLabel(text, first == recent ? MatchDate(first) : MatchDate(first) + " — " + MatchDate(recent), 17, MutedInk);
            }
            var grounds = appearances.GroupBy(s => (s.Ground, s.City)).ToList();
            if (grounds.Count > 0)
            {
                var marks = new HFlowContainer { Name = "member-ground-stubs" };
                dossier.AddChild(marks);
                foreach (var ground in grounds.Take(3))
                {
                    var mark = ground.First();
                    var stub = AddButton(marks, $"{AtlasCityLabel(mark.City)}  /  {ground.Count()}", () => OpenMatchday(mark.FixtureId));
                    stub.TooltipText = mark.Ground + "  ·  " + LongDate(mark.Date);
                    stub.AddThemeFontOverride("font", _figureFont);
                    stub.AccessibilityName = stub.TooltipText;
                }
            }
            var objects = _world.Banners.Where(b => b.OwnerId == group.Id && b.CreatorId == person.Id).ToArray();
            Rule(dossier, RuleInk, 1);
            BoldLabel(dossier, BiographyText($"Match stamps  {appearances.Length}    /    Banners made  {objects.Length}",
                $"Отметок о матчах  {appearances.Length}    /    Создано баннеров  {objects.Length}"), 18, Ink).Name = "member-evidence";
            var events = appearances.Select(s => (On: s.Date, Label: s.Ground + " · " + AtlasCityLabel(s.City), Id: s.HistoryId))
                .Concat(objects.Select(b => (On: b.CreatedOn, Label: b.Name, Id: b.CreationHistoryId)))
                .Concat(_world.LeadershipDecisions.Where(d => d.OrganizationId == group.Id && d.Outcome != null &&
                    (d.Outcome.LeaderId == person.Id || d.IncumbentAtOpening == person.Id)).Select(d =>
                    (On: d.Outcome.ConcludedOn, Label: d.Outcome.LeaderId == person.Id ? BiographyText("Leadership confirmed","Полномочия руководителя подтверждены") :
                        BiographyText("Term ended","Смена руководителя"), Id: d.Outcome.HistoryId)));
            foreach (var e in events.OrderByDescending(e => e.On).Take(5))
            {
                if (_simulator.HistoryTextFor(e.Id, group.Id) == null) continue;
                var link = RoomLink(dossier, OverviewDate(e.On) + "   /   " + e.Label, () => OpenArchiveRecord(e.Id));
                // A shrink-to-content link with word wrapping collapses to a single
                // character and forces the entire index to several screens in height.
                link.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                link.Alignment = HorizontalAlignment.Left;
                link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            }
        }
        void Filter(string query)
        {
            var term = query.Trim();
            matches.Clear();
            list.Clear();
            for (int i = 0; i < current.Count; i++)
            {
                var id = current[i].Key;
                var person = _world.Characters[id];
                var name = namesakes.Contains(id) ? $"{person.Name}  ·  {person.BirthDate:dd.MM.yyyy}" : person.Name;
                if (onlyConcerns && !concerns.ContainsKey(id)) continue;
                if (!name.Contains(term, StringComparison.OrdinalIgnoreCase)) continue;
                matches.Add(i);
                list.AddItem(name, SupporterMark(id));
            }
            if (matches.Count == 0)
            {
                ClearChildren(dossier);
                OverviewLabel(dossier, BiographyText("No matching members", "Участники не найдены"), 18, Ink);
                return;
            }
            var choice = Math.Max(0, matches.FindIndex(i => current[i].Key == _registerMember));
            list.Select(choice);
            list.EnsureCurrentIsVisible();
            ShowMember(matches[choice]);
        }
        list.ItemSelected += row => ShowMember(matches[(int)row]);
        search.TextChanged += Filter;
        if (showCases != null) showCases.Toggled += pressed =>
        {
            onlyConcerns = pressed;
            Filter(search.Text);
        };
        Filter(string.Empty);
    }

    private void RegisterInventory(Organization group)
    {
        MemberPrint(_registerSheet, "register-inventory-print", PhaseSixArt.Environment("gallery"),
            group.Name, BiographyText("Inventory", "Опись имущества"), 150);
        var rows = new List<(DateOnly Day, string Kind, string Name, Action Open)>();
        rows.AddRange(_simulator.BannersOf(group.Id).Select(banner => (banner.CreatedOn, BiographyText("Banner", "Баннер"), banner.Name, (Action)(() =>
        {
            ShowWorkspace(Workspace.Museum);
            _accessionYear = 0;
            ClearMuseumSearch();
            _museumSelection = banner.Id.Value;
            _museumShelf = MuseumShelf.All;
            RefreshMuseum();
        }))));
        rows.AddRange(_simulator.MuseumTicketsOf(group.Id).Select(item => (item.Acquired, BiographyText("Ticket", "Билет"), MuseumStubLabel(item),
            (Action)(() => OpenCaseObject(group.Id,item.Id)))));
        rows.AddRange(_simulator.CollectiblesOf(group.Id).Select(item => (item.AcquiredOn, BiographyText("Souvenir", "Памятный предмет"), item.Name,
            (Action)(() => OpenMuseumCollectible(item.Id)))));
        rows.AddRange(_simulator.FanzineIssuesOf(group.Id).Select(issue => (issue.PublishedOn, BiographyText("Printed issue", "Печатный номер"), issue.Title,
            (Action)(() => OpenPrintedFanzine(issue.Id)))));
        if (rows.Count == 0)
            OverviewLabel(_registerSheet, BiographyText("The group has no recorded banners, keepsakes or printed issues.",
                "В описи группы пока нет баннеров, памятных предметов и отпечатанных номеров."), 19, MutedInk);
        foreach (var (day, kind, name, open) in rows.OrderByDescending(row => row.Day).ThenBy(row => row.Name, StringComparer.Ordinal))
        {
            var line = new HBoxContainer();
            _registerSheet.AddChild(line);
            OverviewLabel(line, OverviewDate(day) + " · " + kind, 17, MutedInk).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            RoomLink(line, name, open);
            Rule(_registerSheet, RuleInk, 1);
        }
    }
}
