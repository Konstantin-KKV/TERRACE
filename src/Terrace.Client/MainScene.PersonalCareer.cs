using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

/// <summary>
/// Personal Career: the supporter's own shift and travel book. The day (date, free hours, work, what was done) faces the next
/// match (date, hours that day, tickets and their prices). The group, then the records, follow. Every figure, price, reason and
/// record comes from the campaign or <see cref="CampaignSimulator"/>; the client only arranges and formats them.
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
    private ClubId? _careerCandidateClub;
    private (DateOnly On, string Message)? _careerRejection;
    private bool _careerAllPeople;
    private bool _careerAllRecords;

    private string CareerUi(string key, params object[] args) => LocalText(CareerText, key, args);

    private static readonly IReadOnlyDictionary<string, (string English, string Russian)> CareerText =
        new Dictionary<string, (string English, string Russian)>(StringComparer.Ordinal)
        {
            ["chooser-title"] = ("Begin a personal career", "Начать личную карьеру"),
            ["chooser-intro"] = ("Choose one supporter from this campaign. The book opens on {0} with {1} units of personal savings.",
                "Выберите одного болельщика из этой кампании. Книга откроется {0}, личные сбережения — {1} ед."),
            ["begin-career"] = ("Begin personal career", "Начать личную карьеру"),
            ["no-eligible"] = ("This campaign has no eligible supporter.", "В этой кампании нет подходящего болельщика."),
            ["all-clubs"] = ("All clubs", "Все клубы"),
            ["supports"] = ("Supports", "Болеет за"),
            ["age"] = ("Age", "Возраст"),
            ["lives-in"] = ("Lives in", "Живёт в"),
            ["groups"] = ("Groups", "Группы"),
            ["no-groups"] = ("Not on any group's register", "Не числится ни в одной группе"),
            ["begin-as"] = ("Begin as {0}", "Начать за: {0}"),
            ["career-started"] = ("Personal career started in the current campaign.", "Личная карьера начата в текущей кампании."),
            ["book-title"] = ("Shift and travel book", "Книга смен и выездов"),
            ["book-owner"] = ("{0} · {1} supporter · age {2} · kept since {3}",
                "{0} · болельщик {1} · возраст {2} · ведётся с {3}"),
            ["funds-unit"] = ("units in personal funds", "ед. личных средств"),
            ["not-done"] = ("Not done: {0} Nothing was paid or recorded.", "Не выполнено: {0} Ничего не оплачено и не записано."),
            // "ч" (hours) reads correctly after any number, so Russian needs no plural forms here.
            ["free-hour"] = ("free hour left today", "ч свободно сегодня"),
            ["free-hours"] = ("free hours left today", "ч свободно сегодня"),
            ["empty-day"] = ("Nothing is on today's page yet.", "На сегодняшней странице пока пусто."),
            ["hours-short"] = ("{0} h", "{0} ч"),
            ["work"] = ("Work", "Работа"),
            ["no-pay"] = ("No pay received yet in this career.", "В этой карьере зарплата ещё не получена."),
            ["last-pay"] = ("Last pay {0} on {1}.", "Последняя зарплата: {0}, {1}."),
            ["work-changed"] = ("Work schedule changed to {0}.", "График работы изменён: {0}."),
            ["time-today"] = ("Time today", "Время сегодня"),
            ["hours-summary"] = ("{0} reserved · {1} free", "Занято: {0} ч · свободно: {1} ч"),
            ["job-Unemployed"] = ("Between jobs", "Без работы"),
            ["job-PartTime"] = ("Part-time shifts", "Неполная занятость"),
            ["job-FullTime"] = ("Full-time shifts", "Полная занятость"),
            ["activity-Rest"] = ("Rest", "Отдохнуть"),
            ["activity-Family"] = ("Spend time with family", "Побыть с семьёй"),
            ["activity-Study"] = ("Study logistics", "Учиться логистике"),
            ["activity-Volunteer"] = ("Volunteer at the terrace workshop", "Помочь в мастерской"),
            ["activity-recorded"] = ("Added to the personal schedule: {0}.", "В личном расписании: {0}."),
            ["condition-health"] = ("Health of 100", "Здоровье из 100"),
            ["condition-family"] = ("Family support of 100", "Поддержка семьи из 100"),
            ["condition-reputation"] = ("Reputation of 100", "Репутация из 100"),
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
            ["short-hours"] = ("Your schedule is {0} h short for this day.", "На поездку в этот день не хватает {0} ч."),
            ["that-day"] = ("That day", "В день матча"),
            ["free-with-work"] = ("{0} h free on your current work schedule", "При текущих сменах свободно {0} ч"),
            ["free-with-trip"] = ("{0} h free after reserving {1} h for travel", "После брони {1} ч на поездку свободно {0} ч"),
            ["travel-HomeTicket"] = ("Home ticket", "Домашний билет"),
            ["travel-AwayRail"] = ("Away rail ticket", "Билет на поезд"),
            ["travel-AwayExpress"] = ("Away express ticket", "Билет на экспресс"),
            ["trip-confirmed"] = ("{0}. Reserved {1} h. Entry depends on access rules, your available time and health on matchday.",
                "{0}. В расписании занято {1} ч. Допуск зависит от правил, времени и здоровья в день матча."),
            ["trip-paid"] = ("Paid {0}", "Оплачено {0}"),
            ["ticket-none"] = ("No personal ticket is sold for this match.", "На этот матч нет личных билетов."),
            ["rail-earlier"] = ("{0} earlier", "ранее: {0}"),
            ["rail-later"] = ("{0} later", "позже: {0}"),
            ["rail-paid"] = ("paid", "оплачено"),
            ["offer-hours"] = ("{0} h on matchday", "В день матча: {0} ч"),
            ["offer-balance"] = ("{0} would remain", "Останется {0}"),
            ["offer-book"] = ("Pay {0} and book", "Оплатить {0} и забронировать"),
            ["offer-booked"] = ("Booked {0} on the shared football calendar.", "Бронь внесена в календарь: {0}."),
            ["record-diary"] = ("Recent days", "Последние дни"),
            ["record-no-diary"] = ("No activity or commitment recorded yet.", "Дел и обязательств пока нет."),
            ["record-passport"] = ("Tickets and passport", "Билеты и паспорт"),
            ["record-passport-stamps"] = ("Passport stamps", "Штампы в паспорте"),
            ["record-no-ticket"] = ("No ticket booked and no match attended yet.", "Билетов и посещённых матчей пока нет."),
            ["record-ledger"] = ("Personal ledger", "Личная касса"),
            ["record-passport-totals"] = ("Matches {0} · Home {1} · Away {2}", "Матчи {0} · Дома {1} · В гостях {2}"),
            ["record-grounds"] = (" · Grounds {0}", " · Стадионы {0}"),
            ["record-attended"] = ("Attended independently", "Посетил самостоятельно"),
            ["record-attended-with-group"] = ("Attended with the group", "Посетил с группой"),
            ["record-denied"] = ("Denied entry", "Отказано во входе"),
            ["record-time-conflict"] = ("Missed due to a schedule conflict", "Пропустил из-за расписания"),
            ["record-health-conflict"] = ("Missed for health reasons", "Пропустил по состоянию здоровья"),
            ["record-booked"] = ("Booked {0}. Match to come", "Бронь от {0}. Матч впереди"),
            ["record-ticket-line"] = ("{0}. Paid {1}. {2}.", "{0}. Оплачено {1}. {2}."),
            ["record-show-recent"] = ("Show recent records", "Показать последние записи"),
            ["record-show-all"] = ("Show all records", "Показать все записи")
        };

    private void ToggleCareerMode()
    {
        _careerRejection = null;
        if (_world.Career is { } career) _simulator.SetPersonalMode(!career.IsPersonalMode);
        else _choosingCareer = !_choosingCareer;
        RefreshAll();
        _campaignScroll.ScrollVertical = 0;
        if (_careerPanel.Visible) FocusFirstIn(_careerMode);
    }

    private void RefreshPersonalCareer()
    {
        var career = _world.Career;
        var active = career?.IsPersonalMode ?? _choosingCareer;
        _organizationMode.Visible = !active;
        _workspaceNavigation.Visible = !active;
        _organizationHeader.Visible = !active;
        _organizationSelector.Visible = !active;
        _careerPanel.Visible = active;
        _careerModeButton.Text = active ? Ui("organization-mode") : Ui("career");
        if (!active) return;

        ClearChildren(_careerMode);
        _careerMode.AddThemeConstantOverride("separation", 20);
        if (career is null)
        {
            BuildCareerChooser();
            return;
        }

        var character = _world.Characters[career.CharacterId];
        BuildCareerHead(career, character);
        var spread = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spread.AddThemeConstantOverride("separation", 24);
        _careerMode.AddChild(spread);
        BuildPersonalSchedule(Panel(spread, MinutesStyle(), 1f), career);
        BuildPersonalFixtures(Panel(spread, TicketStyle(), 1.05f), career);
        BuildCareerBiography(_careerMode, career, character);
        BuildCareerProgression(CareerSheet(_careerMode), career);
        BuildPersonalRecords(_careerMode, career);
    }

    /// <summary>No career yet: pick one supporter of the current campaign. Starting savings are the simulation's constant.</summary>
    private void BuildCareerChooser()
    {
        EditorialLabel(_careerMode, CareerUi("chooser-title"), 37, Ink);
        OverviewLabel(_careerMode, CareerUi("chooser-intro", LongDate(_world.CurrentDate), Money(PersonalCareer.OpeningSavings)),
            20, MutedInk);
        Rule(_careerMode, Ink, 2);

        var sheet = CareerSheet(_careerMode);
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
        if (clubs.Count > 1)
        {
            var clubFilter = new OptionButton { Name = "career-club", SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
            sheet.AddChild(clubFilter);
            clubFilter.AddItem(CareerUi("all-clubs"));
            foreach (var id in clubs)
                clubFilter.AddItem(_world.Clubs[id].Name);
            clubFilter.Select(_careerCandidateClub is { } selectedClub ? clubs.IndexOf(selectedClub) + 1 : 0);
            clubFilter.ItemSelected += index =>
            {
                _careerCandidateClub = index == 0 ? null : clubs[(int)index - 1];
                RefreshPersonalCareer();
                FocusCareer("career-club");
            };
        }

        var choices = eligible.Where(item => _careerCandidateClub is null || item.ClubAffinity == _careerCandidateClub).ToList();
        if (_careerCandidate is not { } wanted || choices.All(item => item.Id != wanted)) _careerCandidate = choices[0].Id;
        var chosen = choices.First(item => item.Id == _careerCandidate);
        var supporters = new OptionButton
        {
            Name = "career-candidate", ClipText = true, FitToLongestItem = false, TooltipText = chosen.Name,
            CustomMinimumSize = new Vector2(520, 0), SizeFlagsHorizontal = SizeFlags.ShrinkBegin
        };
        sheet.AddChild(supporters);
        for (var index = 0; index < choices.Count; index++)
        {
            supporters.AddItem($"{choices[index].Name} · {_world.Clubs[choices[index].ClubAffinity].Name}");
            if (choices[index].Id == chosen.Id) supporters.Select(index);
        }
        supporters.ItemSelected += index =>
        {
            _careerCandidate = choices[(int)index].Id;
            RefreshPersonalCareer();
            FocusCareer("career-candidate");
        };

        var club = _world.Clubs[chosen.ClubAffinity];
        EditorialLabel(sheet, chosen.Name, 33, Ink);
        FieldLine(sheet, CareerUi("supports"), $"{club.Name}, {club.City}");
        FieldLine(sheet, CareerUi("age"), chosen.Age(_world.CurrentDate).ToString(CultureInfo.InvariantCulture));
        if (chosen.Locality is { } locality) FieldLine(sheet, CareerUi("lives-in"), locality);
        var groups = _world.Organizations.Values.Where(item => item.Members.ContainsKey(chosen.Id))
            .OrderBy(item => item.Name, StringComparer.Ordinal)
            .Select(item => $"{item.Name} ({MembershipStatusLabel(item.Members[chosen.Id]).ToLowerInvariant()})").ToList();
        FieldLine(sheet, CareerUi("groups"), groups.Count == 0 ? CareerUi("no-groups") : string.Join(", ", groups));

        var start = AddButton(sheet, CareerUi("begin-as", chosen.Name), () => RunCareerAction(() =>
        {
            _simulator.BeginPersonalCareer(chosen.Id);
            _choosingCareer = false;
            _careerCandidate = null;
            return CareerUi("career-started");
        }, "begin"));
        start.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        PrimaryStyle(start);
    }

    /// <summary>The book's title, whose book it is, and personal funds as the largest figure.</summary>
    private void BuildCareerHead(PersonalCareer career, Character character)
    {
        var head = new HBoxContainer();
        _careerMode.AddChild(head);
        var title = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        title.AddThemeConstantOverride("separation", 2);
        head.AddChild(title);
        EditorialLabel(title, CareerUi("book-title"), 37, Ink);
        var club = _world.Clubs[character.ClubAffinity];
        OverviewLabel(title, CareerUi("book-owner", character.Name, club.Name,
            character.Age(_world.CurrentDate).ToString(CultureInfo.InvariantCulture), LongDate(career.StartedOn)), 20, MutedInk);

        var money = new VBoxContainer();
        money.AddThemeConstantOverride("separation", 0);
        head.AddChild(money);
        var funds = EditorialLabel(money, Money(_world.PersonalBalance(character.Id)), 46, Ink);
        funds.AutowrapMode = TextServer.AutowrapMode.Off;
        funds.HorizontalAlignment = HorizontalAlignment.Right;
        var unit = OverviewLabel(money, CareerUi("funds-unit"), 19, MutedInk);
        unit.AutowrapMode = TextServer.AutowrapMode.Off;
        unit.HorizontalAlignment = HorizontalAlignment.Right;
        Rule(_careerMode, Ink, 2);

        // A rejected action is reported here, where the player is looking, until the day changes.
        if (_careerRejection is { } rejected && rejected.On == _world.CurrentDate)
            BoldLabel(_careerMode, CareerUi("not-done", rejected.Message), 21, Burgundy);
    }

    /// <summary>The day page: date, free hours, what today already holds, work, and what can still be done today.</summary>
    private void BuildPersonalSchedule(VBoxContainer page, PersonalCareer career)
    {
        var today = _world.CurrentDate;
        EditorialLabel(page, today.ToString("dddd, d MMMM yyyy", UiCulture), 33, Ink);

        var entries = DayEntries(career, today).ToList();
        var free = _simulator.PersonalFreeHours(today);
        var booked = entries.Sum(entry => entry.Hours);
        var hours = new HBoxContainer();
        hours.AddThemeConstantOverride("separation", 12);
        page.AddChild(hours);
        var figure = EditorialLabel(hours, free.ToString(CultureInfo.InvariantCulture), 46, Ink);
        figure.AutowrapMode = TextServer.AutowrapMode.Off;
        var caption = OverviewLabel(hours, CareerUi(free == 1 ? "free-hour" : "free-hours"), 21, Ink);
        caption.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        caption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        HourStrip(page, booked, free);

        if (entries.Count == 0) OverviewLabel(page, CareerUi("empty-day"), 19, MutedInk);
        foreach (var entry in entries)
            FieldLine(page, CareerUi("hours-short", entry.Hours.ToString(CultureInfo.InvariantCulture)), entry.Text);

        Rule(page, RuleInk, 1);
        BoldLabel(page, CareerUi("work"), 21, Ink);
        var account = career.CharacterId.Value.ToString();
        var pay = _world.Transactions.LastOrDefault(item => item.Destination == account && item.Category == "Personal: Weekly pay");
        OverviewLabel(page, $"{CareerUi($"job-{career.Employment}")}. "
            + (pay is null ? CareerUi("no-pay") : CareerUi("last-pay", Money(pay.Amount), OverviewDate(pay.Date))), 19, Ink);
        var work = new HBoxContainer();
        work.AddThemeConstantOverride("separation", 8);
        page.AddChild(work);
        string blockedChange = null;
        foreach (var employment in Enum.GetValues<PersonalEmployment>())
        {
            var label = CareerUi($"job-{employment}");
            var key = $"work-{employment}";
            var shift = AddButton(work, label, () => RunCareerAction(() =>
            {
                _simulator.ChangePersonalEmployment(employment);
                return CareerUi("work-changed", label);
            }, key));
            shift.Name = key;
            var current = employment == career.Employment;
            if (current) TerracePresentation.UseStyle(shift, "disabled", PaperStyle(new Color("ece4d2"), Ink, 12, 8));
            if (current) shift.AddThemeColorOverride("font_disabled_color", Ink);
            var reason = _simulator.PersonalEmploymentUnavailableReason(employment);
            SetAvailability(shift, reason);
            if (!current && reason is not null) blockedChange = reason;
        }
        if (blockedChange is not null) OverviewLabel(page, blockedChange, 18, MutedInk);

        Rule(page, RuleInk, 1);
        BoldLabel(page, CareerUi("time-today"), 21, Ink);
        var activities = ActionGrid(page);
        foreach (var kind in Enum.GetValues<PersonalActionKind>())
        {
            var label = CareerUi($"activity-{kind}");
            CareerActionRow(activities, $"act-{kind}", label, _simulator.PersonalActivityUnavailableReason(kind), () =>
            {
                _simulator.DoPersonalActivity(kind);
                return CareerUi("activity-recorded", label);
            });
        }

        Rule(page, RuleInk, 1);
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

    /// <summary>The ticket page: the match picked on the rail, its date and hours, and either the paid ticket or the offers.</summary>
    private void BuildPersonalFixtures(VBoxContainer page, PersonalCareer career)
    {
        var character = _world.Characters[career.CharacterId];
        var matches = _simulator.UpcomingPersonalFixtures();
        if (matches.Count == 0)
        {
            BoldLabel(page, CareerUi("next-match"), 19, MutedInk);
            EditorialLabel(page, CareerUi("no-match-title"), 33, Ink);
            OverviewLabel(page, CareerUi("no-matches", _world.Clubs[character.ClubAffinity].Name), 20, Ink);
            AddCredentialLine(page);
            return;
        }

        if (_personalFixture is not { } wanted || matches.All(item => item.Id != wanted)) _personalFixture = matches[0].Id;
        var match = matches.First(item => item.Id == _personalFixture);
        BoldLabel(page, CareerUi(match.Id == matches[0].Id ? "next-match" : "later-match"), 19, MutedInk);
        BuildPersonalRail(page, career, matches, match.Id);

        var venue = _world.SupporterVenueOf(character.ClubAffinity, match);
        var (ground, city) = _world.VenueOf(match);
        EditorialLabel(page, FixtureLabel(match), 36, Ink);
        var days = match.Date.DayNumber - _world.CurrentDate.DayNumber;
        var when = days switch { 0 => CareerUi("today"), 1 => CareerUi("tomorrow"), _ => CareerUi("in-days", days) };
        var kind = match.Kind switch
        {
            FootballFixtureKind.NationalFriendly => " · " + CareerUi("national-friendly"),
            FootballFixtureKind.InternationalClubFriendly => " · " + CareerUi("club-exchange"),
            _ => string.Empty
        };
        BoldLabel(page, $"{match.Date.ToString("dddd d MMMM", UiCulture)} · {when}", 22, Ink);
        OverviewLabel(page, $"{CareerUi(venue == MatchdayVenue.Away ? "away" : "home")} · {ground}, {city}{kind}", 20, Ink);

        var trip = career.Trips.SingleOrDefault(item => item.FixtureId == match.Id);
        var balance = _simulator.PersonalHoursBalance(match.Date);
        if (balance < 0)
            BoldLabel(page, CareerUi("short-hours", -balance), 22, Burgundy);
        else
            FieldLine(page, CareerUi("that-day"), trip is null
                ? CareerUi("free-with-work", balance)
                : CareerUi("free-with-trip", balance, trip.Hours));

        var offers = _simulator.PersonalTripOffers(match.Id);
        Rule(page, Ink, 1);
        if (trip is not null)
        {
            var label = CareerUi($"travel-{trip.Travel}");
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 16);
            page.AddChild(row);
            OverviewLabel(row, CareerUi("trip-confirmed", label, trip.Hours), 20, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            AddStamp(row, CareerUi("trip-paid", Money(trip.Cost)) + "\n" + OverviewDate(trip.BookedOn));
        }
        else
        {
            var funds = _world.PersonalBalance(career.CharacterId);
            foreach (var offer in offers)
                AddTripOffer(page, match, offer, funds);
            if (offers.Count == 0) OverviewLabel(page, CareerUi("ticket-none"), 20, Ink);
        }

        // The supporter's own groups and what they have booked for the same match.
        foreach (var group in _simulator.CareerOrganizations()
                     .Where(item => item.Members.TryGetValue(career.CharacterId, out var status) && WorldState.IsCurrentMember(status)))
            if (_simulator.MatchdayPlanFor(group.Id, match.Id) is { } plan)
                FieldLine(page, "Group", $"{group.Name} booked {OptionLabel(plan.OptionId)} on {OverviewDate(plan.ConfirmedOn)}.");
        AddCredentialLine(page);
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
        var club = _world.Characters[career.CharacterId].ClubAffinity;
        foreach (var fixture in matches.Skip(first).Take(window))
        {
            var away = _world.SupporterVenueOf(club, fixture) == MatchdayVenue.Away;
            var booked = career.Trips.Any(item => item.FixtureId == fixture.Id);
            var id = fixture.Id;
            var post = new Button
            {
                Name = $"post-{fixture.Id.Value}",
                Text = $"{fixture.Date.ToString("ddd d MMM", UiCulture)} · {CareerUi(away ? "away" : "home")}"
                    + (booked ? " · " + CareerUi("rail-paid") : string.Empty),
                ToggleMode = true,
                ClipText = true,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0, 50),
                TooltipText = $"{FixtureLabel(fixture)}, {LongDate(fixture.Date)}"
            };
            post.SetPressedNoSignal(fixture.Id == current);
            post.AddThemeFontSizeOverride("font_size", 19);
            var idle = PaperStyle(Sheet, RuleInk, 8, 5);
            idle.SetBorderWidthAll(0);
            idle.BorderWidthTop = 3;
            var here = PaperStyle(new Color("ece4d2"), Burgundy, 8, 5);
            here.SetBorderWidthAll(0);
            here.BorderWidthTop = 6;
            post.AddThemeStyleboxOverride("normal", idle);
            post.AddThemeStyleboxOverride("hover", here);
            post.AddThemeStyleboxOverride("pressed", here);
            post.AddThemeStyleboxOverride("hover_pressed", here);
            post.AddThemeColorOverride("font_pressed_color", Ink);
            post.AddThemeColorOverride("font_hover_pressed_color", Ink);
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

    private void AddTripOffer(VBoxContainer page, Fixture match, PersonalTripOffer offer, decimal funds)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        page.AddChild(row);
        var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        text.AddThemeConstantOverride("separation", 4);
        row.AddChild(text);
        var transport = CareerUi($"travel-{offer.Travel}");
        BoldLabel(text, transport, 23, Ink);
        OverviewLabel(text, CareerUi("offer-hours", offer.Hours), 19, Ink);
        if (offer.UnavailableReason is { } reason) BoldLabel(text, reason, 19, Burgundy);
        else OverviewLabel(text, CareerUi("offer-balance", Money(funds - offer.Cost)), 19, MutedInk);
        var key = $"trip-{offer.Travel}";
        var book = AddButton(text, CareerUi("offer-book", Money(offer.Cost)), () => RunCareerAction(() =>
        {
            _personalFixture = match.Id;
            _simulator.BookPersonalTrip(match.Id, offer.Travel);
            return CareerUi("offer-booked", transport);
        }, key));
        book.Name = key;
        book.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        SetAvailability(book, offer.UnavailableReason);

        var price = EditorialLabel(row, Money(offer.Cost), 38, offer.UnavailableReason is null ? Ink : MutedInk);
        price.AutowrapMode = TextServer.AutowrapMode.Off;
        price.HorizontalAlignment = HorizontalAlignment.Right;
        price.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        Rule(page, RuleInk, 1);
    }

    /// <summary>Fan ID is an access condition for matches, so it sits on the ticket page. Shown only once registration exists.</summary>
    private void AddCredentialLine(VBoxContainer page)
    {
        if (_world.ClubTransitions.Count == 0) return;
        var reason = _simulator.PersonalRegistrationBlockedReason();
        var grid = ActionGrid(page);
        CareerActionRow(grid, "fan-id", $"Register personal Fan ID ({Money(ClubTransition.CredentialPrice)} units)", reason,
            _simulator.RegisterPersonalCredential);
    }

    /// <summary>The supporter's standing in one group of their club, what they can commit to there, and the dated record.</summary>
    private void BuildCareerProgression(VBoxContainer sheet, PersonalCareer career)
    {
        var groups = _simulator.CareerOrganizations();
        var club = _world.Clubs[_world.Characters[career.CharacterId].ClubAffinity].Name;
        if (groups.Count == 0)
        {
            EditorialLabel(sheet, "Supporter group", 30, Ink);
            OverviewLabel(sheet, $"No supporter group backs {club} in this campaign.", 20, Ink);
            return;
        }

        var id = career.CharacterId;
        if (_careerGroup is not { } wanted || groups.All(item => item.Id != wanted))
            _careerGroup = (groups.FirstOrDefault(item => item.Members.TryGetValue(id, out var status)
                && WorldState.IsCurrentMember(status)) ?? groups[0]).Id;
        var organization = groups.First(item => item.Id == _careerGroup);

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 16);
        sheet.AddChild(head);
        EditorialLabel(head, organization.Name, 30, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (groups.Count > 1)
        {
            var list = new OptionButton
            {
                Name = "career-group", SizeFlagsVertical = SizeFlags.ShrinkCenter,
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
        if (organization.Members.TryGetValue(id, out var status))
        {
            standing.Add(MembershipStatusLabel(status));
            if (_simulator.AuthorityOf(organization.Id).FirstOrDefault(item => item.CharacterId == id) is { } authority)
                standing.Add(BiographyText($"authority {authority.Total}", $"авторитет {authority.Total}"));
            if (organization.LeaderId == id) standing.Add(BiographyText("holds office", "занимает должность"));
        }
        else standing.Add(BiographyText("Not on the register", "В списках группы нет"));
        var retirement = career.CurrentRetirement()?.On;
        if ((retirement ?? (status == MembershipStatus.Veteran ? _world.Characters[id].SteppedBackOn : null)) is { } steppedBack)
            standing.Add(BiographyText($"stepped back {OverviewDate(steppedBack)}", $"отошёл от дел {OverviewDate(steppedBack)}"));
        BoldLabel(sheet, string.Join(" · ", standing), 21, Ink);
        Rule(sheet, Ink, 1);

        var columns = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 32);
        sheet.AddChild(columns);
        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.3f };
        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddChild(left);
        columns.AddChild(right);

        if (_simulator.OpenCandidacy(organization.Id, id) is { } bid)
            FieldLine(left, "Application", $"Open since {OverviewDate(bid.NominatedOn)}. "
                + (bid.Recommendation is { } recommendation
                    ? $"{CharacterName(recommendation.RecommenderId)} vouched on {OverviewDate(recommendation.RecordedOn)}."
                    : "No member has vouched yet.")
                + (bid.Refusals.Count > 0 ? $" Declined to vouch: {string.Join(", ", bid.Refusals.Select(item => CharacterName(item.MemberId)))}." : string.Empty));

        var submitted = career.Commitments.LastOrDefault(item => item.Kind == CareerCommitmentKind.StandForOffice
            && item.OrganizationId == organization.Id);
        if (submitted is not null && _world.LeadershipDecisions.FirstOrDefault(item => item.Id.Value == submitted.Subject) is { } decision)
            FieldLine(left, "Leadership", decision.Outcome is { } outcome
                ? $"Decided {OverviewDate(outcome.ConcludedOn)}: {CharacterName(outcome.LeaderId)} holds office."
                : $"Requested {OverviewDate(submitted.On)}; the decision is pending.");

        var choices = _simulator.PersonalProgressionChoices(organization.Id);
        var roles = choices.Where(item => item.Counterpart is null)
            .OrderBy(item => item.Kind is CareerCommitmentKind.Resign or CareerCommitmentKind.Retire).ToList();
        if (roles.Count > 0)
        {
            BoldLabel(left, BiographyText("In the group today", "Дела группы сегодня"), 21, Ink);
            var grid = ActionGrid(left);
            for (var index = 0; index < roles.Count; index++)
            {
                var choice = roles[index];
                var label = choice.Kind switch
                {
                    CareerCommitmentKind.Retire => BiographyText(choice.Label, "Перейти в ветераны"),
                    CareerCommitmentKind.ReturnToActivity => BiographyText(choice.Label, "Вернуться к активной жизни в группе"),
                    CareerCommitmentKind.HelpGroup => BiographyText(choice.Label, "Взять смену в мастерской"),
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
                AddCareerChoice(grid, $"role-{choice.Kind}-{index}", label, choice, organization.Id);
            }
        }
        BuildCareerPeople(left, career, organization, choices.Where(item => item.Counterpart is not null).ToList());

        BoldLabel(right, BiographyText("On record with the group", "В записях группы"), 21, Ink);
        var record = career.Commitments.Where(item => item.OrganizationId == organization.Id).Reverse().Take(8).ToList();
        if (record.Count == 0) OverviewLabel(right, BiographyText("Nothing yet.", "Записей пока нет."), 19, MutedInk);
        foreach (var commitment in record)
            FieldLine(right, OverviewDate(commitment.On), OwnRecordText(commitment, career.CharacterId));
    }

    /// <summary>
    /// People in the group, one row each: the supporter's known trust and affinity, and the actions offered with that person.
    /// Known contacts come first by trust; the rest follow by name.
    /// </summary>
    private void BuildCareerPeople(VBoxContainer column, PersonalCareer career, Organization organization, IReadOnlyList<CareerChoice> choices)
    {
        var id = career.CharacterId;
        var ties = _world.Relationships.Where(item => item.From == id && item.IsKnown && organization.Members.ContainsKey(item.To))
            .GroupBy(item => item.To).ToDictionary(item => item.Key, item => item.Last());
        var people = choices.Select(item => item.Counterpart!.Value).Concat(ties.Keys).Distinct()
            .OrderByDescending(person => ties.TryGetValue(person, out var tie) ? tie.Trust : int.MinValue)
            .ThenBy(person => CharacterName(person), StringComparer.Ordinal).ToList();
        if (people.Count == 0) return;

        BoldLabel(column, BiographyText("People", "Люди"), 21, Ink);
        var reasons = choices.Select(item => item.UnavailableReason).Distinct().ToList();
        var shared = reasons.Count == 1 ? reasons[0] : null;
        if (shared is not null) OverviewLabel(column, $"Not available now: {shared}", 18, Burgundy);

        var grid = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 6);
        column.AddChild(grid);
        var shown = _careerAllPeople ? people : people.Take(6).ToList();
        foreach (var person in shown)
        {
            var name = BoldLabel(grid, CharacterName(person), 19, Ink);
            name.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            name.CustomMinimumSize = new Vector2(180, 0);
            var tie = ties.TryGetValue(person, out var known)
                ? BiographyText($"Your trust {known.Trust:+0;-0;0} · affinity {known.Affinity:+0;-0;0}",
                    $"Доверие {known.Trust:+0;-0;0} · симпатия {known.Affinity:+0;-0;0}")
                : BiographyText("Not yet acquainted", "Пока не знакомы");
            var status = organization.Members.TryGetValue(person, out var their) ? $"{MembershipStatusLabel(their)} · " : string.Empty;
            var detail = OverviewLabel(grid, status + tie, 18, MutedInk);
            detail.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            detail.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            var controls = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            grid.AddChild(controls);
            var actions = new HBoxContainer();
            actions.AddThemeConstantOverride("separation", 6);
            controls.AddChild(actions);
            var personChoices = choices.Where(item => item.Counterpart == person).ToList();
            foreach (var choice in personChoices)
            {
                var key = $"person-{choice.Kind}-{person.Value}";
                var button = AddButton(actions, PersonActionLabel(choice.Kind), () => RunCareerAction(() =>
                    _simulator.DoCareerChoice(choice.Kind, organization.Id, choice.Counterpart, choice.Position), key));
                button.Name = key;
                button.TooltipText = choice.Label;
                SetAvailability(button, choice.UnavailableReason);
            }
            if (shared is null)
                foreach (var reason in personChoices.Select(item => item.UnavailableReason).OfType<string>().Distinct())
                    OverviewLabel(controls, reason, 17, Burgundy);
        }
        if (people.Count > 6)
            RoomLink(column, _careerAllPeople ? "Show fewer people" : $"Show all {people.Count} people", () =>
            {
                _careerAllPeople = !_careerAllPeople;
                RefreshPersonalCareer();
                FocusCareer("career-people-toggle");
            }).Name = "career-people-toggle";
    }

    /// <summary>Records: recent days of the diary, tickets and passport stamps, and the personal ledger. Newest first.</summary>
    private void BuildPersonalRecords(VBoxContainer container, PersonalCareer career)
    {
        var limit = _careerAllRecords ? int.MaxValue : 6;
        var columns = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 24);
        container.AddChild(columns);
        var days = Panel(columns, MinutesStyle(), 1f);
        var travel = Panel(columns, MinutesStyle(), 1.2f);
        var ledger = Panel(columns, MinutesStyle(), 0.9f);
        var longest = 0;

        EditorialLabel(days, CareerUi("record-diary"), 26, Ink);
        var diary = career.Activities.Select(item => (item.On, Hours: item.Hours, Text: CareerUi($"activity-{item.Kind}")))
            .Concat(career.Commitments.Select(item => (item.On, item.Hours, Text: OwnRecordText(item, career.CharacterId))))
            .OrderByDescending(item => item.On).ToList();
        longest = Math.Max(longest, diary.Count);
        if (diary.Count == 0) OverviewLabel(days, CareerUi("record-no-diary"), 19, MutedInk);
        foreach (var entry in diary.Take(limit))
            FieldLine(days, OverviewDate(entry.On), $"{entry.Text} ({CareerUi("hours-short", entry.Hours)})");

        var passport = _simulator.IndividualPassport(career.CharacterId);
        EditorialLabel(travel, CareerUi("record-passport"), 26, Ink);
        var totals = CareerUi("record-passport-totals", passport.Matches, passport.HomeMatches, passport.AwayMatches);
        if (passport.Grounds.Count > 0) totals += CareerUi("record-grounds", passport.Grounds.Count);
        OverviewLabel(travel, totals, 19, MutedInk);
        var trips = career.Trips.Select(item => (Trip: item, Match: _world.Fixtures.SingleOrDefault(fixture => fixture.Id == item.FixtureId)))
            .Where(item => item.Match is not null).OrderByDescending(item => item.Match!.Date).ToList();
        longest = Math.Max(longest, trips.Count);
        foreach (var (trip, match) in trips.Take(limit))
        {
            var (outcome, setback) = trip.Result switch
            {
                PersonalTripResult.Attended => (CareerUi("record-attended"), false),
                PersonalTripResult.AttendedWithGroup => (CareerUi("record-attended-with-group"), false),
                PersonalTripResult.AccessDenied => (CareerUi("record-denied"), true),
                PersonalTripResult.TimeConflict => (CareerUi("record-time-conflict"), true),
                PersonalTripResult.HealthConflict => (CareerUi("record-health-conflict"), true),
                _ => (CareerUi("record-booked", OverviewDate(trip.BookedOn)), false)
            };
            var line = new HBoxContainer();
            line.AddThemeConstantOverride("separation", 14);
            travel.AddChild(line);
            var date = OverviewLabel(line, OverviewDate(match!.Date), 19, MutedInk);
            date.AutowrapMode = TextServer.AutowrapMode.Off;
            date.CustomMinimumSize = new Vector2(80, 0);
            var score = match.Result is { } result ? $" {result.HomeGoals}–{result.AwayGoals}" : string.Empty;
            OverviewLabel(line, CareerUi("record-ticket-line", FixtureLabel(match) + score, Money(trip.Cost), outcome),
                19, setback ? Burgundy : Ink)
                .SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
        if (passport.Entries.Count > 0)
        {
            Rule(travel, RuleInk, 1);
            BoldLabel(travel, CareerUi("record-passport-stamps"), 19, Ink);
            longest = Math.Max(longest, passport.Entries.Count);
            foreach (var entry in passport.Entries.Reverse().Take(limit))
                FieldLine(travel, OverviewDate(entry.Date), $"{entry.Match}{(entry.Score is { } score ? $" {score}" : string.Empty)} · "
                    + $"{entry.Ground}, {entry.City} · {entry.With}");
        }
        else if (trips.Count == 0) OverviewLabel(travel, CareerUi("record-no-ticket"), 19, MutedInk);

        EditorialLabel(ledger, CareerUi("record-ledger"), 26, Ink);
        var account = career.CharacterId.Value.ToString();
        var payments = _world.Transactions.Where(item => item.Source == account || item.Destination == account).Reverse().ToList();
        longest = Math.Max(longest, payments.Count);
        foreach (var payment in payments.Take(limit))
        {
            var line = new HBoxContainer();
            line.AddThemeConstantOverride("separation", 12);
            ledger.AddChild(line);
            var date = OverviewLabel(line, OverviewDate(payment.Date), 19, MutedInk);
            date.AutowrapMode = TextServer.AutowrapMode.Off;
            date.CustomMinimumSize = new Vector2(80, 0);
            OverviewLabel(line, PersonalPaymentLabel(payment.Category), 19, Ink)
                .SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var amount = OverviewLabel(line, payment.Amount.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture), 19, Ink);
            amount.AutowrapMode = TextServer.AutowrapMode.Off;
            amount.HorizontalAlignment = HorizontalAlignment.Right;
        }

        if (longest > 6)
            RoomLink(container, CareerUi(_careerAllRecords ? "record-show-recent" : "record-show-all"), () =>
            {
                _careerAllRecords = !_careerAllRecords;
                RefreshPersonalCareer();
                FocusCareer("career-records-toggle");
            }).Name = "career-records-toggle";
    }

    // ---- small parts of the book ----

    /// <summary>What today's page already holds: activities, commitments, and a matchday trip that uses today's hours.</summary>
    private IEnumerable<(int Hours, string Text)> DayEntries(PersonalCareer career, DateOnly day)
    {
        foreach (var activity in career.Activities.Where(item => item.On == day))
        {
            var paid = activity.TransactionId is { } payment && _world.Transactions.FirstOrDefault(item => item.Id == payment) is { } line
                ? $", paid {Money(-line.Amount)}" : string.Empty;
            yield return (activity.Hours, CareerUi($"activity-{activity.Kind}") + paid);
        }
        foreach (var commitment in career.Commitments.Where(item => item.On == day))
            yield return (commitment.Hours, OwnRecordText(commitment, career.CharacterId));
        foreach (var trip in career.Trips.Where(item => item.Result is null or PersonalTripResult.Attended or PersonalTripResult.AttendedWithGroup))
            if (_world.Fixtures.SingleOrDefault(item => item.Id == trip.FixtureId) is { } fixture && fixture.Date == day)
                yield return (trip.Hours, $"Match: {FixtureLabel(fixture)}");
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
        note.AutowrapMode = TextServer.AutowrapMode.Off;
        note.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    private void ConditionFigure(GridContainer grid, string value, string caption)
    {
        var cell = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        cell.AddThemeConstantOverride("separation", 0);
        grid.AddChild(cell);
        EditorialLabel(cell, value, 28, Ink).AutowrapMode = TextServer.AutowrapMode.Off;
        OverviewLabel(cell, caption, 17, MutedInk);
    }

    private static GridContainer ActionGrid(VBoxContainer parent)
    {
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 6);
        parent.AddChild(grid);
        return grid;
    }

    /// <summary>An action and, beside it, the simulation's reason when it cannot be taken now, so the reason is read without hovering.</summary>
    private void CareerActionRow(GridContainer grid, string key, string label, string reason, Func<string> action)
    {
        var button = AddButton(grid, label, () => RunCareerAction(action, key));
        button.Name = key;
        button.Alignment = HorizontalAlignment.Left;
        SetAvailability(button, reason);
        var note = OverviewLabel(grid, reason ?? string.Empty, 18, Burgundy);
        note.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        note.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    private void AddCareerChoice(GridContainer grid, string key, string label, CareerChoice choice, OrganizationId organization) =>
        CareerActionRow(grid, key, label, choice.UnavailableReason,
            () =>
            {
                var result = _simulator.DoCareerChoice(choice.Kind, organization, choice.Counterpart, choice.Position);
                return CareerCommitmentCopy(choice.Kind, result);
            });

    private static VBoxContainer CareerSheet(VBoxContainer parent)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        TerracePresentation.UseStyle(panel, "panel", MinutesStyle());
        parent.AddChild(panel);
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 10);
        panel.AddChild(body);
        return body;
    }

    private static void RailNote(Container rail, string text)
    {
        var label = OverviewLabel(rail, text, 17, MutedInk);
        label.AutowrapMode = TextServer.AutowrapMode.Off;
        label.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    /// <summary>The supporter's own record of a commitment, without the leading name the history line carries.</summary>
    private string OwnRecordText(CareerCommitment commitment, CharacterId owner)
    {
        if (_simulator.PersonalCommitmentText(commitment.RecordId, owner) is not { } text)
            return BiographyText("Entry unavailable", "Запись недоступна");
        var prefix = $"{CharacterName(owner)}: ";
        var caption = text.StartsWith(prefix, StringComparison.Ordinal) ? text[prefix.Length..] : text;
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
        CareerCommitmentKind.SeekSponsor => BiographyText("Ask to vouch", "Просить рекомендацию"),
        CareerCommitmentKind.Mentor => BiographyText("Mentor", "Помочь освоиться"),
        _ => kind.ToString()
    };

    private string PersonalPaymentLabel(string category)
    {
        var label = category.StartsWith("Personal: ", StringComparison.Ordinal) ? category[10..] : category;
        return label switch
        {
            "Starting savings" => BiographyText(label, "Начальные сбережения"),
            "Weekly pay" => BiographyText(label, "Недельный заработок"),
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
            var dash = key.IndexOf('-');
            target = dash > 0 ? FirstUsableNamed(_careerMode, key[..(dash + 1)]) : null;
        }
        (target ?? FirstPressed(_careerMode))?.GrabFocus();
    }).CallDeferred();

    private static bool IsUsable(Control control) => control is { Visible: true } && control is not BaseButton { Disabled: true };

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
