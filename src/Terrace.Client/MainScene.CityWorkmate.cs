using Godot;
using System;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private void CityLessonLink(Container host, CityLesson lesson)
    {
        var title = lesson.Duty == CareerDutyKind.EditIssue
            ? BiographyText("Your editing lesson", "Ваше занятие по выпуску фанзина")
            : BiographyText("Your travel lesson", "Ваше занятие по выездам");
        var link = RoomLink(host, title + " · " + LongDate(lesson.TaughtOn),
            () => OpenLifeSource(lesson.Lesson, StoryKind.All));
        link.Name = "city-lesson";
        link.SetMeta("source", lesson.Lesson.Value.ToString());
        link.SetMeta("work", lesson.Work.Value.ToString());
        link.TooltipText = link.AccessibilityDescription = CharacterName(lesson.Host) +
            BiographyText(" · Open the session based on work from ", " · Открыть занятие по работе от ") +
            LongDate(lesson.WorkedOn);
    }

    private void SharedWorkLink(Container host,CityWorkmate shift)
    {
        var source=shift.Visit;
        var name=CharacterName(source.Host);
        var title=source.Activity==CityActivity.PrintTable
            ? BiographyText("Folding together · ","Вместе на фальцовке · ")
            : BiographyText("Logistics class · ","Занятие по логистике · ");
        var link=RoomLink(host,title+MatchDate(source.On)+" · "+name,()=>
            OpenLifeSource(shift.Work,StoryKind.All));
        link.Name="city-previous-work";
        link.SetMeta("source",shift.Work.Value.ToString());
        link.SetMeta("meeting",source.Meeting.Value.ToString());
        link.TooltipText=link.AccessibilityDescription=FiledPlace(source.Place)+" · "+
            BiographyText("Open the earlier diary entry","К предыдущей записи в дневнике");
    }

    private void NextWorkingDay(VBoxContainer desk,CityVisit visit)
    {
        if (visit.On!=_world.CurrentDate || visit.Activity is not (CityActivity.PrintTable or CityActivity.Training) ||
            !CityVisit.Scheduled(visit.Activity,visit.On) || visit.On.DayNumber>DateOnly.MaxValue.DayNumber-7) return;
        var day=visit.On.AddDays(7);
        var colleague=_simulator.AvailableWorkmate(visit.Group,visit.Activity,day);
        if (colleague?.Visit.Receipt!=visit.Receipt) return;
        var text=BiographyText("Next time · ","В следующий раз · ")+MatchDate(day)+" · "+CharacterName(visit.Host)+
            BiographyText(". Check the rota on the day. No booking yet.",
                ". Сверьтесь с расписанием в день встречи. Брони нет.");
        OverviewLabel(desk,text,17,Ink).Name="city-next-shift";
    }
}
