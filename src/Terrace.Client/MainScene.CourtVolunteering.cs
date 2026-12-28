using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private bool _courtHelper;
    private bool _courtHall;
    private CharacterId? _courtPreferred;

    private void SelectCourtPage(bool helping, DateOnly? day = null, CharacterId? preferred = null, bool hall = false)
    {
        _sectionsOpen=false;
        _hallCircuit = false;
        _meetDiscipline = null;
        _courtHelper = helping;
        _courtHall = hall;
        _courtSelection = day;
        _courtPreferred = preferred;
    }

    private void CourtRoleSwitch(VBoxContainer dates, CourtSession last)
    {
        var title = _courtHelper ? BiographyText("Training and cup", "Занятия и кубок")
            : BiographyText("Organize or coach", "Организовать или тренировать");
        bool held = last is { Result: null, Hall: null, Meet: null } && last.Slot().IsShift != _courtHelper;
        if (held) title += "   ·   " + OverviewDate(last.Day);
        var change = RoomLink(dates, title, () =>
        {
            SelectCourtPage(!_courtHelper, held ? last.Day : null);
            ReadPaper(_journalDesk, "sport");
            FocusCareer("sport-roles");
        });
        change.Name = "sport-roles";
        string other = _courtHall ? BiographyText("Training and cup", "Занятия и кубок")
            : BiographyText("Boxing, wrestling and judo", "Бокс, борьба и дзюдо");
        bool pending = last is { Result: null, Meet: null } && !last.Slot().IsShift && (last.Hall != null) != _courtHall;
        if (pending) other += "   ·   " + OverviewDate(last.Day);
        SeasonLink(dates, other, "sport-hall", () =>
        {
            SelectCourtPage(false, pending ? last.Day : null, hall: !_courtHall);
            ReadPaper(_journalDesk, "sport");
            FocusCareer("sport-hall");
        });
    }

    private void CourtServiceRecord(VBoxContainer dates, PersonalCareer career, DateOnly today)
    {
        foreach (var role in new[] { CourtClass.Organize, CourtClass.Coach })
        {
            int grade = career.CourtGrade(role, today);
            int shifts = career.CourtShifts(role, today);
            var standing = grade == 0 ? BiographyText("Experience needed", "Нужен опыт")
                : BiographyText($"Grade {grade} · {shifts} shifts", $"Уровень {grade} · смен {shifts}");
            PrintLine(dates, CourtTitle(role), standing);
        }
        OverviewLabel(dates, BiographyText("Two shifts in a role let you take one more participant from the next day.",
            "После двух смен в одной роли со следующего дня можно взять ещё одного участника."), 17, MutedInk);
    }

    private void CourtAttendance(VBoxContainer pitch, CourtShift shift, bool played)
    {
        var roster = shift.Volunteers.People().Select(CharacterName).ToList();
        var label = played ? BiographyText("Attended", "Пришли") : BiographyText("Confirmed", "Согласились");
        var names = string.Join("   ·   ", roster);
        OverviewLabel(pitch, $"{label} ({roster.Count})   /   {names}", 18, Burgundy).Name = "sport-attendance";
    }

    private void CourtVolunteerPanel(VBoxContainer pitch, CourtOffer chosen, CourtSession current)
    {
        var slot = chosen.Slot;
        bool organizer = slot.Class == CourtClass.Organize;
        var duty = current?.Shift ?? chosen.Shift;
        var description = organizer
            ? BiographyText("Select the guest list and share the cost of the local pitch. The coach leads the session.",
                "Выберите состав встречи и внесите свою долю аренды площадки. Занятие ведёт тренер.")
            : BiographyText("Choose who to support in a supervised football class. Your share covers the pitch.",
                "Выберите, кому помочь на занятии под руководством тренера. Взнос идёт на аренду поля.");
        OverviewLabel(pitch, description, 18, Ink);
        if (duty == null) return;
        CourtAttendance(pitch, duty, current?.Result == CourtResult.Completed);
        if (current != null) return;
        var candidates = _simulator.CourtCandidates(slot.Day).ToList();
        if (candidates.Count <= duty.Volunteers.People().Count()) return;
        int next = (candidates.IndexOf(duty.Volunteers.First) + 1) % candidates.Count;
        var rotate = RoomLink(pitch, organizer ? BiographyText("Next guest list", "Другой состав")
            : BiographyText("Next trainee", "Другой ученик"), () =>
        {
            SelectCourtPage(true, slot.Day, candidates[next]);
            ReadPaper(_journalDesk, "sport");
            FocusCareer("sport-next-group");
        });
        rotate.Name = "sport-next-group";
    }

    private string CourtNotice(CourtSession session) => session.Shift != null && session.Result == CourtResult.Completed
        ? BiographyText("Shift completed", "Смена проведена")
        : CourtDecision(session.Result, session.Slot().IsCup);
}
