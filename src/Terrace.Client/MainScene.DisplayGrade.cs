using Terrace.Simulation;

public partial class MainScene
{
    // Quote components are transient. Receipts and match reports use the paid revision and the recorded grade.
    private string DrawingBreakdown(StandQualityParts p) => BiographyText(
        $"Base {p.Basis} + coverage {p.Coverage} + variety {p.Variety} + material {p.Material} + text {p.Text} + crew skills {p.Experience}",
        $"Основа {p.Basis} + площадь {p.Coverage} + разнообразие {p.Variety} + материал {p.Material} + текст {p.Text} + навыки {p.Experience}")
        + $" = {p.Total}/100";

    private string DisplayGrade(int estimate, int count, int required, int score, bool actual)
    {
        var lead = actual ? BiographyText("Result", "Итог") : BiographyText("Forecast", "Прогноз");
        var value = $"{score}/100";
        if (required <= 0 || count < 0 || ChoreographyCatalog.QualityAtAttendance(estimate, count, required) != score)
            return $"{lead} · {value}";
        if (count >= required)
            return $"{lead} · {value}" + BiographyText(" · full crew", " · людей хватает");
        var relation = estimate * count % required == 0 ? "=" : "≈";
        return $"{lead} · {estimate} × {count}/{required} {relation} {value}";
    }

    private string GradeExplanation() => BiographyText(
        "Drawing score × share of required holders, up to 100% of the drawing. Half points round up. The deployment percentage is rounded separately.",
        "Балл эскиза умножается на долю держателей, максимум — балл эскиза. Полбалла округляется вверх. Процент раскрытия округляется отдельно.");
}
