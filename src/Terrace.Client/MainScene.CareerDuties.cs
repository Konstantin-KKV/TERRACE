using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string PetitionText(StandPetition pair) =>
        BiographyText("Joint request · ","Совместное предложение · ")+CharacterName(pair.Proposer)+" + "+CharacterName(pair.Second)+
        " · "+PolicyPositionTitle(TerraceMandate.Id,pair.Side,string.Empty);

    private bool _careerDutiesOpen;
    private Action<CareerDuty> _showStoryDuty;
    private Action<OrganizationId, FixtureId> _readCrewFare;

    private void ReadCrewFare(CrewBooking plan)
    {
        if (_simulator.SignedDeparture(plan.Group, plan.Fixture) == null) return;
        _careerDutiesOpen = true;
        ReadPaper(_journalDesk, "duties");
        _readCrewFare?.Invoke(plan.Group, plan.Fixture);
    }
    private CareerDutyKind _careerDuty = CareerDutyKind.ArrangeTravel;
    private FixtureId? _dutyFixture;

    private string DutyLabel(CareerDutyKind duty) => duty switch
    {
        CareerDutyKind.ArrangeTravel => BiographyText("Organize an away trip", "Организовать выезд"),
        CareerDutyKind.EditIssue => BiographyText("Edit a fanzine", "Подготовить фанзин"),
        CareerDutyKind.TableQuestion => BiographyText("Table a council question", "Внести вопрос в совет"),
        CareerDutyKind.CouncilBallot => BiographyText("Vote at the council", "Голосовать на совете"),
        _ => BiographyText("Review a group payment", "Сверить платёж группы")
    };

    private string DutyReason(string reason)
    {
        if (!_russian) return reason;
        return reason switch
        {
            "An active voting member of this group must take the duty." => "Поручение доступно действующему участнику с правом голоса.",
            "The group has no members' council or assembly." => "В этой группе нет совета или собрания участников.",
            "Learn logistics or complete two away trips first." => "Изучите логистику или посетите два выезда.",
            "Gain cultural work experience or volunteer in three different weeks first." => "Нужен навык культурной работы или три недели волонтёрства в мастерской.",
            "At least two voting members must attend." => "Для голосования нужны хотя бы два участника.",
            "A seat on the council is required for a ballot." => "Голосовать могут участники совета.",
            "This question is before an open leadership decision." => "Этот вопрос уже рассматривается при принятии решения о руководстве.",
            "There is no open council question." => "Нет открытых вопросов.",
            "The members need seven days to discuss the question before a ballot." => "До голосования участникам нужна неделя на обсуждение.",
            CampaignSimulator.CouncilDiscussionNeeded => "Одного вашего голоса не хватит. Выступите на собрании или дайте группе ещё две недели на обсуждение.",
            "This motion lapsed. Members can reopen it after one year." => "Вопрос снят. Повторно внести его можно через год.",
            "There are not enough free hours today." => "Сегодня не хватает свободного времени.",
            _ => reason
        };
    }

    private void ShowDutyRequirement(VBoxContainer details, PersonalCareer career, string block)
    {
        if (block is not ("Learn logistics or complete two away trips first."
            or "Gain cultural work experience or volunteer in three different weeks first.")) return;
        bool travel = _careerDuty == CareerDutyKind.ArrangeTravel;
        var practice = _simulator.CareerPractice();
        var action = travel ? PersonalActionKind.Study : PersonalActionKind.Volunteer;
        var (hours, cost) = CampaignSimulator.ActivityTerms(action);
        Rule(details, RuleInk, 1);
        var progress = travel
            ? BiographyText($"Logistics · {career.EducationSessions}/{PersonalCareer.EducationTarget} sessions",
                $"Логистика · занятий {career.EducationSessions}/{PersonalCareer.EducationTarget}")
            : BiographyText("Workshop weeks · ","Практика · недель ") + PracticeTotal(practice.WorkshopWeeks,PersonalPractice.WorkshopWeekTarget);
        var conditions = OverviewLabel(details, progress, 19, Ink);
        conditions.Name = "career-duty-progress";
        if (travel) conditions.Text += BiographyText("   /   Away trips · ","   /   Посещено выездов · ") +
            PracticeTotal(practice.CompletedAwayTrips,PersonalPractice.AwayTripTarget);
        var review = RoomLink(details, CareerUi($"activity-{action}") + "   /   " + CareerUi("hours-short", hours)
            + (cost > 0 ? BiographyText($" · {Money(cost)} personal", $" · из личных средств {Money(cost)}") : ""), () =>
        {
            ReadPaper(_journalDesk, "day");
            if (_careerMode.FindChild("act-" + action, true, false) is not Button button) return;
            if (!button.Disabled) button.GrabFocus();
            Callable.From(() =>
            {
                if (IsInstanceValid(button) && button.IsVisibleInTree()) _campaignScroll.EnsureControlVisible(button);
            }).CallDeferred();
        });
        review.Name = "career-duty-next-step";
        review.ThemeTypeVariation = TerraceDesign.PaperLink;
        if (_simulator.PersonalActivityUnavailableReason(action) is { } reason)
            OverviewLabel(details, CareerRestrictionText(reason), 17, Burgundy);
        if (travel)
        {
            var trips = RoomLink(details, BiographyText("Check upcoming fixtures", "Посмотреть ближайшие матчи"), () =>
            {
                ReadPaper(_journalDesk, "travel-book");
            });
            trips.Name = "career-duty-away-fixtures";
            trips.ThemeTypeVariation = TerraceDesign.PaperLink;
        }
    }

    private string CopyTopic(ReaderCopy copy)
    {
        if (copy.Visit is { } source && _world.PassportStamps.FirstOrDefault(s =>
            s.CharacterId == _world.Career?.CharacterId && s.HistoryId == source) is { } stamp)
            return BiographyText("Back from ", "После матча · ") + stamp.Ground + " · " + MatchDate(stamp.Date);
        return copy.Interest == CareerAim.Press
            ? BiographyText("Discuss the article", "Обсудить статью")
            : BiographyText("For a private collection", "Для личной коллекции");
    }

    private string CopyReceipt(CareerCommitment visit)
    {
        var issue = _world.FanzineIssues.First(i => i.Id == visit.Copy.Issue);
        return BiographyText("Personal copy", "Личный экземпляр") + " · " +
            CharacterName(visit.Counterpart.Value) + " · «" + issue.Title + "» · " + MatchDate(visit.On) +
            " · " + CareerUi("hours-short", visit.Hours);
    }

    private Button ReaderCopyDesk(VBoxContainer paper, PersonalCareer career, OrganizationId group)
    {
        var offers = _simulator.ReaderCopyOffers(group);
        var previous = career.Commitments.LastOrDefault(v => v.OrganizationId == group && v.Copy != null);
        if (previous == null && offers.Count == 0) return null;
        Rule(paper, Burgundy, 1);
        if (previous != null)
            OverviewLabel(paper, CopyReceipt(previous), 17, Ink).Name = "career-copy-receipt";
        if (offers.Count == 0)
        {
            var next = DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber, previous.On.DayNumber + ReaderCopy.Interval));
            OverviewLabel(paper, BiographyText(
                $"Another conversation with this reader from {MatchDate(next)}. Attend another game and publish new material within 28 days of it.",
                $"Следующая встреча с этим читателем возможна с {MatchDate(next)}. Сходите ещё на матч и за 28 дней после него выпустите номер с новым текстом."), 17, MutedInk);
            return null;
        }
        OptionButton who = null;
        if (offers.Count > 1)
        {
            who = new OptionButton { Name = "career-copy-reader", FitToLongestItem = false };
            foreach (var o in offers) who.AddItem(CharacterName(o.Reader));
            paper.AddChild(who);
        }
        else BoldLabel(paper, CharacterName(offers[0].Reader), 19, Burgundy);
        var preview = OverviewLabel(paper, "", 17, Ink);
        preview.Name = "career-copy-preview";
        var choice = offers[0];
        var share = RoomLink(paper, BiographyText("Give one copy · 2 h", "Передать экземпляр · 2 ч"),
            () => RunCareerAction(() => CopyReceipt(_simulator.DiscussReaderCopy(choice)), "career-duty-kind"));
        share.Name = "career-copy-give";
        void ShowOffer(long index)
        {
            choice = offers[(int)index];
            var issue = _world.FanzineIssues.First(i => i.Id == choice.Copy.Issue);
            preview.Text = CopyTopic(choice.Copy) + " · «" + issue.Title + "»\n" +
                BiographyText($"Until {MatchDate(choice.Until)} · {choice.Remaining} left · no charge · {choice.HoursLeft} h free afterwards",
                    $"До {MatchDate(choice.Until)} · в остатке {choice.Remaining} · без оплаты · останется {choice.HoursLeft} ч");
        }
        if (who != null) who.ItemSelected += ShowOffer;
        ShowOffer(0);
        return share;
    }

    private void BuildPersonalDuties(VBoxContainer journal, PersonalCareer career)
    {
        _showStoryDuty = null;
        _readCrewFare = null;
        var groups = _simulator.CareerOrganizations().Where(group => group.Members.TryGetValue(career.CharacterId, out var status)
            && WorldState.IsCurrentMember(status)).ToList();
        if (groups.Count == 0) return;
        var fold = new FoldableContainer { Name = "career-duties", Title = BiographyText("Group duties", "Поручения группы"), Folded = !_careerDutiesOpen };
        journal.AddChild(fold);
        var page = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        fold.AddChild(page);
        var groupPicker = new OptionButton { Name = "career-duty-group", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        var desk = new HFlowContainer();
        desk.AddThemeConstantOverride("h_separation", 14);
        page.AddChild(desk);
        desk.AddChild(groupPicker);
        foreach (var group in groups) groupPicker.AddItem(OrganizationName(group.Id));
        var kinds = Enum.GetValues<CareerDutyKind>();
        var selector = new OptionButton { Name = "career-duty-kind", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        desk.AddChild(selector);
        foreach (var kind in kinds) selector.AddItem(DutyLabel(kind));
        selector.Select((int)_careerDuty);
        var file = new VBoxContainer { Name = "career-duty-paper" };
        page.AddChild(file);
        void DrawDuty()
        {
            ClearChildren(file);
            var group = groups[groupPicker.Selected];
            var kind = _careerDuty;
            var (skin, photo) = kind switch
            {
                CareerDutyKind.ArrangeTravel => ("ticket", TerraceKitArt.Photo("world_station_platform")),
                CareerDutyKind.EditIssue => ("fanzine", PhaseSixArt.Environment("print-workshop")),
                CareerDutyKind.TableQuestion => ("archive_folder", PhaseSixArt.Environment("meeting-room")),
                CareerDutyKind.CouncilBallot => ("document", (Texture2D)TerraceKitArt.Crop("ref05", new Rect2(209,154,1034,277))),
                _ => ("receipt", TerraceKitArt.Photo("hq_native"))
            };
            var spread = Columns(file, 8);
            var work = ColumnBody(spread, 1.08f);
            var stub = DocumentSurface(work, skin, Sheet, 1, 14, 12);
            var details = DocumentSurface(spread, "document", Sheet, 1.65f, 16, 12);
            details.Name = "duty-" + kind;
            MemberPrint(stub, "duty-title", photo, MatchDate(_world.CurrentDate), DutyLabel(kind), 170, 35);
            var free = _simulator.PersonalFreeHours(_world.CurrentDate);
            var dutyHours = career.DutyHours(_world,group.Id,kind,_world.CurrentDate);
            if (dutyHours < PersonalCareer.StandardHours(kind))
                OverviewLabel(stub,BiographyText("Three completed runs save an hour on this duty.",
                    "Опыт трёх выполненных поручений экономит час."),17,Burgundy).Name = "career-duty-experience";
            PrintLine(stub, BiographyText("Free hours", "Свободно часов"), free.ToString());
            PrintLine(stub, BiographyText("Group cash", "Касса группы"), Money(group.Cash));
            Rule(stub, Ink, 2);
            var previous = career.Duties?.LastOrDefault(duty => duty.Group == group.Id && duty.Kind == kind);
            OverviewLabel(stub, previous == null ? BiographyText("No previous entries.", "Ранее не выполнялось.")
                : BiographyText("Last entry", "Последняя запись") + "   /   " + MatchDate(previous.Day), 17, MutedInk);
            if (kind == CareerDutyKind.EditIssue && previous != null &&
                _world.FanzineIssues.Find(i => i.Id.Value == previous.Subject && i.OrganizationId == group.Id &&
                    i.EditorId == career.CharacterId) is { Handout: not null } signed)
                OverviewLabel(stub, ReadershipText(signed), 17, Ink).Name = "career-duty-readership";
            var share = kind == CareerDutyKind.EditIssue && previous != null
                ? ReaderCopyDesk(stub, career, group.Id) : null;
            var header = Columns(details, 14);
            ClubPrint(header, _world.Clubs[group.ClubId], 49);
            var signer = ColumnBody(header);
            BoldLabel(signer, OrganizationName(group.Id).ToUpper(UiCulture), 19, Burgundy);
            OverviewLabel(signer, CharacterName(career.CharacterId), 18, Ink);
            Rule(details, Burgundy, 2);
            if (_simulator.PersonalDutyBlock(group.Id, kind) is { } block)
            {
                EditorialLabel(details, BiographyText("Before taking this duty", "Что нужно для поручения"), 25, Ink);
                OverviewLabel(details, DutyReason(block), 19, Burgundy);
                ShowDutyRequirement(details, career, block);
                return;
            }
            if (kind == CareerDutyKind.ArrangeTravel)
            {
                EditorialLabel(details, BiographyText("Available journeys", "Выезды без брони"), 24, Ink);
                var fixtures = _simulator.UpcomingMatchdays(group.Id).Where(f => _simulator.MatchdayVenueFor(group.Id, f.Id) == MatchdayVenue.Away
                    && _simulator.MatchdayPlanFor(group.Id, f.Id) is null).ToList();
                if (fixtures.Count == 0) { OverviewLabel(details, BiographyText("No unbooked away fixtures.", "Свободных выездов в расписании нет."), 19, MutedInk); return; }
                var fixturePicker = new OptionButton { Name = "career-duty-fixture", FitToLongestItem = false };
                details.AddChild(fixturePicker);
                foreach (var match in fixtures) fixturePicker.AddItem($"{OverviewDate(match.Date)} · {FixtureLabel(match)}");
                var index = Math.Max(0, fixtures.FindIndex(f => f.Id == _dutyFixture));
                fixturePicker.Select(index);
                var fixture = fixtures[index];
                fixturePicker.ItemSelected += row => { _dutyFixture = fixtures[(int)row].Id; DrawDuty(); };
                if (_simulator.GuestTickets(fixture.Id, group.Id) is { } seats)
                    OverviewLabel(details, BiographyText(
                        $"Visitor tickets available to the group · {seats.ForGroups}/{seats.Capacity} · release {OverviewDate(seats.Release)}",
                        $"Группе доступны гостевые билеты · {seats.ForGroups} из {seats.Capacity} · снятие резерва {OverviewDate(seats.Release)}"), 17, Burgundy);
                foreach (var offer in _simulator.PersonalGroupTravelOffers(group.Id, fixture.Id))
                {
                    var quote = new CrewQuote(group.Id, fixture.Id, _world.CurrentDate, dutyHours, offer);
                    var action = RoomLink(details, OptionLabel(offer.Option.Id) + $" · {Money(offer.Option.Cost)} · " + CareerUi("hours-short",dutyHours), () => RunCareerAction(() =>
                    {
                        _simulator.ArrangeFromQuote(quote);
                        return BiographyText("Group travel booked.", "Выезд группы оплачен.");
                    }));
                    action.Name = "career-duty-" + offer.Option.Id;
                    var reason = offer.FundingGap > 0
                        ? Ui("matchday-booking-short", Money(offer.Option.Cost), Money(group.Cash), Money(offer.FundingGap))
                        : MatchdayBookingReason(offer.UnavailableReason, fixture, offer);
                    SetAvailability(action, reason);
                    var last = OverviewDate(fixture.Date.AddDays(-offer.BookingDays));
                    OverviewLabel(details, reason ?? BiographyText(
                        $"Book by {last} · expected {offer.ProjectedAttendance}/{offer.EligibleRoster} · group cash after booking {Money(offer.BalanceAfter)}",
                        $"До {last} · прогноз явки {offer.ProjectedAttendance} из {offer.EligibleRoster} · в кассе после брони {Money(offer.BalanceAfter)}"),
                        17, reason == null ? MutedInk : Burgundy).Name = "career-fare-" + offer.Option.Id;
                }
            }
            else if (kind == CareerDutyKind.EditIssue)
            {
                PressName(details, BiographyText("Editorial copy", "Рукопись номера"), 26);
                var title = new LineEdit { Name = "career-duty-title", MaxLength = FanzineCatalog.MaximumTitleLength, PlaceholderText = BiographyText("Issue title", "Заголовок номера") };
                var body = new TextEdit { Name = "career-duty-copy", CustomMinimumSize = new Vector2(0, 100), WrapMode = TextEdit.LineWrappingMode.Boundary,
                    PlaceholderText = BiographyText("Your article", "Ваша статья") };
                details.AddChild(title);
                details.AddChild(body);
                if (ReportSource(group) != null)
                {
                    var draft = RoomLink(details, BiographyText("Draft from last match", "Заметка о прошлом матче"),
                        () => DraftMatchReport(group, title, body));
                    draft.Name = "career-duty-report";
                    body.TextChanged += () => draft.Disabled = !string.IsNullOrWhiteSpace(body.Text);
                }
                var byline = _simulator.PersonalIssueSignature();
                OptionButton signature = null;
                if (byline != null)
                {
                    signature = new OptionButton { Name = "career-duty-byline", FitToLongestItem = false,
                        SizeFlagsHorizontal = SizeFlags.ExpandFill,
                        AccessibilityName = BiographyText("Signature on this issue", "Подпись на этом номере") };
                    signature.AddItem(CharacterName(career.CharacterId), 0);
                    signature.AddItem(byline.Name, 1);
                    signature.Select(0);
                    OrderField(details, BiographyText("Sign as", "Подпись"), signature);
                    OverviewLabel(details, BiographyText("This issue keeps the printed name, even if you change it later.",
                        "Даже после смены имени подпись на этом номере останется прежней."), 17, Ink);
                }
                var handout = NewHandoutPicker("career-duty-handout");
                FillHandouts(handout, group);
                OrderField(details, BiographyText("Hand out at", "Раздача на матче"), handout);
                var run = new OptionButton { Name = "career-duty-copies" };
                details.AddChild(run);
                foreach (var copies in FanzineCatalog.CopyChoices) run.AddItem(copies + BiographyText(" copies", " экз."), copies);
                var print = RoomLink(details, "", () => RunCareerAction(() =>
                {
                    _simulator.EditPersonalIssue(group.Id, title.Text, body.Text, run.GetSelectedId(), HandoutChoice(handout),
                        signature?.GetSelectedId() == 1 ? byline : null);
                    return BiographyText("Signed issue printed.", "Подписанный номер отпечатан.");
                }));
                print.Name = "career-duty-print";
                var balance = OverviewLabel(details, "", 18, MutedInk);
                void Quote()
                {
                    if (share != null)
                        SetAvailability(share, title.Text.Length + body.Text.Length == 0 ? null :
                            BiographyText("Finish the draft before leaving.", "Сначала закончите рукопись."));
                    var quote = _simulator.PersonalPrintQuote(group.Id, title.Text, body.Text, run.GetSelectedId());
                    print.Text = BiographyText("Print from the group account", "Оплатить из кассы группы") + $" · {Money(quote.Cost)} · " + CareerUi("hours-short",dutyHours);
                    SetAvailability(print, FanzineReason(group, quote));
                    balance.Text = FanzineReason(group, quote) ?? BiographyText($"Group cash after printing {Money(group.Cash - quote.Cost)}.",
                        $"В кассе после печати останется {Money(group.Cash - quote.Cost)}.");
                    if (quote.UnavailableReason == null && quote.ProtectedHomeBudget > 0)
                        balance.Text += BiographyText($" Keep {Money(quote.ProtectedHomeBudget)} for mentoring at home.",
                            $" Из них {Money(quote.ProtectedHomeBudget)} оставляем на подготовку смены на домашнем матче.");
                }
                title.TextChanged += _ => Quote();
                body.TextChanged += Quote;
                run.ItemSelected += _ => Quote();
                Quote();
            }
            else if (kind == CareerDutyKind.TableQuestion)
            {
                EditorialLabel(details, BiographyText("Agenda", "Повестка заседания"), 27, Ink);
                var ordinal = 0;
                foreach (var policy in GovernancePolicy.PilotPolicies)
                {
                    var row = Columns(details);
                    var number = BoldLabel(row, (++ordinal).ToString("00"), 18, Burgundy);
                    number.AutowrapMode = TextServer.AutowrapMode.Off;
                    var button = RoomLink(row, PolicyTitle(policy.Id, policy.Title) + BiographyText(" · 1 hour", " · 1 час"), () => RunCareerAction(() =>
                    {
                        _simulator.TablePersonalQuestion(group.Id, policy.Id);
                        return BiographyText("Question placed before members.", "Вопрос передан на обсуждение участникам.");
                    }));
                    button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                    button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                    button.Alignment = HorizontalAlignment.Left;
                    button.Name = "career-duty-" + policy.Id;
                    SetAvailability(button, DutyReason(_simulator.PersonalAgendaBlock(group.Id, policy.Id)));
                    if (policy.Id == TerraceMandate.Id)
                        OverviewLabel(details, MandateTerms(), 17, MutedInk).Name = "mandate-explained";
                }
                if (_simulator.PetitionFor(group.Id) is { } pair)
                {
                    BoldLabel(details,PetitionText(pair),18,Burgundy).Name="petition-signers";
                    OverviewLabel(details,BiographyText(
                        "After your recent meetings a dissenter offers to sign with you. If you both stand by the request, a hesitant colleague who trusts you may join you. The earlier rule holds until a majority agrees.",
                        "После ваших встреч участник, который возражал на прошлом заседании, готов подписаться вместе с вами. Если вы оба поддержите предложение, к вам может присоединиться тот, кто вам доверяет. До решения большинства действует прежнее правило."),
                        17,Ink);
                    RoomLink(details,BiographyText("File together · 1 hour","Выступить вместе · 1 час"),()=>RunCareerAction(()=>
                    {
                        _simulator.TablePetition(pair);
                        return BiographyText("Both names are in the minutes.","Обе подписи в протоколе.");
                    })).Name="petition-table";
                }
            }
            else if (kind == CareerDutyKind.CouncilBallot)
            {
                EditorialLabel(details, BiographyText("Ballot", "Бюллетень"), 27, Ink);
                var last = career.Duties?.LastOrDefault(duty => duty.Group == group.Id && duty.Ballot is not null);
                if (last?.Ballot is { } ballot)
                {
                    var lapsed = _world.PolicyDisputes.Any(q => q.Id.Value == last.Subject && q.Status == PolicyDisputeStatus.Lapsed);
                    var decision = lapsed ? BiographyText("Motion closed. Existing policy stands", "Вопрос снят. Правила прежние")
                        : ballot.Decision is null ? BiographyText("Discussion continues", "Обсуждение продолжается")
                        : BiographyText("Decision recorded", "Решение принято");
                    OverviewLabel(details, $"{OverviewDate(last.Day)} · {decision} · " +
                        BiographyText($"for {ballot.For}, against {ballot.Against}, abstained {ballot.Abstentions}; {ballot.Required} needed.",
                            $"за {ballot.For}, против {ballot.Against}, воздержались {ballot.Abstentions}. Для решения нужно {ballot.Required}."), 19, Ink).Name = "career-ballot-receipt";
                }
                if (_world.Decision(group.Id) is { } rule)
                    OverviewLabel(details, OverviewDate(rule.SettledOn!.Value) + " · " + MandateTerms(rule.SettledPosition), 18, Ink)
                        .Name = "career-mandate";
                if (_simulator.OpenDispute(group.Id) is not { } question)
                {
                    OverviewLabel(details, BiographyText("No open question.", "Нет открытых вопросов."), 19, MutedInk);
                    RoomLink(details, DutyLabel(CareerDutyKind.TableQuestion), () =>
                    {
                        _careerDuty = CareerDutyKind.TableQuestion;
                        selector.Select(Array.IndexOf(kinds, _careerDuty));
                        selector.GrabFocus();
                        DrawDuty();
                    }).Name = "duty-open-agenda";
                    return;
                }
                EditorialLabel(details, PolicyTitle(question.PolicyId, question.Title), 23, Ink);
                if (TerraceMandate.IsPolicy(question)) OverviewLabel(details, MandateTerms(), 17, MutedInk);
                if (TerraceMandate.IsPolicy(question))
                {
                    var route=_simulator.PrintPractice();
                    Rule(stub,Ink,1);
                    if (route.Trained)
                    {
                        OverviewLabel(stub,BiographyText("You can edit an issue while the council deliberates.",
                            "Пока идёт обсуждение, можно выпустить фанзин."),17,Ink);
                        RoomLink(stub,DutyLabel(CareerDutyKind.EditIssue),() =>
                        {
                            _careerDuty=CareerDutyKind.EditIssue;
                            selector.Select(Array.IndexOf(kinds,_careerDuty));
                            selector.GrabFocus();
                            DrawDuty();
                        }).Name="council-print-issue";
                    }
                    else
                    {
                        var goal=PersonalPractice.WorkshopWeekTarget;
                        var progress=BiographyText($"Train as an editor · {route.Weeks}/{goal} weeks. No public statement needed.",
                            $"Практика редактора · {route.Weeks}/{goal} недель. Выступать на совете не обязательно.");
                        if (route.ThisWeek)
                            progress+=BiographyText(" This week already counts."," Эта неделя уже зачтена.");
                        OverviewLabel(stub,progress,17,Ink).Name="council-print-practice";
                        if (!route.ThisWeek)
                        {
                            var text=BiographyText($"Workshop shift · {route.Hours}h · −{route.Health} health",
                                $"Смена в мастерской · {route.Hours} ч · здоровье −{route.Health}");
                            var shift=RoomLink(stub,text,()=>RunCareerAction(()=>
                            {
                                _simulator.DoPersonalActivity(PersonalActionKind.Volunteer);
                                return CareerUi("activity-recorded",CareerUi("activity-Volunteer"));
                            }));
                            shift.Name="council-print-shift";
                            SetAvailability(shift,CareerRestrictionText(_simulator.PersonalActivityUnavailableReason(PersonalActionKind.Volunteer)));
                        }
                    }
                }
                if (question.Petition is { } proposal)
                    OverviewLabel(details,PetitionText(proposal),18,Burgundy).Name="petition-ballot";
                var rounds = career.Duties?.Count(d => d.Kind == CareerDutyKind.CouncilBallot && d.Subject == question.Id.Value) ?? 0;
                var ballotBlock = _simulator.PersonalBallotBlock(group.Id);
                if (rounds >= PolicyDispute.MaximumInconclusiveBallots - 1)
                    OverviewLabel(details, BiographyText("Final ballot. Without a majority the motion closes and existing policy stands.",
                        "Последнее голосование. Если голосов не хватит, вопрос снимут, а правила останутся прежними."), 18, Burgundy);
                if (ballotBlock == CampaignSimulator.CouncilDiscussionNeeded)
                {
                    var next = last!.Day.AddDays(3 * GovernancePolicy.ConsultationCooldownDays);
                    OverviewLabel(details, BiographyText($"Speak publicly to persuade undecided members, or keep your position private and vote from {OverviewDate(next)}.",
                        $"Можно убедить сомневающихся открытым выступлением или сохранить позицию в тайне и проголосовать с {OverviewDate(next)}."), 18, Burgundy);
                    foreach (var side in new[] { PolicyPosition.For, PolicyPosition.Against })
                    {
                        var title = PolicyPositionTitle(question.PolicyId, side, question.Label(side));
                        var speak = RoomLink(details, BiographyText($"Speak for “{title}” · 1h", $"Поддержать «{title}» · 1 ч"),
                            () => RunCareerAction(() =>
                            {
                                _simulator.DoCareerChoice(CareerCommitmentKind.SpeakAtAssembly, group.Id, position: side);
                                return BiographyText("Statement recorded. Your ballot is still private.", "Выступление записано. Ваш голос останется тайным.");
                            }));
                        speak.Name = "career-duty-speak-" + side;
                    }
                }
                OverviewLabel(details, group.Governance == GovernanceKind.CollectiveCouncil
                    ? BiographyText("A decision needs two thirds of the council seats.", "Для решения нужны две трети голосов совета.")
                    : BiographyText("A decision needs more than half of all members’ votes.", "Для решения нужно больше половины голосов участников."), 18, MutedInk);
                var options = TerraceMandate.IsPolicy(question)
                    ? new[] { PolicyPosition.For, PolicyPosition.Against, PolicyPosition.Uncommitted }
                    : new[] { PolicyPosition.For, PolicyPosition.Against };
                foreach (var vote in options)
                {
                    var choice = vote == PolicyPosition.Uncommitted ? BiographyText("Abstain", "Воздержаться")
                        : PolicyPositionTitle(question.PolicyId, vote, question.Label(vote));
                    var action = RoomLink(details, choice, () => RunCareerAction(() =>
                    {
                        var result = _simulator.VoteInPersonalCouncil(group.Id, vote);
                        return BiographyText($"For {result.For}, against {result.Against}, abstentions {result.Abstentions}.",
                            $"За: {result.For}, против: {result.Against}, воздержались: {result.Abstentions}.");
                    }));
                    action.Name = "career-duty-vote-" + vote;
                    SetAvailability(action, DutyReason(ballotBlock));
                }
            }
            else
            {
                EditorialLabel(details, BiographyText("Payment check", "Контрольная ведомость"), 24, Ink);
                var payments = _simulator.PersonalCouncilPayments(group.Id);
                if (payments.Count == 0) OverviewLabel(details, BiographyText("No group payments awaiting review.", "Нет платежей для сверки."), 18, MutedInk);
                foreach (var item in payments)
                    RoomLink(details, $"{OverviewDate(item.Date)} · {item.Destination} · {Money(-item.Amount)}" + BiographyText(" · 1 hour", " · 1 час"), () => RunCareerAction(() =>
                    {
                        _simulator.ReviewPersonalCouncilPayment(group.Id, item.Id);
                        return BiographyText("Payment checked against the group account.", "Платёж сверен с кассой группы.");
                    }));
            }
        }
        _readCrewFare = (owner, fixture) =>
        {
            var index = groups.FindIndex(group => group.Id == owner);
            if (index < 0) return;
            groupPicker.Select(index);
            _dutyFixture = fixture;
            _careerDuty = CareerDutyKind.ArrangeTravel;
            selector.Select(Array.IndexOf(kinds, _careerDuty));
            if (fold.Folded) fold.Folded = false;
            DrawDuty();
            // The picker is safe to activate even if the player holds Enter.
            FocusCareer("career-duty-fixture");
        };
        _showStoryDuty = duty =>
        {
            var index = groups.FindIndex(group => group.Id == duty.Group);
            if (index < 0) return;
            if (groupPicker.Selected != index || _careerDuty != duty.Kind)
            {
                groupPicker.Select(index);
                _careerDuty = duty.Kind;
                selector.Select(Array.IndexOf(kinds, duty.Kind));
                DrawDuty();
            }
            selector.GrabFocus();
        };
        groupPicker.ItemSelected += _ => DrawDuty();
        selector.ItemSelected += row => { _careerDuty = kinds[(int)row]; DrawDuty(); };
        fold.FoldingChanged += folded => { _careerDutiesOpen = !folded; if (!folded && file.GetChildCount() == 0) DrawDuty(); };
        if (_careerDutiesOpen) DrawDuty();
    }
}
