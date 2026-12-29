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

    private void CityVisitMargin(Container parent, string name, Button command, CitySession session, HouseholdForecast bill)
    {
        if (bill == null || session.Day != _world.CurrentDate || session.Block != null ||
            session.Cost <= bill.Remaining || command.Disabled) return;
        // An opportunity remains affordable now, though it competes with the
        // next payment. Do not promise or pre-charge any future pantry support.
        var due = OverviewDate(bill.Due);
        var text = bill.Shortfall > 0
            ? BiographyText($"Before this visit · already short by {Money(bill.Shortfall)} on {due}.",
                $"К {due} уже не хватает {Money(bill.Shortfall)} без учёта встречи.")
            : BiographyText($"After bills on {due} · {Money(bill.Remaining)} left for a {Money(session.Cost)} visit.",
                $"После счетов {due} останется {Money(bill.Remaining)}. Встреча стоит {Money(session.Cost)}.");
        var line = OverviewLabel(parent, text, 17, Burgundy);
        line.Name = name;
        if (command.GetParent() == parent) parent.MoveChild(line, command.GetIndex());
        line.SetMeta("price", (double)session.Cost);
        line.SetMeta("margin", (double)bill.Remaining);
        line.SetMeta("due", bill.Due.ToString("yyyy-MM-dd"));
        command.AccessibilityDescription = command.TooltipText =
            string.IsNullOrEmpty(command.TooltipText) ? text : command.TooltipText + " " + text;
    }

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
        var notice = OverviewLabel(page, forecast, 17, MutedInk);
        notice.Name = "day-option-forecast";
        if (option.Reserve is { } reserve)
        {
            var other = reserve.Activity is { } task ? CareerUi("activity-" + task) : ActivityTitle(reserve.Meeting.Value);
            var due = OverviewDate(reserve.Due);
            var priceLine = other + " · " + Money(reserve.Price);
            var warning = BiographyText(
                $"After bills on {due} · {Money(reserve.Margin)}. {priceLine}.",
                $"После счетов {due} · {Money(reserve.Margin)}. {priceLine}.");
            if (reserve.BillReduction > 0)
                warning += BiographyText($" Cooking saves {Money(reserve.BillReduction)}.",
                    $" Помощь дома сэкономит {Money(reserve.BillReduction)}.");
            var note = OverviewLabel(page, warning, 17, Burgundy);
            note.Name = "day-protected-funds";
            note.SetMeta("margin", (double)reserve.Margin);
            note.SetMeta("price", (double)reserve.Price);
            note.SetMeta("saving", (double)reserve.BillReduction);
            forecast = warning + " " + forecast;
        }
        link.TooltipText = link.AccessibilityDescription = (visit == null ? "" : FiledPlace(visit.Place)+" · ") +
            forecast + BiographyText(". Review only. Nothing reserved.",". Сначала откроются условия. Время и деньги не списаны.");
    }
}
