using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    // Fixed actors in the ordinary pilot. Do not top up accounts, seed contacts or grant admission.
    private static readonly CharacterId StudyAida = new(new Guid("30000000-0000-0000-0000-000000000002"));
    private static readonly CharacterId StudyNikita = new(new Guid("30000000-0000-0000-0000-000000000005"));

    private void PrepareStudyCareer() => _simulator.BeginPersonalCareer(StudyAida);

    private void PrepareStudyJoin()
    {
        _simulator.BeginPersonalCareer(StudyNikita);
        _careerGroup = StudyNorth;
    }

    private bool StudyPaper(string key) => _reading == _journalDesk && _readingKey == key;

    private bool StudyStory(StoryKind filter, EventId? id) =>
        id.HasValue && StudyPaper("career-path") && _storyFilter == filter &&
        _storyOwner == _world.Career.CharacterId && _storySelection == id && StudyVisible("career-path-detail");

    private StudyCue StudyReturnToJournal() => new(BiographyText(
        "Switch back to Personal career. Only your own choices count here.",
        "Вернитесь в «Личную карьеру». Здесь учитываются только личные решения."), false);

    private string CompletedStudyHint()
    {
        if (_studyHints && _study=="career" && _world.Career is {IsPersonalMode:true} career)
        {
            if (career.Aims?.LastOrDefault() is { } choice)
                return BiographyText("Practice complete. Your plan in this copy · ","Практика пройдена. План в учебной копии · ")
                    + AimTitle(choice.Aim);
            if (StudyPaper("travel-book"))
                return BiographyText("Practice complete. Try Plan my next goal under your stamps.",
                    "Практика пройдена. Под штампами можно выбрать следующую цель.");
            if (StudyPaper("career-path"))
                return BiographyText("Optional · Choose a goal and record it in this practice copy.",
                    "По желанию выберите цель и запишите её в учебной копии.");
        }
        return BiographyText("Practice complete. You can keep playing in this copy.",
            "Занятие пройдено. Можно продолжать в учебной копии.");
    }

    private void StudyCareer(ref StudyCue cue)
    {
        if (_world.Career is not { IsPersonalMode: true } career)
        {
            cue = StudyReturnToJournal();
            return;
        }

        // Accept an early purchase, including after a reload. Never count the group budget or a reservation
        // made by another person. Before purchase, follow the next available home fixture if the date slipped.
        bool Paid(Guid? id, decimal price) => id.HasValue && _world.Transactions.Any(t =>
            t.Id == id && t.Source == career.CharacterId.Value.ToString() && t.Amount == -price);
        var ticket = career.Trips.FirstOrDefault(t => t.Travel == PersonalTravel.HomeTicket && Paid(t.TransactionId, t.Cost));
        var match = ticket != null ? _world.Fixtures.FirstOrDefault(f => f.Id == ticket.FixtureId) :
            _simulator.UpcomingPersonalFixtures().FirstOrDefault(f =>
                _world.SupporterVenueOf(_world.PrimaryClub(career.CharacterId), f) == MatchdayVenue.Home);
        if (match == null)
        {
            cue = new(BiographyText("No home game scheduled. Advance to the next season or restart practice.",
                "Домашних матчей пока нет. Перейдите к следующему сезону или начните занятие сначала."), false);
            return;
        }

        var day = StudyPaper("day");
        string OpenMatch(string action) => !day ? "read-day"
            : _personalFixture != match.Id ? $"post-{match.Id.Value}" : action;
        string ReadMatch(string action) => !StudyPaper("career-path") ? "read-career-path"
            : _storyFilter != StoryKind.Matches ? "career-path-Matches"
            : _storySelection != ticket?.OutcomeId ? "career-path-events" : action;
        var date = MatchDate(match.Date);
        var funds = Money(_world.PersonalBalance(career.CharacterId));
        var hours = _simulator.PersonalFreeHours(_world.CurrentDate);
        var (length, fee) = CampaignSimulator.ActivityTerms(PersonalActionKind.Study);
        var attended = ticket?.Result is PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup;
        switch (_studyStep)
        {
            case 0:
                cue = new(BiographyText($"Work and match → find the home fixture on {date}.",
                    $"«Работа и матч» → найдите домашний матч {date}."),
                    day && _personalFixture == match.Id && StudyVisible("career-fixture-page"), Target: OpenMatch(null));
                break;
            case 1:
                cue = new(BiographyText($"Open Personal cashbook. {funds} is yours to spend. The group pays separately.",
                    $"Откройте «Личную кассу». Ваши средства — {funds}. У группы свой счёт."),
                    StudyPaper("personal-money") && StudyVisible("career-cashbook-lines"), Target: "read-personal-money");
                break;
            case 2:
                cue = new(BiographyText($"Work and match → check your shift. You have {hours} h free today.",
                    $"«Работа и матч» → сверьтесь с графиком смен. Свободно сегодня — {hours} ч."),
                    day && StudyVisible("career-work-register"), Target: "read-day");
                break;
            case 3:
                cue = new(hours < length
                    ? BiographyText($"Logistics needs {length} h. Advance one day and check your shift again.",
                        $"Для логистики нужно {length} ч. Пройдите день и снова проверьте смену.")
                    : BiographyText($"Work and match → Study logistics. Allow {length} h and {Money(fee)} from your own cash.",
                        $"«Работа и матч» → «Учиться логистике». Заложите {length} ч и {Money(fee)} из личной кассы."),
                    career.EducationSessions > 0 && career.Activities.Any(a => a.Kind == PersonalActionKind.Study &&
                        a.Hours == length && Paid(a.TransactionId, fee)),
                    Target: hours < length ? "campaign-advance-day" : day ? "act-Study" : "read-day");
                break;
            case 4:
                var price = ticket?.Cost ?? _simulator.PersonalTripOffers(match.Id)
                    .First(o => o.Travel == PersonalTravel.HomeTicket).Cost;
                cue = new(BiographyText($"Work and match → {date} → Home ticket. Price {Money(price)}, balance {funds}.",
                    $"«Работа и матч» → {date} → «Домашний билет». Цена {Money(price)}, у вас {funds}."),
                    ticket != null, Target: OpenMatch("trip-HomeTicket"));
                break;
            case 5:
                cue = new(BiographyText($"To match → {date}. Payment reserves a place. Health and free time still matter.",
                    $"«К матчу» → {date}. Билет оплачен. Чтобы попасть на стадион, нужны время и здоровье."),
                    ticket?.OutcomeId != null && ticket.Result != null && match.Result != null && _world.CurrentDate >= match.Date,
                    Target: "campaign-advance-fixture");
                break;
            case 6:
                cue = new(BiographyText($"My story → Matches. Select the outcome on {date} and compare it with the booking.",
                    $"«Мой путь» → «Матчи». Выберите итог за {date} и сравните с покупкой билета."),
                    StudyStory(StoryKind.Matches, ticket?.OutcomeId), !attended, ReadMatch(null));
                break;
            case 7:
                var focus = GetViewport().GuiGetFocusOwner();
                cue = new(BiographyText($"My story → Matches → {date} → Find stamp. Verify the visit in your passport.",
                    $"«Мой путь» → «Матчи» → {date} → «Найти штамп». Сверьте посещение в паспорте."),
                    StudyPaper("travel-book") && StudyTapped("career-source-travel-book") && attended &&
                    focus?.GetMeta("fixture_id", "").AsString() == match.Id.Value.ToString() &&
                    _world.PassportStamps.Any(s => s.CharacterId == career.CharacterId && s.FixtureId == match.Id), true,
                    ReadMatch("career-source-travel-book"));
                break;
        }
    }

    private void StudyJoin(ref StudyCue cue)
    {
        if (_world.Career is not { IsPersonalMode: true } career)
        {
            cue = StudyReturnToJournal();
            return;
        }
        var north = _world.Organizations[StudyNorth];
        var register = StudyPaper("membership") && _careerGroup == north.Id;
        var bid = _world.MembershipCandidacies.LastOrDefault(b =>
            b.CharacterId == career.CharacterId && b.OrganizationId == north.Id && !b.NominatedByNpc);
        var resolved = bid?.ResolutionHistoryId != null && bid.ResolvedOn <= _world.CurrentDate && !bid.IsOpen;
        var admitted = resolved && bid.Status == CandidacyStatus.Admitted;
        var shift = career.Commitments.LastOrDefault(c => c.Kind == CareerCommitmentKind.HelpGroup &&
            c.OrganizationId == north.Id && c.On >= bid?.ResolvedOn && c.Hours > 0);
        var person = _world.Characters[StudyAida].Name;
        var asked = bid?.Recommendation != null || bid?.Refusals.Count > 0;

        switch (_studyStep)
        {
            case 0:
                cue = new(BiographyText($"Group and people → {north.Name}. Check who belongs to the group.",
                    $"«Группа и люди» → {north.Name}. Посмотрите, кто состоит в группе."),
                    register && StudyVisible("career-people-grid"));
                break;
            case 1:
                cue = new(BiographyText($"Group and people → {person} → Spend time. Introduce yourself before applying.",
                    $"«Группа и люди» → {person} → «Пообщаться». Познакомьтесь до подачи заявки."),
                    career.Commitments.Any(c => c.Kind == CareerCommitmentKind.MeetSupporter &&
                        c.OrganizationId == north.Id && c.Counterpart == StudyAida && c.Hours > 0));
                break;
            case 2:
                cue = new(BiographyText($"Group and people → apply to {north.Name}. Candidates still need a decision.",
                    $"«Группа и люди» → подайте заявку в {north.Name}. Кандидату предстоит отбор."),
                    bid != null && career.Commitments.Any(c => c.Kind == CareerCommitmentKind.Apply &&
                        c.OrganizationId == north.Id && c.On == bid.NominatedOn));
                break;
            case 3:
                cue = new(BiographyText($"Group and people → {person} → Ask to vouch. A member can refuse.",
                    $"«Группа и люди» → {person} → «Просить рекомендацию». Участник может отказать."),
                    asked || resolved);
                break;
            case 4:
                cue = new(asked && bid.Recommendation == null
                    ? BiographyText("No recommendation yet. Ask another member or advance a day at a time until the decision.",
                        "Рекомендации пока нет. Спросите другого участника или идите по дню до решения.")
                    : BiographyText("To decision → wait for the group’s verdict. A recommendation alone grants no rights.",
                        "«К решению» → дождитесь ответа группы. Сама рекомендация прав не даёт."), resolved);
                break;
            case 5:
                cue = admitted
                    ? new(BiographyText("Accepted. Group and people → take a workshop shift. This costs personal time.",
                        "Вас приняли. «Группа и люди» → возьмите смену в мастерской. На неё уйдёт личное время."),
                        shift != null && north.Members.TryGetValue(career.CharacterId, out var status) && WorldState.IsCurrentMember(status))
                    : new(ClosedApplication(career, bid) + BiographyText($". Reopen Group and people → {north.Name} to review the register.",
                        $". Снова откройте «Группа и люди» → {north.Name} и сверьтесь со списком."),
                        resolved && register && StudyTapped("read-membership"), true);
                break;
            case 6:
                cue = new(BiographyText("My story → Groups. Select your workshop shift and check how many hours it took.",
                    "«Мой путь» → «Группы». Выберите смену в мастерской и проверьте, сколько часов она заняла."),
                    StudyStory(StoryKind.Groups, shift?.RecordId), true);
                break;
        }
    }
}
