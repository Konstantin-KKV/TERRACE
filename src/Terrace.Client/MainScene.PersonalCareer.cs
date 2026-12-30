using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>
/// Personal Career: the supporter's diary. A masthead names whose diary it is and the money in hand. One open spread faces the
/// working day (date, free hours, work, what can still be done) with the next match, where the ticket decision shows what it
/// costs in units and in matchday hours. The group follows on the open desk, then a single dated record that runs days, tickets,
/// passport stamps and money together, with the biography folded beneath it. Every figure, price, reason and record comes
/// from the campaign or <see cref="CampaignSimulator"/>; the client only arranges, subtracts and formats them.
/// </summary>
public partial class MainScene
{
    private Control _organizationMode = null!;
    private Label _organizationHeader = null!;
    private Button _careerModeButton = null!;
    private Control _careerPanel = null!;
    private VBoxContainer _careerMode = null!;
    private FixtureId? _personalFixture;
    private OrganizationId? _careerGroup;
    private bool _choosingCareer;
    private CharacterId? _careerCandidate;
    private CareerOpening _careerOpening;
    private StartingRoute? _startRoute;
    private ClubId? _careerCandidateClub;
    private (DateOnly On, string Message)? _careerRejection;
    private bool _careerAllPeople;
    private int _careerPeoplePage;
    private string _careerPeopleTerm = "";
    private Action<CharacterId> _showStoryPerson;
    private int _careerRecordPage;

    private const int CareerRecordPageSize = 10;

    private string CareerUi(string key, params object[] args) =>
        key=="record-health-conflict" && PresentationSettingsDialog.BriefNotices
            ? BriefAbsence() : LocalText(CareerText, key, args);

