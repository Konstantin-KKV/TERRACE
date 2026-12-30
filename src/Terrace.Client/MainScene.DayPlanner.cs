using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    // Keep the spine outside the writing area. Both pages must remain direct children
    // of the spread for scroll anchoring, even when the pages have very different lengths.
    private static VBoxContainer DayLeaf(HBoxContainer spread, bool right)
    {
        var paper = PaperStyle(right ? Newsprint : new Color("f3ebd7"), RuleInk, 20, 15);
        paper.SetBorderWidthAll(1);
        if (right) paper.BorderWidthLeft = 4;
        else paper.BorderWidthRight = 4;
        paper.CornerRadiusTopLeft = paper.CornerRadiusBottomLeft = right ? 0 : 12;
        paper.CornerRadiusTopRight = paper.CornerRadiusBottomRight = right ? 12 : 0;
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = right ? 1.06f : 1f
        };
        TerracePresentation.UseStyle(panel, "panel", paper);
        spread.AddChild(panel);
        var page = new VBoxContainer();
        page.AddThemeConstantOverride("separation", 6);
        panel.AddChild(page);
        return page;
    }

    private void PlannerHeading(VBoxContainer day, PersonalCareer career, DateOnly today)
    {
        var row = Columns(day, 12);
        row.Name = "career-workday-print";
        var caption = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        row.AddChild(caption);
        var owner = _world.Characters[career.CharacterId];
        var city = AtlasCityLabel(owner.Locality ?? _world.Clubs[owner.ClubAffinity].City);
        EditorialLabel(caption, today.ToString("dddd  '/'  d MMMM yyyy", UiCulture).ToUpper(UiCulture), 36, Ink);
        BoldLabel(caption, city + "   /   " + CareerUi($"job-{career.EmploymentOn(today)}"), 19, Burgundy);
        var photo = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var border = PaperStyle(Sheet, Burgundy, 4, 4);
        border.SetBorderWidthAll(2);
        TerracePresentation.UseStyle(photo, "panel", border);
        row.AddChild(photo);
        AddSupporterMark(photo, owner.Id, 80);
    }

    // The simulation owns a personal hour allowance, not clock times. A shorter
    // commute gives hours back. Show that credit separately, never as occupied time.
    private void DayAllocation(VBoxContainer page, PersonalDayBudget budget, PersonalCareer career)
    {
        var costs = new List<(string Label, int Hours, Color Ink)>();
        var credits = new List<string>();
        string Hours(int hours) => CareerUi("hours-short", hours);
        void Cost(string en, string ru, int hours, Color ink)
        {
            if (hours > 0) costs.Add((BiographyText(en, ru), hours, ink));
            if (hours < 0) credits.Add(BiographyText(en, ru) + " +" + Hours(-hours));
        }
        var blue = new Color("375666");
        Cost("Work", "Занято работой", budget.WorkCost, Ink);
        Cost("Posting", "Подработка", budget.PostingCost, blue);
        Cost("Shift moved", "Перенос", -budget.ShiftTransfer, blue);
        Cost("Weekend duties", "Быт", budget.WeekendDuties, Burgundy);
        if (career.Opening == CareerOpening.Carer) Cost("Care", "Уход", budget.HomeOrCollege, Burgundy);
        else Cost("Class", "Учёба", budget.HomeOrCollege, Burgundy);
        Cost("Commute", "Дорога", budget.CommuteCost, blue);
        Cost("Family", "Семья", budget.FamilyVisit, Burgundy);
        var ordinary = career.Activities.Where(a => a.On == _world.CurrentDate).ToList();
        var other = budget.Activities - ordinary.Sum(a => a.Hours);
        foreach (var group in ordinary.GroupBy(a => a.Kind))
        {
            var name = CareerUi($"activity-{group.Key}");
            Cost(name, name, group.Sum(a => a.Hours), new Color("705239"));
        }
        Cost("Commitments", "Дела", other, new Color("705239"));
        Cost("Travel", "В пути", budget.Travel, blue);
        Cost("Match", "Матч", budget.Match, Burgundy);

        var text = costs.Select(c => c.Label + " " + Hours(c.Hours)).Concat(credits).ToList();
        var end = budget.Shortfall > 0
            ? BiographyText("Short by ", "Не хватает ") + Hours(budget.Shortfall)
            : BiographyText("Free ", "Свободно ") + Hours(budget.Free);
        text.Add(end);
        var legend = BiographyText("Personal time    ", "Личное время    ") + string.Join("   /   ", text);
        var note = BoldLabel(page, legend, 19, budget.Shortfall > 0 ? Burgundy : Ink);
        note.Name = "career-day-hours";
        note.SetMeta("booked", budget.Committed);
        note.SetMeta("free", budget.Free);
        note.SetMeta("shortfall", budget.Shortfall);
        note.SetMeta("after_schedule", budget.AfterSchedule);
        note.AccessibilityName = note.TooltipText = BiographyText(
            "Personal time, in hours. Work shows hours lost from your allowance. ",
            "Личное время в часах. Работа показывает, сколько часов вычитается из запаса. ") + legend;

        var strip = Columns(page, 2);
        strip.Name = "career-day-allocation";
        strip.AccessibilityName = note.AccessibilityName;
        // Overbooking appears in the legend without extending the allowance.
        var left = budget.Free + costs.Sum(c => c.Hours) - budget.Shortfall;
        void Block(string caption, int amount, Color color)
        {
            if (amount <= 0) return;
            var panel = new Godot.Panel
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = amount,
                CustomMinimumSize = new Vector2(0, 22), MouseFilter = MouseFilterEnum.Pass,
                AccessibilityName = caption, TooltipText = caption
            };
            panel.SetMeta("hours", amount);
            TerracePresentation.UseStyle(panel, "panel", PaperStyle(color, Ink, 0, 0));
            strip.AddChild(panel);
        }
        foreach (var cost in costs)
        {
            var within = Math.Min(cost.Hours, Math.Max(0, left));
            Block(cost.Label + " " + Hours(within), within, cost.Ink);
            left -= within;
        }
        Block(end, budget.Free, Sheet);
        if (budget.Shortfall > 0)
            note.AddThemeColorOverride("font_color", Burgundy);
    }

    private Label PlannerChoice(GridContainer grid, string key, string heading, string reason,
        Func<string> action, string consequence)
    {
        var frame = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var paper = PaperStyle(new Color("f9f1dc"), reason == null ? Ink : RuleInk, 11, 8);
        paper.SetCornerRadiusAll(5);
        TerracePresentation.UseStyle(frame, "panel", paper);
        grid.AddChild(frame);
        var field = new VBoxContainer();
        frame.AddChild(field);
        var button = AddButton(field, heading, () => RunCareerAction(action, key));
        button.Name = key;
        button.ThemeTypeVariation = TerraceDesign.PaperLink;
        button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        button.Alignment = HorizontalAlignment.Left;
        reason = CareerRestrictionText(reason);
        SetAvailability(button, reason);
        var outcome = reason ?? consequence;
        button.AccessibilityDescription = button.TooltipText = outcome;
        return OverviewLabel(field, outcome, 18, reason == null ? Ink : Burgundy);
    }
}
