using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    // A lifetime count can exceed a practice requirement without creating another level.
    private string PracticeTotal(int count,int threshold) => count <= threshold
        ? $"{count} / {threshold}"
        : BiographyText($"{count} total · needed {threshold}",$"всего {count} · порог {threshold}");

    private string DayForecast(int free,decimal remaining) =>
        BiographyText($"Afterwards · {free} h free today · personal funds {Money(remaining)}",
            $"После занятия · свободно {free} ч · на личном счёте {Money(remaining)}");

    private void TodayOption(VBoxContainer page,PersonalCareer career,int free,PersonalDayOption option)
    {
        var visit = option.Visit;
        var balance = _world.PersonalBalance(career.CharacterId);
        string title;
        if (visit != null)
        {
            var activity = OralLeaf.Thursday(visit.Activity,visit.Day)
                ? BiographyText("Two calls for a pass","Как попросить пас") : ActivityTitle(visit.Activity);
            title = activity + " · " + CharacterName(visit.Host.Value);
        }
        else title = CareerUi("activity-" + option.Activity);

        var hours = BiographyText($"{option.Hours} h", $"{option.Hours} ч");
        var price = option.Cost == 0 ? "" : BiographyText($" · {Money(option.Cost)} units", $" · {Money(option.Cost)} ед.");
        var link = SeasonLink(page,title+"   /   "+hours+price,"day-review-option",() =>
        {
            if (visit == null)
            {
                FocusCareer("act-"+option.Activity);
                return;
            }
            ReviewWeekVisit(visit);
        });
        link.ThemeTypeVariation = TerraceDesign.PaperLink;
        var forecast = DayForecast(free-option.Hours,balance-option.Cost);
        OverviewLabel(page,forecast,17,MutedInk).Name="day-option-forecast";
        link.TooltipText = link.AccessibilityDescription = (visit == null ? "" : FiledPlace(visit.Place)+" · ") +
            forecast + BiographyText(". Review only. Nothing reserved.",". Сначала откроются условия. Время и деньги не списаны.");
    }
}