    private string BriefAbsence()=>BiographyText("Absent · rest", "Пропуск · отдых");

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> CareerText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["chooser-title"] = ("Begin a personal career", "Начать личную карьеру"),
            ["chooser-intro"] = ("Choose a supporter · savings {0}", "Выберите болельщика · сбережения {0} ед."),
            ["begin-career"] = ("Begin personal career", "Начать личную карьеру"),
            ["no-eligible"] = ("This campaign has no eligible supporter.", "В этой кампании нет подходящего болельщика."),
            ["all-clubs"] = ("All clubs", "Все клубы"),
            ["supports"] = ("Supports", "Болеет за"),
            ["age"] = ("Age", "Возраст"),
            ["lives-in"] = ("Home city", "Город проживания"),
            ["groups"] = ("Groups", "Группы"),
            ["no-groups"] = ("Not on any group's register", "Не числится ни в одной группе"),
            ["begin-as"] = ("Begin as {0}", "Начать за: {0}"),
            ["career-started"] = ("Personal career started in the current campaign.", "Личная карьера начата в текущей кампании."),
            ["diary-kicker"] = ("Supporter's diary", "Дневник болельщика"),
            ["diary-owner"] = ("{0} supporter · age {1} · kept since {2}", "болельщик {0} · возраст {1} · ведётся с {2}"),
            ["funds-unit"] = ("units in personal funds", "ед. личных средств"),
            ["not-done"] = ("Not done: {0} Nothing was paid or recorded.", "Не выполнено: {0} Ничего не оплачено и не записано."),
            ["entry-paid"] = (", paid {0}", ", оплачено {0}"),
            ["entry-match"] = ("Match: {0}", "Матч: {0}"),
            ["hours-short"] = ("{0} h", "{0} ч"),
            ["work"] = ("Work", "Работа"),
            ["no-pay"] = ("No pay received yet in this career.", "В этой карьере зарплата ещё не получена."),
            ["last-pay"] = ("Last pay {0} on {1}.", "Последняя зарплата: {0}, {1}."),
            ["work-changed"] = ("Work schedule changed to {0}.", "График работы изменён: {0}."),
            ["time-today"] = ("Time today", "Время сегодня"),
            ["hours-summary"] = ("{0} h reserved · {1} h free today", "Занято {0} ч · свободно сегодня {1} ч"),
            ["job-Unemployed"] = ("Between jobs", "Без работы"),
            ["job-PartTime"] = ("Part-time shifts", "Неполная занятость"),
            ["job-FullTime"] = ("Full-time shifts", "Полная занятость"),
            ["activity-Rest"] = ("Rest", "Отдохнуть"),
            ["activity-Family"] = ("Spend time with family", "Побыть с семьёй"),
            ["activity-FamilySundays"] = (PersonalCareer.SundayPlan, "Семейные воскресенья"),
            ["activity-SingleSunday"] = (PersonalCareer.SingleSundayPlan, "Одно воскресенье с семьёй"),
            ["activity-Housework"] = ("Cook and help at home", "Помочь по дому"),
            ["activity-Study"] = ("Study logistics", "Учиться логистике"),
            ["activity-Volunteer"] = ("Volunteer at the terrace workshop", "Помочь в мастерской"),
            ["activity-recorded"] = ("Added to the personal schedule: {0}.", "В личном расписании: {0}."),
            ["condition"] = ("Condition", "Состояние"),
            ["condition-health"] = ("Health of 100", "Здоровье из 100"),
            ["condition-family"] = ("Family support of 100", "Поддержка семьи из 100"),
            ["condition-reputation"] = ("Recognition", "Известность"),
            ["condition-study"] = ("Logistics course", "Курс логистики"),
            ["skills-list"] = ("Skills: {0}", "Навыки: {0}"),
            ["next-match"] = ("Next match", "Следующий матч"),
            ["later-match"] = ("Later match", "Один из следующих матчей"),
            ["no-match-title"] = ("No match to plan", "Нет матча для подготовки"),
            ["no-matches"] = ("There are no upcoming {0} matches on the calendar.", "В календаре нет предстоящих матчей клуба «{0}»."),
            ["today"] = ("today", "сегодня"),
            ["tomorrow"] = ("tomorrow", "завтра"),
            ["in-days"] = ("in {0} days", "через {0} дн."),
            ["national-friendly"] = ("National friendly", "Матч сборных"),
            ["club-exchange"] = ("Club exchange", "Обмен болельщиков"),
            ["home"] = ("Home", "Дома"),
            ["away"] = ("Away", "В гостях"),
            ["decision-title"] = ("Your decision for this match", "Ваше решение по этому матчу"),
            ["decision-booked"] = ("Decided for this match", "Решение по матчу принято"),
            ["short-hours"] = ("Your schedule is {0} h short for this day.", "На поездку в этот день не хватает {0} ч."),
            ["that-day"] = ("That day", "В день матча"),
            ["free-with-work"] = ("{0} h free on your current work schedule", "При текущих сменах свободно {0} ч"),
            ["free-with-trip"] = ("{0} h free after reserving {1} h for travel", "После брони {1} ч на поездку свободно {0} ч"),
            ["travel-HomeTicket"] = ("Home ticket", "Домашний билет"),
            ["travel-AwayBus"] = ("Away bus ticket", "Билет на автобус"),
            ["travel-AwayRail"] = ("Away rail ticket", "Билет на поезд"),
            ["travel-AwayExpress"] = ("Away express ticket", "Билет на экспресс"),
            ["travel-AwayFirst"] = ("First match · outward", "Первый матч · туда"),
            ["travel-AwayReturn"] = ("Second match · stay and return", "Второй матч · ночлег и обратно"),
            ["trip-confirmed"] = ("{0}. Reserved {1} h. Entry depends on access rules, your available time and health on matchday.",
                "{0}. В расписании занято {1} ч. Допуск зависит от правил, времени и здоровья в день матча."),
            ["trip-paid"] = ("Paid {0}", "Оплачено {0}"),
            ["ticket-none"] = ("No personal ticket is sold for this match.", "На этот матч нет личных билетов."),
            ["rail-earlier"] = ("{0} earlier", "ранее: {0}"),
            ["rail-later"] = ("{0} later", "позже: {0}"),
            ["record-returned"] = ("Ticket returned", "Билет возвращён"),
            ["record-missed"] = ("Missed departure · connection released", "Пропуск отправления · второй билет сдан"),
            ["rail-paid"] = ("paid", "оплачено"),
            ["trade-funds"] = ("Funds {0} → {1} units", "Средства: {0} → {1} ед."),
            ["trade-funds-short"] = ("Funds {0}: {1} units short", "Средства: {0}, не хватает {1} ед."),
            ["trade-hours"] = ("Matchday free time {0} h → {1} h", "Свободно в день матча: {0} ч → {1} ч"),
            ["trade-hours-short"] = ("Matchday free time {0} h: {1} h short", "Свободно в день матча: {0} ч, не хватает {1} ч"),
            ["offer-book"] = ("Pay {0} and book", "Оплатить {0} и забронировать"),
            ["offer-booked"] = ("Booked {0} on the shared football calendar.", "Бронь внесена в календарь: {0}."),
            ["group-field"] = ("Group", "Группа"),
            ["group-booked"] = ("{0} booked {1} on {2}.", "«{0}»: бронь «{1}» от {2}."),
            ["fan-id"] = ("Register personal Fan ID ({0} units)", "Оформить личный Fan ID ({0} ед.)"),
            ["record-title"] = ("Personal record", "Личные записи"),
            ["record-col-date"] = ("Date", "Дата"),
            ["record-col-entry"] = ("Entry", "Запись"),
            ["record-col-hours"] = ("Hours", "Часы"),
            ["record-col-units"] = ("Units", "Ед."),
            ["record-no-diary"] = ("No activity or commitment recorded yet.", "Дел и обязательств пока нет."),
            ["record-ticket"] = ("Ticket: {0}, {1}", "Билет: {0}, {1}"),
            ["record-match-to-come"] = ("match on {0} to come", "матч {0} впереди"),
            ["record-stamp"] = ("Passport stamp: {0}", "Штамп в паспорте: {0}"),
            ["figure-matches"] = ("Matches", "Матчи"),
            ["figure-grounds"] = ("Grounds", "Стадионы"),
            ["record-attended"] = ("Attended independently", "На матче самостоятельно"),
            ["record-attended-with-group"] = ("Attended with the group", "На матче с группой"),
            ["record-absent"] = ("Chose to stay away", "Решение не идти"),
            ["record-denied"] = ("Denied entry", "Отказано во входе"),
            ["record-time-conflict"] = ("Missed due to a schedule conflict", "Пропуск из-за расписания"),
            ["record-health-conflict"] = ("Missed for health reasons", "Пропуск по состоянию здоровья"),
            ["record-newer"] = ("Newer", "Новее"),
            ["record-older"] = ("Older", "Старее"),
            ["record-page"] = ("Records {0}–{1} of {2}", "Записи {0}–{1} из {2}")
        };

    private void ToggleCareerMode()
    {
        _careerRejection = null;
        _personalReport = null;
        if (_bookNumber != null)
        {
            _bookNumber = null;
            ShowMatchbook();
        }
        if (_world.Career is { } career) _simulator.SetPersonalMode(!career.IsPersonalMode);
        else
        {
            _choosingCareer = !_choosingCareer;
            // Keep the all-clubs selector. A regional start should first offer the stand the player picked.
            if (_choosingCareer && _world.CircuitOrigin != null)
            {
                var group = GetSelectedOrganization();
                _careerCandidateClub = group.ClubId;
                _careerCandidate = group.LeaderId;
            }
        }
        // A refresh while playing a person binds read-only group controls. Rebind those
        // controls on return. Merely looking at the journal leaves the group view intact.
        if (_groupBoundAsObserver && _world.Career?.IsPersonalMode != true) RefreshAll();
        else RefreshPersonalCareer();
        RefreshAtlasMeetings();
        _campaignScroll.ScrollVertical = 0;
        if (!_careerPanel.Visible) return;
        if (_world.Career is null) FocusFirstIn(_careerMode);
        // The diary opens with focus on the match whose ticket is being decided, never on an action that spends or changes work.
        else Callable.From(() =>
        {
            if (_careerMode.IsVisibleInTree() && (FirstPressed(_careerMode) ?? FirstFocusable(_careerMode)) is { } target)
                target.GrabFocus();
        }).CallDeferred();
    }

    private bool _preparedJournal, _groupBoundAsObserver;

    private void PrepareJournal()
    {
        if (_world.Career is not { IsPersonalMode: false } career) return;
        // The diary queries require personal mode. While binding an unopened save we can
        // read them synchronously with the panel hidden. No events or frames can intervene.
        _simulator.SetPersonalMode(true);
        try
        {
            ComposeJournal(career, null);
            _preparedJournal = true;
        }
        finally { _simulator.SetPersonalMode(false); }
    }

    private void RefreshPersonalCareer()
    {
        var career = _world.Career;
        var active = career?.IsPersonalMode ?? _choosingCareer;
        var reopen = _reading != null && _reading == _journalDesk ? _readingKey : null;
        if (reopen != null) CloseReading();
        if (active && !_careerPanel.Visible) CloseReading();
        _organizationMode.Visible = !active;
        _workspaceNavigation.Visible = !active;
        _organizationHeader.Visible = !active;
        _organizationSelector.Visible = !active;
        _careerPanel.Visible = active;
        if (IsInstanceValid(_journalRail)) _journalRail.Visible = active && career != null;
        ApplyWorkspaceSurface(active || !_overview.Visible);
        _careerModeButton.Text = active ? Ui("organization-mode") : Ui("career");
        if (!active) return;

        if (_preparedJournal)
        {
            _preparedJournal = false;
            return;
        }
        ComposeJournal(career, reopen);
    }

    private void ComposeJournal(PersonalCareer career, string reopen)
    {
        // The binding sits outside the scrolling pages. Retire it with its own journal.
        if (IsInstanceValid(_journalRail))
        {
            _journalRail.GetParent()?.RemoveChild(_journalRail);
            _journalRail.QueueFree();
            _journalRail = null;
        }
        ClearChildren(_careerMode);
        _careerMode.AddThemeConstantOverride("separation", 18);
        if (career is null)
        {
            BuildCareerChooser();
            return;
        }

        var character = _world.Characters[career.CharacterId];
        var timings = System.Environment.GetEnvironmentVariable("TERRACE_LOAD_TIMINGS") == "1"
            ? System.Diagnostics.Stopwatch.StartNew() : null;
        void RecordCost(string part)
        {
            if (timings == null) return;
            GD.Print($"CAREER {part} us={timings.Elapsed.Ticks / 10}");
            timings.Restart();
        }
        var passport = _simulator.IndividualPassport(career.CharacterId);
        BuildCareerHead(career, character, passport);
        RecordCost("CareerHead");
        // Keep the day's commitments beside the match they affect.
        var pages = Columns(_careerMode, 10);
        var day = DocumentSurface(pages, "document", Sheet, 1f, 20, 16);
        var match = DocumentSurface(pages, "archive_folder", Newsprint, 1.1f, 20, 16);
        pages.Name = "career-day-spread";
        var account = career.CharacterId.Value.ToString();
        var payments = _world.Transactions.Where(item => item.Source == account || item.Destination == account).ToArray();
        BuildPersonalSchedule(day, career, payments);
        RecordCost("PersonalSchedule");
        BuildPersonalFixtures(match, career);
        KeepDayInView(day);
        KeepDayInView(match);
        RecordCost("PersonalFixtures");

        BuildPersonalDuties(_careerMode, career);
        RecordCost("PersonalDuties");
        BuildSupporterIdentity(_careerMode, career);
        RecordCost("SupporterIdentity");
        BuildPersonalCashbook(_careerMode, career);
        RecordCost("PersonalCashbook");

        // The passport is its own document: stamped attendance, never the diary's plans.
        BuildCareerPassport(career, character, passport);
        RecordCost("CareerPassport");

        // Group responsibilities have a separate membership card.
        var group = DocumentSurface(_careerMode, "membership_card", Sheet, 1, 21, 17);
        group.AddThemeConstantOverride("separation", 10);
        BuildCareerProgression(group, career);
        RecordCost("CareerProgression");

        // The record is a register: one dated table under a heavy head rule, with the biography folded beneath it.
        var record = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        TerracePresentation.UseStyle(record, "panel", RecordStyle());
        _careerMode.AddChild(record);
        var register = new VBoxContainer();
        register.AddThemeConstantOverride("separation", 6);
        record.AddChild(register);
        var diary = new VBoxContainer { Name = "career-diary-pages" };
        diary.AddThemeConstantOverride("separation", 6);
        register.AddChild(diary);
        BuildPersonalRecords(diary, PersonalRecordLines(career, passport, payments));
        RecordCost("PersonalRecords");
        BuildCareerBiography(register, career, character);
        RecordCost("CareerBiography");
        JournalPages(career, character, passport, payments, pages, group.GetParent<Control>(), record, reopen);
    }

    private string StartTitle(StartingRoute role)=>role switch
    {
        StartingRoute.Casual=>BiographyText("Casual supporter","Обычный болельщик"),
        StartingRoute.Active=>BiographyText("First active season","Первый активный сезон"),
        StartingRoute.Artist=>BiographyText("Independent artist","Независимый художник"),
        StartingRoute.Volunteer=>BiographyText("Experienced volunteer","Опытный волонтёр"),
        StartingRoute.DormantMember=>BiographyText("Dormant group member","Группа на паузе"),
        StartingRoute.YoungCreator=>BiographyText("Young printmaker","Молодой художник"),
        StartingRoute.OverseasArchivist=>BiographyText("Berlin archivist","Архивист в Берлине"),
        StartingRoute.RevivalOrganizer=>BiographyText("Revival organizer","Организатор встреч"),
        _=>BiographyText("Organizer","Организатор")
    };

    private string StartDescription(StartingRoute role)=>role switch
    {
        StartingRoute.Casual=>BiographyText("No membership. Buy your own tickets and keep a record of the grounds you visit.",
            "Без членства в группе. Покупайте билеты сами и отмечайте стадионы в паспорте."),
        StartingRoute.Active=>BiographyText("Already a member. Make time for group shifts alongside your day job.",
            "Вы уже в группе. Совмещайте смены в мастерской с основной работой."),
        StartingRoute.Artist=>BiographyText("No membership. Look for an art brief and decide whether the group may use your work.",
            "Без членства в группе. Найдите заказ на эскиз и решите, разрешать ли группе его использовать."),
        StartingRoute.Volunteer=>BiographyText("You have already helped locally. Set aside time for new shifts and home commitments.",
            "У вас есть опыт местных дел. Распределите время между волонтёрскими сменами и домом."),
        StartingRoute.DormantMember=>BiographyText("Start with a witness to the old stand. You can work together while group attendance is suspended.",
            "Познакомьтесь со свидетелем первых выездов. Пока группа на паузе, вместе можно работать в мастерской."),
        StartingRoute.YoungCreator=>BiographyText("Train at the depot and find someone from the original crew to share your first shift.",
            "Совместите стажировку в депо с первой сменой в мастерской. Напарника можно найти среди основателей."),
        StartingRoute.OverseasArchivist=>BiographyText("The reading room has received both copies. Work with a local reader or printer on your first shift.",
            "В читальный зал пришли обе копии. Первую смену можно провести с местной читательницей или печатником."),
        StartingRoute.RevivalOrganizer=>BiographyText("Hear a different view before taking a shift. A meeting leaves the collective vote intact.",
            "Перед сменой выслушайте участника с другой позицией. Разговор не отменяет решения группы."),
        _=>BiographyText("You already organize the stand. Your own time and money stay separate from the group budget.",
            "Вы уже организуете работу сектора. Личные расходы и время учитываются отдельно от кассы группы.")
    };

    private string OpeningTitle(CareerOpening opening) => opening switch
    {
        CareerOpening.Trainee => BiographyText("Depot trainee", "Стажировка в депо"),
        CareerOpening.Carer => BiographyText("Work and care", "Работа и уход за близкими"),
        _ => BiographyText("Part-time work", "Неполная занятость")
    };

    private string OpeningTerms(CareerOpening opening) => opening switch
    {
        CareerOpening.Trainee => BiographyText(
            "Eight weeks at the depot. Classes take 2 h on Tuesdays and Thursdays. Part-time rate 22, then 30 or 36 with the logistics course.",
            "Восемь недель практики. По вторникам и четвергам занятия по 2 ч. Ставка на полдня 22, затем 30. С курсом логистики — 36."),
        CareerOpening.Carer => BiographyText(
            "Full-time shifts. Keep 3 h free every Saturday. After the grace period, a week without family time or housework costs 8 extra.",
            "Полная занятость. По субботам 3 ч уходят на заботу о близких. После льготного месяца неделя без помощи дома или времени с семьёй обойдётся на 8 дороже."),
        _ => BiographyText("Part-time shifts leave 7 h free on weekdays. A regular ticket and a place with the group are separate choices.",
            "В будни свободно 7 ч. Можно купить билет самому или записаться на выезд с группой.")
    };

    // The local timetable is a projection. The application remains reversible
    // until the player chooses the named start command.
    private void OpeningTimetable(VBoxContainer heading, OpeningWeek week)
    {
        string T(string en,string ru) => BiographyText(en,ru);
        var date = _world.CurrentDate;
        var accent = new Color("f6ce8e");
        var cap = BoldLabel(heading,T("FREE HOURS  ·  ","СВОБОДНЫЕ ЧАСЫ  ·  ") +
            OverviewDate(date) + " – " + OverviewDate(date.AddDays(6)),18,accent);
        cap.Name = "opening-week";
        var times = Columns(heading,4);
        for (int i=0;i<7;i++)
        {
            var day = date.AddDays(i);
            var col = ColumnBody(times);
            col.AddThemeConstantOverride("separation",0);
            var colour = i == 0 ? accent : Sheet;
            var name = OverviewLabel(col,day.ToString("ddd",UiCulture).TrimEnd('.').ToUpper(UiCulture),16,colour);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            var hours = BoldLabel(col,week.AvailableHours[i].ToString(UiCulture),21,colour);
            hours.HorizontalAlignment = HorizontalAlignment.Center;
            hours.Name = "opening-hours-" + i;
            hours.AddThemeFontOverride("font",_figureFont);
            hours.AccessibilityName = MatchDate(day) + " · " + CareerUi("hours-short",week.AvailableHours[i]);
        }
        Rule(heading,accent,1);
        var payday = OverviewDate(week.Payday);
        var pay = Money(week.ExpectedPay);
        var wage = week.ExpectedPay > 0
            ? T($"Expected pay on {payday} · {pay}",$"Ожидаемая зарплата {payday} · {pay}")
            : T($"No shifts before {payday}. No pay due.",$"До {payday} смен нет. Зарплаты в этот раз не будет.");
        OverviewLabel(heading,wage,18,Sheet).Name = "opening-pay";
        if (week.FirstHouseholdBill is { } bill)
            OverviewLabel(heading,T("First household bill · ","Первый платёж за быт · ")+OverviewDate(bill),17,Sheet)
                .Name = "opening-household";
        if (week.Dues is { } dues)
        {
            var day = OverviewDate(dues.Day);
            var paid = Money(dues.Paid);
            var message = dues.AllPaused
                ? T($"Dues paused on {day}", $"Сбор взносов {day} приостановлен")
                : T($"Estimated dues on {day} · {paid} above the weekly reserve",
                    $"Прогноз взносов {day} · {paid} сверх недельного запаса");
            OverviewLabel(heading,message,17,Sheet).Name = "opening-dues";
        }
    }

    private void OpeningConnections(VBoxContainer pass, OpeningWeek week)
    {
        var known = week.Known.Select(CharacterName).ToArray();
        int remaining = Math.Max(0,known.Length-3);
        var sample = known.Length == 0 ? BiographyText("No introductions yet","Пока никого") :
            string.Join(", ",known.Take(3)) + (remaining > 0 ? BiographyText($" and {remaining} more",$" и ещё {remaining}") : "");
        FieldLine(pass,BiographyText("Knows","Знакомые"),sample,"opening-contacts");
    }

    /// <summary>The selection previews the terms. Only starting the career commits them.</summary>
    private void BuildCareerChooser()
    {
        var application = Columns(_careerMode, 10);
        var gate = (Texture2D)TerraceKitArt.Crop("ref13", new Rect2(484, 200, 866, 332));
        var heading = MemberPrint(application, "career-chooser-jacket", gate,
            MatchDate(_world.CurrentDate), BiographyText("FIRST WEEK", "ПЕРВАЯ НЕДЕЛЯ"), 576, 34, .93f);
        Rule(heading, Burgundy, 5);
        OverviewLabel(heading, CareerUi("chooser-intro", Money(PersonalCareer.SavingsFor(_careerOpening))),
            20, Sheet);

        var contract = new OptionButton { Name = "career-opening", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        heading.AddChild(contract);
        foreach (var opening in Enum.GetValues<CareerOpening>()) contract.AddItem(OpeningTitle(opening), (int)opening);
        contract.Select((int)_careerOpening);
        contract.ItemSelected += index =>
        {
            _careerOpening = (CareerOpening)index;
            RefreshPersonalCareer();
            FocusCareer("career-opening");
        };
        OverviewLabel(heading, OpeningTerms(_careerOpening), 18, Sheet).Name = "career-opening-terms";

        var sheet = DocumentSurface(application, "membership_card", Sheet, 1.5f, 20, 17);
        var eligible = _simulator.CareerChoices();
        if (eligible.Count == 0)
        {
            var none = AddButton(sheet, CareerUi("begin-career"), () => { });
            none.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            SetAvailability(none, CareerUi("no-eligible"));
            return;
        }

        var clubs = eligible.Select(item => item.ClubAffinity).Distinct()
            .OrderBy(id => _world.Clubs[id].Name, StringComparer.Ordinal).ToList();
        if (_careerCandidateClub is { } recordedClub && !clubs.Contains(recordedClub))
            _careerCandidateClub = null;
        var pickers = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        pickers.AddThemeConstantOverride("h_separation", 10);
        sheet.AddChild(pickers);
        if (clubs.Count > 1)
        {
            var clubFilter = new OptionButton { Name = "career-club", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
            clubFilter.FitToLongestItem = false;
            clubFilter.ClipText = true;
            clubFilter.CustomMinimumSize = new Vector2(238, 0);
            pickers.AddChild(clubFilter);
            clubFilter.AddItem(CareerUi("all-clubs"));
            foreach (var id in clubs)
                clubFilter.AddItem(ClubTableName(id));
            clubFilter.Select(_careerCandidateClub is { } selectedClub ? clubs.IndexOf(selectedClub) + 1 : 0);
            clubFilter.ItemSelected += index =>
            {
                _careerCandidateClub = index == 0 ? null : clubs[(int)index - 1];
                if(_startRoute is { } route && !_simulator.SupporterStarts(_careerCandidateClub).Any(o=>o.Route==route))
                {
                    _startRoute=null;
                    _careerOpening=CareerOpening.Regular;
                    if(_applicationDraft?.Campaign==_world) _applicationDraft.Aim=CareerAim.None;
                }
                RefreshPersonalCareer();
                FocusCareer("career-club");
            };
        }

        var routes=_simulator.SupporterStarts(_careerCandidateClub);
        var rolePicker=new OptionButton{Name="career-route",FitToLongestItem=false,ClipText=true};
        heading.AddChild(rolePicker);
        rolePicker.AddItem(BiographyText("All supporters · choose freely","Все болельщики · свободный выбор"));
        foreach(var role in Enum.GetValues<StartingRoute>())
        {
            if((int)role>(int)StartingRoute.Organizer && (_world.CircuitOrigin?.Key!=StandCompact.Circuit ||
                _world.StandMinutes.Count==0)) break;
            int count=routes.Count(o=>o.Route==role);
            rolePicker.AddItem(StartTitle(role)+"   /   "+count);
            rolePicker.SetItemDisabled((int)role+1,count==0);
        }
        if(_startRoute is { } prior && !routes.Any(o=>o.Route==prior)) _startRoute=null;
        rolePicker.Select(_startRoute is { } selected?(int)selected+1:0);
        rolePicker.ItemSelected+=index=>
        {
            _startRoute=index>0?(StartingRoute)(index-1):null;
            _careerOpening=_startRoute is { } role?SupporterStart.Contract(role):CareerOpening.Regular;
            if(_applicationDraft?.Campaign==_world)
                _applicationDraft.Aim=_startRoute is { } use?SupporterStart.Aim(use):CareerAim.None;
            RefreshPersonalCareer();
            FocusCareer("career-route");
        };
        var proposed=routes.Where(o=>o.Route==_startRoute).ToDictionary(o=>o.Person);
        var choices = eligible.Where(item => (_careerCandidateClub is null || item.ClubAffinity == _careerCandidateClub) &&
            (!_startRoute.HasValue || proposed.ContainsKey(item.Id))).ToList();
        if (_careerCandidate is not { } wanted || choices.All(item => item.Id != wanted)) _careerCandidate = choices[0].Id;
        var chosen = choices.First(item => item.Id == _careerCandidate);
        var supporters = new OptionButton
        {
            Name = "career-candidate", ClipText = true, FitToLongestItem = false, TooltipText = chosen.Name,
            CustomMinimumSize = new Vector2(395, 0), SizeFlagsHorizontal = SizeFlags.ShrinkBegin
        };
        pickers.AddChild(supporters);
        for (var index = 0; index < choices.Count; index++)
        {
            supporters.AddItem($"{CharacterName(choices[index].Id)} · {ClubTableName(choices[index].ClubAffinity)}");
            if (choices[index].Id == chosen.Id) supporters.Select(index);
        }
        supporters.ItemSelected += index =>
        {
            _careerCandidate = choices[(int)index].Id;
            RefreshPersonalCareer();
            FocusCareer("career-candidate");
        };

        var origin=proposed.GetValueOrDefault(chosen.Id);
        if(origin!=null)
            OverviewLabel(heading,StartDescription(origin.Route),18,Sheet).Name="career-route-title";
        var week = _simulator.PreviewOpeningWeek(chosen.Id,_careerOpening);
        OpeningTimetable(heading,week);
        var club = _world.Clubs[chosen.ClubAffinity];
        var card = new HBoxContainer { Name = "career-candidate-identity" };
        card.AddThemeConstantOverride("separation", 20);
        var pass = sheet;
        Rule(pass, RuleInk, 1);
        var headingRow = Columns(pass);
        ClubPrint(headingRow, club, 60);
        var clubCaption = ColumnBody(headingRow);
        BoldLabel(clubCaption, ClubTableName(club.Id).ToUpper(UiCulture), 22, Burgundy);
        OverviewLabel(clubCaption, LongDate(_world.CurrentDate), 17, Ink);
        Rule(pass, Burgundy, 2);
        pass.AddChild(card);
        var photograph = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin };
        TerracePresentation.UseStyle(photograph, "panel", (StyleBox)TerraceKitArt.Skin("photo_frame", 7) ?? PaperStyle(Ink, RuleInk, 5, 5));
        card.AddChild(photograph);
        AddCareerPortrait(photograph, chosen, 194);
        var details = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        card.AddChild(details);
        EditorialLabel(details, CharacterName(chosen.Id), 33, Ink);
        FieldLine(details, CareerUi("supports"), $"{ClubTableName(club.Id)}, {AtlasCityLabel(club.City)}");
        FieldLine(details, CareerUi("age"), chosen.Age(_world.CurrentDate).ToString(CultureInfo.InvariantCulture));
        FieldLine(details, CareerUi("lives-in"), AtlasCityLabel(week.Residence), "opening-residence");
        if (chosen.Skills.Count > 0)
            FieldLine(details, BiographyText("Skills", "Навыки"), string.Join(", ", chosen.Skills.OrderBy(skill => skill).Select(LocalizedSkill)));
        var groups = _world.Organizations.Values.Where(item => item.Members.TryGetValue(chosen.Id, out var status) && WorldState.IsCurrentMember(status))
            .OrderBy(item => item.Name, StringComparer.Ordinal)
            .Select(item => $"{OrganizationName(item.Id)} ({MembershipStatusLabel(item.Members[chosen.Id]).ToLowerInvariant()})").ToList();
        FieldLine(pass, CareerUi("groups"), groups.Count == 0 ? CareerUi("no-groups") : string.Join(", ", groups));

        Rule(pass, RuleInk, 1);
        OpeningConnections(pass,week);
        var draft=CareerApplicationForm(pass,chosen);
        var start = AddButton(pass, CareerUi("begin-as", _applicationDraft.Preview), () =>
        {
            var fields=draft();
            if (fields==null) return;
            RunCareerAction(() =>
            {
                if(origin==null) _simulator.BeginWithProfile(chosen.Id,_careerOpening,fields);
                else
                {
                    _simulator.BeginFromRoute(origin,_careerOpening,fields);
                    if(origin.IsStandOpening()) _careerGroup=origin.Group;
                }
                _startRoute=null;
                _applicationDraft=null;
                _careerOpening = CareerOpening.Regular;
                _choosingCareer = false;
                _careerCandidate = null;
                return CareerUi("career-started");
            }, "begin");
        });
        start.Name="application-start";
        start.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        start.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        start.CustomMinimumSize = new Vector2(0, 49);
        PrimaryStyle(start);

        BuildApplicantFixtures(chosen.ClubAffinity);

        // A contact sheet alongside the full selector. Selecting a face only changes the preview.
        if (choices.Count <= 1) return;
        var strip = Columns(pass, 8);
        var first = Math.Max(0, Math.Min(supporters.Selected - 3, choices.Count - 7));
        for (int index = first; index < Math.Min(choices.Count, first + 7); ++index)
        {
            var choice = choices[index];
            var face = AddButton(strip, "", () =>
            {
                _careerCandidate = choice.Id;
                RefreshPersonalCareer();
                FocusCareer("career-candidate");
            });
            face.Name = "candidate-face-" + choice.Id.Value;
            face.TooltipText = face.AccessibilityName = choice.Name + " · " + _world.Clubs[choice.ClubAffinity].Name;
            face.Icon = SupporterMark(choice.Id);
            face.IconAlignment = HorizontalAlignment.Center;
            face.ExpandIcon = true;
            face.CustomMinimumSize = new Vector2(0, 92);
            face.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            face.ToggleMode = true;
            face.SetPressedNoSignal(choice.Id == chosen.Id);
            face.AddThemeConstantOverride("icon_max_width", 77);
            StyleFixtureTab(face);
        }
    }

    private void BuildApplicantFixtures(ClubId supported)
    {
        // The applicant may support a different club from the one selected on the group desk.
        var games = _world.Fixtures.Where(f => f.Date > _world.CurrentDate && f.Result is null
                && _world.SupporterVenueOf(supported, f) is not null)
            .OrderBy(f => f.Date).ThenBy(f => f.Id.Value).Take(3).ToList();
        if (games.Count == 0) return;
        var dates = Columns(_careerMode, 10);
        dates.Name = "career-applicant-fixtures";
        foreach (var game in games)
        {
            var slip = DocumentSurface(dates, "ticket", Sheet, 1, 16, 11);
            var line = Columns(slip, 13);
            var home = _world.SupporterVenueOf(supported, game) == MatchdayVenue.Home;
            ClubPrint(line, _world.Clubs[home ? game.AwayClubId : game.HomeClubId], 63);
            var fixture = ColumnBody(line);
            var venue = CareerUi(home ? "home" : "away");
            BoldLabel(fixture, MatchDate(game.Date) + "   /   " + venue.ToUpper(UiCulture), 18, Burgundy);
            EditorialLabel(fixture, FixtureLabel(game), 25, Ink);
            Rule(slip, RuleInk, 1);
            var (ground, city) = _world.VenueOf(game);
            OverviewLabel(slip, string.Join("   ·   ", new[] { AtlasCityLabel(city), ground }
                .Where(text => !string.IsNullOrWhiteSpace(text))), 17, Ink);
        }
    }

    /// <summary>The masthead: whose diary this is, and personal funds as the largest figure on the screen.</summary>
    private void BuildCareerHead(PersonalCareer career, Character character, PassportView passport)
    {
        var head = SupporterArtMount(_careerMode, "career-journal-cover");
        PrintPhoto(head.GetParent<Control>(), TerraceKitArt.Photo("material_graphite"), .6f, .52f);
        head.AddThemeConstantOverride("separation", 24);
        var portrait = new PanelContainer { Name = "career-identity-portrait", SizeFlagsVertical = SizeFlags.ShrinkCenter };
        TerracePresentation.UseStyle(portrait, "panel", (StyleBox)TerraceKitArt.Skin("photo_frame", 9) ?? PaperStyle(Sheet, RuleInk, 7, 7));
        head.AddChild(portrait);
        AddCareerPortrait(portrait, character, 222);
        var title = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = .8f,
            SizeFlagsVertical = SizeFlags.ShrinkCenter };
        title.AddThemeConstantOverride("separation", 4);
        head.AddChild(title);
        var journal = CareerUi("diary-kicker").ToUpper(UiCulture);
        CareerKicker(title, journal, TerraceDesign.Focus);
        EditorialLabel(title, career.PersonalLabel(character,_russian), 47, Sheet);
        if (career.CurrentName is { Nickname.Length: > 0 } current)
            OverviewLabel(title,SignatureText(current),18,TerraceDesign.Focus).Name = "journal-signature";
        var club = _world.Clubs[_world.PrimaryClub(character.Id)];
        var colour = TerraceDesign.ResolveClubTheme(club);
        Rule(title, colour.Palette.Accent, 5);
        var woven = new Control { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(27,0) };
        head.AddChild(woven);
        head.MoveChild(woven, 0);
        woven.Draw += () =>
        {
            woven.DrawRect(new Rect2(Vector2.Zero, woven.Size), colour.Palette.Deep);
            for (float y = 9; y < woven.Size.Y - 19; y += 37)
            {
                woven.DrawLine(new Vector2(0,y+11), new Vector2(27,y), Sheet, 5);
                woven.DrawLine(new Vector2(0,y+18), new Vector2(27,y+7), colour.Palette.Accent, 3);
            }
        };
        woven.Resized += woven.QueueRedraw;
        OverviewLabel(title, CareerUi("diary-owner", ClubTableName(club.Id),
            character.Age(_world.CurrentDate).ToString(CultureInfo.InvariantCulture), LongDate(career.StartedOn)), 19, new Color("d9d3c4"));
        var membership = _world.Organizations.Values.Where(g => g.Members.TryGetValue(character.Id, out var status) && WorldState.IsCurrentMember(status))
            .OrderBy(g => g.Name, StringComparer.Ordinal).FirstOrDefault();
        if (membership is not null)
            OverviewLabel(title, $"{OrganizationName(membership.Id)} · {MembershipStatusLabel(membership.Members[character.Id])}", 19, Sheet);
        if (character.Locality is { } locality)
            OverviewLabel(title, CareerUi("lives-in") + " · " + AtlasCityLabel(locality), 17, new Color("d9d3c4"));
        var nextBooked = career.Trips.Where(trip => trip.Result is null).Join(_world.Fixtures,
            trip => trip.FixtureId, fixture => fixture.Id, (_, fixture) => fixture)
            .Where(fixture => fixture.Date >= _world.CurrentDate).OrderBy(fixture => fixture.Date).ThenBy(fixture => fixture.Id.Value).FirstOrDefault();
        if (nextBooked is not null)
            BoldLabel(title, BiographyText("Booked", "Билет") + $" · {MatchDate(nextBooked.Date)} · {FixtureLabel(nextBooked)}", 17, new Color("efb49c"));
        Rule(title, new Color("716a59"), 1);
        BoldLabel(title, Money(_world.PersonalBalance(character.Id)) + " · " + CareerUi("funds-unit"), 20, Sheet);
        var links = new HFlowContainer { Name = "career-journal-links" };
        title.AddChild(links);
        BuildCounterEntry(links);
        BuildArtistLink(links,career);
        void Bookmark(string text, string node)
        {
            var link = RoomLink(links, text, () =>
            {
                if (_careerMode.FindChild(node, true, false) is not Control target) return;
                if (target is FoldableContainer fold) fold.Folded = false;
                target.FocusMode = FocusModeEnum.All;
                target.GrabFocus();
                // Align to the top after the fold and keyboard focus have both completed.
                // EnsureControlVisible alone can keep the previously focused link on a short page.
                void ToPage()
                {
                    if (!IsInstanceValid(target) || !target.IsVisibleInTree() || !target.HasFocus()) return;
                    _campaignScroll.ScrollVertical += (int)Math.Round(target.GlobalPosition.Y - _campaignScroll.GlobalPosition.Y);
                }
                ToPage();
                Callable.From(ToPage).CallDeferred();
            });
            link.Name = "jump-" + node;
        }
        ArchiveRequestLink(links);
        if (_simulator.PendingTeachingInvitation() is { } invite)
        {
            var sender = CharacterName(invite.Letter.Sender);
            var prompt = BiographyText($"From {sender} · 2h", $"Просьба от {sender} · 2 ч");
            RoomLink(links,prompt,() =>
            {
                if (_careerGroup != invite.Letter.Group)
                {
                    _careerGroup = invite.Letter.Group;
                    RefreshPersonalCareer();
                }
                ReadPaper(_journalDesk,"membership");
            }).Name = "jump-teaching-letter";
        }
        RoomLink(links, BiographyText("My story", "Мой путь"), () => ReadPaper(_journalDesk, "career-path")).Name = "jump-career-path";
        Bookmark(BiographyText("Passport", "Паспорт"), "career-passport");
        Bookmark(BiographyText("Diary", "Дневник"), "career-diary-pages");
        // The diary cover carries a picture from the latest stamped ground, or the
        // home ground while there are no stamps. A ticket is never counted as a visit.
        var last = passport.Entries.LastOrDefault();
        var lastMatch = last == null ? null : _world.Fixtures.FirstOrDefault(f => f.Id == last.FixtureId);
        var venue = lastMatch == null ? club.HomeVenueId : _world.GroundIdOf(lastMatch);
        var photo = StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(venue?.Value));
        if (photo != null)
        {
            var titleLine = lastMatch == null ? BiographyText("Home ground", "Домашняя арена")
                : BiographyText("Last stamp", "Последняя отметка");
            var dateLine = lastMatch == null ? ClubTableName(club.Id) : MatchDate(last.Date) + "\n" + last.Ground;
            var plate = PhotoLink(head, "career-ground-print", photo, titleLine, dateLine, () =>
            {
                if (_careerMode.FindChild("jump-career-passport", true, false) is Button button)
                    button.EmitSignal(BaseButton.SignalName.Pressed);
            }, 168);
            plate.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            plate.SizeFlagsStretchRatio = .66f;
            plate.TooltipText = dateLine + "   →   " + BiographyText("Passport", "Паспорт");
        }
        BuildCareerReceipt(head, career);

        // A rejected action is reported here, where the player is looking, until the day changes.
        if (_careerRejection is { } rejected && rejected.On == _world.CurrentDate)
            BoldLabel(_careerMode, CareerUi("not-done", rejected.Message), 21, Burgundy);
    }

    /// <summary>The left page: date, free hours, what today already holds, work, what can still be done, and condition.</summary>
    private string CivilJobLabel(CivilJob job) => job switch
    {
        CivilJob.ParcelCounter=>BiographyText("Parcel counter clerk","Оператор пункта выдачи"),
        CivilJob.SportsHall=>BiographyText("Sports hall assistant","Помощник в спортзале"),
        CivilJob.CommunityDesk=>BiographyText("Community coordinator","Координатор местных проектов"),
        CivilJob.ArchiveRoom=>BiographyText("Collection cataloguer","Составитель описи архива"),
        CivilJob.CopyDesk=>BiographyText("Match report editor","Редактор отчётов о матчах"),
        _=>BiographyText("Library assistant","Помощник библиотекаря")
    };

    private string ExperienceDates(CivilPosting post)
    {
        var subject=post.Job switch
        {
            CivilJob.SportsHall=>BiographyText("Sessions","Занятия"),
            CivilJob.CommunityDesk=>BiographyText("Volunteer shifts","Волонтёрские смены"),
            CivilJob.ArchiveRoom=>BiographyText("Collection records","Записи в коллекции"),
            _=>BiographyText("Published pieces","Публикации")
        };
        if(post.CoverProof!=null) subject=BiographyText("Workshop cover · Wednesday only","Подмена в мастерской · только по средам");
        return subject+" · "+OverviewDate(post.Work.First.Day)+" / "+OverviewDate(post.Work.Latest.Day);
    }

    private void PrintPostingWork(VBoxContainer sheet,CivilPosting post)
    {
        if(post.Work==null) return;
        OverviewLabel(sheet,ExperienceDates(post),18,Burgundy).Name="civil-examples";
        int wed=post.ExtraHours(post.First.AddDays(2)),fri=post.ExtraHours(post.First.AddDays(4));
        OverviewLabel(sheet,BiographyText($"Work hours · Wed {wed:+#;-#;0}, Fri {fri:+#;-#;0}. Changing schedule ends the job.",
            $"Рабочие часы · ср {wed:+#;-#;0}, пт {fri:+#;-#;0}. При смене графика подработка закончится."),17,Ink);
    }

    private string PostingCaption(CivilPosting post)
    {
        var end=_world.Career?.PostingEnd(post) ?? post.End;
        return CivilJobLabel(post.Job)+(post.CoverProof!=null ? BiographyText(" · Wed"," · ср") : "")+"   /   "+(end<=post.First
            ? BiographyText("Cancelled before the first shift","Отменено до первой смены")
            : OverviewDate(post.First)+" — "+OverviewDate(end.AddDays(-1)));
    }

    private string ParcelCaption(ParcelNotice notice) => BiographyText(
        $"Depot stoppage · parcel shifts cancelled from {LongDate(notice.Closed)}. The base part-time job stays. Work already done still counts.",
        $"Остановка депо · с {LongDate(notice.Closed)} дополнительные смены в пункте выдачи отменены. Основная работа остаётся. Отработанные часы оплатят.");

    private void JobVacancies(VBoxContainer body,PersonalCareer career)
    {
        if(!career.IsPersonalMode || career.Employment!=PersonalEmployment.PartTime) return;
        var today=_world.CurrentDate;
        Rule(body,RuleInk,1);
        if(career.ParcelLoss is { } loss && career.Postings?.Find(p=>p.Entry(career).Id==loss.Appointment) is { } former &&
            today<former.End && career.ContractOn(today)==former.Contract)
            OverviewLabel(body,ParcelCaption(loss),18,Burgundy).Name="civil-notice";
        if(career.PostingOn(today) is { } live)
        {
            BoldLabel(body,PostingCaption(live),19,Burgundy).Name="civil-active";
            if(career.PostingEnd(live)!=live.End) return;
            if(live.Work!=null)
            {
                PrintPostingWork(body,live);
                return;
            }
            OverviewLabel(body,live.Job==CivilJob.ParcelCounter
                ? BiographyText("Wed and Fri · two extra hours each, less recovery. The assignment ends if you change schedule.",
                    "Ср и пт · по два дополнительных часа, меньше отдыха. Смена графика завершит подработку.")
                : BiographyText("Wed · two hours free, Fri · one hour free. Lower pay. Changing schedule ends the assignment.",
                    "Ср · свободны ещё два часа, пт · ещё час. Доход ниже. Смена графика завершит подработку."),17,Ink);
            return;
        }
        var first=_simulator.PreviewCivilPost(CivilJob.ParcelCounter);
        if(first.Block==PostBlock.Training)
        {
            OverviewLabel(body,BiographyText("Temporary jobs open after the placement.","После практики можно брать подработки."),17,MutedInk);
            return;
        }
        var start=OverviewDate(first.Post.First);
        var due=OverviewDate(first.Post.First.AddDays(7));
        OverviewLabel(body,BiographyText($"Four weeks from {start} · pay on {due} / free hours on Wed and Fri",
            $"Четыре недели с {start} · выплата {due} / свободные часы в ср и пт"),17,Burgundy);
        var jobs=Columns(body,8);
        foreach(var offer in new[]{first,_simulator.PreviewCivilPost(CivilJob.LibraryDesk)}.Concat(_simulator.EarnedPostings()))
        {
            var post=offer.Post;
            var key="civil-"+post.Job+(post.CoverProof!=null ? "-Wednesday" : "");
            var line=(post.CoverProof!=null ? BiographyText("Both hours on Wednesday","Оба часа в среду") : CivilJobLabel(post.Job))+"\n"+(offer.Block==PostBlock.Depot ? BiographyText("Intake paused","Набор приостановлен")
                : Money(offer.Pay)+"   /   "+offer.HoursWed+" · "+offer.HoursFri);
            var row=jobs;
            if(post.Work!=null)
            {
                row=Columns(body,8);
                var proof=OverviewLabel(row,ExperienceDates(post),17,Ink);
                proof.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            }
            var pick=AddButton(row,line,()=>RunCareerAction(()=>PostingCaption(_simulator.SignCivilPost(offer)),"work-PartTime"));
            pick.Name=key;
            pick.SizeFlagsHorizontal=SizeFlags.ExpandFill;
            pick.AutowrapMode=TextServer.AutowrapMode.WordSmart;
            pick.SetMeta("first_pay_cents",(long)(offer.Pay*100));
            pick.SetMeta("wed",offer.HoursWed);
            pick.SetMeta("fri",offer.HoursFri);
            if(offer.Block==null) continue;
            var reason=offer.Block==PostBlock.Depot ? BiographyText("Waiting for the depot to resume service.",
                "Ждём возобновления работы депо.") : offer.Clash is { } clash ? BiographyText("A prior commitment takes priority on ",
                "Уже есть обязательство на ")+LongDate(clash) : BiographyText("The shift is already booked.","Смена уже занята.");
            SetAvailability(pick,reason);
            OverviewLabel(body,CivilJobLabel(post.Job)+" · "+reason,17,Burgundy).Name=key+"-clash";
        }
        if(first.Block==PostBlock.Depot)
        {
            var payday=first.Post.First.AddDays(7);
            var baseline=career.PayWeek(payday,_world.EconomyAt(_world.Characters[career.CharacterId].ClubAffinity,payday).HouseholdIncome);
            var pay=Money(baseline.Amount);
            var label=OverviewLabel(body,BiographyText(
                $"Keep your regular hours · {pay} on {due}. The library frees up three hours a week.",
                $"Без подработки {due} вы получите {pay}. В библиотеке освободятся три часа в неделю."),17,Ink);
            label.Name="civil-base";
            label.SetMeta("base_cents",(long)(baseline.Amount*100));
            return;
        }
        OverviewLabel(body,BiographyText("Long shifts cost one recovery point each. Two different days of sport, volunteering, collecting or published work can open a job in that field.",
            "Каждый длинный день отнимает балл восстановления. Два занятия, смены, предмета коллекции или публикации в разные дни открывают подработку по профилю."),17,MutedInk);
    }

    // The two papers share a single wheel and reading order. Move only the
    // contents inside the shorter sheet. Leave the skin, layout and scrollbar
    // extent fixed so that neither page can resize the other as it moves.
    private void KeepDayInView(VBoxContainer sheet)
    {
        var panel=(PanelContainer)sheet.GetParent();
        var scroll=_campaignScroll;
        var bar=scroll.GetVScrollBar();
        var content=scroll.GetChild<Control>(0);
        var viewport=GetViewport();
        sheet.SizeFlagsVertical=SizeFlags.ShrinkBegin;
        var paper=panel.GetThemeStylebox("panel");
        float top=paper.ContentMarginTop;
        float padding=top+paper.ContentMarginBottom;
        float Origin() => panel.GlobalPosition.Y-content.GlobalPosition.Y;
        void Follow()
        {
            if (!sheet.IsVisibleInTree()) return;
            var extra=Mathf.Max(0,panel.Size.Y-padding-sheet.Size.Y);
            var own=Mathf.Max(0,sheet.Size.Y+padding-scroll.Size.Y);
            var offset=Mathf.Clamp((float)bar.Value-Origin()-own,0,extra);
            var y=Mathf.Round(top+offset);
            if (!Mathf.IsEqualApprox(sheet.Position.Y,y)) sheet.Position=new(sheet.Position.X,y);
        }
        void Scroll(double _) => Follow();
        void Focus(Control control)
        {
            if (!scroll.FollowFocus || !sheet.IsVisibleInTree() || !sheet.IsAncestorOf(control)) return;
            // Native follow-focus can move the wheel by less than the pinned
            // distance. Restore the actual document coordinate when tabbing back.
            Callable.From(() =>
            {
                if (!IsInstanceValid(sheet) || !sheet.IsVisibleInTree() || !IsInstanceValid(control) ||
                    viewport.GuiGetFocusOwner()!=control || !sheet.IsAncestorOf(control)) return;
                var screen=scroll.GetGlobalRect();
                var rect=control.GetGlobalRect();
                if (rect.Position.Y<screen.Position.Y)
                    scroll.ScrollVertical=Mathf.FloorToInt(Origin()+top+rect.Position.Y-sheet.GlobalPosition.Y)-4;
                else if (rect.End.Y>screen.End.Y)
                    scroll.ScrollVertical+=Mathf.CeilToInt(rect.End.Y-screen.End.Y)+4;
            }).CallDeferred();
        }
        // PlacePaper moves the existing spread into the open journal, then
        // puts it back. Each such move sends an exit and a fresh entry.
        var connected=false;
        void Attach()
        {
            if (connected) return;
            connected=true;
            bar.ValueChanged+=Scroll;
            scroll.Resized+=Follow;
            viewport.GuiFocusChanged+=Focus;
            Follow();
        }
        panel.SortChildren+=Follow;
        sheet.SortChildren+=Follow;
        sheet.VisibilityChanged+=Follow;
        sheet.TreeEntered+=Attach;
        sheet.TreeExiting+=()=>
        {
            if (!connected) return;
            connected=false;
            viewport.GuiFocusChanged-=Focus;
            scroll.Resized-=Follow;
            bar.ValueChanged-=Scroll;
        };
        if (sheet.IsInsideTree()) Attach();
    }

    private void BuildPersonalSchedule(VBoxContainer page, PersonalCareer career, FinancialTransaction[] payments)
    {
        var today = _world.CurrentDate;
        MemberPrint(page, "career-workday-print", TerraceKitArt.Photo("world_station_hall"),
            AtlasCityLabel(_world.Characters[career.CharacterId].Locality ?? _world.Clubs[_world.Characters[career.CharacterId].ClubAffinity].City)
                + "   /   " + CareerUi($"job-{career.Employment}"), today.ToString("dddd, d MMMM yyyy", UiCulture), 96);

        var entries = DayEntries(career, today).ToList();
        var free = _simulator.PersonalFreeHours(today);
        var booked = entries.Sum(entry => entry.Hours);
        var headline = Columns(page,8);
        var cash = Money(_world.PersonalBalance(career.CharacterId));
        BoldLabel(headline,BiographyText($"Personal funds · {cash}",$"Личные средства · {cash}"),20,Ink)
            .SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var dayHealth = BoldLabel(headline,BiographyText($"Health · {career.Health}/100",$"Здоровье · {career.Health}/100"),18,
            career.Health < 50 ? Burgundy : MutedInk);
        dayHealth.Name = "day-condition";
        dayHealth.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        dayHealth.HorizontalAlignment = HorizontalAlignment.Right;
        HourStrip(page, booked, free);
        int weekPosition=page.GetChildCount();
        PersonalStandQuestions(page);
        var festival=PersonalFestivalCalls(page,career);
        BuildPersonalShare(page,career);
        BuildPersonalLetter(page,career);
        BuildWitnessPage(page,career);
        BuildWitnessFolio(page,career);
        BuildLeavingContacts(page,career);
        if(career.LettersHome?.LastOrDefault() is { Missed:{ } whenMissed } recent &&
            today.DayNumber-whenMissed.DayNumber<=14 && !career.CanAnswer(today))
            BuildRepairOffer(page,recent.Request.Reader,"day");
        if (career.Continuity==null && _world.ClubTransitions.Count!=0 && _simulator.FirstHomeDecision()!=null)
            RoomLink(page,BiographyText("First home game after the sale","Первый домашний матч после смены владельца"),
                ()=>ReadPaper(_journalDesk,"travel-book")).Name="continuity-open";

        var daily = !festival && free > 0 ? _simulator.PersonalDayAlternative() : null;
        VBoxContainer suggestion=null;
        if (daily!=null)
        {
            suggestion=new VBoxContainer { Name="personal-day-suggestion" };
            page.AddChild(suggestion);
            TodayOption(suggestion,career,free,daily);
        }
        PersonalWeekFold(page,career,weekPosition,suggestion,daily?.Visit);
        foreach (var entry in entries)
            RecordLine(page, CareerUi("hours-short", entry.Hours.ToString(CultureInfo.InvariantCulture)), entry.Text, Ink, gutter: 56);

        Rule(page, RuleInk, 1);
        var shifts = DocumentSurface(page, "document", Sheet, marginX: 12, marginY: 10);
        shifts.Name = "career-work-register";
        BoldLabel(shifts, CareerUi("work").ToUpper(UiCulture), 19, Burgundy);
        var account = career.CharacterId.Value.ToString();
        var pay = payments.LastOrDefault(item => item.Destination == account && item.Category == "Personal: Weekly pay");
        OverviewLabel(shifts, $"{CareerUi($"job-{career.Employment}")}. "
            + (pay is null ? CareerUi("no-pay") : CareerUi("last-pay", Money(pay.Amount), OverviewDate(pay.Date))), 19, Ink);
        var payday = PersonalCareer.NextPayDay(today);
        var due = OverviewDate(payday);
        if (career.Opening is { } opening)
        {
            var line = opening == CareerOpening.Trainee && !career.OnPlacement(today)
                ? (career.LogisticsCourseBefore(today) ? BiographyText("Qualified · part-time rate 36", "Курс окончен · ставка на полдня 36")
                    : BiographyText("Part-time rate 30 · finish logistics for 36", "Ставка на полдня 30 · с курсом логистики 36"))
                : opening == CareerOpening.Carer
                    ? BiographyText("Family care · Saturday 3 h. Help at home or spend time with family this week to save 8 on the next bill.",
                        "Забота о близких · в субботу занято 3 ч. Помощь дома или день с семьёй экономят 8 в неделю после льготного месяца.")
                    : OpeningTerms(opening);
            if (opening == CareerOpening.Carer && career.SundayBooking(payday.AddDays(-1)) != null)
                line = BiographyText("Family care · Saturday 3 h. Sunday visit covers this week's care.",
                    "Забота о близких · в субботу занято 3 ч. Воскресная встреча покрывает уход на этой неделе.");
            OverviewLabel(shifts, line, 17, Burgundy).Name = "career-opening-schedule";
            if (_simulator.PreviewMemberDues() is { } fee)
            {
                var last = career.Contributions?.LastOrDefault();
                var waived = last is { Paid: 0 } ? BiographyText(" · previous dues waived", " · прошлый взнос отменён") : "";
                var reserve = Money(career.ProtectedSavings(fee.Day));
                var share = Money(fee.Assessed);
                var estimate = Money(fee.Paid);
                OverviewLabel(shifts, fee.AllPaused ? BiographyText(
                    $"{OverviewDate(fee.Day)} · Collection paused · group reserves cover planned costs",
                    $"{OverviewDate(fee.Day)} · Сбор приостановлен · группе хватает резерва") : BiographyText(
                    $"Dues on {OverviewDate(fee.Day)} · share {share} · estimated payment {estimate} · protected {reserve}",
                    $"Взносы {OverviewDate(fee.Day)} · доля {share} · прогноз оплаты {estimate} · неприкосновенный запас {reserve}") + waived,
                    17, Ink).Name = "career-member-dues";
            }
        }
        OverviewLabel(shifts, BiographyText($"Estimated pay on {due}  /  Monday hours after work  /  health change",
            $"Прогноз на {due}  /  в понедельник после работы  /  здоровье"), 17, Burgundy).Name = "career-pay-legend";
        // A flow, so the three schedules wrap rather than widen the page in Russian or on a narrow window.
        var work = new HFlowContainer();
        work.AddThemeConstantOverride("h_separation", 8);
        work.AddThemeConstantOverride("v_separation", 8);
        shifts.AddChild(work);
        string blockedChange = null;
        var conflicts = new List<string>();
        foreach (var employment in Enum.GetValues<PersonalEmployment>())
        {
            var label = CareerUi($"job-{employment}");
            var key = $"work-{employment}";
            var offer = _simulator.PreviewPersonalEmployment(employment);
            var week = offer.NextPay;
            var details = $"{Money(week.Amount)}  /  {CareerUi("hours-short", offer.WeekdayHours)}  /  {week.HealthChange:+0;-0;0}";
            var shift = AddButton(work, label + "\n" + details, () => RunCareerAction(() =>
            {
                _simulator.ChangePersonalEmployment(employment);
                return CareerUi("work-changed", label);
            }, key));
            shift.Name = key;
            shift.SetMeta("pay_cents", (long)(week.Amount * 100));
            shift.SetMeta("weekday_hours", offer.WeekdayHours);
            shift.SetMeta("health_delta", week.HealthChange);
            var current = employment == career.Employment;
            if (current)
            {
                var held = PaperStyle(Burgundy, TerraceDesign.Focus, 12, 8);
                held.SetBorderWidthAll(0);
                held.BorderWidthBottom = 3;
                TerracePresentation.UseStyle(shift, "disabled", held);
                shift.AddThemeColorOverride("font_disabled_color", Sheet);
            }
            var block = _simulator.PersonalEmploymentUnavailableReason(employment);
            var reason = CareerRestrictionText(block);
            SetAvailability(shift, reason);
            var breakdown = BiographyText($"This week · full shifts {week.FullDays}, part shifts {week.PartDays} of {week.Weekdays} weekdays",
                $"На этой неделе · полных смен {week.FullDays}, неполных {week.PartDays}. Будних дней {week.Weekdays}");
            if (career.WorkedAfterShift(payday, (today, employment)) && !career.HasHousework(payday))
                breakdown += BiographyText($" · prepared meal {Money(PersonalCareer.PreparedMeal)} unless you cook",
                    $" · готовый ужин {Money(PersonalCareer.PreparedMeal)}, если не приготовить дома");
            shift.TooltipText = reason is null ? breakdown : reason + "\n" + breakdown;
            if (offer.ConflictDay is { } conflict && (current || reason is null || block == AwayStay.ShiftConflict))
                conflicts.Add($"{label} · {OverviewDate(conflict)} · {CareerUi("short-hours", offer.Shortfall)}");
            if (!current && reason is not null) blockedChange = reason;
        }
        if (conflicts.Count > 0) OverviewLabel(shifts, string.Join("\n", conflicts), 18, Burgundy).Name = "career-pay-conflict";
        JobVacancies(shifts,career);
        var budget = _simulator.PreviewHousehold();
        if (budget is not null)
        {
            BuildLeaseOptions(shifts,career,budget);
            ResidenceOptions(shifts,career,budget);
            var cost = Money(budget.Cost);
            var net = Money(budget.Remaining);
            var text = BiographyText($"Household costs on {due} · −{cost}   /   funds after pay and costs {net}",
                $"На хозяйство {due} · −{cost}   /   после зарплаты и расходов останется {net}");
            if (budget.HouseworkDone) text += BiographyText(" · helped at home", " · помощь по дому учтена");
            var age = _world.Characters[career.CharacterId].Age(budget.Due);
            if (age >= 45 && career.ShiftWeekEligible(budget.Due))
                text += BiographyText($" · at {age} part-time weeks restore up to {PersonalCareer.PartTimeRecovery(age)} health",
                    $" · в {age} при неполной занятости восстанавливается до {PersonalCareer.PartTimeRecovery(age)} здоровья за неделю");
            if (career.WorkedAfterShift(budget.Due))
            {
                var fatigue = career.ShiftFatigue(budget.Due, age);
                var meal = Money(PersonalCareer.PreparedMeal);
                text += BiographyText(" · extra work after a shift", " · нагрузка после смены");
                text += budget.HouseworkDone
                    ? BiographyText(" · meal prepared at home", " · ужин приготовлен дома")
                    : BiographyText($" · meal {meal} included, cook at home to save it", $" · в том числе {meal} за ужин, можно приготовить дома");
                text += fatigue == 0 ? BiographyText(" · rested", " · отдых учтён")
                    : BiographyText($" · −{fatigue} health in the forecast. Rest for 2 h before Monday to avoid it.",
                        $" · в прогнозе −{fatigue} здоровья. До понедельника отдохните 2 ч, чтобы избежать потери.");
            }
            if (career.Opening == CareerOpening.Carer && !career.HelpedBefore(budget.Due, 7))
                text += PresentationSettingsDialog.BriefNotices
                    ? BiographyText(" · home support 8 included", " · помощь дома 8 включена")
                    : BiographyText(" · includes 8 for care", " · в том числе 8 за уход");
            if (career.NeedsCover(budget.Due))
                text += PresentationSettingsDialog.BriefNotices
                    ? BiographyText(" · before Monday, family time or housework prevents a charge of 13 and −4 health",
                        " · до понедельника побудьте с семьёй или помогите дома, чтобы избежать расхода 13 и потери 4 здоровья")
                    : BiographyText(" · includes 13 for home help, −4 health. Spend time with family or help at home before Monday to avoid both.",
                    " · в том числе 13 за помощь по дому, здоровье −4. До понедельника можно побыть с семьёй или помочь по дому, чтобы избежать обеих потерь.");
            else if (budget.Due.DayNumber - career.StartedOn.DayNumber >= PersonalCareer.IntroDays
                && !career.HelpedBefore(budget.Due, PersonalCareer.CoverInterval))
                text += BiographyText(" · four weeks without family time or housework limit recovery to 80. On the first Monday of the month, home help costs 13 and health falls by 4.",
                    " · без помощи дома четыре недели здоровье само восстанавливается лишь до 80. В первый понедельник месяца помощь обойдётся в 13, здоровье снизится на 4.");
            else if (budget.Due.DayNumber - career.StartedOn.DayNumber < PersonalCareer.IntroDays)
                text += BiographyText(" · after week 12, make time for family or housework every four weeks. Otherwise, on the first Monday of the month, costs rise by 13 and health falls by 4.",
                    " · после 12-й недели уделяйте время семье или дому раз в четыре недели. Иначе в первый понедельник месяца расходы вырастут на 13, здоровье снизится на 4.");
            var shiftsDue = (career.AwayDays ?? []).Count(d => d.Choice == AwayDayChoice.StationShift
                && d.Result == null && d.Day < budget.Due);
            if (shiftsDue > 0)
            {
                var contingent = Money(shiftsDue * PersonalAwayDay.ShiftPay(career.LogisticsCourseBefore(budget.Due)));
                text += BiographyText($" · excludes {contingent} still to earn on shifts", $" · ещё {contingent} за смены в расчёт не входят");
            }
            OverviewLabel(shifts, text, 18, Ink).Name = "career-household";
            if (budget.PantryEstimate>0 || budget.PantryLastWeek>0)
            {
                var estimate=budget.PantryEstimate>0;
                var amount=Money(estimate ? budget.PantryEstimate : budget.PantryLastWeek);
                OverviewLabel(shifts,estimate
                    ? BiographyText($"Kalinovka pantry · groceries can cover {amount} on Monday. No cash payment.",
                        $"Калиновка · в понедельник продуктовый набор покроет нехватку на {amount}. Денежных выплат нет.")
                    : BiographyText($"Last Monday the Kalinovka pantry covered {amount} in groceries. Your cash balance is unchanged.",
                        $"В прошлый понедельник пункт помощи в Калиновке выдал продукты на {amount}. Сумма не зачисляется на счёт."),
                    18,Burgundy).Name="career-pantry";
            }
            if (budget.Shortfall > 0 || budget.LastShortfall > 0)
            {
                var warning = new List<string>();
                var brief = PresentationSettingsDialog.BriefNotices;
                if (budget.LastShortfall > 0) warning.Add(brief
                    ? BiographyText("Last week", "Прошлая неделя") + " −" + Money(budget.LastShortfall)
                    : BiographyText($"Last week went without {Money(budget.LastShortfall)}",
                        $"На прошлой неделе не хватило {Money(budget.LastShortfall)}"));
                if (budget.Shortfall > 0) warning.Add(brief
                    ? MatchDate(budget.Due) + " −" + Money(budget.Shortfall)
                    : BiographyText($"Short by {Money(budget.Shortfall)} this week",
                        $"На этой неделе не хватает {Money(budget.Shortfall)}"));
                var health = PersonalCareer.ShortfallHealthCost;
                var family = PersonalCareer.ShortfallSupportCost;
                warning.Add(brief
                    ? BiographyText($"Per affected week · health −{health}, family support −{family}",
                        $"За неделю с дефицитом · здоровье −{health}, поддержка семьи −{family}")
                    : BiographyText($"Each shortfall costs {health} health and {family} family support.",
                        $"Каждую неделю с нехваткой средств теряете {health} здоровья и {family} поддержки семьи."));
                var risk = OverviewLabel(shifts, string.Join(" · ", warning), 18, Burgundy);
                risk.Name = "career-household-warning";
                risk.FocusMode = Control.FocusModeEnum.All;
                risk.AccessibilityName = risk.Text;
            }
        }
        if (blockedChange is not null) OverviewLabel(page, blockedChange, 18, MutedInk);

        Rule(page, RuleInk, 1);
        var wallet = _world.PersonalBalance(career.CharacterId);
        var todayLead = Columns(page);
        BoldLabel(todayLead, CareerUi("time-today"), 20, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var funds = BoldLabel(todayLead, BiographyText("Personal funds   ", "Личные средства   ") + Money(wallet), 19, Burgundy);
        funds.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        funds.HorizontalAlignment = HorizontalAlignment.Right;
        var activities = ActionGrid(page);
        OfferWorkshopCover(activities);
        var sunday = PersonalCareer.NextSunday(today);
        var plan = career.SundayBooking(sunday);
        var window = budget!=null ? _simulator.PreviewHouseholdSlot() : null;
        foreach (var kind in Enum.GetValues<PersonalActionKind>())
        {
            if (kind == PersonalActionKind.Housework && budget is null) continue;
            if (kind==PersonalActionKind.SingleSunday && plan!=null) continue;
            if (PersonalCareer.FamilyVisits(kind)>0 &&
                (career.FirstHouseholdBill is not { } firstBill || firstBill > today)) continue;
            var label = CareerUi($"activity-{kind}");
            var blocked = _simulator.PersonalActivityUnavailableReason(kind);
            var (duration, cost) = CampaignSimulator.ActivityTerms(kind);
            var effect = kind switch
            {
                PersonalActionKind.Rest when budget is not null && career.ShiftFatigue(budget.Due, _world.Characters[career.CharacterId].Age(budget.Due)) > 0
                    => BiographyText("Offset extra fatigue", "Снять усталость после смены"),
                PersonalActionKind.Rest => career.Health >= 100 ? BiographyText("Already rested", "Здоровье на максимуме")
                    : BiographyText("Recover health", "Восстановить здоровье"),
                PersonalActionKind.SingleSunday => BiographyText(
                    $"Only {OverviewDate(sunday)} · 3 h, up to +15 support. Other Sundays unchanged.",
                    $"Только {OverviewDate(sunday)} · 3 ч, до +15 поддержки. Остальные воскресенья без изменений."),
                PersonalActionKind.FamilySundays => BiographyText(
                    $"Prepay 4 Sundays from {OverviewDate(sunday)} · 3 h, support +15 each",
                    $"Оплатить 4 воскресенья с {OverviewDate(sunday)} · по 3 ч, поддержка +15 за встречу"),
                PersonalActionKind.Family => career.FamilySupport >= 100 ? BiographyText("Support at maximum", "Поддержка на максимуме")
                    : BiographyText("Strengthen family support", "Укрепить поддержку семьи"),
                PersonalActionKind.Housework => BiographyText($"Save {Money(budget.CookingSaving(career))} · family +{Math.Min(5, 100 - career.FamilySupport)}",
                    $"Экономия {Money(budget.CookingSaving(career))} · семья +{Math.Min(5, 100 - career.FamilySupport)}"),
                PersonalActionKind.Study => BiographyText("Logistics", "Логистика")
                    + $" {Math.Min(career.EducationSessions + 1, PersonalCareer.EducationTarget)}/{PersonalCareer.EducationTarget}",
                _ => BiographyText("Workshop practice, fatigue", "Практика в мастерской, усталость")
            };
            if (kind == PersonalActionKind.FamilySundays && plan != null)
            {
                var end = PersonalCareer.NextSunday(plan.On).AddDays(7 * (PersonalCareer.FamilyVisits(plan.Kind) - 1));
                var dates = OverviewDate(sunday) + (end == sunday ? "" : " – " + OverviewDate(end));
                blocked = BiographyText($"Family visits paid · {dates} · 3 h each · support +15",
                    $"Встречи с семьёй оплачены · {dates} · по 3 ч, поддержка +15");
            }
            else if (cost > 0 && blocked is null && budget != null && budget.Remaining < cost)
                effect += BiographyText(" · check household costs", " · проверьте расходы на хозяйство");
            var balance = blocked is not null ? null : BiographyText(
                $"Afterwards {free-duration} h free", $"Останется {free-duration} ч")
                + (cost == 0 ? "" : BiographyText($" and {Money(wallet-cost)} units", $" и {Money(wallet-cost)} ед."));
            var terms = CareerUi("hours-short", duration)
                + (cost == 0 ? "" : BiographyText($" · {Money(cost)} units", $" · {Money(cost)} ед."));
            var showWindow = kind == PersonalActionKind.Housework && blocked==null && window!=null;
            if (showWindow)
            {
                var last = window.Last==today ? BiographyText("Last slot today","Сегодня последний срок")
                    : BiographyText("By ","До ")+OverviewDate(window.Last);
                var outcome = window.ShortfallAfter>0
                    ? BiographyText("still short ","всё ещё не хватит ") + Money(window.ShortfallAfter)
                    : BiographyText("bill covered","на счёт хватит");
                effect = last + " · " + effect + "\n" + OverviewDate(window.Due) + " · " + outcome;
            }
            if (kind==PersonalActionKind.FamilySundays && plan?.Kind==PersonalActionKind.SingleSunday)
            {
                label=CareerUi("activity-SingleSunday");
                terms=OverviewDate(sunday)+BiographyText(" · paid"," · оплачено");
            }
            var note = CareerActionRow(activities, $"act-{kind}", label + "   /   " + terms, blocked, () =>
            {
                _simulator.DoPersonalActivity(kind);
                return CareerUi("activity-recorded", label);
            }, blocked is null ? effect + "\n" + balance : null);
            if (showWindow)
            {
                note.Name = "home-window";
                note.FocusMode = Control.FocusModeEnum.All;
                note.AccessibilityName = label + " · " + note.Text;
                note.SetMeta("saving",(long)(window.Saving*100m));
                note.SetMeta("gap",(long)(window.ShortfallAfter*100m));
                if (window.Last == today) note.AddThemeColorOverride("font_color",Burgundy);
            }
            if (kind == PersonalActionKind.FamilySundays && plan != null) note.Name = "career-family-sundays";
        }

        var practice = _simulator.CareerPractice();
        OverviewLabel(page, practice.HasWorkshopRoutine
            ? BiographyText("Workshop routine. Shifts cost half as much health.", "Освоились в мастерской. Смены вдвое меньше сказываются на здоровье.")
            : BiographyText($"Workshop practice {practice.WorkshopWeeks}/{PersonalPractice.WorkshopWeekTarget} weeks. Regular shifts reduce fatigue.",
                $"Практика в мастерской {practice.WorkshopWeeks}/{PersonalPractice.WorkshopWeekTarget} недель. Регулярные смены снижают усталость."),
            18, MutedInk).Name = "career-workshop-practice";

        Rule(page, RuleInk, 1);
        CareerKicker(page, CareerUi("condition"), MutedInk);
        var condition = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        condition.AddThemeConstantOverride("h_separation", 18);
        page.AddChild(condition);
        ConditionFigure(condition, $"{career.Health}", CareerUi("condition-health"));
        ConditionFigure(condition, $"{career.FamilySupport}", CareerUi("condition-family"));
        ConditionFigure(condition, $"{career.Reputation}", CareerUi("condition-reputation"));
        ConditionFigure(condition, $"{career.EducationSessions}/{PersonalCareer.EducationTarget}", CareerUi("condition-study"));
        var skills = _world.Characters[career.CharacterId].Skills;
        if (skills.Count > 0)
            OverviewLabel(page, CareerUi("skills-list", string.Join(", ", skills.OrderBy(item => item).Select(LocalizedSkill))), 18, MutedInk);
    }

    /// <summary>
    /// The right page: which match, then the decision. The ticket block puts each offer's price beside what it leaves in funds and
    /// in free matchday hours, with the simulation's reason when it cannot be bought; once paid, it carries the stamp instead.
    /// </summary>
    private void BuildPersonalFixtures(VBoxContainer page, PersonalCareer career)
    {
        var character = _world.Characters[career.CharacterId];
        PortChoiceCard(page,career);
        var matches = _simulator.UpcomingPersonalFixtures();
        if (matches.Count == 0)
        {
            CareerKicker(page, CareerUi("next-match"), MutedInk);
            EditorialLabel(page, CareerUi("no-match-title"), 30, Ink);
            OverviewLabel(page, CareerUi("no-matches", ClubTableName(_world.PrimaryClub(character.Id))), 20, Ink);
            AddCredentialLine(page);
            return;
        }

        if (_personalFixture is not { } wanted || matches.All(item => item.Id != wanted)) _personalFixture = matches[0].Id;
        var match = matches.First(item => item.Id == _personalFixture);
        page.Name = "career-fixture-page";
        var days = match.Date.DayNumber - _world.CurrentDate.DayNumber;
        var when = days switch { 0 => CareerUi("today"), 1 => CareerUi("tomorrow"), _ => CareerUi("in-days", days) };
        CareerKicker(page, $"{CareerUi(match.Id == matches[0].Id ? "next-match" : "later-match")} · {when}", MutedInk);
        BuildPersonalRail(page, career, matches, match.Id);

        var venue = _world.PersonalTravelSide(career,match,_world.PrimaryClub(character.Id));
        var (ground, city) = _world.VenueOf(match);
        var stadium = StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(_world.GroundIdOf(match)?.Value));
        MemberPrint(page, "career-fixture-print", stadium ?? TerraceKitArt.Photo("world_ground_gate"),
            AtlasCityLabel(city), FixtureLabel(match), 135);
        var kind = match.Kind switch
        {
            FootballFixtureKind.NationalFriendly when _world.Nations?.Includes(match.Id)==true => " · " + NationsName(),
            FootballFixtureKind.NationalFriendly => " · " + CareerUi("national-friendly"),
            FootballFixtureKind.InternationalClubFriendly => " · " + CareerUi("club-exchange"),
            _ => string.Empty
        };
        BoldLabel(page, $"{match.Date.ToString("dddd d MMMM", UiCulture)} · {CareerUi(venue == MatchdayVenue.Away ? "away" : "home")}", 20, Ink);
        OverviewLabel(page, $"{ground}, {AtlasCityLabel(city)}{kind}", 19, MutedInk);

        var ticket = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        StyleBox ticketStyle = (StyleBox)TerraceKitArt.Skin("ticket", 12) ?? TicketStyle();
        ticketStyle.ContentMarginLeft = ticketStyle.ContentMarginRight = 22;
        ticketStyle.ContentMarginTop = ticketStyle.ContentMarginBottom = 18;
        TerracePresentation.UseStyle(ticket, "panel", ticketStyle);
        page.AddChild(ticket);
        var decision = new VBoxContainer();
        decision.AddThemeConstantOverride("separation", 8);
        ticket.AddChild(decision);

        NationalCard(decision,career,match,false);
        var watched = career.WatchList(_world,match,_world.CurrentDate).ToList();
        if (watched.Count > 0)
        {
            var title = string.Join("   ·   ",watched.Take(2).Select(PlayerLabel));
            if (watched.Count > 2) title += $"   +{watched.Count - 2}";
            SeasonLink(decision,BiographyText("Following · team not confirmed","В избранном · состав пока неизвестен")
                + "   /   " + title,"fixture-player-interest",() =>
            {
                SelectCourtPage(false);
                _sportBook = watched[0].Figure();
                ReadPaper(_journalDesk,"sport");
                FocusCareer("sport-book-people");
            });
        }
        if (venue == MatchdayVenue.Away) GuestPlaces(decision, match);
        var trip = career.Trips.SingleOrDefault(item => item.FixtureId == match.Id);
        var credentialAtQuote = false;
        var balance = _simulator.PersonalHoursBalance(match.Date);
        var returned = trip != null && PersonalRefund.Closed(trip);
        if (returned) ReturnedTicket(decision, trip);
        if (trip?.Shift is { } ticketShift) ShowAwayShift(decision,career,ticketShift);
        if (!returned && trip?.Stay is { } stay)
            StayTerms(decision,stay,"stay-booked");
        if (career.AwayDays?.FirstOrDefault(d => d.Day == match.Date) is { } planForDay)
            AwayDayReceipt(decision, planForDay, balance, career);
        else if (returned)
            AwayDayOptions(decision, match, career, afterReturn: true);
        else if (trip is not null)
        {
            CareerKicker(decision, CareerUi("decision-booked"), MutedInk);
            if (_simulator.BookedItinerary(match.Id) is { } path)
                ItineraryReceipt(decision, career, path);
            if(trip.Pledge?.Alone==false)
                FieldLine(decision,CareerUi("that-day"),BiographyText($"Released {trip.Hours}h · free {balance}h",$"Освобождено {trip.Hours} ч · свободно {balance} ч"));
            else if(balance<0)
                FieldLine(decision,CareerUi("that-day"),BiographyText($"Travel needs {trip.Hours} h · short by {-balance} h",
                    $"На поездку нужно {trip.Hours} ч · не хватает {-balance} ч"));
            else FieldLine(decision, CareerUi("that-day"), CareerUi("free-with-trip", balance, trip.Hours));
            var label = CareerUi($"travel-{trip.Travel}");
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 16);
            decision.AddChild(row);
            var registered=trip.Pledge?.Alone==false ? BiographyText("Ticket left unused · no refund","Билет останется неиспользованным · возврата нет")
                : CareerUi("trip-confirmed", label, trip.Stay?.Schedule.TotalHours() ?? trip.Hours);
            OverviewLabel(row,registered,19,Ink).SizeFlagsHorizontal=SizeFlags.ExpandFill;
            AddStamp(row, (trip.ClubCard!=null && trip.Cost==0 ? BiographyText("Season ticket","Абонемент") :
                CareerUi("trip-paid", Money(trip.Cost))) + "\n" + OverviewDate(trip.BookedOn));
            if (trip.Crossing is {} crossing)
                OverviewLabel(decision,CrossingTitle(crossing),18,Ink).Name="wharf-receipt";
            if (trip.Passage is { } passage)
            {
                var filed = MatchDate(trip.BookedOn);
                var proof = OverviewLabel(decision, PassageName(passage) + " · " + filed +
                    BiographyText($" · {passage.BookingHours} h used when booking", $" · на оформление ушло {passage.BookingHours} ч"),
                    18, Ink);
                proof.Name = "passage-paid";
                var terms = _world.CoastAgreements.Single(c => c.Record == passage.Bulletin);
                var rules = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                decision.AddChild(rules);
                var source = OverviewLabel(rules, CoastArchive(terms), 17, Ink);
                source.Name = "passage-rules";
                source.SetMeta("history_id", terms.Record.Value.ToString("N"));
                source.Visible = false;
                var toggle = RoomLink(rules, BiographyText("Entry rules at purchase","Правила въезда при покупке"),
                    () => source.Visible = !source.Visible);
                toggle.Name = "passage-source";
                rules.MoveChild(toggle,0);
            }
            TicketReturnControl(decision, match.Id);
            BoycottReplyDesk(decision,match,trip);
            ScarfPacking(decision,match,trip);
            ChorusChoice(decision,match,trip);
            if (venue == MatchdayVenue.Home)
            {
                WelcomeDeskControls(decision,match,trip);
                IntervalControls(decision,match,trip);
                HomeExchangeDesk(decision,match);
            }
        }
        else
        {
            AwayDayOptions(decision, match, career);
            CareerKicker(decision, CareerUi("decision-title"), Burgundy);
            if (balance < 0) BoldLabel(decision, CareerUi("short-hours", -balance), 20, Burgundy);
            else FieldLine(decision, CareerUi("that-day"), CareerUi("free-with-work", balance));
            var offers = _simulator.PersonalTripOffers(match.Id);
            if (offers.Any(o => o.UnavailableReason == CampaignSimulator.CredentialRequired))
            {
                credentialAtQuote = true;
                var date = match.Date.ToString("dd.MM.yyyy", UiCulture);
                var warning = BoldLabel(decision, BiographyText($"Fan ID required · {date} · {ground}",
                    $"На входе нужен Fan ID · {date} · {ground}"), 18, Burgundy);
                warning.Name = "fan-id-match";
                warning.FocusMode = FocusModeEnum.All;
                warning.AccessibilityName = warning.Text;
                AddCredentialLine(decision, true);
            }
            if(venue==MatchdayVenue.Home && _world.PriceOrder(match.Id)?.AdmissionVote is {} cut &&
                (cut.Reply==PricingAnswer.Granted || cut.Meeting is {Result:CounterReply.Accepted}))
            {
                var msg=cut.Meeting is {} bargain ? MeetingText(bargain,match,false) : HomePriceText(cut,match,true);
                if(career.CurrentCard(_world,match) is { } card && (cut.Meeting?.Ask!=CounterRequest.Card || card.Pass!=null))
                    msg+=card.Pass is { } pass && HomeBook.Covers(pass,_world,match)
                        ? BiographyText(" · prepaid date unchanged"," · по абонементу без изменений")
                        : BiographyText(" · extra card discount below"," · ниже цена с учётом карты");
                OverviewLabel(decision,msg,18,Burgundy).Name="home-price-published";
            }
            if(venue==MatchdayVenue.Home && career.CurrentCard(_world,match) is { } home &&
               home.Membership.Places.Any(p=>p.Game==match.Id && p.Ground==GroundTransfer.Bank) &&
               _world.GroundIdOf(match)==GroundTransfer.Wharf.Id)
                OverviewLabel(decision,BiographyText($"New ground · {GroundTransfer.Wharf.Name}. Your card transfers at no fee.",
                    $"Новый стадион · {GroundTransfer.Wharf.Name}. Ваша карта действует без доплаты."),18,Burgundy).Name="home-book-moved";
            if (venue == MatchdayVenue.Away)
            {
                OverviewLabel(decision, BiographyText("Refund before departure · 80% with four days’ notice, then 40% until the day before",
                    "Возврат · за 4 дня и раньше 80%, за 1–3 дня до выезда 40%"), 17, Burgundy);
                var practice = _simulator.CareerPractice();
                var distance = offers.FirstOrDefault()?.Kilometres is { } km
                    ? BiographyText($"About {km} km each way · ", $"Около {km} км в одну сторону · ") : "";
                bool bus=offers.Any(o=>o.Travel==PersonalTravel.AwayBus);
                OverviewLabel(decision, distance + (bus
                    ? (practice.KnowsAwayRoutine
                        ? BiographyText("Away routine saves an hour on the bus.","Опыт выездов экономит час при поездке на автобусе.")
                        : BiographyText($"Away trips {practice.CompletedAwayTrips}/{PersonalPractice.AwayTripTarget}. Experience saves an hour on the bus.",
                            $"Выезды {practice.CompletedAwayTrips}/{PersonalPractice.AwayTripTarget}. Опыт сэкономит час в поездках на автобусе."))
                    : practice.KnowsAwayRoutine
                    ? BiographyText("Away routine saves one hour on rail bookings.", "Опыт выездов экономит час при поездке на обычном поезде.")
                    : BiographyText($"Away trips {practice.CompletedAwayTrips}/{PersonalPractice.AwayTripTarget}. Experience saves an hour on rail travel.",
                        $"Посещённые выезды {practice.CompletedAwayTrips}/{PersonalPractice.AwayTripTarget}. Опыт сэкономит час в поездках на поезде.")),
                    18, MutedInk).Name = "career-away-practice";
            }
            var funds = _world.PersonalBalance(career.CharacterId);
            var budget = _simulator.PreviewHousehold();
            foreach (var offer in offers)
            {
                Rule(decision, RuleInk, 1);
                AddTripOffer(decision, match, offer, funds, Math.Max(0, balance), budget);
            }
            if (venue==MatchdayVenue.Home && _simulator.PreviewHomeBook(match.Id) is { } deal)
                HomeBookShop(decision,deal,funds,budget);
            if (offers.Count == 0) OverviewLabel(decision, CareerUi("ticket-none"), 19, Ink);
            if (venue == MatchdayVenue.Away && offers.Any(o => o.Kilometres.HasValue))
                ItineraryOptions(decision, match, funds, budget);
        }

        // The supporter's own groups and what they have booked for the same match: part of the same decision.
        foreach (var group in _simulator.CareerOrganizations()
                     .Where(item => item.Members.TryGetValue(career.CharacterId, out var status) && WorldState.IsCurrentMember(status)))
            if (_simulator.MatchdayPlanFor(group.Id, match.Id) is { } plan)
                FieldLine(decision, CareerUi("group-field"), career.National is { } choice &&
                    !choice.SharesAllocation(match,_world.SupporterVenueOf(group,match))
                    ? BiographyText($"{OrganizationName(group.Id)} booked separately. Your place is not included.",
                        $"В группе «{OrganizationName(group.Id)}» оформили бронь отдельно. Ваше место в неё не входит.")
                    : CareerUi("group-booked", OrganizationName(group.Id), OptionLabel(plan.OptionId), OverviewDate(plan.ConfirmedOn)));
        if (!credentialAtQuote) AddCredentialLine(page);
    }

    private string AwayDayLabel(AwayDayChoice choice, AwayDayResult? result = null) => result switch
    {
        AwayDayResult.Travelled => BiographyText("Travelled with the group", "Выезд с группой состоялся"),
        AwayDayResult.NoPlace => BiographyText("No seat left", "В транспорте не хватило мест"),
        AwayDayResult.NoTransport => BiographyText("The group did not travel", "Группа не выехала"),
        AwayDayResult.NoAccess => BiographyText("No longer eligible to travel", "Нет допуска к поездке с группой"),
        AwayDayResult.TimeConflict => BiographyText("Missed after a schedule change", "Планы сорвались из-за графика"),
        AwayDayResult.HealthConflict => PresentationSettingsDialog.BriefNotices ? BriefAbsence() : BiographyText("Missed due to poor health", "Пропуск по состоянию здоровья"),
        AwayDayResult.FiledScore => BiographyText("Match brief filed from home","Сводка подготовлена дома"),
        AwayDayResult.Worked => BiographyText("Station shift completed", "Смена на вокзале отработана"),
        AwayDayResult.FamilyTime => BiographyText("Spent the day with family", "День с семьёй"),
        _ => choice switch
        {
            AwayDayChoice.WithGroup => BiographyText("Join the group trip", "Записаться на выезд"),
            AwayDayChoice.ScoreDesk => BiographyText("Write a match brief","Сделать сводку"),
            AwayDayChoice.StationShift => BiographyText("Take a station shift", "Взять смену на вокзале"),
            _ => BiographyText("Stay with family", "Остаться с семьёй")
        }
    };

    private string GroupTripHours(GroupTravelHours route) =>
        BiographyText($"Day before {route.Outward} h · matchday {route.Matchday} h · next day {route.Return} h",
            $"Накануне {route.Outward} ч · в день матча {route.Matchday} ч · на следующий день {route.Return} ч");

    private void AwayDayOptions(VBoxContainer ticket, Fixture match, PersonalCareer career, bool afterReturn = false)
    {
        var choices = _simulator.PersonalAwayOffers(match.Id);
        if (choices.Count == 0) return;
        var trained = career.LogisticsCourseBefore(match.Date);
        var pay = PersonalAwayDay.ShiftPay(trained);
        var page = new VBoxContainer { Name = "away-day-choices" };
        ticket.AddChild(page);
        CareerKicker(page, afterReturn ? BiographyText("STAY IN TOWN", "ОСТАТЬСЯ В ГОРОДЕ")
            : BiographyText("BEFORE YOU BUY A TICKET", "ДО ПОКУПКИ БИЛЕТА"), Burgundy);
        OverviewLabel(page, afterReturn
            ? BiographyText("Choose once for this date. Your refund is already in your account.",
                "Возврат уже в личной кассе. Выбор на эту дату окончательный.")
            : BiographyText("Choose once for this date. Without a booking or a sign-up, the group travels without you.",
                "Выбор на эту дату окончательный. Без билета или записи группа поедет без вас."), 17, Ink);
        var actionButtons = new List<Button>();
        foreach (var offer in choices)
        {
            var choice = offer.Choice;
            var text = choice switch
            {
                AwayDayChoice.WithGroup => OrganizationName(offer.Group.Value) + BiographyText(" · subject to transport and seats · −12 health",
                    " · если будут транспорт и место · −12 здоровья"),
                AwayDayChoice.ScoreDesk => BiographyText("From home · no fare or pay. Two briefs can qualify you for copy desk work.",
                    "Из дома · без расходов и оплаты. Две сводки помогут устроиться в редакцию."),
                AwayDayChoice.StationShift => BiographyText($"+{Money(pay)} after work · −8 health · −4 family support",
                    $"+{Money(pay)} после смены · −8 здоровья · −4 поддержки семьи")
                    + (trained ? "" : BiographyText(" · 16 with a logistics course", " · 16 с курсом логистики")),
                _ => BiographyText("+12 family support · +6 health · no weekly support loss",
                    "+12 поддержки семьи · +6 здоровья · без снижения поддержки за неделю")
            };
            if (offer.Group != null && (offer.Shift != null || offer.Block == null))
                text += offer.TransportPaid ? BiographyText(" · transport paid", " · транспорт оплачен")
                    : offer.TransportShortfall ? BiographyText(" · unbooked, over the group's current travel budget",
                        " · брони нет, на поездку сейчас не хватает средств группы")
                    : BiographyText(" · no transport booked yet"," · транспорт ещё не оплачен");
            if (offer.Journey is { } route && route.Outward + route.Return > 0)
                text += "\n" + GroupTripHours(route);
            var reason = offer.Block switch
            {
                AwayDayBlock.SoldOut => BiographyText("No places for this group", "Для этой группы мест нет"),
                AwayDayBlock.Deadline => BiographyText("Group booking closed", "Срок бронирования истёк"),
                AwayDayBlock.LocalBooking => BiographyText("Another commitment on a travel day", "День в пути уже занят"),
                AwayDayBlock.Hours => BiographyText("Too few free hours", "Не хватает времени"),
                AwayDayBlock.Health => BiographyText("Rest first", "Сначала нужен отдых"),
                AwayDayBlock.Access => BiographyText("Entry unavailable", "Нет допуска"),
                _ => null
            };
            if (offer.Block == AwayDayBlock.Hours && offer.Journey is { } blocked)
            {
                var stage = blocked.Stages(match.Date).FirstOrDefault(item => _simulator.PersonalFreeHours(item.Day) < item.Hours);
                reason = stage.Hours == 0 ? BiographyText("Clashes with a booked journey", "Пересечение с другой поездкой")
                    : OverviewDate(stage.Day) + " · " + CareerUi("short-hours", stage.Hours - _simulator.PersonalFreeHours(stage.Day));
            }
            var row = Columns(page);
            var prompt = AwayDayLabel(choice) + " · " + CareerUi("hours-short", offer.Journey?.TotalHours() ?? offer.Hours);
            var book = AddButton(row, prompt, () => RunCareerAction(() =>
            {
                _simulator.CommitPersonalAwayDay(match.Id, choice, offer.Group);
                _personalFixture = match.Id;
                return $"{OverviewDate(match.Date)} · {prompt}";
            }, $"post-{match.Id.Value}"));
            actionButtons.Add(book);
            book.Name = "away-day-" + choice + (offer.Group is { } group ? "-" + group.Value : "");
            book.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            SetAvailability(book, reason);
            var detail = OverviewLabel(row, reason == null ? text : reason + " · " + text, 17, reason == null ? Ink : Burgundy);
            detail.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            if (offer.Group is { } team) detail.Name = "away-day-budget-" + team.Value;
            if (offer.Shift is { } swap && offer.Group is { } owner)
            {
                var alternative = Columns(page);
                var earlier = OverviewDate(swap.WorkOn);
                var label = BiographyText($"Move {swap.Hours} h and sign up", $"Записаться · смена +{swap.Hours} ч");
                var shiftButton = AddButton(alternative,label,() => RunCareerAction(() =>
                {
                    _simulator.CommitPersonalAwayShift(match.Id,owner);
                    _personalFixture = match.Id;
                    return BiographyText($"Extra work on {earlier} · {swap.Hours} h", $"Длинная смена {earlier} · +{swap.Hours} ч");
                }, $"post-{match.Id.Value}"));
                shiftButton.Name = "away-shift-" + owner.Value;
                shiftButton.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                actionButtons.Add(shiftButton);
                var terms = BiographyText($"Work {swap.Hours} h longer on {earlier} for the same pay. From then through matchday your shifts are fixed, even if the group stays home.",
                    $"Отработать ещё {swap.Hours} ч {earlier} за ту же зарплату. С этого дня до конца матча график фиксирован, даже если выезд отменят.");
                OverviewLabel(alternative,terms,17,Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            }
        }
        var width = actionButtons.Max(b => b.GetCombinedMinimumSize().X);
        foreach (var button in actionButtons) button.CustomMinimumSize = new Vector2(width, button.CustomMinimumSize.Y);
    }

    private void ShowAwayShift(VBoxContainer ticket,PersonalCareer career,AwayShift swap)
    {
        var earlier = OverviewDate(swap.WorkOn);
        var terms = career.ShiftCurrent(swap)
            ? BiographyText($"{earlier} · {swap.Hours} h more work. Matchday · {swap.Hours} h less. Same pay.",
                $"{earlier} смена длиннее на {swap.Hours} ч, в день матча короче на столько же. Зарплата прежняя.")
            : BiographyText("Work schedule changed. The original swap no longer applies.",
                "График изменился. Договорённость о переносе смены больше не действует.");
        if (_world.CurrentDate < swap.WorkOn && career.ShiftCurrent(swap))
            terms += BiographyText($" Changing jobs before {earlier} cancels the swap.",
                $" Смена работы до {earlier} отменит перенос.");
        OverviewLabel(ticket,terms,17,Ink).Name = "away-shift-receipt";
    }

    private void AwayDayReceipt(VBoxContainer ticket, PersonalAwayDay plan, int balance, PersonalCareer career)
    {
        var title = plan.Choice switch
        {
            AwayDayChoice.WithGroup => BiographyText("Signed up for group travel", "Запись на выезд с группой"),
            AwayDayChoice.ScoreDesk => BiographyText("Match brief from home planned","Запланирована сводка из дома"),
            AwayDayChoice.StationShift => BiographyText("Station shift booked", "Смена на вокзале назначена"),
            _ => BiographyText("Family time reserved", "День с семьёй запланирован")
        };
        BoldLabel(ticket, title + " · " + OverviewDate(plan.Day), 21, Burgundy).Name = "away-day-receipt";
        if (plan.Shift is { } swap) ShowAwayShift(ticket,career,swap);
        if (plan.Group is { } group)
        {
            if (plan.Journey is { } route && route.Outward + route.Return > 0)
                OverviewLabel(ticket, GroupTripHours(route), 17, Ink).Name = "away-day-hours";
            var transport = _simulator.MatchdayPlanFor(group, plan.Fixture);
            if (transport != null) GuestPlaces(ticket, _world.Fixtures.Single(f => f.Id == plan.Fixture), group);
            var withdrawn = _simulator.CancelledMatchdayPlanFor(group, plan.Fixture) != null;
            string status;
            if (transport == null)
                status = withdrawn ? BiographyText("The group cancelled this trip.", "Группа отменила поездку.")
                    : _simulator.SignedTravelShortfall(group, plan.Fixture)
                    ? BiographyText("The travel budget falls short. No booking yet.",
                        "В бюджете на выезды не хватает средств. Брони пока нет.")
                    : BiographyText("No booking yet. The group may stay home.", "Брони пока нет. Группа может не поехать.");
            else
            {
                var roster = _simulator.ProjectedMatchdayMembers(group, plan.Fixture);
                var projected = roster.Take(transport.Capacity ?? roster.Count).Contains(career.CharacterId);
                status = projected ? BiographyText("Paid. You have a seat on the current list.", "Оплачено. По текущему списку место есть.")
                    : BiographyText("Paid. You are outside the current passenger list.", "Оплачено. По текущему списку вы не едете.");
            }
            OverviewLabel(ticket, OrganizationName(group) + " · " + status, 18, Ink).Name = "away-day-transport";
            if (transport == null && !withdrawn && _simulator.SignedDeparture(group, plan.Fixture) is { } fare)
            {
                OverviewLabel(ticket, BiographyText(
                    $"Group fare from {Money(fare.Fare)} · by {OverviewDate(fare.LastDay)} · {fare.Hours} h to arrange",
                    $"Из кассы группы от {Money(fare.Fare)} · до {OverviewDate(fare.LastDay)} · на оформление {fare.Hours} ч"),
                    17, Ink).Name = "away-duty-quote";
                RoomLink(ticket, BiographyText("Compare group fares", "Сравнить тарифы для группы"),
                    () => ReadCrewFare(fare)).Name = "away-duty-terms";
            }
        }
        if (plan.Choice==AwayDayChoice.ScoreDesk)
            OverviewLabel(ticket,BiographyText("The final score will go into your private portfolio. No visit or ticket.",
                "После игры счёт попадёт в личное портфолио. Билета и отметки о посещении не будет."),18,Ink).Name="score-desk-receipt";
        if (plan.Choice == AwayDayChoice.StationShift)
        {
            var pay = PersonalAwayDay.ShiftPay(career.LogisticsCourseBefore(plan.Day));
            var extra = career.LogisticsCourseBefore(plan.Day) ? string.Empty : BiographyText(
                " Finish the logistics course before the shift to earn 16.", " Если закончить курс логистики до смены, ставка вырастет до 16.");
            OverviewLabel(ticket, BiographyText($"Pay after the shift +{Money(pay)}.", $"После смены +{Money(pay)}.") + extra, 18, Ink);
        }
        var health = PersonalAwayDay.MinimumHealth(plan.Choice);
        if (health > 0) OverviewLabel(ticket, BiographyText($"Health required on the day · {health} / 100",
            $"В день матча нужно здоровья · {health} из 100"), 18, career.Health < health ? Burgundy : Ink);
        foreach (var day in plan.ScheduleDates().Where(d => d != plan.Day))
        {
            var left = _simulator.PersonalHoursBalance(day);
            if (left < 0) BoldLabel(ticket, OverviewDate(day) + " · " + CareerUi("short-hours", -left), 20, Burgundy);
        }
        if (balance < 0) BoldLabel(ticket, CareerUi("short-hours", -balance), 20, Burgundy);
        else FieldLine(ticket, CareerUi("that-day"), BiographyText(
            $"{plan.ReservedHours()} h reserved · {balance} h free", $"Занято {plan.ReservedHours()} ч · свободно {balance} ч"));
    }

    private void BuildPersonalRail(VBoxContainer page, PersonalCareer career, IReadOnlyList<Fixture> matches, FixtureId current)
    {
        // A window of posts centred on the match shown; picking an edge post recentres it, so every match stays reachable.
        const int window = 4;
        var at = Math.Max(0, matches.ToList().FindIndex(item => item.Id == current));
        var first = Math.Clamp(at - window / 2, 0, Math.Max(0, matches.Count - window));
        var rail = new HBoxContainer();
        rail.AddThemeConstantOverride("separation", 6);
        page.AddChild(rail);
        if (first > 0) RailNote(rail, CareerUi("rail-earlier", first));
        var club = _world.PrimaryClub(career.CharacterId);
        foreach (var fixture in matches.Skip(first).Take(window))
        {
            var away = _world.PersonalTravelSide(career,fixture,club) == MatchdayVenue.Away;
            var reserved = career.Trips.FirstOrDefault(item => item.FixtureId == fixture.Id);
            var booked = reserved != null && !PersonalRefund.Closed(reserved);
            var planned = career.AwayDays?.Any(d => d.Fixture == fixture.Id) == true;
            var id = fixture.Id;
            var post = new Button
            {
                Name = $"post-{fixture.Id.Value}",
                Text = $"{fixture.Date.ToString(_russian ? "dd.MM" : "d MMM", UiCulture)} · {CareerUi(away ? "away" : "home")}"
                    + (booked ? "\n" + CareerUi("rail-paid") : reserved != null ? BiographyText("\nreturned", "\nвозврат") + (planned ? " ✓" : "") : planned ? " · ✓" : string.Empty),
                ToggleMode = true,
                ClipText = true,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0, reserved==null ? 46 : 58),
                TooltipText = $"{FixtureLabel(fixture)}, {LongDate(fixture.Date)}"
                    + (booked ? " · "+CareerUi("rail-paid") : reserved!=null ? BiographyText(" · returned"," · возврат") : "")
            };
            post.SetPressedNoSignal(fixture.Id == current);
            post.AddThemeFontSizeOverride("font_size", 18);
            StyleFixtureTab(post);
            post.Pressed += () =>
            {
                _personalFixture = id;
                RefreshPersonalCareer();
                FocusCareer($"post-{id.Value}");
            };
            rail.AddChild(post);
        }
        var later = matches.Count - first - Math.Min(window, matches.Count - first);
        if (later > 0) RailNote(rail, CareerUi("rail-later", later));
    }

    private string MendReceipt(Guid item,ScarfMend mend) =>
        BiographyText($"{MatchDate(mend.Day)} · Mended {PaperNumber(item)} · 1 h · {mend.Before} → {mend.After}/100",
            $"{MatchDate(mend.Day)} · Шарф {PaperNumber(item)} заштопан · 1 ч · {mend.Before} → {mend.After}/100");

    private string ScarfReceipt(ScarfTrip scarf)
    {
        var serial=PaperNumber(scarf.Item);
        var state=scarf.End?.Result switch
        {
            ScarfResult.Worn=>BiographyText("Worn","На трибуне"),
            ScarfResult.Missed=>BiographyText("No entry · unused","Без прохода · не надевали"),
            ScarfResult.Returned=>BiographyText("Booking closed · unused","Бронь закрыта · не надевали"),
            ScarfResult.StayedAway=>BiographyText("Stayed home","Остался дома"),
            _=>BiographyText("Packed","Взяли с собой")
        };
        var condition=scarf.End is { Result:ScarfResult.Worn } end ? $"{scarf.Before} → {end.After}" : $"{scarf.Before}";
        return BiographyText($"Scarf {serial} · {state} · condition {condition}/100",
            $"Шарф {serial} · {state} · состояние {condition}/100");
    }

    private void ScarfPacking(VBoxContainer paper, Fixture game, PersonalTrip ticket)
    {
        if (ticket.Scarf is { } packed)
        {
            OverviewLabel(paper,ScarfReceipt(packed),18,Ink).Name="scarf-packed";
            return;
        }
        var options=_simulator.ScarfOffers(game.Id);
        if (options.Count==0) return;
        Rule(paper,RuleInk,1);
        var line=new HBoxContainer();
        paper.AddChild(line);
        var menu=StudyOptions(line,"scarf-choice",BiographyText("Your scarves","Ваши шарфы"),
            options.Select(o=>_world.GoodsRuns.First(j=>j.Id==o.Run).Proof.Caption+
                $" · {PaperNumber(o.Item)} · {o.Condition}/100").ToArray());
        var pack=AddButton(line,BiographyText("Take scarf","Взять шарф"),()=>RunCareerAction(()=>
        {
            var offer=options[menu.Selected];
            _simulator.PackScarf(offer);
            _personalFixture=game.Id;
            return ScarfReceipt(offer.Scarf);
        },"post-"+game.Id.Value));
        pack.AutowrapMode=TextServer.AutowrapMode.Off;
        pack.Name="scarf-pack";
        OverviewLabel(paper,BiographyText("Reserved until the match. Wear on entry only · 10 points, 15 in rain.",
            "До матча шарф будет занят. Износ при посещении · 10 пунктов, в дождь 15."),17,MutedInk);
    }

    private string IntervalText(IntervalResult result) => result switch
    {
        IntervalResult.Met => BiographyText("Met at the kiosk · closer to them · health −2", "Поговорили у киоска · симпатия выросла · здоровье −2"),
        IntervalResult.Separated => BiographyText("Different ends · no meeting", "На разных трибунах · встреча сорвалась"),
        IntervalResult.Absent => BiographyText("You missed the meeting", "Вы не попали на встречу"),
        IntervalResult.Away => BiographyText("No sign of them at the group entrance", "Собеседник не пришёл с группой"),
        IntervalResult.Rested => BiographyText("Low on energy · rested at the break", "Не хватило сил · в перерыве отдыхали"),
        _ => BiographyText("Meeting cancelled with your entry", "Встреча отменена вместе с посещением")
    };

    private string CrossingTitle(WharfCrossing crossing)=>crossing.Payment==null ?
        BiographyText("Wharf Park · on foot along the quay","Wharf Park · пешком по набережной") :
        BiographyText("Wharf Park · shuttle","Wharf Park · автобус")+" · −"+Money(WharfCrossing.Fare);

    private void IntervalControls(VBoxContainer paper, Fixture f, PersonalTrip trip)
    {
        string T(string en,string ru) => BiographyText(en,ru);
        if (trip.Interval is { } meeting)
        {
            var name = CharacterName(meeting.Peer);
            var same = _simulator.MatchdayPlanFor(meeting.Group,f.Id) is { } order &&
                IntervalMeeting.SameEnd(trip,order);
            var memo = meeting.End is { } end ? IntervalText(end.Result) : same ?
                T("Half-time at the kiosk · health −2 if you meet", "У киоска в перерыве · при встрече здоровье −2") :
                T("Different ends · meet only if back on the same side", "Разные трибуны · встретитесь только на одной стороне");
            OverviewLabel(paper,name+" · "+memo,18,same ? Ink : Burgundy).Name="interval-booked";
            if (meeting.Programme != null)
                OverviewLabel(paper,T("Bringing my account of the national friendly.",
                    "Возьму свою запись о матче сборных."),17,Ink).Name="interval-page-booked";
            if (meeting.End==null && trip.Crossing?.OldNeighbours(_world,_world.Career.CharacterId,meeting.Peer)==true)
                OverviewLabel(paper,T("You were both at the farewell. A meeting here can strengthen trust.",
                    "Вы оба были на прощальном матче. Встреча здесь может укрепить доверие."),17,Ink).Name="wharf-neighbours";
            return;
        }
        var offers = _simulator.IntervalOffers(f.Id);
        if (offers.Count == 0) return;
        Rule(paper,RuleInk,1);
        OverviewLabel(paper,T("Half-time · rest or get to know someone at the kiosk. Meet in the same end with 30 health or more.",
            "В перерыве можно отдохнуть или познакомиться у киоска. Нужна общая трибуна и хотя бы 30 здоровья."),18,Ink).Name="interval-terms";
        var line = new HBoxContainer();
        paper.AddChild(line);
        var peer = StudyOptions(line,"interval-peer",T("Meet at half-time","С кем встретиться"),
            offers.Select(o=>CharacterName(o.Peer)).ToArray());
        var button = AddButton(line,T("Arrange to meet · health −2","Договориться · здоровье −2"),()=>RunCareerAction(()=>
        {
            var chosen = offers[peer.Selected];
            _simulator.ArrangeInterval(chosen);
            _personalFixture=f.Id;
            return T("Meet at the kiosk · ","У киоска в перерыве · ")+CharacterName(chosen.Peer);
        },"post-"+f.Id.Value));
        button.Name="interval-invite";
        button.AutowrapMode=TextServer.AutowrapMode.Off;
        if (_world.Career?.National is not { Team:not null } side) return;
        var pages = offers.Select(o => _simulator.IntervalPage(o)).ToArray();
        if (pages.All(p => p == null)) return;
        var explanation = OverviewLabel(paper, "", 17, Ink);
        var share = RoomLink(paper, T("Meet with my notes · health −2", "Встретиться с записью · здоровье −2"), () =>
        {
            var chosen = offers[peer.Selected];
            var page = pages[peer.Selected];
            if (page == null) return;
            RunCareerAction(() =>
            {
                _simulator.ArrangeInterval(chosen,page);
                _personalFixture = f.Id;
                return T("Bringing my notes to the kiosk.", "Возьму запись на встречу у киоска.");
            }, "post-"+f.Id.Value);
        });
        share.Name = "interval-share-page";
        void Describe(long who)
        {
            share.Visible = explanation.Visible = pages[who] != null;
            if (!share.Visible) return;
            var game = _world.Fixtures.Single(g => g.Id == side.Fixture);
            explanation.Text = MatchDate(game.Date) + " · " + FixtureLabel(game) + "\n" +
                T("You had separate tickets. Share your memory with ", "У вас были отдельные билеты. Показать запись · ") +
                CharacterName(offers[(int)who].Peer) +
                T(". Trust grows only if you meet.", ". Доверие вырастет только при встрече.");
        }
        peer.ItemSelected += Describe;
        Describe(peer.Selected);
    }

    private string WelcomeText(WelcomeResult? result) => result switch
    {
        WelcomeResult.Served => BiographyText("Welcomed arrivals · 1h · health −3", "Встретили зрителей · 1 ч · здоровье −3"),
        WelcomeResult.Released => BiographyText("Gave up the shift · hour freed", "Отказались от смены · час свободен"),
        WelcomeResult.Returned => BiographyText("Shift cancelled with the ticket", "Смена снята при возврате билета"),
        WelcomeResult.StayedAway => BiographyText("Stood down for the boycott", "Отказались от смены ради бойкота"),
        WelcomeResult.ShortOfTime => BiographyText("Attended · no time for the shift", "На матч успели, на смену нет"),
        WelcomeResult.Rested => BiographyText("Attended · rested instead of working", "На матче берегли силы · смену пропустили"),
        WelcomeResult.Missed => BiographyText("No entry · shift missed", "На стадион не попали · смену пропустили"),
        _ => BiographyText("Welcome shift booked · 1h", "Запись на встречу зрителей · 1 ч")
    };

    private void ChorusChoice(VBoxContainer paper,Fixture match,PersonalTrip ticket)
    {
        if(ticket.Voice?.Rejoined!=null)
        {
            OverviewLabel(paper,BiographyText("Back in the chorus · attendance still required",
                "Снова в хоре · нужно попасть на матч"),17,Ink).Name="voice-resumed";
            return;
        }
        if(_simulator.VoiceAt(match.Id) is not {} offer) return;
        var cue=_world.ChantPlans.Single(c=>c.Id==offer.Chorus);
        var title=ChantName(cue.MotifId,cue.MotifName)+" · "+OrganizationName(offer.Group);
        var detail=BiographyText($"Without you, {offer.Others} voices expected. Need {offer.Required}. Your ticket and display stay the same.",
            $"Без вас ожидается голосов — {offer.Others}. Нужно — {offer.Required}. Билет и участие в перформансе сохранятся.");
        OverviewLabel(paper,title+"\n"+detail,17,Ink).Name="voice-terms";
        var caption=offer.Rejoin ? BiographyText("Sing after all · final choice","Вернуться в хор · окончательно") :
            BiographyText("Listen only for this match","На этом матче только слушать");
        var choice=AddButton(paper,caption,()=>RunCareerAction(()=>
        {
            _simulator.ChooseVoice(offer);
            _personalFixture=match.Id;
            return offer.Rejoin ? BiographyText("Rejoined the chorus","Снова в хоре") :
                BiographyText("Listening this time","В этот раз слушаю");
        },"post-"+match.Id.Value));
        choice.Name=offer.Rejoin ? "voice-join" : "voice-listen";
        choice.SizeFlagsHorizontal=SizeFlags.ShrinkBegin;
    }

    private void WelcomeDeskControls(VBoxContainer paper, Fixture f, PersonalTrip trip)
    {
        string T(string en,string ru) => BiographyText(en,ru);
        if (trip.Welcome?.End is { } end)
        {
            OverviewLabel(paper,WelcomeText(end.Result),18,MutedInk).Name="welcome-filed";
            return;
        }
        if (_simulator.WelcomeDesk(f.Id) is not { } offer) return;
        Rule(paper,RuleInk,1);
        string terms = offer.Block switch
        {
            WelcomeBlock.Gallery => T("Welcome desk · return the gallery place first.", "Встреча зрителей · сначала освободите место на галерее."),
            WelcomeBlock.Admission => T("Welcome desk · entry required.", "Встреча зрителей · нужен допуск на стадион."),
            WelcomeBlock.Hours => T("Welcome desk · you need a spare hour.", "Встреча зрителей · нужен ещё час."),
            WelcomeBlock.Health => T("Welcome desk · minimum health 35.", "Встреча зрителей · нужно 35 здоровья."),
            _ when offer.Release => T("Welcome desk · 1h reserved. Enter separately. Giving up this shift is final.",
                "Встреча зрителей · отложен час. Вход отдельно. После отказа повторной записи нет."),
            _ => T("Help newcomers find their seats before kick-off. Enter separately and miss the group display.",
                "Помочь новичкам найти места до матча. Вход отдельно, в перформансе группы вы не участвуете.")
        };
        OverviewLabel(paper,terms,18,Ink).Name="welcome-terms";
        if (offer.Block != null) return;
        var title = offer.Release ? T("Give up shift · +1h","Отказаться от смены · +1 ч") :
            T("Volunteer · 1h · health −3","Помочь у входа · 1 ч · здоровье −3");
        var button = AddButton(paper,title,()=>RunCareerAction(()=>
        {
            _simulator.ChooseWelcome(offer);
            _personalFixture=f.Id;
            return WelcomeText(offer.Release ? WelcomeResult.Released : null);
        },"post-"+f.Id.Value));
        button.Name=offer.Release ? "welcome-release" : "welcome-join";
        button.SizeFlagsHorizontal=SizeFlags.ShrinkBegin;
        OverviewLabel(paper,T("Unpaid · only completed shifts count towards experience.",
            "Без оплаты · в стаж войдёт только отработанная смена."),17,MutedInk).Name="welcome-credit";
    }

    private void BoycottReplyDesk(VBoxContainer paper,Fixture f,PersonalTrip trip)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if(trip.Pledge is { } reply)
        {
            OverviewLabel(paper,reply.Alone ? T("Your own ticket · separate from the group. You are outside the boycott.",
                "Свой билет · отдельно от группы. В бойкоте не участвуете.") :
                T("Staying away · no entry stamp. The group counts actual support on matchday.",
                "Остаётесь дома · отметки о входе не будет. Итог бойкота станет известен в день матча."),18,Burgundy).Name="boycott-personal-reply";
            return;
        }
        if(_simulator.PreviewBoycottReply(f.Id) is not { } choice) return;
        Rule(paper,RuleInk,1);
        var club=OrganizationName(choice.Group);
        var text=T($"{club} · {choice.Pledged} pledged, including you. Your Fan ID is valid. Without a reply the group follows your current stance.",
            $"{club} · за бойкот — {choice.Pledged}, включая вас. Fan ID действует. Без ответа учтут вашу текущую позицию.");
        OverviewLabel(paper,text,18,Burgundy).Name="boycott-personal-terms";
        OverviewLabel(paper,T("One decision for this ticket. No refund. Attending separately withdraws your support even if you miss the game.",
            "Решение на одну игру, без возврата. Если идёте отдельно, выйдете из бойкота даже при пропуске матча."),17,Ink);
        var buttons=new HFlowContainer();
        paper.AddChild(buttons);
        void Answer(bool alone)
        {
            var name=alone ? T("Attend on my ticket","Пойти отдельно") :
                T($"Stay away · free {choice.Hours}h",$"Не идти · освободить {choice.Hours} ч");
            var button=AddButton(buttons,name,()=>RunCareerAction(()=>
            {
                _simulator.ReplyToBoycott(choice,alone);
                _personalFixture=f.Id;
                return T("Your choice is recorded. The group vote stands.","Личное решение записано. Итог голосования группы сохранён.");
            },"post-"+f.Id.Value));
            button.Name=alone ? "boycott-independent" : "boycott-stay";
        }
        Answer(false);
        Answer(true);
    }

    private void HomeBookShop(VBoxContainer paper,HomeBookOffer offer,decimal funds,HouseholdForecast budget)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        Rule(paper,RuleInk,1);
        var count=offer.Places.Length;
        var last=OverviewDate(offer.Places[^1].Day);
        var terms=offer.Upgrade
            ? T($"Season ticket · {count} home league games through {last}. Prepaid entry. Break even at {offer.BreakEven} visits.",
                $"Абонемент · домашних игр лиги до {last} — {count}. Единая оплата. Порог окупаемости — {offer.BreakEven} посещений.")
            : T($"Club card · {count} home league games through {last}. This ticket costs {Money(offer.MemberPrice)} with the card. Break even at {offer.BreakEven} visits.",
                $"Клубная карта · домашних игр лиги до {last} — {count}. На эту игру по карте — {Money(offer.MemberPrice)}. Порог окупаемости — {offer.BreakEven} посещений.");
        if(offer.BreakEven>count)
            terms=T($"{count} home league games through {last}. Single tickets cost less for the dates left.",
                $"До {last} домашних игр лиги — {count}. На оставшиеся даты разовые билеты дешевле.");
        else if(offer.Upgrade && offer.Places.Any(p=>_world.HomeReduction(p.Game,offer.Day,member:true)>0))
            terms+=T(" In date order at current prices."," По порядку матчей и текущим ценам.");
        OverviewLabel(paper,terms,18,Ink).Name="home-book-terms";
        var action=offer.Upgrade ? T("Buy season ticket","Купить абонемент") : T("Buy club card","Купить карту");
        var key=offer.Upgrade ? "home-book-prepay" : "home-book-join";
        var next=AddButton(paper,action+" · −"+Money(offer.Cost),()=>RunCareerAction(()=>
        {
            _simulator.BuyHomeBook(offer);
            _personalFixture=offer.Anchor;
            return T("Saved on your profile. Reserve each date separately.","Запись в профиле. Забронируйте дату отдельно.");
        },"trip-HomeTicket"));
        next.Name=key;
        if(!offer.Affordable) SetAvailability(next,T("Insufficient personal funds.","Не хватает личных средств."));
        var rest=funds-offer.Cost;
        var text=rest<0 ? T($"Short by {Money(-rest)}.",$"Не хватает {Money(-rest)}.") :
            T($"Left {Money(rest)}. Reserve each date. Ground rules apply.",
                $"Останется {Money(rest)}. Нужна бронь на каждую игру и допуск на стадион.");
        if(rest>=0 && budget!=null && budget.Remaining<offer.Cost)
            text+=T($" Household shortfall on {OverviewDate(budget.Due)} · {Money(budget.Shortfall+offer.Cost-budget.Remaining)}.",
                $" На хозяйство к {OverviewDate(budget.Due)} не хватит {Money(budget.Shortfall+offer.Cost-budget.Remaining)}.");
        OverviewLabel(paper,text,17,rest<0 || budget!=null && budget.Remaining<offer.Cost ? Burgundy : MutedInk).Name="home-book-budget";
    }

    private string PassageName(CoastTicket ticket) => ticket.Permit
        ? BiographyText("Visitor permit","Разрешение на въезд")
        : BiographyText("Express clearance","Упрощённый въезд");

    private void StayTerms(VBoxContainer paper,AwayStay stay,string name)
    {
        string H(int h) => CareerUi("hours-short",h);
        var s = stay.Schedule;
        var line = OverviewDate(stay.Departure()) + " · " + H(s.Outward) + "   /   " +
            OverviewDate(stay.Match) + " · " + H(s.Matchday) + "   /   " + OverviewDate(stay.ReturnOn()) + " · " + H(s.Return);
        var terms = OverviewLabel(paper,line,18,Ink);
        terms.Name = name;
        if (name != "stay-history") terms.FocusMode = Control.FocusModeEnum.All;
        terms.AccessibilityName = terms.TooltipText = line + BiographyText(" · ticket and two nights "," · билет и две ночи ") + Money(stay.Total());
        terms.SetMeta("total_hours",s.TotalHours());
        terms.SetMeta("total",(double)stay.Total());
        terms.SetMeta("departure",stay.Departure().ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture));
        OverviewLabel(paper,BiographyText("Ticket ","Билет ") + Money(stay.Fare) +
            BiographyText(" + two nights "," + две ночи ") + Money(stay.Rooms) + " = " + Money(stay.Total()),18,Ink);
    }

    private void OfferAwayStay(VBoxContainer paper,AwayStayOffer offer,HouseholdForecast budget)
    {
        var stay = offer.Stay;
        string T(string en,string ru) => BiographyText(en,ru);
        var close = OverviewDate(stay.Deadline);
        BoldLabel(paper,T("Two nights · book by ","Две ночи · оформить до ") + close,19,Burgundy);
        StayTerms(paper,stay,"stay-terms-" + offer.Travel);
        var when = offer.ConflictDay is { } date ? OverviewDate(date) : "";
        var leg = offer.ConflictDay == stay.Departure() ? (offer.Before,stay.Schedule.Outward) :
            offer.ConflictDay == stay.Match ? (offer.During,stay.Schedule.Matchday) : (offer.After,stay.Schedule.Return);
        var gap = Money(Math.Max(0,stay.Total()-offer.Funds));
        var reason = offer.Block switch
        {
            StayBlock.Money => T($"Short by {gap} in personal funds.",$"В личной кассе не хватает {gap} ед."),
            StayBlock.Time => when + T($" · {leg.Item1} h free, need {leg.Item2} h.",$" · свободно {leg.Item1} ч, нужно {leg.Item2} ч."),
            StayBlock.LocalCommitment => when + T(" · already committed."," · на этот день уже есть планы."),
            StayBlock.Deadline => T("Reservations closed on ","Бронь закрыта ") + close,
            StayBlock.Health => T("Rest before making this trip.","Сначала отдохните."),
            StayBlock.Admission => T("Check match access and remaining places.","Проверьте допуск и свободные места."),
            _ => null
        };
        if (reason != null)
        {
            OverviewLabel(paper,reason,18,Burgundy).Name = "stay-block-" + offer.Travel;
            return;
        }
        var total = Money(stay.Total());
        var left = Money(offer.Funds-stay.Total());
        var depart = OverviewDate(stay.Departure());
        OverviewLabel(paper,T($"Personal balance after payment {left}. Refunds end before departure on {depart}.",
            $"В личной кассе останется {left}. Сдать можно до дня отправления, выезд {depart}."),17,Ink);
        if (budget != null && budget.Remaining < stay.Total())
        {
            var shortage = Money(budget.Shortfall + stay.Total() - budget.Remaining);
            OverviewLabel(paper,T("Household shortfall ","На хозяйство не хватит ") + shortage + " · " +
                OverviewDate(budget.Due),18,Burgundy);
        }
        var book = AddButton(paper,T("Book ticket and two nights · ","Оплатить билет и две ночи · ") + total,
            () => RunCareerAction(() =>
            {
                _simulator.BookAwayStay(offer);
                _personalFixture = offer.Fixture;
                return T("Ticket and two nights paid · ","Билет и две ночи оплачены · ") + total;
            },"stay-booked"));
        book.Name = "stay-pay-" + offer.Travel;
        book.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        book.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        PrimaryStyle(book);
    }

    private void AddTripOffer(VBoxContainer decision, Fixture match, PersonalTripOffer offer, decimal funds, int freeOnMatchday,
        HouseholdForecast budget)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        decision.AddChild(row);
        var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        text.AddThemeConstantOverride("separation", 3);
        row.AddChild(text);
        bool prepaid=offer.Travel==PersonalTravel.HomeTicket && offer.Cost==0;
        var transport = prepaid ? BiographyText("Season ticket","Абонемент") : CareerUi($"travel-{offer.Travel}");
        var threshold=CampaignSimulator.MinimumTripHealth(offer.Travel);
        var healthTerms = offer.Travel is PersonalTravel.HomeTicket or PersonalTravel.AwayExpress or PersonalTravel.AwayRail or PersonalTravel.AwayBus
            ? BiographyText($" · health ≥ {threshold}",$" · здоровье ≥ {threshold}") : "";
        BoldLabel(text, $"{transport} · {CareerUi("hours-short", offer.Hours)}" + healthTerms, 21, Ink).Name = "trip-terms-" + offer.Travel;
        if (offer.Passage is { } passage)
        {
            var deadline = MatchDate(passage.Deadline);
            int today = _simulator.PersonalFreeHours(_world.CurrentDate);
            var line = OverviewLabel(text, PassageName(passage) + BiographyText(
                $" · apply by {deadline} · {passage.BookingHours} h today ({today} free) · included in fare",
                $" · оформить до {deadline} вкл. · сегодня {passage.BookingHours} ч из {today} свободных · входит в цену"),
                17, Ink);
            line.Name = "passage-" + offer.Travel;
            line.SetMeta("cost", (double)offer.Cost);
            line.SetMeta("hours", passage.BookingHours);
        }

        bool longTrip = offer.Hours>10 && offer.Kilometres.HasValue && _world.CircuitOrigin!=null;
        var needsId = offer.UnavailableReason == CampaignSimulator.CredentialRequired;
        var totalOutlay = offer.Cost + (needsId ? ClubTransition.CredentialPrice : 0);
        var leftFunds = funds - totalOutlay;
        if (needsId && !longTrip)
        {
            var combined = Money(totalOutlay);
            var outcome = leftFunds < 0
                ? BiographyText("short by ", "не хватает ") + Money(-leftFunds)
                : BiographyText("left ", "останется ") + Money(leftFunds);
            OverviewLabel(text, BiographyText($"Fan ID + ticket · {combined} · {outcome}",
                $"Fan ID и билет · {combined} · {outcome}"), 19, leftFunds < 0 ? Burgundy : Ink)
                .Name = "fan-id-total-" + offer.Travel;
        }
        else if (!longTrip) OverviewLabel(text, leftFunds < 0
            ? CareerUi("trade-funds-short", Money(funds), Money(-leftFunds))
            : CareerUi("trade-funds", Money(funds), Money(leftFunds)), 19, leftFunds < 0 ? Burgundy : Ink);
        var leftHours = freeOnMatchday - offer.Hours;
        var extended = longTrip ? _simulator.PreviewAwayStay(match.Id,offer.Travel) : null;
        if (longTrip && extended == null)
            OverviewLabel(text,BiographyText("Too far for a day trip. No two-night connection on this route.",
                "За день не успеть. Маршрута с двумя ночёвками нет."),18,Burgundy).Name = "long-route-" + offer.Travel;
        if (!longTrip) OverviewLabel(text, leftHours < 0
            ? CareerUi("trade-hours-short", freeOnMatchday, -leftHours)
            : CareerUi("trade-hours", freeOnMatchday, leftHours), 19, leftHours < 0 ? Burgundy : Ink);
        var blocked = CareerRestrictionText(offer.UnavailableReason);
        if (offer.UnavailableReason?.StartsWith("Your personal funds do not cover", StringComparison.Ordinal) == true)
            blocked = CareerUi("trade-funds-short", Money(funds), Money(-leftFunds));
        else if (offer.UnavailableReason?.StartsWith("Your current schedule cannot spare", StringComparison.Ordinal) == true)
            blocked = CareerUi("trade-hours-short", freeOnMatchday, -leftHours);
        else if (blocked is not null && !needsId) BoldLabel(text, blocked, 18, Burgundy);
        if ((blocked == null || offer.Shift != null || (needsId && !longTrip)) &&
            budget is not null && budget.Remaining < totalOutlay)
        {
            var gap = Money(budget.Shortfall + totalOutlay - budget.Remaining);
            var date = OverviewDate(budget.Due);
            OverviewLabel(text, BiographyText($"After booking, household funds on {date} would fall short by {gap}.",
                $"После покупки на хозяйство {date} не хватит {gap} ед."), 18, Burgundy);
        }

        var key = $"trip-{offer.Travel}";
        var shuttle=offer.Travel==PersonalTravel.HomeTicket ? _simulator.WharfShuttle(match.Id) : null;
        if (shuttle!=null) OverviewLabel(text,BiographyText(
            "Wharf Park · the walk along the quay adds an hour. The shuttle fare is separate and non-refundable.",
            "Wharf Park · пешком по набережной на час дольше. Билет на автобус оплачивается отдельно, без возврата."),17,Ink).Name="wharf-terms";
        var book = AddButton(text, shuttle!=null ?
            (prepaid ? BiographyText("Walk · 4 h · season ticket","Пешком · 4 ч · по абонементу") :
            BiographyText($"Walk · 4 h · {Money(offer.Cost)}",$"Пешком · 4 ч · {Money(offer.Cost)}")) : prepaid ? BiographyText("Reserve · already paid","Занять место · оплачено") :
            CareerUi("offer-book", Money(offer.Cost)), () => RunCareerAction(() =>
        {
            _personalFixture = match.Id;
            _simulator.BookPersonalTrip(match.Id, offer.Travel);
            return CareerUi("offer-booked", transport);
        }, key));
        book.Name = key;
        book.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        PrimaryStyle(book);
        SetAvailability(book, blocked);
        if (longTrip && book.Disabled)
        {
            book.Text = BiographyText("Day return unavailable", "Без ночёвки не успеть");
            if (offer.UnavailableReason?.StartsWith("Your current schedule cannot spare", StringComparison.Ordinal) == true)
                book.TooltipText = BiographyText("The total includes travel both ways and the match.",
                    "Время включает дорогу туда и обратно и сам матч.");
            if (extended != null) OfferAwayStay(text,extended,budget);
        }
        if (shuttle!=null)
        {
            var total=shuttle.Cost+shuttle.LocalFare;
            var fareText=Money(shuttle.LocalFare);
            var label=prepaid ? BiographyText($"Shuttle · 3 h · fare {fareText}",$"На автобусе · 3 ч · проезд {fareText}") :
                BiographyText($"With shuttle (+{fareText}) · {shuttle.Hours} h · total {Money(total)}",
                $"С автобусом (+{fareText}) · {shuttle.Hours} ч · всего {Money(total)}");
            var bus=AddButton(text,label,()=>RunCareerAction(()=>
            {
                _simulator.TakeWharfShuttle(shuttle);
                _personalFixture=match.Id;
                return BiographyText("Shuttle reserved.","Место в автобусе забронировано.");
            },"wharf-receipt"));
            bus.Name="wharf-bus";
            bus.SizeFlagsHorizontal=SizeFlags.ShrinkBegin;
            SetAvailability(bus,total>funds ? CareerUi("trade-funds-short", Money(funds), Money(total-funds)) :
                CareerRestrictionText(shuttle.UnavailableReason));
            if (total<=funds && budget!=null && budget.Remaining>=offer.Cost && budget.Remaining<total)
                OverviewLabel(text,BiographyText("The bus leaves too little for the next household payment.",
                    "После оплаты автобуса не хватит на ближайшие расходы по дому."),17,Burgundy);
        }
        if (offer.Shift is { } swap)
        {
            book.Visible = false;
            var earlier = OverviewDate(swap.WorkOn);
            var terms = BiographyText($"Work {swap.Hours} h more on {earlier}. Pay stays the same. From then through matchday your shifts are fixed, even after a refund.",
                $"{earlier} отработать ещё {swap.Hours} ч за ту же зарплату. С этого дня до конца матча график фиксирован даже при возврате билета.");
            OverviewLabel(text,terms,17,Ink);
            var shifted = "shift-ticket-" + offer.Travel;
            var buy = AddButton(text,BiographyText($"Move hours and pay {Money(offer.Cost)}", $"Сдвинуть смену и оплатить {Money(offer.Cost)}"),() =>
                RunCareerAction(() =>
                {
                    _personalFixture = match.Id;
                    _simulator.BookPersonalTripWithShift(match.Id,offer.Travel);
                    return CareerUi("offer-booked", transport);
                },shifted));
            buy.Name = shifted;
            buy.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        }

        var amount = extended?.Stay.Total() ?? offer.Cost;
        var price = EditorialLabel(row, Money(amount), 38,
            offer.UnavailableReason is null || extended is { Block:null } ? Ink : MutedInk);
        price.Name = "trip-price-" + offer.Travel;
        price.SetMeta("cents",(long)(amount*100m));
        price.AutowrapMode = TextServer.AutowrapMode.Off;
        price.HorizontalAlignment = HorizontalAlignment.Right;
        price.SizeFlagsVertical = SizeFlags.ShrinkBegin;
    }

    /// <summary>Fan ID is an access condition for matches, so it sits on the match page. Shown only once registration exists.</summary>
    private void AddCredentialLine(VBoxContainer page, bool atQuote = false)
    {
        if (_world.ClubTransitions.Count == 0) return;
        var actor=_world.Career.CharacterId;
        if(_world.CountryOf(_world.PrimaryClub(actor)) is { } country &&
           _world.ClubTransitions.Find(p=>p.CountryId==country.Id)?.Credentials.Find(c=>c.CharacterId==actor) is { } card)
        {
            var payer=card.SponsorId is { } group ? OrganizationName(group) : BiographyText("Personal funds","Личные средства");
            OverviewLabel(page,BiographyText("Fan ID issued ","Fan ID оформлен ")+OverviewDate(card.IssuedOn)+" · "+payer,
                18,Ink).Name="fan-id-issued";
            return;
        }
        var reason = _simulator.PersonalRegistrationBlockedReason();
        var terms = BiographyText("1h today · no extra ticket","1 ч сегодня · без покупки билета");
        if (atQuote && reason == null)
        {
            var funds = _world.PersonalBalance(actor);
            terms += "\n" + BiographyText("Personal funds ", "Личные средства ") + Money(funds) + " → " +
                Money(funds - ClubTransition.CredentialPrice);
        }
        var grid = ActionGrid(page);
        CareerActionRow(grid,"fan-id",CareerUi("fan-id",Money(ClubTransition.CredentialPrice)),reason,()=>
        {
            _simulator.RegisterPersonalCredential();
            return BiographyText("Personal Fan ID issued.","Личный Fan ID оформлен.");
        },terms).Name = "fan-id-terms";
    }

    /// <summary>The supporter's standing in one group of their club, what they can commit to there, and the dated record.</summary>
    private void BuildCareerProgression(VBoxContainer desk, PersonalCareer career)
    {
        _showStoryPerson = null;
        var groups = _simulator.CareerOrganizations();
        var club = ClubTableName(_world.PrimaryClub(career.CharacterId));
        if (groups.Count == 0)
        {
            OverviewLabel(desk, BiographyText($"No supporter group backs {club} in this campaign.",
                $"В этой кампании нет группы болельщиков клуба «{club}»."), 20, Ink);
            return;
        }

        var id = career.CharacterId;
        if (_careerGroup is not { } wanted || groups.All(item => item.Id != wanted))
            _careerGroup = (groups.FirstOrDefault(item => item.Members.TryGetValue(id, out var status)
                && WorldState.IsCurrentMember(status)) ?? groups[0]).Id;
        var organization = groups.First(item => item.Id == _careerGroup);

        GroupColours(desk, organization, "journal-knit", BiographyText("Supporter group", "Группа болельщиков") + "   /   " + club);
        if (groups.Count > 1)
        {
            var head = Columns(desk, 16);
            var list = new OptionButton
            {
                Name = "career-group", SizeFlagsVertical = SizeFlags.ShrinkCenter,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(280, 0), ClipText = true, FitToLongestItem = false,
                TooltipText = organization.Name
            };
            head.AddChild(list);
            for (var index = 0; index < groups.Count; index++)
            {
                list.AddItem(groups[index].Name);
                if (groups[index].Id == organization.Id) list.Select(index);
            }
            list.ItemSelected += index =>
            {
                _careerGroup = groups[(int)index].Id;
                _careerAllPeople = false;
                RefreshPersonalCareer();
                FocusCareer("career-group");
            };
        }

        var standing = new List<string>();
        string closedApplication = null;
        if (organization.Members.TryGetValue(id, out var status))
        {
            // The register forbids a second bid by recording former status even for unsuccessful
            // applicants. Distinguish the dated decision from someone leaving after admission.
            if (status == MembershipStatus.FormerMember && _world.MembershipCandidacies.FindLast(b =>
                    b.OrganizationId == organization.Id && b.CharacterId == id) is
                { Status: CandidacyStatus.Declined, ResolvedOn: { } decisionDay } refusedBid)
                closedApplication = $"{ClosedApplication(career, refusedBid)} · {MatchDate(decisionDay)}";
            standing.Add(closedApplication ?? MembershipStatusLabel(status));
            if (_simulator.AuthorityOf(organization.Id).FirstOrDefault(item => item.CharacterId == id) is { } authority)
                standing.Add(BiographyText($"authority {authority.Total}", $"авторитет {authority.Total}"));
            if (organization.LeaderId == id) standing.Add(BiographyText("holds office", "занимает должность"));
        }
        else standing.Add(BiographyText("Not on the register", "В списках группы нет"));
        var retirement = career.CurrentRetirement()?.On;
        if ((retirement ?? (status == MembershipStatus.Veteran ? _world.Characters[id].SteppedBackOn : null)) is { } steppedBack)
            standing.Add(BiographyText($"stepped back {MatchDate(steppedBack)}", $"дата перехода {MatchDate(steppedBack)}"));
        BoldLabel(desk, string.Join(" · ", standing), 20, Ink);
        Rule(desk, Ink, 1);

        if (!organization.Members.ContainsKey(id)) StandAbout(desk, organization, true);
        var invited=BuildFirstStandShift(desk,career,organization);
        BuildLocalMeeting(desk,career,organization);
        BuildArchiveReturn(desk,career,organization);
        BuildContributions(desk,career,organization);
        var columns = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 32);
        desk.AddChild(columns);
        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.3f };
        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddChild(left);
        columns.AddChild(right);

        var application = _simulator.OpenCandidacy(organization.Id, id);
        var conditions = application == null ? _simulator.AdmissionAt(organization.Id) : application.Article;
        if (conditions != null && (application is { Recommendation: null } || !organization.Members.ContainsKey(id)) &&
            (application?.NominatedOn ?? _world.CurrentDate).DayNumber <= DateOnly.MaxValue.DayNumber - CampaignSimulator.CareerReviewDeadline)
        {
            var due = (application?.NominatedOn ?? _world.CurrentDate).AddDays(CampaignSimulator.CareerReviewDeadline);
            var alternative = conditions.Rule == PolicyPosition.For
                ? BiographyText($"Or attend a home game on your own ticket with the group by {OverviewDate(due)}.",
                    $"Или сходите с группой на домашний матч по своему билету по {OverviewDate(due)} включительно.")
                : BiographyText("Attendance alone does not count.", "Одного посещения матча недостаточно.");
            var sponsor = organization.Governance switch
            {
                GovernanceKind.SingleLeader => BiographyText("the leader", "руководителя"),
                GovernanceKind.CollectiveCouncil => BiographyText("a council member", "члена совета"),
                _ => BiographyText("a full member", "полноправного участника")
            };
            var title = application == null ? BiographyText("If you apply today", "Если подать сегодня")
                : BiographyText("Terms on file", "Условия заявки");
            var through = OverviewDate(due.AddDays(-1));
            FieldLine(left, title, BiographyText($"Ask {sponsor} to vouch by {through}. ",
                $"Попросите поручиться {sponsor}. Последний день — {through}. ") + alternative, "career-admission-terms");
        }
        if ((!organization.Members.ContainsKey(id) || application is { Recommendation: null }) &&
            _simulator.ServiceReference(organization.Id) is { } previous)
            FieldLine(left, BiographyText("Reference", "Рекомендация с прежнего места"),
                BiographyText($"Recent workshop service at {previous.Name} counts with members you have met. Ask within 90 days of your shift.",
                    $"Знакомые участники учтут смену в мастерской {previous.Name}. Попросите поручиться в течение 90 дней после смены."));
        if (application is { } bid)
            FieldLine(left, BiographyText("Application", "Заявка"),
                BiographyText($"Open since {OverviewDate(bid.NominatedOn)}. ", $"Открыта с {OverviewDate(bid.NominatedOn)}. ")
                + (bid.Recommendation is { } recommendation
                    ? BiographyText($"{CharacterName(recommendation.RecommenderId)} vouched on {OverviewDate(recommendation.RecordedOn)}.",
                        $"Рекомендация от {CharacterName(recommendation.RecommenderId)} · {OverviewDate(recommendation.RecordedOn)}.")
                    : BiographyText("No member has vouched yet.", "Пока никто не поручился."))
                + (bid.Refusals.Count > 0
                    ? BiographyText(" Declined to vouch: ", " Отказались поручиться: ")
                        + string.Join(", ", bid.Refusals.Select(item => CharacterName(item.MemberId))) + "."
                    : string.Empty));

        var endorsed = _world.MembershipCandidacies.FindLast(b => b.OrganizationId == organization.Id &&
            b.CharacterId == id && b.Recommendation?.Home != null)?.Recommendation;
        if (endorsed?.Home is { } link && _world.PassportStamps.FirstOrDefault(s => s.HistoryId == link.Ticket) is { } gate)
            FieldLine(left, BiographyText("Witness", "Поручитель"), CharacterName(endorsed.RecommenderId) +
                " · " + gate.Ground + " · " + MatchDate(gate.Date), "career-home-reference");
        if (WorldState.IsCurrentMember(status) && organization.Members.ContainsKey(id))
        {
            var leader = organization.LeaderId is { } heldBy ? CharacterName(heldBy)
                : BiographyText("Office vacant", "Должность свободна");
            FieldLine(left, BiographyText("Leader today", "Лидер сейчас"), leader, "career-current-leader");
        }
        var submitted = career.Commitments.LastOrDefault(item => item.Kind == CareerCommitmentKind.StandForOffice
            && item.OrganizationId == organization.Id);
        if (submitted is not null && _world.LeadershipDecisions.FirstOrDefault(item => item.Id.Value == submitted.Subject) is { } decision)
            FieldLine(left, BiographyText("Your last bid", "Ваши выборы"), decision.Outcome is { } outcome
                ? BiographyText($"{MatchDate(outcome.ConcludedOn)} · elected {CharacterName(outcome.LeaderId)}",
                    $"{MatchDate(outcome.ConcludedOn)} · выбор группы — {CharacterName(outcome.LeaderId)}")
                : BiographyText($"Requested {MatchDate(submitted.On)} · awaiting a decision",
                    $"Заявка от {MatchDate(submitted.On)} · ждём решения"));

        var choices = _simulator.PersonalProgressionChoices(organization.Id);
        if (_simulator.CareerSuccessionAt(organization.Id) is { } training)
        {
            var pupil = CharacterName(training.Pupil);
            var sponsor = CharacterName(training.Sponsor);
            var since = training.Joined.ToString("dd.MM.yyyy", UiCulture);
            var service = string.Join(" · ", training.Service.Select(day => day.ToString("dd.MM.yyyy", UiCulture)));
            var caption = training.TookOffice is { } on
                ? BiographyText($"{MatchDate(on)} · {pupil} took over from {sponsor}.", $"{MatchDate(on)} · {sponsor} передаёт пост. Новый руководитель — {pupil}.")
                : BiographyText($"Since {since} · {pupil} is learning the role with {sponsor}.", $"С {since} · {pupil} осваивает обязанности вместе с {sponsor}.");
            var shifts = training.Service.Count == 0 ? BiographyText("No shared duties yet.", "Совместных дежурств пока нет.")
                : BiographyText($"Match duties together · {service}", $"Вместе дежурили на матчах · {service}");
            OverviewLabel(left, caption + "\n" + shifts, 18, Ink).Name = "career-chair-service";
            if (choices.Any(c => c.Kind == CareerCommitmentKind.MeetSupporter && c.Counterpart == training.Pupil))
            {
                var open = RoomLink(left, BiographyText("Find in People", "Найти в списке группы"),
                    () => _showStoryPerson?.Invoke(training.Pupil));
                open.Name = "career-chair-contact";
                open.AccessibilityName = open.TooltipText = open.Text + " " + pupil;
            }
        }
        if (_simulator.PreviewOfficeReply(organization.Id) is { } reply)
        {
            var title=reply.Decline ? BiographyText("Decline leadership","Отказаться от руководства")
                : BiographyText("Allow my nomination","Разрешить выдвижение");
            var helper=reply.Decline ? BiographyText("You can be considered for leadership. You may stay a member without standing.",
                "Вас могут рассмотреть на пост руководителя. Можно остаться в группе без выдвижения.")
                : BiographyText("You declined this office. Your other responsibilities stay the same.",
                    "Вы отказались от должности. Остальные обязанности в группе сохраняются.");
            OverviewLabel(left,helper,18,Ink).Name="office-consent";
            RoomLink(left,title,()=>RunCareerAction(()=>
            {
                _simulator.AnswerOffice(reply);
                return OfficeReplyCaption(reply);
            },"read-membership")).Name=reply.Decline?"office-no":"office-yes";
        }
        else if(career.DeclinedOffice(organization.Id))
            OverviewLabel(left,BiographyText("You are unavailable for leadership here.","Вы отказались от руководства этой группой."),18,MutedInk);
        var roles = choices.Where(item => item.Counterpart is null)
            .OrderBy(item => item.Kind is CareerCommitmentKind.Resign or CareerCommitmentKind.Retire).ToList();
        if (roles.Count > 0)
        {
            BoldLabel(left, BiographyText("In the group today", "Дела группы сегодня"), 20, Ink);
            var grid = ActionGrid(left);
            for (var index = 0; index < roles.Count; index++)
            {
                var choice = roles[index];
                var label = choice.Kind switch
                {
                    CareerCommitmentKind.Apply => BiographyText(choice.Label, $"Подать заявку в группу «{organization.Name}»"),
                    CareerCommitmentKind.Retire when status==MembershipStatus.Veteran =>
                        BiographyText("Take a break from active duties","Сделать перерыв в работе группы"),
                    CareerCommitmentKind.Retire => BiographyText(choice.Label, "Перейти в ветераны"),
                    CareerCommitmentKind.ReturnToActivity => BiographyText(choice.Label, "Вернуться к активной жизни в группе"),
                    CareerCommitmentKind.Promote => BiographyText(choice.Label, choice.Label == "Take an active member role"
                        ? "Стать активным участником" : "Стать организатором"),
                    CareerCommitmentKind.HelpGroup => BiographyText(choice.Label, "Взять смену в мастерской"),
                    CareerCommitmentKind.StandForOffice => BiographyText("Stand for leadership · 2h", "Выдвинуться в лидеры · 2 ч"),
                    CareerCommitmentKind.Resign when application != null =>
                        BiographyText("Withdraw application", "Отозвать заявку"),
                    CareerCommitmentKind.Resign => BiographyText(choice.Label, $"Выйти из группы «{organization.Name}»"),
                    _ => choice.Label
                };
                if (choice.Kind == CareerCommitmentKind.ReturnToActivity && choice.UnavailableReason is not null)
                    choice = choice with
                    {
                        UnavailableReason = _simulator.PersonalReturnAvailableOn() switch
                        {
                            { } date when date > _world.CurrentDate =>
                                BiographyText($"Available from {OverviewDate(date)}.", $"Можно вернуться с {OverviewDate(date)}."),
                            null => BiographyText("The break runs beyond the campaign calendar.", "Перерыв выходит за пределы календаря."),
                            _ => BiographyText("One free hour is required.", "Нужен один свободный час.")
                        }
                    };
                // The permanent restriction still applies if today's time or action limit is reached first.
                if (closedApplication != null && choice.Kind == CareerCommitmentKind.Apply && choice.UnavailableReason != null)
                    choice = choice with { UnavailableReason = BiographyText("This group does not accept repeat applications.",
                        "Повторную заявку в эту группу подать нельзя.") };
                var warning = choice.Kind == CareerCommitmentKind.Resign && application != null
                    ? BiographyText("You cannot reapply after withdrawing.", "После отзыва подать заявку снова нельзя.") : null;
                if (choice.Kind == CareerCommitmentKind.Retire)
                {
                    var days = PersonalCareer.RetirementBreakDays;
                    warning = BiographyText($"1h · at least {days} days away from active duties.",
                        $"1 ч · перерыв в обязанностях минимум на {days} дн.");
                    if (organization.LeaderId == career.CharacterId)
                        warning += BiographyText(" You give up the chair. Returning will not restore it.",
                            " Вы сложите полномочия. После перерыва должность не восстановится.");
                }
                if (choice.Kind == CareerCommitmentKind.ReturnToActivity)
                    warning = BiographyText("1h · resume duties. Teaching from your portfolio ends with this break.",
                        "1 ч · снова можно брать смены. Занятия по своим работам закончатся.");
                if(choice.Kind==CareerCommitmentKind.Resign && status!=MembershipStatus.Candidate)
                {
                    var reason=new OptionButton{Name="private-departure",FitToLongestItem=false,ClipText=true,
                        SizeFlagsHorizontal=SizeFlags.ExpandFill};
                    reason.AddItem(BiographyText("Private reason · optional","Личная причина · по желанию"));
                    foreach(var why in Enum.GetValues<DepartureReason>())
                    {
                        if (why==DepartureReason.Mandate && DepartureNote.Disagreed(_world,organization.Id)==null) continue;
                        reason.AddItem(why switch
                        {
                            DepartureReason.Mandate=>BiographyText("Rule dispute · private calls only","Спор о правиле · личные звонки"),
                            DepartureReason.Independent=>BiographyText("Going solo · no reference","Самостоятельно · без рекомендаций"),
                            _=>DepartureText(why)
                        },(int)why+1);
                        reason.GetPopup().SetItemTooltip(reason.ItemCount-1,DepartureText(why));
                    }
                    var key=$"role-{choice.Kind}-{index}";
                    var leave=AddButton(grid,label,()=>
                    {
                        var selected=reason.Selected==0?(DepartureReason?)null:(DepartureReason)(reason.GetSelectedId()-1);
                        RunCareerAction(()=>OwnRecordText(_simulator.LeaveGroup(organization.Id,selected),id),key);
                    });
                    leave.Name=key;
                    leave.Alignment=HorizontalAlignment.Left;
                    SetAvailability(leave,CareerRestrictionText(choice.UnavailableReason));
                    grid.AddChild(reason);
                    if(choice.UnavailableReason!=null)
                    {
                        reason.Disabled=true;
                        reason.TooltipText=CareerRestrictionText(choice.UnavailableReason);
                    }
                    continue;
                }
                AddCareerChoice(grid, $"role-{choice.Kind}-{index}", label, choice, organization.Id, warning);
                if(choice.Kind==CareerCommitmentKind.HelpGroup && _simulator.SharedReturn(organization.Id) is { } shift)
                {
                    var pupil=CharacterName(shift.Partner.Pupil);
                    var offerNote = CareerActionRow(grid,"role-shared-return",BiographyText("Work together · 3h","Вместе в мастерской · 3 ч"),
                        null,()=>OwnRecordText(_simulator.WorkWithPupil(shift),career.CharacterId),
                        BiographyText($"{pupil} offers to help after your lesson. Health −{shift.Partner.Cost} together, −{shift.SoloCost} alone.",
                            $"{pupil} предлагает помощь после вашего урока. Здоровье −{shift.Partner.Cost} вдвоём, −{shift.SoloCost} в одиночку."));
                    offerNote.Name = "role-return-terms";
                    offerNote.FocusMode = FocusModeEnum.All;
                }
            }
        }
        BuildPortfolioLessons(left,career,organization);
        BuildVeteranLessons(left, career, organization, choices);
        BuildCareerPeople(right, career, organization, invited, choices.Where(item => item.Counterpart is not null &&
            (application?.Recommendation == null || item.Kind != CareerCommitmentKind.SeekSponsor)).ToList());

        // A short, dated selection goes below the role controls. The complete
        // chronological record stays in My Story, including repeated meetings.
        Rule(left, RuleInk, 1);
        BoldLabel(left, BiographyText("On record with the group", "В записях группы"), 20, Ink);
        var contacts = career.Commitments.Where(c => c.OrganizationId == organization.Id).Reverse()
            .DistinctBy(c => (c.Kind,c.Counterpart)).Take(5)
            .Select(c => (Date:c.On, Text:OwnRecordText(c,career.CharacterId)));
        var duties = (career.Duties ?? []).Where(d => d.Group == organization.Id).Reverse().Take(5)
            .Select(d => (Date:d.Day, Text:GroupDutyCaption(d)));
        var record = contacts.Concat(duties).OrderByDescending(entry => entry.Date).Take(5).ToList();
        if (record.Count == 0) OverviewLabel(left, BiographyText("Nothing yet.", "Записей пока нет."), 19, MutedInk);
        foreach (var entry in record)
            RecordLine(left, entry.Date.ToString("dd.MM.yyyy", UiCulture),entry.Text,Ink);
    }

    private void BuildVeteranLessons(VBoxContainer left, PersonalCareer career, Organization group, IReadOnlyList<CareerChoice> choices)
    {
        var lessons = choices.Where(c => c.Story != null).Select(c => c.Story!).ToArray();
        var last = career.Commitments.LastOrDefault(c => c.Kind == CareerCommitmentKind.ShareHistory && c.OrganizationId == group.Id);
        if (lessons.Length == 0 && last == null) return;
        Rule(left, RuleInk, 1);
        BoldLabel(left, BiographyText("Matches we remember", "Память трибуны"), 21, Ink);
        var source = lessons.FirstOrDefault()?.FixtureId.Value ?? last?.Subject;
        if (_world.Fixtures.FirstOrDefault(f => f.Id.Value == source) is { Result: { } score } match)
        {
            var photo = StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(_world.GroundIdOf(match)?.Value));
            var (ground, _) = _world.VenueOf(match);
            MemberPrint(left, "career-history-ground", photo, $"{MatchDate(match.Date)}   /   {ground}",
                $"{FixtureLabel(match)}   {score.HomeGoals}–{score.AwayGoals}", 158, 30);
        }
        if (lessons.Length != 0)
        {
            OverviewLabel(left, BiographyText(
                "You were there. A younger supporter missed that match but stood with you later. Choose who to teach. Each match and each learner can be chosen once.",
                "Вы были на этом матче. Ваши младшие товарищи пришли на трибуну позже. Выберите, кому передать опыт. Для каждого матча и каждого ученика доступно одно занятие."),
                18, Ink);
            foreach (var lesson in lessons)
            {
                var place = lesson.Skill == CharacterSkill.Logistics
                    ? BiographyText("travel", "выезд") : BiographyText("displays", "трибуна");
                RecordLine(left, $"{lesson.Day:dd.MM.yyyy}", $"{CharacterName(lesson.Learner)} · {place}", Burgundy);
            }
        }
        if (last != null)
        {
            Rule(left, RuleInk, 1);
            FieldLine(left, BiographyText("Last shared match story", "Последний рассказ о матче"), MatchDate(last.On), "career-history-taught");
            OverviewLabel(left, OwnRecordText(last, career.CharacterId), 18, Ink);
        }
    }

    /// <summary>
    /// People in the group, one row each: the supporter's known trust and affinity, and the actions offered with that person.
    /// Known contacts come first by trust; the rest follow by name.
    /// </summary>
    private void BuildCareerPeople(VBoxContainer column, PersonalCareer career, Organization organization, CharacterId? invited, IReadOnlyList<CareerChoice> choices)
    {
        var id = career.CharacterId;
        var introductions = career.Commitments.Where(c => c.Kind is (CareerCommitmentKind.MeetSupporter or CareerCommitmentKind.Contribute)
            && c.OrganizationId == organization.Id && c.Counterpart.HasValue).Select(c => c.Counterpart!.Value).ToHashSet();
        var ties = _world.Relationships.Where(item => item.From == id && item.IsKnown
                && (organization.Members.ContainsKey(item.To) || introductions.Contains(item.To)))
            .GroupBy(item => item.To).ToDictionary(item => item.Key, item => item.Last());
        var stories = choices.Where(c => c.Story != null).Select(c => c.Story!.Learner).ToHashSet();
        var current = choices.Where(c => c.GuestInvitation is { Block: null } || c.Outreach != null || c.Debrief != null || !organization.Members.ContainsKey(c.Counterpart!.Value))
            .Select(c => c.Counterpart!.Value).ToHashSet();
        var witnesses = _simulator.HomeWitnesses(organization.Id);
        var people = choices.Select(item => item.Counterpart!.Value).Concat(ties.Keys).Distinct()
            .OrderByDescending(stories.Contains)
            .ThenByDescending(witnesses.ContainsKey)
            .ThenByDescending(current.Contains)
            .ThenByDescending(person => organization.Members.ContainsKey(person))
            .ThenByDescending(person => ties.TryGetValue(person, out var tie) ? tie.Trust : int.MinValue)
            .ThenBy(person => CharacterName(person), StringComparer.Ordinal).ToList();
        if (people.Count == 0) return;

        BoldLabel(column, BiographyText("People", "Люди"), 20, Ink);
        var reasons = choices.Select(item => item.UnavailableReason).Distinct().ToList();
        var shared = reasons.Count == 1 ? CareerRestrictionText(reasons[0]) : null;
        if (shared is not null) OverviewLabel(column, BiographyText("Not available now: ", "Сейчас недоступно: ") + shared, 18, Burgundy);

        const int size = 6;
        if (people.Count <= size) _careerAllPeople = false;
        if (!_careerAllPeople)
        {
            _careerPeoplePage = 0;
            _careerPeopleTerm = "";
        }
        Button toggle = null!, previous = null!, next = null!;
        Label range = null!;
        HBoxContainer controlsRow = null!;
        GridContainer grid = null!;
        LineEdit search = null!;
        var actionsByPerson = choices.ToLookup(item => item.Counterpart);
        toggle = RoomLink(column, "", TogglePeople);
        toggle.Name = "career-people-toggle";
        toggle.Visible = people.Count > size;
        controlsRow = Columns(column, 8);
        search = new LineEdit
        {
            Name = "career-people-search", Text = _careerPeopleTerm, ClearButtonEnabled = true,
            PlaceholderText = BiographyText("Find by name", "Найти по имени"), SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        search.AccessibilityName = search.PlaceholderText;
        controlsRow.AddChild(search);
        previous = RoomLink(controlsRow, "←", () => Turn(-1), arrow: false);
        previous.Name = "career-people-previous";
        previous.AccessibilityName = previous.TooltipText = BiographyText("Previous people", "Предыдущая страница");
        range = BoldLabel(controlsRow, "", 18, Burgundy);
        range.Name = "career-people-range";
        range.AutowrapMode = TextServer.AutowrapMode.Off;
        next = RoomLink(controlsRow, "→", () => Turn(1), arrow: false);
        next.Name = "career-people-next";
        next.AccessibilityName = next.TooltipText = BiographyText("Next people", "Следующая страница");
        grid = new GridContainer { Name = "career-people-grid", Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 6);
        column.AddChild(grid);
        void DrawPerson(CharacterId person)
        {
            var identity = Columns(grid, 11);
            identity.Name = "career-contact-" + person.Value;
            identity.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            AddCareerPortrait(identity, _world.Characters[person], 72);
            var contact = ColumnBody(identity);
            contact.CustomMinimumSize = new Vector2(162, 0);
            BoldLabel(contact, CharacterName(person), 20, Ink);
            var tie = ties.TryGetValue(person, out var known)
                ? BiographyText($"Your trust {known.Trust:+0;-0;0} · affinity {known.Affinity:+0;-0;0}",
                    $"Доверие {known.Trust:+0;-0;0} · симпатия {known.Affinity:+0;-0;0}")
                : BiographyText("Not yet acquainted", "Пока не знакомы");
            var status = organization.Members.TryGetValue(person, out var their) ? $"{MembershipStatusLabel(their)} · " : string.Empty;
            OverviewLabel(contact, status + tie, 18, Ink);
            if (witnesses.TryGetValue(person, out var witness))
            {
                var through = OverviewDate(witness.AskBy);
                var hint = witness.Spoke
                    ? BiographyText($"Spoke after the match · ask by {through}", $"Уже общались после матча · срок до {through}")
                    : BiographyText($"Shared match · talk by {through}", $"Были на матче · для разговора есть время до {through}");
                OverviewLabel(contact, hint, 17, Burgundy).Name = "career-home-witness-" + person.Value;
            }
            if (_simulator.OpenCandidacy(organization.Id, person) is { } bid && bid.Recommendation?.RecommenderId == id)
            {
                var review = OverviewDate(bid.NominatedOn.AddDays(2));
                OverviewLabel(contact, BiographyText($"You vouched · review from {review}", $"Вы поручились · рассмотрение с {review}"), 17, Burgundy);
            }
            var controls = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            grid.AddChild(controls);
            var actions = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            actions.AddThemeConstantOverride("h_separation", 6);
            controls.AddChild(actions);
            var personChoices = actionsByPerson[person];
            foreach (var choice in personChoices)
            {
                if(person==invited && choice.Kind==CareerCommitmentKind.MeetSupporter && choice.GuestInvitation==null)
                    continue;
                var key = $"person-{choice.Kind}-{person.Value}";
                var caption = PersonActionLabel(choice.Kind);
                if (choice.GuestInvitation is { } invitation)
                {
                    var stamp = invitation.Visit.Mine;
                    var stop = OverviewDate(DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber,
                        stamp.Date.DayNumber + GuestConversation.Days)));
                    caption = invitation.Block != null ? BiographyText("After the trip · 2h", "После выезда · 2 ч")
                        : invitation.Topic switch
                        {
                            GuestTopic.TravelDuty => BiographyText("Review the journey · 2h", "Обсудить дорогу · 2 ч"),
                            GuestTopic.Album => BiographyText("Discuss the album · 2h", "Обсудить альбом · 2 ч"),
                            _ => BiographyText("Accept invitation · 2h", "Познакомиться · 2 ч")
                        };
                    var details = $"{OverviewDate(stamp.Date)} · {AtlasCityLabel(stamp.City)}";
                    if (invitation.Block == null) details += BiographyText($" · until {stop}", $" · до {stop}");
                    OverviewLabel(contact, details, 17, Burgundy).Name = $"guest-contact-{person.Value}";
                }
                else if (choice.Outreach is { } outreach)
                {
                    caption = choice.Kind == CareerCommitmentKind.Mentor
                        ? _world.Characters[person].Skills.Contains(CharacterSkill.Logistics)
                            ? BiographyText("Supervise a practice trip · 2h", "Проверить план выезда · 2 ч")
                            : BiographyText("Teach travel planning · 2h", "Научить планировать выезд · 2 ч")
                        : outreach.Meetings == 0 ? BiographyText("Introduce yourself · 2h", "Познакомиться · 2 ч")
                        : BiographyText("Meet again · 2h", "Встретиться снова · 2 ч");
                    string until = OverviewDate(outreach.Occasion.AddDays(CampaignSimulator.OutreachDays));
                    OverviewLabel(contact, BiographyText($"Until {until} · meetings {outreach.Meetings}/2",
                        $"До {until} · встреч {outreach.Meetings}/2"), 17, Burgundy);
                }
                else if (choice.Story is { } story)
                {
                    var lesson = story.Skill == CharacterSkill.Logistics
                        ? BiographyText("Organising an away trip", "Организация выезда")
                        : BiographyText("Stand displays", "Оформление трибуны");
                    OverviewLabel(contact, $"{story.Day:dd.MM.yyyy}  ·  {story.Ground}", 17, Burgundy);
                    OverviewLabel(contact, BiographyText($"Pass on a skill · {lesson}", $"Передать навык · {lesson}"), 17, Ink);
                }
                else if (choice.Debrief is { } review)
                {
                    var game = OverviewDate(review.Plan.Outcome!.ResolvedOn);
                    var fixture = _world.Fixtures.First(f => f.Id == review.Plan.FixtureId);
                    var until = OverviewDate(review.Plan.Outcome.ResolvedOn.AddDays(PersonalCareer.DebriefDays));
                    var nextRole = MembershipStatusLabel(review.NextRole);
                    var progress = $"{review.Completed}/{CampaignSimulator.DutiesPerRole} → {nextRole}";
                    OverviewLabel(contact, $"{game} · {FixtureLabel(fixture)}\n{progress}", 17, Burgundy);
                    OverviewLabel(contact, BiographyText($"Review by {until}", $"Разобрать до {until}"), 17, MutedInk);
                }
                else if (choice.Kind == CareerCommitmentKind.VouchForTrainee)
                {
                    var lesson = career.Commitments.Last(c => c.Kind == CareerCommitmentKind.Mentor
                        && c.OrganizationId == organization.Id && c.Counterpart == person);
                    string until = OverviewDate(DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber,
                        lesson.On.DayNumber + PersonalCareer.SponsorWindowDays)));
                    var notice = BiographyText($"Sign by {until}.", $"Поручиться до {until}.");
                    if (choice.UnavailableReason == null)
                    {
                        string first = OverviewDate(_world.CurrentDate.AddDays(CampaignSimulator.EarliestCareerReview));
                        string last = OverviewDate(_world.CurrentDate.AddDays(CampaignSimulator.CareerReviewDeadline));
                        notice += BiographyText($" Sign today for a decision from {first} to {last}.",
                            $" Подпись сегодня — решение с {first} по {last}.");
                    }
                    OverviewLabel(contact, notice, 17, Burgundy).Name="reference-terms-"+person.Value;
                }
                var button = AddButton(actions, caption, () => RunCareerAction(() =>
                {
                    var result = _simulator.DoCareerChoice(choice.Kind, organization.Id, choice.Counterpart, choice.Position);
                    return CareerRecordText(career.Commitments[^1], id, result);
                }, choice.Story == null ? key : $"person-{CareerCommitmentKind.MeetSupporter}-{person.Value}"));
                button.Name = key;
                if (choice.GuestInvitation is { Block: null }) button.SetMeta("guest_invite", true);
                if (choice.Story is { } source)
                {
                    button.Name = person == people[0] ? "career-share-history" : $"career-share-history-{person.Value}";
                    button.SetMeta("fixture", source.FixtureId.Value.ToString());
                    button.SetMeta("learner", person.Value.ToString());
                    button.SetMeta("skill", (int)source.Skill);
                }
                button.TooltipText = caption + "   ·   " + CharacterName(person);
                SetAvailability(button, CareerRestrictionText(choice.UnavailableReason));
            }
            if (shared is null)
                foreach (var reason in personChoices.Select(item => item.UnavailableReason).OfType<string>().Distinct())
                {
                    var explanation = CareerRestrictionText(reason);
                    if (stories.Contains(person) && personChoices.Any(c => c.Kind == CareerCommitmentKind.Mentor && c.UnavailableReason == reason))
                        explanation = BiographyText("Mentoring · ", "Наставничество · ") + explanation;
                    OverviewLabel(controls, explanation, 17, Burgundy);
                }
        }
        void Draw()
        {
            ClearChildren(grid);
            toggle.Text = _careerAllPeople ? BiographyText("Close search", "Закрыть поиск")
                : BiographyText($"Find a supporter · {people.Count}", $"Найти болельщика · {people.Count}");
            controlsRow.Visible = _careerAllPeople;
            var query = _careerPeopleTerm.Trim();
            var matches = query.Length == 0 ? people
                : people.Where(member => CharacterName(member).Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
            var lastPage = Math.Max(0, (matches.Count - 1) / size);
            _careerPeoplePage = Math.Clamp(_careerPeoplePage, 0, lastPage);
            var first = _careerPeoplePage * size;
            previous.Disabled = first == 0;
            next.Disabled = _careerPeoplePage >= lastPage;
            range.Text = matches.Count == 0 ? BiographyText("No matches", "Нет совпадений")
                : $"{first + 1}–{Math.Min(first + size, matches.Count)} / {matches.Count}";
            range.SetMeta("matches", matches.Count);
            foreach (var member in matches.Skip(first).Take(size)) DrawPerson(member);
        }
        void TogglePeople()
        {
            _careerAllPeople = !_careerAllPeople;
            _careerPeoplePage = 0;
            _careerPeopleTerm = search.Text = "";
            Draw();
            if (_careerAllPeople) search.GrabFocus();
        }
        void Turn(int direction)
        {
            _careerPeoplePage += direction;
            Draw();
            if (next.Disabled || previous.Disabled) (next.Disabled ? previous : next).GrabFocus();
        }
        search.TextChanged += term => { _careerPeopleTerm = term; _careerPeoplePage = 0; Draw(); };
        _showStoryPerson = person =>
        {
            var index = people.IndexOf(person);
            if (index < 0) return;
            _careerAllPeople = people.Count > size;
            _careerPeopleTerm = search.Text = "";
            _careerPeoplePage = index / size;
            Draw();
            var contact = grid.GetChild<Control>(index % size * 2);
            contact.FocusMode = FocusModeEnum.All;
            contact.GrabFocus();
            RevealStoryContact(contact);
        };
        Draw();
    }

    // The target may be the last row of a freshly populated page. The focus signal
    // fires before the grid has its final size, so reveal it after layout settles.
    private async void RevealStoryContact(Control contact)
    {
        var tree = GetTree();
        for (var pass = 0; pass < 2; pass++)
        {
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (!IsInsideTree() || !IsInstanceValid(contact) || !contact.IsVisibleInTree() || !contact.HasFocus()
                || _reading != _journalDesk || _readingKey != "membership") return;
            _campaignScroll.EnsureControlVisible(contact);
        }
    }

    /// <summary>
    /// The dated record: one register, newest first, with a date gutter, a year mark where the year turns, and hours and units in
    /// their own columns. A paid activity or ticket carries its own payment; other payments stand as their own lines, so every
    /// movement of the personal account still appears exactly once. Passport stamps join the matchday line of the same match.
    /// </summary>
    private void BuildPersonalRecords(VBoxContainer register,
        List<(DateOnly On, string Text, int Hours, decimal? Amount, bool Setback)> lines)
    {
        // The passport band above carries the attendance figures; the register head is the title alone.
        EditorialLabel(register, CareerUi("record-title"), 30, Ink);
        Rule(register, Ink, 2);

        if (lines.Count == 0) OverviewLabel(register, CareerUi("record-no-diary"), 19, MutedInk);
        else
            RecordLine(register, CareerUi("record-col-date"), CareerUi("record-col-entry"), MutedInk,
                CareerUi("record-col-hours"), CareerUi("record-col-units"), header: true);
        int? year = null;
        DateOnly? day = null;
        var lastPage = Math.Max(0, (lines.Count - 1) / CareerRecordPageSize);
        _careerRecordPage = Math.Clamp(_careerRecordPage, 0, lastPage);
        var first = _careerRecordPage * CareerRecordPageSize;
        foreach (var line in lines.Skip(first).Take(CareerRecordPageSize))
        {
            if (line.On.Year != year)
            {
                year = line.On.Year;
                EditorialLabel(register, year.Value.ToString(CultureInfo.InvariantCulture), 22, Ink);
            }
            else if (line.On != day) Rule(register, RuleInk, 1);
            RecordLine(register, line.On == day ? string.Empty : OverviewDate(line.On), line.Text, line.Setback ? Burgundy : Ink,
                line.Hours > 0 ? CareerUi("hours-short", line.Hours) : string.Empty,
                line.Amount is { } amount ? amount.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture) : string.Empty);
            day = line.On;
        }

        if (lastPage > 0)
        {
            var navigation = new HFlowContainer();
            register.AddChild(navigation);
            var range = OverviewLabel(navigation,
                CareerUi("record-page", first + 1, Math.Min(first + CareerRecordPageSize, lines.Count), lines.Count), 18, MutedInk);
            range.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            range.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            var newer = AddButton(navigation, CareerUi("record-newer"), () => StepCareerRegister(-1, lastPage));
            newer.Name = "career-records-newer";
            newer.Disabled = _careerRecordPage == 0;
            var older = AddButton(navigation, CareerUi("record-older"), () => StepCareerRegister(1, lastPage));
            older.Name = "career-records-toggle";
            older.Disabled = _careerRecordPage == lastPage;
        }

        // The diary is an immutable projection for this refresh. Turning its pages
        // must not rebuild every duty, fixture, portrait and personal record.
        void StepCareerRegister(int direction, int limit)
        {
            _careerRecordPage = Math.Clamp(_careerRecordPage + direction, 0, limit);
            ClearChildren(register);
            BuildPersonalRecords(register, lines);
            var focusOlder = _careerRecordPage == 0 || direction > 0 && _careerRecordPage < limit;
            FocusCareer(focusOlder ? "career-records-toggle" : "career-records-newer");
        }
    }

    private List<(DateOnly On, string Text, int Hours, decimal? Amount, bool Setback)> PersonalRecordLines(PersonalCareer career, PassportView passport, FinancialTransaction[] payments)
    {
        var paid = payments.GroupBy(item => item.Id).ToDictionary(item => item.Key, item => item.First());
        var linked = new HashSet<Guid>();
        var lines = new List<(DateOnly On, string Text, int Hours, decimal? Amount, bool Setback)>();
        foreach (var job in career.DesignCommissions ?? [])
        {
            foreach (var proof in job.Studies)
                lines.Add((proof.On,proof.Cut.Title+" · "+ArtFeedback(proof.Verdict),proof.Hours,null,false));
            if (job.Closure is { } end || job.Reserve == null)
                lines.Add((job.Closure?.On ?? job.Terms.Offered,ArtPayer(job.Terms)+" · "+ArtStatus(job),
                    0,null,job.Standing < 0));
        }

        if (_world.ClubTrust is { Subscription: { } contribution } bid)
        {
            linked.Add(contribution.Debit);
            lines.Add((contribution.PaidOn,TrustTitle(false),1,-SupporterTrust.Stake,false));
            if (bid.Ruling?.ReturnToDonor is { } returned)
            {
                linked.Add(returned);
                lines.Add((bid.Hearing(),TrustTitle(true),0,SupporterTrust.Stake,false));
            }
        }
        foreach (var move in career.Programmes ?? [])
        {
            if (move.Debit is { } receipt) linked.Add(receipt);
            lines.Add((move.On,ProgrammeHeading(move),1,move.Paid==0 ? null : -move.Paid,false));
        }
        foreach (var sale in career.ShirtTransfers ?? [])
        {
            linked.Add(sale.Credit);
            lines.Add((sale.On,SaleTitle(sale),1,sale.Paid,false));
        }
        foreach (var reply in career.KitReports ?? [])
            lines.Add((reply.On,KitHeadline(reply),1,null,reply.Status == KitDisposition.Spare));
        foreach (var slip in career.ShirtSlips ?? [])
        {
            linked.Add(slip.Debit);
            lines.Add((slip.On,ShirtHeadline(slip),1,-slip.Piece.Due(slip.Action),
                slip.Piece.Assess(slip.Document) == ShirtFinding.Contradicted));
        }
        foreach (var gift in career.TicketGifts ?? [])
            lines.Add((gift.On,GiftHeading(gift),1,null,false));
        foreach (var lot in career.Charity?.Auctions ?? [])
        {
            lines.Add((lot.Listed, StubHeadline(career,lot.Registration), 1, null, false));
            if (lot.Result != null)
                lines.Add((lot.Ends(), StubHeadline(career,lot.Result.Record), 0, null, lot.Result.Buyer == null));
        }
        foreach (var pass in career.SectionPasses ?? [])
        {
            linked.Add(pass.Payment);
            var title=SectionTitle(pass.Game);
            lines.Add((pass.Bought,title+" · "+OverviewDate(pass.Day),0,-pass.Cost,false));
            if (pass.Result is not { } report) continue;
            var here=report.Entry==SectionEntry.Present;
            lines.Add((pass.Day,$"{title}  {report.Home}–{report.Away}  ·  "+SectionMessage(report.Entry),here ? pass.Hours : 0,null,!here));
        }
        foreach (var session in career.Sport ?? [])
        {
            if (session.Record is not { } result) continue;
            decimal? fee = null;
            if (session.Charge is { } id && paid.TryGetValue(id, out var charge))
            {
                linked.Add(id);
                fee = charge.Amount;
            }
            lines.Add((session.ClosedOn!.Value, CourtHeading(session, result), session.ReservedHours(), fee,
                session.Result is not (CourtResult.Completed or CourtResult.Withdrawn)));
        }
        foreach (var activity in career.Activities)
        {
            decimal? amount = null;
            if (activity.TransactionId is { } payment && paid.TryGetValue(payment, out var line))
            {
                amount = line.Amount;
                linked.Add(payment);
            }
            lines.Add((activity.On, CareerUi($"activity-{activity.Kind}"), activity.Hours, amount, false));
        }
        foreach (var change in career.WorkChanges ?? [])
            lines.Add((change.Day, $"{CareerUi("work")} · {CareerUi($"job-{change.Before}")} → {CareerUi($"job-{change.After}")}", 0, null, false));
        if (career.Commitments.Count > 0)
        {
            var authorized = _simulator.PersonalHistory(career.CharacterId).ToLookup(record => record.Id);
            foreach (var commitment in career.Commitments)
                lines.Add((commitment.On, CareerRecordText(commitment, career.CharacterId, authorized[commitment.RecordId].FirstOrDefault()?.Description),
                    commitment.Hours, null, false));
        }

        var fixtures = _world.Fixtures.ToLookup(item => item.Id);
        var stampOf = passport.Entries.Select((entry, index) => (entry.FixtureId, index))
            .GroupBy(item => item.FixtureId).ToDictionary(item => item.Key, item => item.First().index);
        var usedStamps = new HashSet<int>();
        foreach (var trip in career.Trips)
        {
            if (fixtures[trip.FixtureId].FirstOrDefault() is not { } match) continue;
            bool prepaid=trip.ClubCard!=null && trip.Cost==0;
            decimal? amount = prepaid ? null : -trip.Cost;
            if (!prepaid && paid.TryGetValue(trip.TransactionId, out var payment))
            {
                amount = payment.Amount;
                linked.Add(trip.TransactionId);
            }
            var booking = CareerUi("record-ticket", prepaid ? BiographyText("Season ticket","Абонемент") :
                CareerUi($"travel-{trip.Travel}"), FixtureLabel(match));
            if (trip.Result is null) booking += " · " + CareerUi("record-match-to-come", OverviewDate(match.Date));
            if (trip.Passage is { } entry) booking += " · " + PassageName(entry);
            lines.Add((trip.BookedOn, booking, trip.Passage?.BookingHours ?? 0, amount, false));
            if (trip.Result is not { } result) continue;

            var outcome = TripResultText(result);
            if (PersonalRefund.Closed(trip))
            {
                var credit = ReturnedFare(trip);
                linked.Add(credit.Credit);
                lines.Add((credit.Day, $"{FixtureLabel(match)} · {outcome}", 0, credit.Amount, true));
                continue;
            }
            var setback = result is not (PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup);
            var score = match.Result is { } final ? $" {final.HomeGoals}–{final.AwayGoals}" : string.Empty;
            var text = $"{FixtureLabel(match)}{score}: {outcome}";
            if (stampOf.TryGetValue(match.Id, out var index) && usedStamps.Add(index))
            {
                var stamp = passport.Entries[index];
                text += $" · {stamp.Ground}, {stamp.City} · {stamp.With}";
            }
            if(SectionSwap.Active(trip)) text+=" · "+HomeEndName(trip.Place!.Section)+" / "+trip.Place.Number;
            lines.Add((match.Date, text, setback ? 0 : trip.Hours, null, setback));
        }
        foreach (var day in career.AwayDays ?? [])
        {
            var fixture = fixtures[day.Fixture].First();
            lines.Add((day.ChosenOn, AwayDayLabel(day.Choice) + " · " + OverviewDate(day.Day), 0, null, false));
            if (day.Result == null) continue;
            decimal? amount = null;
            if (day.Wage is { } wage && paid.TryGetValue(wage, out var payment))
            {
                linked.Add(wage);
                amount = payment.Amount;
            }
            if (stampOf.TryGetValue(day.Fixture, out var stampIndex)) usedStamps.Add(stampIndex);
            lines.Add((day.Day, FixtureLabel(fixture) + " · " + AwayDayLabel(day.Choice, day.Result),
                day.ReservedHours() > 0 && day.Journey is { } route ? route.TotalHours() : day.ReservedHours(),
                amount, day.ReservedHours() == 0));
        }
        for (var index = 0; index < passport.Entries.Count; index++)
        {
            if (usedStamps.Contains(index)) continue;
            var entry = passport.Entries[index];
            var match = entry.Score is { } score ? $"{entry.Match} {score}" : entry.Match;
            lines.Add((entry.Date, CareerUi("record-stamp", match) + $" · {entry.Ground}, {entry.City} · {entry.With}", 0, null, false));
        }
        foreach (var entry in career.Press?.Publication ?? [])
        {
            var transfer = entry.Payment(career);
            if (transfer != null) linked.Add(transfer.Id);
            lines.Add((entry.Day, PrintEventName(entry),
                entry.Hours, transfer?.Amount, entry.Discarded > 0));
        }
        foreach (var payment in payments.Where(item => !linked.Contains(item.Id)))
            lines.Add((payment.Date, PersonalPaymentLabel(payment.Category), 0, payment.Amount, false));

        return lines.OrderByDescending(item => item.On).ToList();
    }

    // ---- small parts of the diary ----

    /// <summary>What today's page already holds: activities, commitments, and a matchday trip that uses today's hours.</summary>
    private IEnumerable<(int Hours, string Text)> DayEntries(PersonalCareer career, DateOnly day)
    {
        if(career.Farewells?.Find(f=>f.Day==day) is { } answer)
            yield return (answer.Hours,LeavingTitle(answer));
        if(career.WitnessPages?.Find(w=>w.Day==day && w.Joint) is { } signed)
            yield return (1,PageTitle(true)+" · "+CharacterName(signed.Reader));
        if(career.ContactRepairs?.Find(c=>c.Day==day) is { } talk)
            yield return (ContactRepair.Hours,RepairTitle(talk.Reader));
        foreach(var letter in career.LettersHome ?? [])
            if(letter.HoursOn(day)>0) yield return (PromisedAccount.Hours,
                LetterStatus(letter.State.ToString())+" · "+CharacterName(letter.Request.Reader));
        if (_world.ClubTrust?.Subscription?.PaidOn == day) yield return (1,TrustTitle(false));
        if (career.OralHistory?.Exists(p=>p.Day==day && p.Edition==OralEdition.Parallel)==true)
            yield return (OralLeaf.CopyHours,BiographyText("Interview transcription","Расшифровка интервью"));
        if (career.National?.Day==day) yield return (NationalFollowing.Hours,NationalTitle(career.National));
        if (career.Port is { } story && story.Hours(day)>0)
            yield return (story.Hours(day),PortDecisionTitle(story,story.Gathering==day ? story.Memory : story.Change.Record));
        if (career.Continuity is { Ticket:null } entry && entry.On==day)
            yield return (ClubContinuity.ArchiveHours,ContinuityTitle(entry));
        foreach (var move in career.Programmes ?? [])
            if (move.On==day) yield return (1,ProgrammeHeading(move));
        foreach (var sale in career.ShirtTransfers ?? [])
            if (sale.On == day) yield return (1,SaleTitle(sale));
        foreach (var reply in career.KitReports ?? [])
            if (reply.On == day) yield return (1,KitHeadline(reply));
        foreach (var slip in career.ShirtSlips ?? [])
            if (slip.On == day) yield return (1,ShirtHeadline(slip));
        foreach (var gift in career.TicketGifts ?? [])
            if (gift.On == day) yield return (1,GiftHeading(gift));
        if (career.Charity?.Auctions.Exists(a => a.Listed == day) == true)
            yield return (1,BiographyText("Ticket offered for charity","Билет на благотворительных торгах"));
        if (career.SocietyDay(day) is { Result: null or { Entry:SectionEntry.Present } } pass)
            yield return (pass.Hours,SectionTitle(pass.Game));
        if (career.Sport?.FindLast(s => s.Day == day && s.Result == CourtResult.Completed) is { } session)
            yield return (session.ReservedHours(), CourtTitle(session.Slot().Class));
        if (_simulator.JourneyHomeHours(day) is var journey && journey > 0)
            yield return (journey, BiographyText("Journey home after returning the match ticket", "Обратная дорога после сдачи билета на матч"));
        if (_simulator.StopoverHours(day) is var held && held > 0)
            yield return (held, BiographyText("Away between matches", "В дороге между матчами"));
        foreach (var shift in career.AwayShifts())
            if (shift.WorkOn == day && career.ShiftCurrent(shift))
                yield return (shift.Hours,BiographyText($"Work moved from {OverviewDate(shift.Match)}", $"Работа за {OverviewDate(shift.Match)}"));
        foreach (var plan in career.AwayDays ?? [])
        {
            if (plan.Day == day) yield return (plan.ReservedHours(), AwayDayLabel(plan.Choice, plan.Result));
            else if (plan.ReservedOn(day) > 0)
                yield return (plan.ReservedOn(day), day < plan.Day
                    ? BiographyText("Outward trip with the group", "Выезд с группой")
                    : BiographyText("Return with the group", "Возвращение с группой"));
        }
        foreach (var duty in (career.Duties ?? []).Where(item => item.Day == day))
            yield return (duty.Hours, DutyLabel(duty.Kind));
        foreach (var printTask in (career.Press?.Publication ?? []).Where(e => e.Day == day && e.Hours > 0))
            yield return (printTask.Hours, PrintEventName(printTask));
        foreach (var reply in (career.Responses??[]).Where(r=>r.Copy!=null && r.Day==day))
            yield return (1,ResponseTitle(reply));
        foreach (var item in career.Press?.Reports ?? [])
            if (item.Hours(day) is var hours && hours > 0) yield return (hours, PaperName(item.Desk) + " · " + item.Match);
        foreach (var keepsake in (career.Keepsakes ?? []).Where(item => item.FiledOn == day))
            yield return (1, KeepsakeLabel(keepsake.Kind) + " · " + keepsake.Caption);
        foreach (var activity in career.Activities.Where(item => item.On == day))
        {
            var paid = activity.TransactionId is { } payment && _world.Transactions.FirstOrDefault(item => item.Id == payment) is { } line
                ? CareerUi("entry-paid", Money(-line.Amount)) : string.Empty;
            yield return (activity.Hours, CareerUi($"activity-{activity.Kind}") + paid);
        }
        foreach (var commitment in career.Commitments.Where(item => item.On == day))
            yield return (commitment.Hours, OwnRecordText(commitment, career.CharacterId));
        foreach (var trip in career.Trips)
            if (trip.BookedOn == day && trip.Passage is { } permit)
                yield return (permit.BookingHours, PassageName(permit) + " · " +
                    FixtureLabel(_world.Fixtures.Single(f => f.Id == trip.FixtureId)));
        foreach (var trip in career.Trips.Where(item => item.Result is null or PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup))
            if (_world.Fixtures.SingleOrDefault(item => item.Id == trip.FixtureId) is { } fixture && fixture.Date == day)
                yield return (trip.Hours, CareerUi("entry-match", FixtureLabel(fixture)));
    }

    /// <summary>One cell per hour: filled for hours already written into today, open for free hours.</summary>
    private void HourStrip(VBoxContainer parent, int booked, int free)
    {
        if (booked + free == 0) return;
        var strip = new HBoxContainer();
        strip.AddThemeConstantOverride("separation", 4);
        parent.AddChild(strip);
        for (var hour = 0; hour < booked + free; hour++)
        {
            var cell = new Godot.Panel { CustomMinimumSize = new Vector2(26, 22), MouseFilter = Control.MouseFilterEnum.Ignore };
            var style = PaperStyle(hour < booked ? Ink : Sheet, Ink, 0, 0);
            cell.AddThemeStyleboxOverride("panel", style);
            strip.AddChild(cell);
        }
        var note = OverviewLabel(strip, CareerUi("hours-summary", booked, free), 18, MutedInk);
        note.Name = "career-day-hours";
        note.SetMeta("booked", booked);
        note.SetMeta("free", free);
        note.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        note.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    private void ConditionFigure(Container parent, string value, string caption, bool wrap = true)
    {
        var cell = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        cell.AddThemeConstantOverride("separation", 0);
        parent.AddChild(cell);
        var figure = EditorialLabel(cell, value, 28, Ink);
        figure.AutowrapMode = TextServer.AutowrapMode.Off;
        figure.AddThemeFontOverride("font", _figureFont);
        var label = OverviewLabel(cell, caption, 17, MutedInk);
        if (!wrap) label.AutowrapMode = TextServer.AutowrapMode.Off;
    }

    /// <summary>A short heading above a page or block. Mixed case, so Cyrillic stays readable.</summary>
    private Label CareerKicker(Container parent, string text, Color colour) => BoldLabel(parent, text, 18, colour);

    /// <summary>
    /// A line of a dated list: a fixed gutter (a date, or hours), the entry, and, in the record table, hours and units columns
    /// with right-aligned figures. An empty gutter continues the day above.
    /// </summary>
    private void RecordLine(VBoxContainer parent, string gutterText, string text, Color colour, string hours = null, string units = null,
        bool header = false, int gutter = 112)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        parent.AddChild(row);
        var date = header ? BoldLabel(row, gutterText, 17, MutedInk) : OverviewLabel(row, gutterText, 18, MutedInk);
        date.AutowrapMode = TextServer.AutowrapMode.Off;
        date.CustomMinimumSize = new Vector2(gutter, 0);
        var entry = header ? BoldLabel(row, text, 17, MutedInk) : OverviewLabel(row, text, 19, colour);
        entry.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (hours is null && units is null) return;
        foreach (var (figure, width) in new[] { (hours ?? string.Empty, 64), (units ?? string.Empty, 84) })
        {
            var cell = header ? BoldLabel(row, figure, 17, MutedInk) : OverviewLabel(row, figure, 19, colour);
            cell.AutowrapMode = TextServer.AutowrapMode.Off;
            cell.HorizontalAlignment = HorizontalAlignment.Right;
            cell.CustomMinimumSize = new Vector2(width, 0);
        }
    }

    /// <summary>The register: the same paper, closed by a heavy head rule instead of a box.</summary>
    private static StyleBoxFlat RecordStyle()
    {
        var style = PaperStyle(Sheet, Ink, 30, 22);
        style.SetBorderWidthAll(0);
        style.BorderWidthTop = 4;
        return style;
    }

    private static GridContainer ActionGrid(VBoxContainer parent)
    {
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 6);
        parent.AddChild(grid);
        return grid;
    }

    private string CareerRestrictionText(string reason)
    {
        if (!_russian || reason is null) return reason;
        if (reason.Contains(" has already recommended ", StringComparison.Ordinal))
            return "Рекомендация уже получена. Дождитесь решения группы.";
        if (reason.EndsWith(" and was not prepared to vouch.", StringComparison.Ordinal))
            return "Вы уже получили отказ. За эту заявку можно попросить другого участника.";
        if (reason.EndsWith(" already belongs to another organization.", StringComparison.Ordinal))
            return "Сначала нужно выйти из нынешней группы.";
        if (reason.EndsWith(" after FormerMember status.", StringComparison.Ordinal))
            return "После выхода вернуться в эту группу нельзя.";
        if (reason.EndsWith(" after ExpelledMember status.", StringComparison.Ordinal))
            return "После исключения вернуться в эту группу нельзя.";
        const string onRoad = "A family visit would fall on a travel day: ";
        if (reason.StartsWith(onRoad, StringComparison.Ordinal))
            return $"В этот день вы будете в дороге · {reason[onRoad.Length..]}";
        const string conflict = "A family visit conflicts with your commitments on ";
        if (reason.StartsWith(conflict, StringComparison.Ordinal))
            return $"На встречу с семьёй не хватает времени {reason[conflict.Length..]}";
        const string timePrefix = "This takes ";
        const string timeSuffix = " free hours.";
        if (reason.StartsWith(timePrefix, StringComparison.Ordinal) && reason.EndsWith(timeSuffix, StringComparison.Ordinal))
            return $"Нужно свободное время · {reason[timePrefix.Length..^timeSuffix.Length]} ч.";
        const string costPrefix = "This costs ";
        const string costSuffix = " units from your personal funds.";
        if (reason.StartsWith(costPrefix, StringComparison.Ordinal) && reason.EndsWith(costSuffix, StringComparison.Ordinal))
            return $"Из личных средств потребуется {reason[costPrefix.Length..^costSuffix.Length]} ед.";
        return reason switch
        {
            "The fictional stadium office is not open for registrations." => "Регистрация на стадионе сейчас закрыта.",
            "You already have Fan ID." => "Fan ID уже оформлен.",
            "Registration takes one free hour." => "Для оформления нужен один свободный час.",
            "You cannot afford the registration from personal funds." => "На оформление не хватает личных средств.",
            GuestInvitation.Expired => "Дождитесь следующего совместного выезда.",
            GuestInvitation.Later => "Сегодня у собеседника другие планы.",
            GuestInvitation.Declined => "Встречаться пока не хотят.",
            GuestInvitation.Local => "Вы сейчас в разных городах.",
            GuestInvitation.Familiar => "Пока рано. Встретьтесь ещё раз на выезде.",
            GuestInvitation.Previous => "Этот выезд вы уже обсудили.",
            GuestInvitation.Notes => "Добавьте в альбом запись об этом матче, чтобы обсудить её вместе.",
            "Review today's routine again." => "Проверьте план на сегодня ещё раз.",
            "You have already done this today." => "Сегодня это занятие уже было.",
            "The reading room delegation is away." => "Делегация читальни в поездке.",
            "They're working an extra shift today." => "Сегодня у собеседника дополнительная смена.",
            "They're at a neighbourhood gathering today." => "Сегодня у собеседника городская встреча.",
            "They want to share a match before meeting again." => "Собеседник хочет сначала снова побывать с вами на матче.",
            "They need time after a missed promise. Check your private correspondence." => "После сорванного обещания собеседнику нужно время. Откройте переписку в разделе «Мой путь».",
            "This is already on today's record." => "Сегодня это уже записано в дневнике.",
            "The logistics course is complete." => "Курс логистики пройден.",
            "An organizer who does not hold office can ask for a decision." => "Выдвинуться может организатор, который ещё не занимает должность.",
            "No shared match left to review." => "Нет совместных матчей для разбора.",
            "No recent introduction and lesson for this candidate." => "Для поручительства нужны недавняя встреча и занятие с новичком.",
            "The sitting leader alone decides. A challenge needs an election or a vacancy." =>
                "Решает действующий лидер. Для выдвижения нужны выборы или свободная должность.",
            "Your last challenge lost. Gain visible support or a stronger tie-break, or wait for a change of voters or leader." =>
                "Вы проиграли выборы. Для повторного выдвижения нужна новая поддержка, перевес при равенстве голосов или смена избирателей либо лидера.",
            "Attend another home match or take part in a completed community event first." =>
                "Сначала сходите на следующий домашний матч или поучаствуйте в мероприятии группы.",
            "Give the newcomer a day after the lesson." => "Поручиться можно со следующего дня после занятия.",
            "Your position does not carry a recommendation under these rules." => "По правилам группы ваша роль не даёт права поручиться.",
            "Both supporters must trust each other before sponsorship." => "Для поручительства нужно взаимное доверие.",
            "The newcomer is ready to work independently." => "Подопечный готов работать самостоятельно.",
            "Meet at another match or community event before the next session." =>
                "Перед новым занятием сходите вместе на следующий матч или мероприятие группы.",
            "Start the lesson on a later day." => "Проведите занятие в другой день.",
            "Only an organizer or veteran trained in logistics can teach this lesson." =>
                "Проводить занятие может организатор или ветеран со знанием логистики.",
            "Take one group shift and attend a match during this career first." => "Сначала отработайте смену в группе и посетите матч за время этой карьеры.",
            "Organizer requirements: two group shifts, two matches, 15 reputation and the completed logistics course." =>
                "Для организатора нужны две смены, два матча, 15 очков репутации и пройденный курс логистики.",
            "That work schedule is already in effect." => "Этот график уже действует.",
            "You can change your work schedule once a day." => "График работы можно менять раз в день.",
            PlannedRest.JobConflict => "Смена займёт часы, выделенные на отдых. Сначала освободите их в разделе «Моя неделя».",
            AwayStay.ShiftConflict => "Смена пересекается с оплаченным выездом. Смените график после возвращения или сдайте билет до отправления.",
            AwayShift.Locked => "Смена уже началась. Изменить график можно на следующий день после матча.",
            "Today's commitments leave too little time for this shift." => "На эту смену уже не хватает времени из-за сегодняшних дел.",
            "This week's household costs are already reduced." => "На этой неделе вы уже помогли по дому.",
            "The first household bill has not settled yet." => "Сначала дождитесь первого расчёта за хозяйство.",
            "In transit. This activity takes place back home." => "Вы в дороге. Это занятие доступно в родном городе.",
            "There is less than a week left on the calendar." => "В календаре осталось меньше недели.",
            "There are fewer than four weeks left on the calendar." => "В календаре осталось меньше четырёх недель.",
            "Family Sundays are already booked." => "Встречи с семьёй уже оплачены.",
            "No household bill this week." => "На этой неделе нет расходов на хозяйство.",
            CampaignSimulator.SoldOut => "Гостевая квота исчерпана.",
            CoastAgreement.Notice or CoastAgreement.Closed or CoastAgreement.TooLate => PassageText(reason),
            CoastTicket.Late => BiographyText(reason,"Обычный международный рейс нужно оформить за два дня до матча."),
            CoastTicket.Busy => BiographyText(reason,"Сегодня не хватает времени на оформление поездки."),
            "The day is already committed." => "Этот день уже занят.",
            "You have already booked this match." => "Билет на этот матч уже куплен.",
            "You need to rest before taking this trip." => "Перед поездкой нужно отдохнуть.",
            "This ticket does not serve the upcoming fixture." => "Этот билет не подходит для выбранного матча.",
            ClubContinuity.Absent => "После смены владельца вы решили пропустить этот домашний матч.",
            CampaignSimulator.CredentialRequired => "Для входа на этот матч нужен личный Fan ID.",
            CampaignSimulator.ForeignCredential => "На этом стадионе нужен другой Fan ID. Регистрация в своём клубе здесь не действует.",
            CampaignSimulator.ClubSuspended => "На дату матча клуб отстранён от международных товарищеских встреч.",
            CampaignSimulator.PledgedBoycott => "Вы поддержали бойкот этого матча вместе со своей группой.",
            _ => reason
        };
    }

    /// <summary>An action and, beside it, the simulation's reason when it cannot be taken now, so the reason is read without hovering.</summary>
    private Label CareerActionRow(GridContainer grid, string key, string label, string reason, Func<string> action, string consequence = null)
    {
        reason = CareerRestrictionText(reason);
        var button = AddButton(grid, label, () => RunCareerAction(action, key));
        button.Name = key;
        button.Alignment = HorizontalAlignment.Left;
        SetAvailability(button, reason);
        var note = OverviewLabel(grid, reason ?? consequence ?? string.Empty, 18, reason is null ? Ink : Burgundy);
        if (reason is null && consequence != null)
            button.TooltipText = button.AccessibilityDescription = consequence;
        note.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        note.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        return note;
    }

    private void AddCareerChoice(GridContainer grid, string key, string label, CareerChoice choice, OrganizationId organization,
        string consequence = null) =>
        CareerActionRow(grid, key, label, choice.UnavailableReason,
            () =>
            {
                var result = _simulator.DoCareerChoice(choice.Kind, organization, choice.Counterpart, choice.Position);
                return CareerRecordText(_world.Career.Commitments[^1], _world.Career.CharacterId, result);
            }, consequence);

    private static void RailNote(Container rail, string text)
    {
        var label = OverviewLabel(rail, text, 17, MutedInk);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        label.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    /// <summary>The supporter's own record of a commitment, without the leading name the history line carries.</summary>
    private string OwnRecordText(CareerCommitment commitment, CharacterId owner) =>
        CareerRecordText(commitment, owner, _simulator.PersonalCommitmentText(commitment.RecordId, owner));

    private string ClosedApplication(PersonalCareer career, MembershipCandidacy bid)
    {
        if (career.Commitments.Any(c => c.Kind == CareerCommitmentKind.Resign &&
                c.OrganizationId == bid.OrganizationId && c.On == bid.ResolvedOn))
            return BiographyText("Application withdrawn", "Заявка отозвана");
        return _world.History.FindLast(e => e.Id == bid.ResolutionHistoryId)?.Type == "CandidateDeclined"
            ? BiographyText("Application declined", "Заявка отклонена")
            : BiographyText("Application closed", "Заявка закрыта");
    }

    private string DepartureText(DepartureReason reason)=>reason switch
    {
        DepartureReason.Mandate=>BiographyText("Opposed the stand rule · private calls only, no service reference","Разногласия о правиле трибуны · только личные звонки, без рекомендаций"),
        DepartureReason.TimeAway=>BiographyText("Taking time off · no follow-up for 7 days","Перерыв · 7 дней без звонков после ухода"),
        DepartureReason.Independent=>BiographyText("Going solo · no service reference or public credit","Самостоятельно · без рекомендаций и благодарностей"),
        _=>BiographyText("Looking for another group","Ищу другую группу")
    };

    private string CareerRecordText(CareerCommitment commitment, CharacterId owner, string text)
    {
        if (text is null) return BiographyText("Entry unavailable", "Запись недоступна");
        if (commitment.OpeningPair is {} pair) return FirstStandReceipt(pair);
        if (commitment is {Kind:CareerCommitmentKind.Mentor, Subject:{ } proof, Counterpart:{ } pupil} &&
            _world.Career?.PracticeSamples().FirstOrDefault(s=>s.Source.Value==proof) is { } work)
            return LessonLine(work,pupil);
        if (_world.Career?.Folios?.Find(f=>f.Entry(_world.Career).Id==commitment.RecordId) is { } bound)
            return FolioTitle(bound);
        if (commitment.Reunion != null) return ReunionText(commitment);
        if (commitment.Copy != null) return CopyReceipt(commitment) + " · " + CopyTopic(commitment.Copy);
        if (_world.Career?.InterestSessions?.Find(s=>s.Meeting==commitment.RecordId) is { } gathering)
            return ConversationSubject(gathering.Field)+"   /   "+CharacterName(gathering.Contact);
        if (commitment.Reason is { } why && commitment.OrganizationId is { } former)
            return BiographyText($"Left {OrganizationName(former)}",$"Уход из «{OrganizationName(former)}»")+" · "+DepartureText(why);
        if (commitment.Lead!=null) return IntroductionText(commitment);
        if (commitment.Petition!=null) return PetitionText(commitment);
        if (commitment.Partner is { } partner)
            return BiographyText($"First shift back with {CharacterName(partner.Pupil)} · health −{partner.Cost}",
                $"Первая смена после перерыва вместе с {CharacterName(partner.Pupil)} · здоровье −{partner.Cost}");
        if (_world.Career?.CityExchanges?.Find(e => e.Action == commitment.RecordId) is { } programmes)
            return BiographyText("Compared match programmes", "Сверили программки") + " · " + CharacterName(programmes.Friend);
        if (_world.Career?.SectionFriends?.Find(e => e.Action == commitment.RecordId) is { } meeting)
            return ExchangeHeading(meeting);
        if (PracticeEntry(commitment,owner) is { } practice) return practice;
        if (commitment.Kind == CareerCommitmentKind.MeetSupporter && commitment.Subject is { } game
            && commitment.Counterpart is { } guest && _world.PassportStamps.FirstOrDefault(s =>
                s.FixtureId.Value == game && s.CharacterId == owner) is { } visit)
        {
            var who = CharacterName(guest);
            var where = $"{AtlasCityLabel(visit.City)} · {OverviewDate(visit.Date)}";
            var ids = _world.History.First(h => h.Id == commitment.RecordId).RelatedEntityIds;
            if (ids.Count == 6) return BiographyText($"Met {who} after the trip · {where}", $"Знакомство после выезда · {who} · {where}");
            if (_world.Career?.Duties?.Any(d => d.Record.Value == ids.Last()) == true)
                return BiographyText($"Reviewed the journey with {who} · {where}", $"Разговор о дороге · {who} · {where}");
            return BiographyText($"Discussed the album with {who} · {where}", $"Обмен впечатлениями по альбому · {who} · {where}");
        }
        if (commitment.Kind == CareerCommitmentKind.Contribute) return ContributionText(_world.Career,commitment);
        if (commitment.Kind == CareerCommitmentKind.ShareHistory && commitment.Subject is { } sourceId
            && commitment.Counterpart is { } student && _world.Fixtures.FirstOrDefault(f => f.Id.Value == sourceId) is { } original)
        {
            var home = original.HomeClubId == _world.Characters[owner].ClubAffinity;
            var lesson = home ? BiographyText("stand displays", "оформление трибуны")
                : BiographyText("organising away travel", "организация выезда");
            return $"{CharacterName(student)} · {lesson}. {FixtureLabel(original)}, {MatchDate(original.Date)}.";
        }
        if (commitment.Kind == CareerCommitmentKind.Resign && commitment.OrganizationId is { } groupId &&
            _world.MembershipCandidacies.Any(b => b.OrganizationId == groupId && b.CharacterId == owner &&
                b.Status == CandidacyStatus.Declined && b.ResolvedOn == commitment.On))
            return BiographyText($"Withdrew the application to {OrganizationName(groupId)}.",
                $"Вы отозвали заявку в «{OrganizationName(groupId)}».");
        var prefix = $"{_world.Characters[owner].Name}: ";
        var caption = text.StartsWith(prefix, StringComparison.Ordinal) ? text[prefix.Length..] : text;
        if (_russian && commitment.OrganizationId is { } org && _world.Organizations.TryGetValue(org, out var team))
        {
            if (commitment.Kind == CareerCommitmentKind.Apply)
                return $"Заявка в «{OrganizationName(team.Id)}» подана. Рассмотрение с {OverviewDate(commitment.On.AddDays(2))} по {OverviewDate(commitment.On.AddDays(7))}.";
            if (commitment.Kind == CareerCommitmentKind.Resign)
                return $"Вы вышли из группы «{OrganizationName(team.Id)}». Клуб и история участия сохранились.";
            if (commitment.Kind == CareerCommitmentKind.StandForOffice)
                return $"Вы выдвинули свою кандидатуру на пост главы группы «{OrganizationName(team.Id)}». Решение за группой.";
            if (commitment.Kind == CareerCommitmentKind.Promote)
                return caption.StartsWith("You became an organizer", StringComparison.Ordinal)
                    ? $"Новая роль в группе «{OrganizationName(team.Id)}» · организатор." : $"Вы в активе группы «{OrganizationName(team.Id)}».";
        }
        if (_russian && commitment.Counterpart is { } person && commitment.OrganizationId is { } group)
        {
            var name = CharacterName(person);
            switch (commitment.Kind)
            {
                case CareerCommitmentKind.SeekSponsor:
                    return caption.EndsWith(" declined to vouch.", StringComparison.Ordinal)
                        ? $"Просьба о рекомендации · {name}. Получен отказ."
                        : $"Рекомендация от {name} получена.";
                case CareerCommitmentKind.MeetSupporter:
                    return $"Встреча · {name}. Вы познакомились ближе.";
                case CareerCommitmentKind.Mentor:
                    var lesson = _simulator.HasTaughtNewcomer(group, person)
                        && _world.Career.Commitments.FirstOrDefault(c => c.Kind == CareerCommitmentKind.Mentor
                            && c.OrganizationId == group && c.Counterpart == person)?.RecordId == commitment.RecordId;
                    return lesson ? $"Занятие · {name}. Вы научили планировать выезды."
                        : $"Встреча с подопечным · {name}.";
                case CareerCommitmentKind.VouchForTrainee:
                    return $"Вы поручились за {name}. Начало рассмотрения · {OverviewDate(commitment.On.AddDays(2))}.";
                case CareerCommitmentKind.MatchDebrief:
                    var plan = _world.MatchdayPlans.FirstOrDefault(p => p.Id.Value == commitment.Subject && p.OrganizationId == group);
                    var match = plan is null ? null : _world.Fixtures.FirstOrDefault(f => f.Id == plan.FixtureId);
                    var heading = match is null ? "Разбор матча" : $"Разбор матча {FixtureLabel(match)}";
                    var count = _world.Career.Commitments.Count(c => c.Kind == CareerCommitmentKind.MatchDebrief
                        && c.OrganizationId == group && c.Counterpart == person && c.On <= commitment.On);
                    var result = count switch
                    {
                        CampaignSimulator.DutiesPerRole => " Теперь в активе группы.",
                        2 * CampaignSimulator.DutiesPerRole => " Новая роль в группе · организатор.",
                        _ => ""
                    };
                    return $"{heading} · {name}.{result}";
            }
        }
        return CareerCommitmentCopy(commitment.Kind, caption);
    }

    private string CareerCommitmentCopy(CareerCommitmentKind kind, string recorded) => kind switch
    {
        CareerCommitmentKind.Retire => BiographyText(recorded, "Переход в ветераны. Можно наставлять новичков."),
        CareerCommitmentKind.ReturnToActivity => BiographyText(recorded, "Возвращение к делам группы. Должности сохраняются за их нынешними обладателями."),
        CareerCommitmentKind.HelpGroup => BiographyText(recorded, "Смена в мастерской группы завершена."),
        _ => recorded
    };

    private string PersonActionLabel(CareerCommitmentKind kind) => kind switch
    {
        CareerCommitmentKind.MeetSupporter => BiographyText("Spend time", "Пообщаться"),
        CareerCommitmentKind.Contribute => BiographyText("Skill session · 2h", "Занятие · 2 ч"),
        CareerCommitmentKind.ShareHistory => BiographyText("Share a match story · 2h", "Вспомнить матч · 2 ч"),
        CareerCommitmentKind.MatchDebrief => BiographyText("Review match together · 2h", "Разобрать матч · 2 ч"),
        CareerCommitmentKind.VouchForTrainee => BiographyText("Vouch for admission · 1h", "Поручиться за новичка · 1 ч"),
        CareerCommitmentKind.SeekSponsor => BiographyText("Ask to vouch", "Просить рекомендацию"),
        CareerCommitmentKind.Mentor => BiographyText("Mentor", "Помочь освоиться"),
        _ => kind.ToString()
    };

    private string PersonalPaymentLabel(string category)
    {
        var label = category.StartsWith("Personal: ", StringComparison.Ordinal) ? category[10..] : category;
        return label switch
        {
            SupporterTrust.Gift => TrustTitle(false),
            SupporterTrust.Rebate => TrustTitle(true),
            ProgrammeMove.Payment => BiographyText("Programme fair","Ярмарка программок"),
            ShirtTransfer.Income => BiographyText("Shirt sold","Продажа футболки"),
            ShirtSlip.Payment => BiographyText("Shirt purchase","Покупка футболки"),
            ShirtSlip.Research => BiographyText("Kit register search","Поиск в реестре формы"),
            MemberReservation.Charge=>BiographyText("Member preorder","Предзаказ атрибутики"),
            MemberReservation.Return=>BiographyText("Preorder refund","Возврат предзаказа"),
            GoodsRun.Wallet => BiographyText("Club goods","Атрибутика группы"),
            ArtCommission.Fee => BiographyText("Design fee","Гонорар за эскиз"),
            BranchPetition.Fee => BiographyText(label,"Встреча учредителей отделения"),
            "Starting savings" => BiographyText(label, "Начальные сбережения"),
            PersonalAwayDay.WageCategory => BiographyText(label, "Смена на вокзале"),
            MorningReturn.Label => BiographyText(label,"Дополнительная ночь перед возвращением"),
            PersonalRefund.Label => BiographyText(label, "Возврат за билет"),
            "Weekly pay" => BiographyText(label, "Недельный заработок"),
            CourtSession.Payment => BiographyText("Court fee", "Взнос за занятие"),
            GuestTicket.Charge => BiographyText("Matchbook journey","Поездка на гостевую трибуну"),
            SectionPass.Charge => BiographyText("Sporting society ticket","Билет на секцию"),
            "Column fee" => BiographyText("Column fee","Гонорар за колонку"),
            "Joint cover share" => BiographyText("Co-author share","Доля соавтора"),
            "Print royalty" => BiographyText("Artist royalty","Доля автора тиража"),
            HouseholdMove.Fee => BiographyText("Moving fare","Расходы на переезд"),
            OralLeaf.BenchFee => BiographyText("Two scarves invitation","Приглашение «Два шарфа»"),
            OralLeaf.DerbyFee => BiographyText("Nicosia derby captions","Подписи к дерби Никосии"),
            OralLeaf.RotationFee => BiographyText("Two copies of the team rotation","Две копии плана замен"),
            OralLeaf.ProofFee => BiographyText("Two-language proof sheets","Листы для вычитки на двух языках"),
            OralLeaf.ListFee => BiographyText("Shopping list print","Печать списка покупок"),
            OralLeaf.SlipsFee => BiographyText("Separate reading slips","Два листка для чтений"),
            OralLeaf.Fee => BiographyText("Second interview copy","Второй экземпляр интервью"),
            CityVisit.Fee => BiographyText("City session","Встреча в городе"),
            IndependentPublication.TransferLabel => BiographyText("Independent print business", "Личная печатня"),
            PressBook.FeeCategory => BiographyText("Reporting fee", "Гонорар за репортаж"),
            MemberContribution.Category => BiographyText(label, "Членские взносы"),
            PersonalCareer.CoverCategory => BiographyText(label, "Помощь по дому"),
            PersonalCareer.HouseholdCategory => BiographyText(label, "Расходы на хозяйство"),
            HomeBook.CardPayment=>BiographyText("Club supporter card","Клубная карта"),
            HomeBook.PassPayment=>BiographyText("Season ticket","Абонемент"),
            "Home ticket" => CareerUi("travel-HomeTicket"),
            WharfCrossing.Service => BiographyText("Wharf Park shuttle","Автобус до Wharf Park"),
            "Away bus ticket" => CareerUi("travel-AwayBus"),
            "Away rail ticket" => CareerUi("travel-AwayRail"),
            "Away express ticket" => CareerUi("travel-AwayExpress"),
            PersonalItinerary.FirstLabel => CareerUi("travel-AwayFirst"),
            PersonalItinerary.LastLabel => CareerUi("travel-AwayReturn"),
            "Study logistics" => CareerUi("activity-Study"),
            "Spend time with family" => CareerUi("activity-Family"),
            PersonalCareer.SundayPlan => CareerUi("activity-FamilySundays"),
            PersonalCareer.SingleSundayPlan => CareerUi("activity-SingleSunday"),
            _ => label
        };
    }

    private string MembershipStatusLabel(MembershipStatus status) => status switch
    {
        MembershipStatus.Candidate => Ui("member-candidate"),
        MembershipStatus.NewMember => Ui("member-new"),
        MembershipStatus.RegularMember => Ui("member-regular"),
        MembershipStatus.ActiveMember => Ui("member-active"),
        MembershipStatus.Organizer => Ui("member-organizer"),
        MembershipStatus.Veteran => Ui("member-veteran"),
        MembershipStatus.InactiveMember => Ui("member-inactive"),
        MembershipStatus.FormerMember => Ui("member-former"),
        MembershipStatus.ExpelledMember => Ui("member-expelled"),
        _ => status.ToString()
    };

    /// <summary>Personal commands validate before mutating, so a rejection leaves nothing paid or recorded.</summary>
    private void RunCareerAction(Func<string> action, string focusKey = null)
    {
        try
        {
            var message = action();
            _careerRejection = null;
            RefreshAll();
            _statusLabel.Text = message;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or KeyNotFoundException or InvalidDataException)
        {
            _careerRejection = (_world.CurrentDate, exception.Message);
            RefreshPersonalCareer();
            _statusLabel.Text = $"Not done: {exception.Message}";
        }
        FocusCareer(focusKey);
    }

    /// <summary>
    /// After a rebuild, returns focus to the control with the same key; if it is no longer usable, to another control of the same
    /// group (work, activities, people...), then to the match shown on the rail. Never jumps to an unrelated binding action.
    /// </summary>
    private void FocusCareer(string key) => Callable.From(() =>
    {
        if (!_careerMode.IsVisibleInTree() || key is null) return;
        var target = _careerMode.FindChild(key, true, false) as Control;
        if (!IsUsable(target))
        {
            // A completed shift must not leave the next Enter on resignation.
            if(key.StartsWith("role-",StringComparison.Ordinal))
            {
                var group=_careerMode.FindChild("career-group",true,false) as Control;
                if(IsUsable(group)) group.GrabFocus();
                else if(_careerMode.FindChild("read-membership",true,false) is Control tab && IsUsable(tab)) tab.GrabFocus();
                return;
            }
            var dash = key.IndexOf('-');
            target = dash > 0 ? FirstUsableNamed(_careerMode, key[..(dash + 1)]) : null;
        }
        target ??= FirstPressed(_careerMode);
        if (IsUsable(target)) target.GrabFocus();
    }).CallDeferred();

    private static bool IsUsable(Control control) => control is not null && control.IsVisibleInTree()
        && control.GetFocusModeWithOverride() != Control.FocusModeEnum.None && control is not BaseButton { Disabled: true };

    private static Control FirstUsableNamed(Node node, string prefix)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is Control control && control.Name.ToString().StartsWith(prefix, StringComparison.Ordinal) && IsUsable(control)) return control;
            if (FirstUsableNamed(child, prefix) is { } found) return found;
        }
        return null;
    }
}
