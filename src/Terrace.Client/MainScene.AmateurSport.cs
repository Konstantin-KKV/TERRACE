using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private DateOnly? _courtSelection;

    private string CourtTitle(CourtClass kind) => kind switch
    {
        CourtClass.Boxing => BiographyText("Boxing", "Бокс"),
        CourtClass.Wrestling => BiographyText("Wrestling", "Борьба"),
        CourtClass.Judo => BiographyText("Judo", "Дзюдо"),
        CourtClass.Organize => BiographyText("Organizer", "Организатор"),
        CourtClass.Coach => BiographyText("Assistant coach", "Помощник тренера"),
        CourtClass.CupSemi => BiographyText("Local cup · semifinals", "Кубок города · полуфинал"),
        CourtClass.CupPlaces => BiographyText("Local cup · finals", "Кубок города · финалы"),
        CourtClass.Football => BiographyText("Amateur football", "Любительский футбол"),
        _ => BiographyText("Fitness class", "Общая подготовка")
    };

    private string CourtDecision(CourtResult? result, bool cup = false) => result switch
    {
        CourtResult.BorderClosed => BiographyText("Entry suspended · no charge","Въезд приостановлен · без оплаты"),
        CourtResult.ParticipantUnavailable => BiographyText("Cancelled · guest unavailable", "Отмена · участник выбыл"),
        CourtResult.Weather => BiographyText("Court closed · weather", "Площадка закрыта из-за погоды"),
        CourtResult.TeamUnavailable => BiographyText("Team unavailable", "Не хватило игроков"),
        CourtResult.Completed when cup => BiographyText("Played", "Матч сыгран"),
        CourtResult.Completed => BiographyText("Attended", "Занятие пройдено"),
        CourtResult.Withdrawn => BiographyText("Withdrawn", "Запись отменена"),
        CourtResult.RestNeeded => BiographyText("Missed · needed rest", "Пропуск · нужен отдых"),
        CourtResult.NoTime => BiographyText("Missed · schedule conflict", "Пропуск · занятое время"),
        CourtResult.InsufficientFunds => BiographyText("Missed · short of cash", "Пропуск · не хватило денег"),
        CourtResult.VenueClosed => BiographyText("Cancelled by the venue", "Занятие отменено площадкой"),
        _ => BiographyText("Reserved", "Место забронировано")
    };

    private string CourtBlockText(CourtBlock? reason) => reason switch
    {
        CourtBlock.Border => BiographyText("The host cannot accept this trip under current entry or association rules. No charge.",
            "По условиям въезда или решению ассоциации поездка сейчас недоступна. Взнос не списан."),
        CourtBlock.Departure => BiographyText("Too late to arrange travel. Choose the next tournament.",
            "Срок оформления поездки истёк. Выберите следующий турнир."),
        CourtBlock.Recovering => BiographyText("Sports break. Choose a date after recovery.",
            "Перерыв в занятиях. Выберите дату после восстановления."),
        CourtBlock.HallExperience => BiographyText("Attend two open sessions in this sport first.",
            "Сначала пройдите два открытых занятия по этому виду спорта."),
        CourtBlock.HostExperience => BiographyText("Attend a class or help at the workshop or print table first. Workshop experience counts from tomorrow.",
            "Сначала посетите занятие или помогите в мастерской или типографии. Опыт работы зачтётся на следующий день."),
        CourtBlock.CoachExperience => BiographyText("Attend two football classes, one with a football specialist.",
            "Пройдите два занятия по футболу, хотя бы одно у профильного тренера."),
        CourtBlock.Volunteers => BiographyText("Too few confirmed participants. Choose another date.",
            "Не хватает согласившихся участников. Выберите другую дату."),
        CourtBlock.Qualify => BiographyText("Complete two football classes and reach 3 skill.", "Пройдите два занятия по футболу и наберите 3 очка навыка."),
        CourtBlock.NoSemi => BiographyText("Only teams from this cup’s semifinals can enter.", "Сначала сыграйте в полуфинале этого кубка."),
        CourtBlock.Team => BiographyText("Two local volunteers are needed. Try another date.", "Нужны два свободных местных игрока. Выберите другую дату."),
        CourtBlock.Weather => BiographyText("Weather closed the court. No charge.", "Погода не позволяет играть. Взнос не спишут."),
        CourtBlock.Adults => BiographyText("Adult programme. Come back at 18.", "Занятия для взрослых. Приходите с 18 лет."),
        CourtBlock.Location => BiographyText("Only open to local residents.", "Запись для жителей этого города."),
        CourtBlock.Staff => BiographyText("Instructor off duty. Pick another week.", "Тренер не работает. Выберите другую неделю."),
        CourtBlock.Full => BiographyText("Class full. Choose another date.", "Мест нет. Выберите другую дату."),
        CourtBlock.CityVisit => BiographyText("You already trained with the supporters today.",
            "Сегодня вы уже тренировались с болельщиками."),
        CourtBlock.Travelling => BiographyText("You are on the road. Choose another date.",
            "В этот день вы в дороге. Выберите другую дату."),
        CourtBlock.Fixture => BiographyText("Matchday. Choose a free date.", "День матча. Выберите свободную дату."),
        CourtBlock.Busy => BiographyText("Your group has an event then.", "На этот день назначена встреча группы."),
        CourtBlock.Booked => BiographyText("Use or withdraw the current reservation first.", "Сначала посетите или отмените текущее занятие."),
        CourtBlock.Closed => BiographyText("Registration closed.", "Запись закрыта."),
        CourtBlock.Money => BiographyText("Not enough personal funds. Check your next payday.", "Не хватает личных средств. Проверьте день зарплаты."),
        CourtBlock.Time => BiographyText("Not enough free time. Check Work and match.", "Не хватает времени. Проверьте раздел «Работа и матч»."),
        CourtBlock.Health => BiographyText($"Condition below {CourtSlot.MinimumCondition}. Choose Rest on Work and match.",
            $"Здоровье ниже {CourtSlot.MinimumCondition}. Выберите отдых в разделе «Работа и матч»."),
        CourtBlock.Fatigue => BiographyText("Still recovering. Rest or choose a later session.", "Нужна пауза. Отдохните или выберите другое занятие."),
        _ => null
    };

    private string CourtHeading(CourtSession session, EventId record)
    {
        if (record == session.Record && session.Round?.Ours is { } tie)
            return $"{CourtTitle(session.Slot().Class)} · {tie.HomeGoals}–{tie.AwayGoals}";
        var status = record == session.Record ? CourtNotice(session) : CourtDecision(null);
        if (session.Meet is { } meet)
            return $"{CourtTitle(meet.Sport)} · {MeetName(meet.Tier)} · {status}";
        return $"{CourtTitle(session.Slot().Class)} · {status}";
    }

    private void BuildAmateurSport(VBoxContainer page, PersonalCareer career, Character supporter)
    {
        bool certified = career.Sport?.Any(s => s.Assessment?.Decision == AssessmentResult.Qualified) == true;
        if (_hallCircuit && certified && _sportBook == null)
        {
            BuildMeetCalendar(page,career);
            return;
        }
        _hallCircuit = false;
        var society=SportingSociety.For(_world,supporter.ClubAffinity);
        if (_sectionsOpen && _sportBook==null && society!=null)
        {
            BuildSociety(page,career,society);
            return;
        }
        var today = _world.CurrentDate;
        if (_sportBook is { } selected)
        {
            _sportBook = null;
            _sectionsOpen=false;
            if (career.KitReports?.Count > 0 || career.Sport?.Any(s => SportingFigure.Played(s).Any()) == true)
            {
                SportingBook(page,career,selected);
                return;
            }
        }
        var followed = career.FavouritesOn(today).Select(entry => entry.Figure).ToHashSet();
        var me = career.Conditioning(supporter, today);
        var calendar = _simulator.CourtCalendar(_courtHelper, _courtSelection, _courtPreferred, _courtHall);
        var last = career.Sport?.LastOrDefault();
        var rows = Columns(page, 10);
        var dates = DocumentSurface(rows, "document", Sheet, 1, 16, 12);
        var pitch = DocumentSurface(rows, "fanzine", Newsprint, 1.35f, 16, 12);
        CareerKicker(dates, BiographyText("SPORT   /   NEXT 14 DAYS", "СПОРТ   /   БЛИЖАЙШИЕ 14 ДНЕЙ"), Burgundy);
        EditorialLabel(dates, CharacterName(supporter.Id), 28, Ink);
        CourtRoleSwitch(dates, last);
        if (certified)
        {
            var title = BiographyText("Tournament invitations", "Приглашения на турниры");
            if (last is { Result: null, Meet: not null }) title += "   /   " + OverviewDate(last.Day);
            SeasonLink(dates,title,"sport-circuit",() =>
            {
                SelectMeet();
                ReadPaper(_journalDesk,"sport");
                FocusCareer("meet-return");
            });
        }
        if (career.KitReports?.Count > 0 || career.Sport?.Any(s => SportingFigure.Played(s).Any()) == true)
            SeasonLink(dates,BiographyText($"Players and coaches · {followed.Count} favourites",
                $"Игроки и тренеры · в избранном {followed.Count}"),"sport-book",() =>
            {
                _sportBook = default(SportingFigure);
                ReadPaper(_journalDesk,"sport");
                FocusCareer("sport-book-people");
            });
        if (society!=null) SocietySwitch(dates,true);
        var interest = me.Interest is { } preferred ? CourtTitle(preferred) : BiographyText("Casual", "По настроению");
        if (_courtHall)
        {
            foreach (var sport in new[] { CourtClass.Boxing, CourtClass.Wrestling, CourtClass.Judo })
            {
                var form = career.HallRecord(sport, today);
                PrintLine(dates, CourtTitle(sport), BiographyText($"{form.Visits} visits · skill {form.Skill}",
                    $"Занятий {form.Visits} · навык {form.Skill}")).Name = $"sport-skill-{sport}";
            }
        }
        else if (_courtHelper) CourtServiceRecord(dates, career, today);
        else
        {
            PrintLine(dates, BiographyText("Interest", "Предпочтение"), interest);
            PrintLine(dates, BiographyText("Motivation", "Мотивация"), $"{me.Motivation} / 4");
        }
        PrintLine(dates, BiographyText("Stamina / capacity", "Запас сил / форма"), $"{me.Stamina} / {me.Fitness}");
        if (!_courtHall) PrintLine(dates, BiographyText("Football skill", "Навык игры"), $"{me.FootballSkill} / 100");
        var condition = career.SportsReturn(today) is { } back
            ? BiographyText($"Sports injury · return {OverviewDate(back)}", $"Травма · возврат к занятиям {OverviewDate(back)}")
            : me.DaysToRecover == 0 ? BiographyText("Rested", "Есть силы")
            : BiographyText($"Fatigue {me.Fatigue} · {me.DaysToRecover} d to recover",
                $"Усталость {me.Fatigue} · отдых {me.DaysToRecover} дн.");
        OverviewLabel(dates, BiographyText($"Health {career.Health} · ", $"Здоровье {career.Health} · ") + condition, 18, Burgundy)
            .Name = "sport-condition";
        Rule(dates, Ink, 2);
        if (calendar.Count == 0)
        {
            OverviewLabel(pitch, BiographyText("No local court timetable.", "Расписания местной площадки пока нет."), 19, Ink);
            return;
        }

        var chosen = calendar.FirstOrDefault(o => o.Slot.Day == _courtSelection)
            ?? calendar.FirstOrDefault(o => o.Slot.Day == last?.Day)
            ?? (_courtHall ? calendar.FirstOrDefault(o => o.Block == null) : null) ?? calendar[0];
        foreach (var offer in calendar)
        {
            var day = offer.Slot.Day;
            var booking = career.Sport?.FindLast(s => s.Day == day && s.Meet == null);
            var mark = booking != null ? "   ·   " + CourtNotice(booking) : "";
            if (followed.Count>0 && booking?.Result == null && (booking != null || offer.Block == null))
            {
                var people = SportingFigure.At(offer.Slot,booking?.Entered ?? offer.Partners)
                    .Where(followed.Contains).Select(FigureName).ToArray();
                if (people.Length>0) mark += "   /   + "+string.Join(", ",people);
            }
            var option = RoomLink(dates, $"{day:dd.MM}   /   {CourtTitle(offer.Slot.Class)}{mark}", () =>
            {
                SelectCourtPage(_courtHelper, day, hall: _courtHall);
                ReadPaper(_journalDesk, "sport");
                FocusCareer($"sport-date-{day:yyyyMMdd}");
            }, arrow: false);
            option.Name = $"sport-date-{day:yyyyMMdd}";
            if (offer.Hall != null)
            {
                option.SetMeta("available", offer.Block == null);
                if (booking == null && offer.Block != null) option.Text += BiographyText("   ·   Closed", "   ·   Нет записи");
            }
            option.ToggleMode = true;
            option.SetPressedNoSignal(offer == chosen);
            StyleIndexEntry(option);
        }
        Rule(dates, RuleInk, 1);
        if (!_courtHall) PrintLine(dates, BiographyText("Football / fitness sessions", "Занятий · футбол / подготовка"),
            $"{me.FootballClasses} / {me.FitnessClasses}");
        PrintLine(dates, BiographyText($"Recovery · age {supporter.Age(today)}", $"Восстановление · возраст {supporter.Age(today)}"),
            BiographyText($"{me.RecoveryPerDay} per day", $"{me.RecoveryPerDay} в день"));
        var balance = Money(_world.PersonalBalance(career.CharacterId));
        PrintLine(dates, BiographyText("Personal funds", "Личные средства"), balance);
        if (career.LocalTitles() > 0)
            PrintLine(dates, BiographyText("Local cup titles", "Кубки города"), career.LocalTitles().ToString(UiCulture),
                Burgundy).Name = "sport-titles";
        var completed = career.Sport?.FindLast(s => s.Record != null);
        if (completed != null)
        {
            Rule(dates, RuleInk, 1);
            var recent = RoomLink(dates, $"{OverviewDate(completed.ClosedOn!.Value)}   /   {CourtNotice(completed)}", () =>
            {
                _storyOwner = career.CharacterId;
                _storySelection = completed.Record;
                _storyFilter = StoryKind.Life;
                ReadPaper(_journalDesk, "career-path");
            });
            recent.Name = "sport-history";
        }

        var slot = chosen.Slot;
        CityTrainingLink(dates,slot.Day);
        var current = career.Sport?.FindLast(s => s.Day == slot.Day && s.Meet == null);
        var site = Terrace.Application.PilotNames.Ground(slot.Venue, _world.Venues[slot.Venue].Name).In(_russian);
        MemberPrint(pitch, "sport-header", StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(slot.Venue.Value)),
            $"{MatchDate(slot.Day)}   /   {site}", CourtTitle(slot.Class), 142, 31);
        var staff = slot.Instructor;
        var specialism = CourtTitle(staff.Specialty);
        PrintLine(pitch, slot.IsCup ? BiographyText("Referee", "Судья") : BiographyText("Coach", "Тренер"),
            BiographyText($"{staff.Badge} · {specialism} · grade {staff.Grade}", $"{staff.Badge} · {specialism} · уровень {staff.Grade}"));
        var open = slot.Places - slot.Taken - career.GrantSeats(slot.Day) - (current is { Result: null or CourtResult.Completed } ? 1 : 0);
        if (slot.IsShift) CourtVolunteerPanel(pitch, chosen, current);
        else PrintLine(pitch, BiographyText("Places left · ages 18+", "Свободно · 18+"), $"{open} / {slot.Places}");
        var fee = Money(current == null ? chosen.Fee : slot.Fee(current.Rate));
        int duration = slot.Hours + (current?.Assessment == null ? 0 : HallAssessment.ExtraHours);
        PrintLine(pitch, BiographyText("Duration / fee", "Время / взнос"), BiographyText($"{duration} h · {fee}", $"{duration} ч · {fee}"));
        if (current?.Assessment != null) HallDecision(pitch, current, true);
        if ((current?.Hall ?? chosen.Hall) is { } agreement) HallTerms(pitch, agreement, current?.Result);
        if (slot.IsCup && current?.Round == null && (current?.Entered ?? chosen.Partners) is { } partners)
            CupRoster(pitch, supporter.Id, partners);
        if (current?.Result is { } outcome)
        {
            var paid = outcome == CourtResult.Completed;
            var summary = paid ? BiographyText($"Paid {fee} · {duration} h", $"Оплачено {fee} · {duration} ч")
                : BiographyText("No charge · time released", "Без оплаты · время свободно");
            PrintLine(pitch, CourtNotice(current), summary, Burgundy).Name = "sport-receipt";
            if (current.Round != null) CupScorecard(pitch, career, current);
            else if (current.Entered != null && outcome != CourtResult.Completed)
                OverviewLabel(pitch, BiographyText("No game recorded. No ranking or title.",
                    "Игра не состоялась. Место и кубок не присуждены."), 18, Burgundy);
        }
        else
        {
            var free = _simulator.PersonalFreeHours(slot.Day);
            PrintLine(pitch, BiographyText("Free on the day", "Свободно в этот день"), BiographyText($"{free} h", $"{free} ч"));
            var forecast = career.Conditioning(supporter, slot.Day);
            int gain = slot.Tuition(forecast.Interest, forecast.Motivation);
            string focus = slot.Class == CourtClass.Football
                ? BiographyText($"Football skill · up to +{gain}", $"Навык игры · до +{gain}")
                : BiographyText($"Fitness · up to +{gain + 1}", $"Форма · до +{gain + 1}");
            Rule(pitch, RuleInk, 1);
            if (slot.IsCup)
            {
                string mark = slot.Class == CourtClass.CupSemi
                    ? BiographyText($"3-a-side · two rounds · return {OverviewDate(slot.Day.AddDays(7))}",
                        $"3 на 3 · две игры · второй тур {OverviewDate(slot.Day.AddDays(7))}")
                    : career.Qualifier(slot.Day)?.Round?.Ours.Won() switch
                    {
                        true => BiographyText("Final · playing for first", "Финал · игра за первое место"),
                        false => BiographyText("Play-off · playing for third", "Игра за третье место"),
                        _ => BiographyText("Local three-a-side cup", "Кубок города · 3 на 3")
                    };
                BoldLabel(pitch, mark, 20, Burgundy);
                OverviewLabel(pitch, BiographyText("Ties go to penalties. Each game needs separate entry. Weather can cancel play.",
                    "При ничьей — пенальти. На каждый тур нужна отдельная запись. Возможна отмена из-за погоды."), 17, Ink);
            }
            else if (slot.IsHall) OverviewLabel(pitch, BiographyText(
                "Adult class with a licensed coach. The supervisor may stop the session. No charge if cancelled.",
                "Занятие 18+ с аттестованным тренером. Тренер вправе отменить занятие. При отмене взнос не спишут."), 17, Ink);
            else if (!slot.IsShift) BoldLabel(pitch, focus, 20, Burgundy);
            else OverviewLabel(pitch, BiographyText("If a confirmed adult cannot come, the shift is cancelled without charge.",
                "Если хотя бы один из взрослых участников не сможет прийти, смену отменят без оплаты."), 17, Burgundy);
            OverviewLabel(pitch, BiographyText($"Participation uses {slot.HealthCost} health and adds {slot.Load} fatigue. Rest speeds recovery.",
                $"Участие отнимет {slot.HealthCost} здоровья и добавит {slot.Load} усталости. Отдых ускоряет восстановление."), 18, Ink);
            if (slot.Day != today)
                OverviewLabel(pitch, BiographyText("Automatic attendance if eligible. Pay on arrival. Withdraw free before the day. No repeat booking.",
                    "При допуске придёте автоматически. Оплата на месте. Накануне можно отказаться бесплатно, без повторной записи."), 18, MutedInk);
            if (current != null)
            {
                CourtWithdrawalTerms(pitch,current);
                var cancel = RoomLink(pitch, BiographyText("Withdraw", "Отменить запись"), () =>
                    RunCareerAction(() => CourtDecision(_simulator.WithdrawFromCourt(current.Reservation).Result), $"sport-date-{slot.Day:yyyyMMdd}"));
                cancel.Name = "sport-withdraw";
            }
            else
            {
                var action = slot.Day == today ? BiographyText($"Attend and pay {fee}", $"Посетить и заплатить {fee}")
                    : BiographyText("Reserve a place", "Забронировать место");
                if (slot.IsShift) action = slot.Day == today
                    ? BiographyText($"Run shift and pay {fee}", $"Провести смену и внести {fee}")
                    : BiographyText("Commit to this shift", "Взять смену");
                Button consent = null;
                Button extra = null;
                var assessment = _simulator.AssessmentFor(chosen);
                if (assessment != null)
                {
                    var risk = assessment.Crowded()
                        ? BiographyText("Recent workload raises injury risk. A setback means eight days away from sport.",
                            "Из-за недавней нагрузки есть риск травмы. При травме перерыв в занятиях составит восемь дней.")
                        : BiographyText("Spaced sessions. No injury risk on this assessment.",
                            "Между занятиями достаточно времени. На этой аттестации риска травмы нет.");
                    OverviewLabel(pitch, risk, 17, assessment.Crowded() ? Burgundy : Ink).Name = "sport-assessment-risk";
                    OverviewLabel(pitch, BiographyText("A pass earns a certificate for this sport. Next attempt in 28 days.",
                        "За успешную сдачу выдадут свидетельство по этому виду спорта. Повторная попытка через 28 дней."), 17, Ink);
                    extra = RoomLink(pitch, "", () => { }, arrow: false);
                    extra.Name = "sport-assessment";
                    extra.ToggleMode = true;
                    void LabelTest(bool yes) => extra.Text = (yes ? "[×]   " : "[  ]   ") +
                        BiographyText("Add assessment · +1 h, no extra fee", "Добавить аттестацию · +1 ч, без доплаты");
                    LabelTest(false);
                    extra.Toggled += LabelTest;
                }
                if (slot.IsHall && chosen.Block == null)
                {
                    consent = RoomLink(pitch, "", () => { }, arrow: false);
                    consent.Name = "sport-consent";
                    consent.ToggleMode = true;
                    void LabelConsent(bool yes) => consent.Text = (yes ? "[×]   " : "[  ]   ") +
                        BiographyText("I accept the rules for this date", "Принимаю правила на эту дату");
                    LabelConsent(false);
                    consent.Toggled += LabelConsent;
                    if (extra != null) extra.Toggled += _ => consent.ButtonPressed = false;
                }
                var book = RoomLink(pitch, action, () => RunCareerAction(() =>
                {
                    _courtSelection = slot.Day;
                    return CourtNotice(_simulator.RegisterForCourt(chosen, consent?.ButtonPressed == true,
                        extra?.ButtonPressed == true ? assessment : null));
                }, $"sport-date-{slot.Day:yyyyMMdd}"));
                book.Name = "sport-register";
                var reason = CourtBlockText(chosen.Block);
                if (consent != null)
                {
                    var prompt = BiographyText("Accept the rules to register.", "Для записи примите правила.");
                    SetAvailability(book, prompt);
                    consent.Toggled += yes => SetAvailability(book, yes ? null : prompt);
                }
                else SetAvailability(book, reason);
                if (reason != null) OverviewLabel(pitch, reason, 18, Burgundy);
            }
        }
        Rule(pitch, RuleInk, 1);
        if (slot.IsShift) OverviewLabel(pitch, BiographyText("Past attendees get first call for your cup team if they volunteer again.",
            "В следующем кубке бывшие участники получат приоритет, если снова согласятся играть."), 17, MutedInk);
        else if (slot.IsHall) OverviewLabel(pitch, BiographyText(
            "Return to the same coach within 35 days for one extra skill point. Progress counts in this sport only.",
            "Если вернуться к тому же тренеру за 35 дней, получите ещё одно очко навыка в этом виде спорта."), 17, MutedInk);
        else if (!slot.IsCup) OverviewLabel(pitch, BiographyText("Fitness helps recovery. A coach in your chosen sport and recent practice improve progress.",
            "Форма ускоряет восстановление. Профильный тренер и недавние занятия помогают прогрессу."), 17, MutedInk);
        RoomLink(pitch, BiographyText("Work and match", "Работа и матч"), () => ReadPaper(_journalDesk, "day"))
            .Name = "sport-workday";
    }

    private void HallDecision(Container page, CourtSession session, bool settled)
    {
        string verdict = !settled ? BiographyText("Assessment requested", "Заявка на аттестацию")
            : session.Assessment.Decision switch
            {
                AssessmentResult.Qualified => BiographyText("Passed · certificate awarded", "Зачёт · выдано свидетельство"),
                AssessmentResult.Deferred => BiographyText("Deferred · try again in 28 days", "Не зачтено · повтор через 28 дней"),
                AssessmentResult.Strain => BiographyText($"Injury · return to sport {OverviewDate(session.ReturnDate().Value)}",
                    $"Травма · возврат к занятиям {OverviewDate(session.ReturnDate().Value)}"),
                _ => session.Result == null ? BiographyText("Assessment reserved", "Запись на аттестацию")
                    : BiographyText("Assessment cancelled", "Аттестация отменена")
            };
        BoldLabel(page, verdict, 18, Burgundy).Name = "sport-assessment-result";
    }

    private void HallTerms(Container page, HallAgreement agreement, CourtResult? outcome)
    {
        string band = agreement.ReturningOnly
            ? BiographyText("Returning · two prior visits", "Продолжение · от двух занятий")
            : BiographyText("Open class", "Открытое занятие");
        var gain = outcome is null or CourtResult.Completed ? agreement.Credit : 0;
        var line = outcome == null ? BiographyText($"On attendance +{gain}", $"При посещении +{gain}")
            : BiographyText($"Skill +{gain}", $"Навык +{gain}");
        if (agreement.RepeatCoach && gain > 0) line += BiographyText(" · same coach", " · тот же тренер");
        PrintLine(page, band, line, Burgundy).Name = "sport-hall-terms";
    }

    private string CupSideName(CupSide side) => side switch
    {
        CupSide.Locals => BiographyText("Our three", "Наша тройка"),
        CupSide.Depot => BiographyText("Depot", "Депо"),
        CupSide.Post => BiographyText("Post Office", "Почта"),
        _ => BiographyText("Foundry", "Литейщики")
    };

    private void CupRoster(VBoxContainer page, CharacterId person, CupPartners team)
    {
        var names = string.Join("   ·   ", CharacterName(person), CharacterName(team.First), CharacterName(team.Second));
        OverviewLabel(page, names, 18, Ink).Name = "sport-squad";
    }

    private void CupScorecard(VBoxContainer page, PersonalCareer career, CourtSession session)
    {
        var round = session.Round;
        CupRoster(page, career.CharacterId, round.Partners);
        if (round.Partners != session.Entered)
            OverviewLabel(page, BiographyText("A local reserve replaced an unavailable player.",
                "Вместо выбывшего игрока вышел местный запасной."), 17, Burgundy);
        string label = round.Place == 0
            ? round.Ours.Won() ? BiographyText("Through to the final", "Выход в финал")
                : BiographyText("Next · third place game", "Дальше · игра за третье место")
            : round.Place == 1 ? BiographyText("Local cup champions", "Кубок города выигран")
                : BiographyText($"Local cup · place {round.Place} of 4", $"Кубок города · место {round.Place} из 4");
        var headline = BoldLabel(page, label, 21, Burgundy);
        headline.Name = "sport-result";
        headline.SetMeta("cup_place", round.Place);
        void Pair(LocalCupGame game)
        {
            string marker = game.HomeGoals == game.AwayGoals
                ? BiographyText(" · pens ", " · пен. ") + CupSideName(game.Winner()) : "";
            PrintLine(page, CupSideName(game.Home) + " — " + CupSideName(game.Away),
                $"{game.HomeGoals}–{game.AwayGoals}{marker}");
        }
        Pair(round.Ours);
        Pair(round.Other);
        if (round.Place == 0)
        {
            var next = session.Day.AddDays(7);
            var entered = career.Sport?.FindLast(s => s.Day == next);
            string status = entered != null ? CourtDecision(entered.Result, true)
                : next < _world.CurrentDate ? BiographyText("Not entered", "Без участия")
                : BiographyText("Separate entry", "Нужна отдельная запись");
            OverviewLabel(page, BiographyText($"Second round · {MatchDate(next)} · ", $"Второй тур · {MatchDate(next)} · ") + status,
                18, Burgundy);
        }
        else
        {
            var table = round.Table().Select((team, i) => $"{i + 1}. {CupSideName(team)}");
            OverviewLabel(page, string.Join("    /    ", table), 18, Ink).Name = "sport-table";
        }
    }
}
