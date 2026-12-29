using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private PersonalCareer _weekOwner;
    private DateOnly? _weekSelection;

    private void ReviewWeekVisit(CitySession visit)
    {
        _cityHost = visit.Group;
        _townFilter = visit.Activity;
        _visitDate = visit.Day;
        ReadPaper(_journalDesk,"city-life");
        if (visit.Day == _world.CurrentDate) FocusCareer("city-attend");
    }

    private string ReunionText(CareerCommitment meeting) =>
        BiographyText("Compared match stamps", "Сверили отметки в паспортах") + " · " +
        CharacterName(meeting.Counterpart.Value) + " · " + MatchDate(meeting.On) + " · " +
        CareerUi("hours-short",meeting.Hours);

    private void WeekAnniversary(VBoxContainer body,PersonalCareer career,PersonalDatePlan slot,PassportStamp first)
    {
        if (first == null || StandReunion.Window(first.Date,slot.Day) is not { } birthday) return;
        string T(string en,string ru) => BiographyText(en,ru);
        var years = birthday.Year - first.Date.Year;
        var until = DateOnly.FromDayNumber(Math.Min(birthday.DayNumber + 6,DateOnly.MaxValue.DayNumber));
        var headline = T("First group outing", "Первый матч с группой") + " · " + first.Ground + " · " +
            MatchDate(first.Date) + T($" · {years} years", $" · {years} лет");
        var caption = BoldLabel(body,headline,18,Burgundy);
        caption.Name = "week-anniversary";
        caption.SetMeta("opening",first.HistoryId.Value.ToString());
        if (career.Commitments.FindLast(c => c.Reunion?.Anniversary == birthday) is { } past)
        {
            SeasonLink(body,ReunionText(past),"week-reunion-diary",() => OpenLifeSource(past.RecordId,StoryKind.Groups));
            return;
        }
        var span = OverviewDate(birthday) + " – " + OverviewDate(until);
        if (slot.Day != _world.CurrentDate)
        {
            OverviewLabel(body,span + T(" · Check who's free on the day.", " · В день встречи проверьте, кто свободен."),17,MutedInk);
            return;
        }
        var offers = _simulator.StandReunions();
        if (offers.Count == 0)
            OverviewLabel(body,span + T(" · No shared visit available today.", " · Сегодня встретиться не получится."),17,MutedInk);
        else
        {
            OverviewLabel(body,span + T(" · One private meeting. Free of charge.", " · Одна личная встреча. Бесплатно."),17,MutedInk);
            foreach (var offer in offers)
            {
                var later = _world.PassportStamps.First(s => s.CharacterId == career.CharacterId &&
                    s.HistoryId == offer.Proof.Later);
                var peer = CharacterName(offer.Peer);
                var line = later.Ground + " · " + MatchDate(later.Date);
                var label = T($"Meet {peer} to compare stamps", $"Сверить отметки вместе · {peer}") +
                    " · " + CareerUi("hours-short",StandReunion.Hours) + "\n" + line + T(" · left ", " · останется ") +
                    CareerUi("hours-short",offer.HoursLeft);
                var action = SeasonLink(body,label,"week-reunion-" + offer.Peer.Value, () =>
                    RunCareerAction(() => ReunionText(_simulator.CompareStandVisits(offer)),"week-reunion-diary"));
                action.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                action.SetMeta("later",offer.Proof.Later.Value.ToString());
            }
        }
        var page = career.Keepsakes?.Find(k => k.FixtureId == first.FixtureId && k.Kind == PassportKeepsakeKind.MatchMemory);
        if (page != null)
            SeasonLink(body,T("Read my own note","Прочитать мою запись"),"week-alone",() =>
                OpenLifeSource(page.HistoryId,StoryKind.Matches));
        else if (slot.HoursLeft > 0)
            SeasonLink(body,T("Write my own note","Сделать запись для себя") + " · " + CareerUi("hours-short",1),
                "week-alone",() => OpenTicketNotebook(first.FixtureId,PassportKeepsakeKind.MatchMemory));
    }

    private void PersonalWeekFold(VBoxContainer page,PersonalCareer career,int position,
        Control suggestion,CitySession todayVisit)
    {
        if (_world.CurrentDate.DayNumber > DateOnly.MaxValue.DayNumber-7) return;
        string T(string en,string ru) => BiographyText(en,ru);
        if (!ReferenceEquals(_weekOwner,career))
        {
            _weekOwner = career;
            _weekSelection = null;
        }
        var aim = career.Aims?.LastOrDefault()?.Aim ?? CareerAim.None;
        var title = T("My week","Моя неделя");
        if (aim != CareerAim.None) title += " · " + AimTitle(aim);
        var first = career.StartedOn.Year + 5 <= _world.CurrentDate.Year + 1
            ? StandReunion.Opening(_world,career) : null;
        if (first != null && StandReunion.Window(first.Date,_world.CurrentDate) != null)
            title = T("My week · match anniversary", "Моя неделя · годовщина матча");
        var fold = new FoldableContainer { Name="personal-week", Title=title,
            Folded=!_weekSelection.HasValue, SizeFlagsHorizontal=SizeFlags.ExpandFill,
            FocusMode=Control.FocusModeEnum.All, AccessibilityName=title };
        page.AddChild(fold);
        page.MoveChild(fold,position);
        bool repeatsToday=false;
        DateOnly? weekDate=null;
        var body = new VBoxContainer { Name="personal-week-book" };
        fold.AddChild(body);

        // Only prepare a week when this page is actually opened. Rebuild on
        // campaign changes so a released seat or paid booking cannot linger.
        void Prepare()
        {
            if (fold.Folded || !body.IsVisibleInTree() || body.GetChildCount()>0 ||
                !ReferenceEquals(_world.Career,career) || !career.IsPersonalMode) return;
            var week = _simulator.PreviewPersonalWeek();
            var active = week.Dates.FirstOrDefault(d=>d.Day==_weekSelection) ?? week.Dates[0];
            _weekSelection = active.Day;
            var heading = T("Free hours after commitments","Свободные часы с учётом планов");
            OverviewLabel(body,heading,17,MutedInk);
            var rail = Columns(body,3);
            var buttons = new List<Button>();
            var group = new ButtonGroup();
            var selection = new VBoxContainer { Name="week-date-detail" };
            body.AddChild(selection);
            void Show(PersonalDatePlan choice)
            {
                _weekSelection = weekDate = choice.Day;
                ClearChildren(selection);
                WeekDetails(selection,career,choice,week,first);
                repeatsToday=todayVisit!=null && choice.Local is { } local && todayVisit.Day==local.Day &&
                    todayVisit.Group==local.Group && todayVisit.Activity==local.Activity &&
                    todayVisit.Host==local.Host && todayVisit.Cost==local.Cost;
                if (suggestion!=null) suggestion.Visible=!repeatsToday;
            }
            foreach (var choice in week.Dates)
            {
                var day = choice.Day;
                var label = day.ToString("ddd d",UiCulture).Replace(".","").ToUpper(UiCulture);
                var value = CareerUi("hours-short",choice.HoursLeft);
                var deadline = choice.Decisions.Any(d=>d.Priority==DecisionPriority.Deadline);
                var button = new Button
                {
                    Name="week-date-"+buttons.Count,
                    Text=label+"\n"+value+(deadline ? " !" : ""),
                    ToggleMode=true, ButtonGroup=group, SizeFlagsHorizontal=SizeFlags.ExpandFill,
                    TooltipText=MatchDate(day)+" · "+heading+" · "+value+
                        (deadline ? T(" · decision due"," · срок решения") : "")
                };
                button.AccessibilityName = button.TooltipText;
                button.SetMeta("free",choice.HoursLeft);
                button.SetMeta("deadline",deadline);
                rail.AddChild(button);
                QuietSystemControl(button);
                foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
                {
                    bool picked = state.Contains("pressed",StringComparison.Ordinal);
                    var ink = picked ? Burgundy : state == "hover" ? TerraceDesign.PanelHover : Ink;
                    TerracePresentation.UseStyle(button,state,TerraceDesign.WayfindingStyle(ink,
                        picked ? TerraceDesign.Focus : RuleInk,1,picked ? 2 : 0,3,3));
                }
                button.AddThemeColorOverride("font_pressed_color",Sheet);
                button.AddThemeColorOverride("font_hover_pressed_color",Sheet);
                button.SetPressedNoSignal(choice==active);
                buttons.Add(button);
                button.Pressed += () => Show(choice);
            }
            Show(active);
        }
        body.VisibilityChanged += Prepare;
        fold.FoldingChanged += closed =>
        {
            if (closed) _weekSelection = null;
            else
            {
                Prepare();
                if (body.GetChildCount()>0 && _weekSelection==null)
                    _weekSelection=weekDate;
            }
            if (suggestion!=null) suggestion.Visible=closed || !repeatsToday;
        };
        Prepare();
    }

    private void WeekRest(VBoxContainer body,PersonalCareer career,DateOnly day)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var today=_world.CurrentDate;
        if (day==today && career.RestPlans?.LastOrDefault(r=>r.On==day && r.Closed==day &&
            r.Result!=RestOutcome.Released) is { } past)
        {
            if (past.Result==RestOutcome.Taken)
                SeasonLink(body,T($"Planned rest · condition {past.Before} → {past.After}",
                    $"Отдых по плану · здоровье {past.Before} → {past.After}"),"week-rest-diary",()=>
                        OpenLifeSource(past.Receipt(career).Id,StoryKind.Life));
            else OverviewLabel(body,T("Rest missed · two hours were no longer free.",
                "Отдых не состоялся · не осталось двух свободных часов."),17,Burgundy).Name="week-rest-missed";
        }
        if (career.PendingRest() is { } booked)
        {
            if (day!=booked.On && day!=today) return;
            var stamp=OverviewDate(booked.On);
            SeasonLink(body,T($"Rest on {stamp} · release 2 h",$"Отдых {stamp} · освободить 2 ч"),
                "week-rest-release",()=>RunCareerAction(()=>
                {
                    _simulator.ReleaseRest(booked);
                    return T("Two hours released.","Два часа снова свободны.");
                },"week-date-"+(day.DayNumber-today.DayNumber)));
            return;
        }
        if (day<=today || _simulator.PreviewRest(day) is not { } offer) return;
        var left=offer.HoursAvailable-PlannedRest.Hours;
        var title=T($"Set aside 2 h to rest · {left} h left",$"Выделить 2 ч на отдых · останется {left} ч");
        var link=SeasonLink(body,title,"week-rest-plan",()=>RunCareerAction(()=>
        {
            _simulator.ReserveRest(offer);
            return T("Rest scheduled for ","Отдых запланирован на ")+OverviewDate(day);
        },"week-date-"+(day.DayNumber-today.DayNumber)));
        link.TooltipText=link.AccessibilityDescription=T(
            "Recover up to 18 on that day. Release the time before then if your plans change.",
            "В этот день восстановится до 18 здоровья. До наступления даты бронь можно снять.");
    }

    private void WeekDetails(VBoxContainer body,PersonalCareer career,PersonalDatePlan slot,PersonalWeek week,PassportStamp first)
    {
        string T(string en,string ru) => BiographyText(en,ru);
        string H(int h) => CareerUi("hours-short",h);
        var day = slot.Day;
        var today = _world.CurrentDate;
        var date = OverviewDate(day);
        string work = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday
            ? T("Weekend","Выходной") : CareerUi("job-"+slot.Work);
        BoldLabel(body,date+" · "+work,19,Burgundy).Name = "week-selected";
        var parts = new List<string>();
        if (slot.HomeOrClass>0)
            parts.Add((career.Opening==CareerOpening.Trainee ? T("Class ","Занятия ") : T("Care ","Уход ")) + H(slot.HomeOrClass));
        if (slot.Travelling) parts.Add(T("Away from home","В дороге"));
        if (career.PendingRest()?.On==day) parts.Add(T("Rest ","Отдых ")+H(PlannedRest.Hours));
        if (slot.FamilyVisit) parts.Add(T("Family visit ","Семейная встреча ")+H(PersonalCareer.VisitHours));
        if (slot.Reserved>(slot.FamilyVisit ? PersonalCareer.VisitHours : 0)) parts.Add(T("Booked in total ","Всего занято ")+H(slot.Reserved));
        parts.Add(slot.HoursLeft<0 ? T("Short ","Не хватает ")+H(-slot.HoursLeft) : T("Free ","Свободно ")+H(slot.HoursLeft));
        OverviewLabel(body,string.Join(" · ",parts),17,slot.HoursLeft<0 ? Burgundy : Ink).Name="week-time";
        var pay = week.Pay;
        var statement = T("Expected pay ","Прогноз зарплаты ")+OverviewDate(pay.PayDay)+" +"+Money(pay.Amount);
        if (week.Household is { } bill)
            statement += T(" · household −"," · быт −")+Money(bill.Cost);
        if (week.Dues is { AllPaused:false } fees && fees.Day<=pay.PayDay)
            statement += T(" · dues "," · взносы ")+OverviewDate(fees.Day)+" −"+Money(fees.Paid);
        OverviewLabel(body,statement,17,Ink).Name="week-income";
        if (week.Household is { Shortfall:>0 } shortfall)
            BoldLabel(body,T("Household shortfall · ","На быт не хватает · ")+Money(shortfall.Shortfall),17,Burgundy);
        // Only quote a dated requirement the player can still act on. Reuse
        // the ticket query so a boycott or an existing booking takes priority.
        if (day > today && _world.ClubTransitions.Count > 0)
        {
            foreach (var fixture in _simulator.UpcomingPersonalFixtures().Where(f => f.Date == day))
            {
                if (!_world.RequiresIdentification(fixture, career.CharacterId) ||
                    !_simulator.PersonalTripOffers(fixture.Id).Any(t => t.UnavailableReason == CampaignSimulator.CredentialRequired))
                    continue;
                var terms = T("Fan ID required · check ticket", "На входе нужен Fan ID · условия билета") +
                    " · " + FixtureLabel(fixture);
                var check = SeasonLink(body, terms, "week-admission-" + fixture.Id.Value, () =>
                {
                    _personalFixture = fixture.Id;
                    RefreshPersonalCareer();
                    ReadPaper(_journalDesk, "day");
                    FocusCareer("fan-id-match");
                });
                check.TooltipText = check.AccessibilityDescription = terms + T(
                    " · Review only. Registration and ticket are separate.", " · Только просмотр. Регистрация и билет оплачиваются отдельно.");
            }
        }
        WeekAnniversary(body,career,slot,first);
        int index=0;
        foreach (var decision in slot.Decisions)
        {
            if (decision.Topic==DecisionTopic.HomeBudget && decision.Priority!=DecisionPriority.Deadline) continue;
            var notice = DecisionLine(decision);
            if (decision.On==today || decision.Fixture.HasValue || decision.Court!=null)
            {
                var key = decision.Topic == DecisionTopic.StandResponse ? "week-stand-response-"+decision.Group?.Value
                    : decision.Learner is { } invitation ? $"week-{decision.Topic}-{invitation.Person.Value}"
                    : decision.Court!=null ? "week-court" : "week-decision-"+index++;
                var link=SeasonLink(body,notice,key,() =>
                {
                    if (_simulator.DecisionJournal().Contains(decision)) OpenDecision(decision);
                });
                if (decision.Learner is { } contact)
                {
                    link.SetMeta("lesson",contact.Lesson.Value.ToString());
                    link.AccessibilityDescription=link.TooltipText=notice;
                }
                if (decision.Court!=null)
                {
                    link.SetMeta("reservation",decision.Court.Reservation.Value.ToString());
                    link.AccessibilityDescription=link.TooltipText=notice;
                }
            }
            else OverviewLabel(body,notice,17,Ink);
        }
        if (slot.Local is { } visit)
        {
            var price = Money(visit.Cost)+T(" units"," ед.");
            var title = OralLeaf.Thursday(visit.Activity,visit.Day)
                ? T("Two calls for a pass","Как попросить пас") : ActivityTitle(visit.Activity);
            var invitation = title+" · "+CharacterName(visit.Host.Value)+" · "+H(CityVisit.Hours)+" · "+price;
            var link = SeasonLink(body,invitation,"week-review-visit",()=>ReviewWeekVisit(visit));
            link.TooltipText = link.AccessibilityDescription = T("Review only. Availability checked on arrival.",
                "Посмотреть условия. Доступность проверяется в день встречи.");
            if (day==today)
            {
                CityVisitMargin(body, "week-visit-reserve", link, visit, week.Household);
                OverviewLabel(body,DayForecast(slot.HoursLeft-CityVisit.Hours,
                    _world.PersonalBalance(career.CharacterId)-visit.Cost),17,MutedInk).Name="week-visit-forecast";
            }
        }
        WeekRest(body,career,day);
        if (day==today) WeekRoutine(body);
        if (day>today)
        {
            var stop = week.Dates.TakeWhile(d=>d.Day<day).SelectMany(d=>d.Decisions)
                .FirstOrDefault(d=>d.Priority==DecisionPriority.Deadline);
            if (stop!=null)
                OverviewLabel(body,T("First stop · ","Первая остановка · ")+DecisionLine(stop),17,Burgundy).Name="week-earlier";
            var jump = SeasonLink(body,T("Advance up to ","До ")+date+
                T(" · stop for decisions and results"," · с остановками на решениях и итогах"),
                "week-advance",()=>ProtectedAdvance(day.DayNumber-_world.CurrentDate.DayNumber));
            jump.AccessibilityDescription = jump.TooltipText = T("No tickets or meetings booked automatically.",
                "Билеты и встречи автоматически не оформляются.");
        }
        Rule(body,RuleInk,1);
        if (week.Aim!=CareerAim.None)
            OverviewLabel(body,PersonalDirection(career,week.Aim),17,MutedInk).Name="week-progress";
        SeasonLink(body,T("Choose, change or pause a goal","Выбрать, изменить или отложить цель"),"week-goal",() =>
        {
            ReadPaper(_journalDesk,"career-path");
            FocusCareer("career-direction-picker");
        });
    }
}
