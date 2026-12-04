using System;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private const int CareerBiographyRecordLimit = 12;

    /// <summary>
    /// The biography folds out of the bottom of the personal record: the history the supporter can read about themselves, each
    /// entry dated in full and with its source. It is built only when first opened, so large careers do not slow the diary.
    /// </summary>
    private void BuildCareerBiography(VBoxContainer register, PersonalCareer career, Character character)
    {
        Rule(register, RuleInk, 1);
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 16);
        register.AddChild(head);
        var toggle = new Button
        {
            Text = BiographyText("Biography", "Биография"), Name = "career-biography",
            ToggleMode = true, Alignment = HorizontalAlignment.Left, SizeFlagsVertical = SizeFlags.ShrinkCenter
        };
        StyleBiographyToggle(toggle);
        head.AddChild(toggle);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = false };
        body.AddThemeConstantOverride("separation", 6);
        register.AddChild(body);

        var id = career.CharacterId;
        const int gutter = 176;

        var place = character.Locality
            ?? (_world.Clubs.TryGetValue(character.ClubAffinity, out var club) ? club.City : null);
        RecordLine(body, BiographyText("Began", "Начало"),
            place is null ? LongDate(career.StartedOn) : $"{place}, {LongDate(career.StartedOn)}", Ink, gutter: gutter);

        var groups = _world.Organizations.Values.Where(item => item.Members.TryGetValue(id, out var membership)
                && WorldState.IsCurrentMember(membership))
            .OrderBy(item => item.Name, StringComparer.Ordinal).ToList();
        if (groups.Count == 0)
            RecordLine(body, BiographyText("Groups", "Группы"), BiographyText("Not on any register.", "Ни в одной группе."), Ink, gutter: gutter);
        foreach (var group in groups)
        {
            var role = MembershipStatusLabel(group.Members[id]);
            if (group.LeaderId == id) role += BiographyText(" · holds office", " · занимает должность");
            RecordLine(body, group.Name, role, Ink, gutter: gutter);
        }

        Rule(body, RuleInk, 1);
        BoldLabel(body, BiographyText("On the record", "В записях"), 19, Ink);

        toggle.Toggled += opened =>
        {
            body.Visible = opened;
            if (!opened || body.HasNode("biography-history")) return;
            var events = new VBoxContainer { Name = "biography-history" };
            events.AddThemeConstantOverride("separation", 6);
            body.AddChild(events);
            var count = 1 + career.Activities.Count + career.Commitments.Count
                + career.Trips.Count + career.Trips.Count(trip => trip.OutcomeId.HasValue);
            var visible = _simulator.PersonalHistory(id);

            foreach (var record in visible.Take(CareerBiographyRecordLimit))
                RecordLine(events, LongDate(record.Date),
                    $"{BiographyRecordText(record, career)} ({BiographyProvenance(record.Provenance)})", Ink, gutter: gutter);

            if (count > visible.Count)
                OverviewLabel(events, BiographyText("Some entries are unavailable in this profile.",
                    "Часть записей недоступна в этой биографии."), 17, MutedInk);
            if (visible.Count > CareerBiographyRecordLimit)
                OverviewLabel(events, BiographyText($"Showing the last {CareerBiographyRecordLimit} entries.",
                    $"Показаны последние {CareerBiographyRecordLimit} записей."), 17, MutedInk);
        };
    }

    /// <summary>A fold on paper: underlined when closed; marked by a bar at the left edge, not only by colour, when open.</summary>
    private static void StyleBiographyToggle(Button toggle)
    {
        var closed = PaperStyle(Sheet, Ink, 12, 6);
        closed.SetBorderWidthAll(0);
        closed.BorderWidthBottom = 2;
        var hover = PaperStyle(new Color("e2d7c6"), Ink, 12, 6);
        hover.SetBorderWidthAll(0);
        hover.BorderWidthBottom = 2;
        var open = PaperStyle(new Color("ece4d2"), Ink, 12, 6);
        open.SetBorderWidthAll(0);
        open.BorderWidthLeft = 5;
        open.BorderWidthBottom = 2;
        toggle.AddThemeStyleboxOverride("normal", closed);
        toggle.AddThemeStyleboxOverride("hover", hover);
        toggle.AddThemeStyleboxOverride("pressed", open);
        toggle.AddThemeStyleboxOverride("hover_pressed", open);
        toggle.AddThemeColorOverride("font_pressed_color", Ink);
        toggle.AddThemeColorOverride("font_hover_pressed_color", Ink);
        toggle.AddThemeFontSizeOverride("font_size", 20);
    }

    private string BiographyRecordText(HistoricalEvent record, PersonalCareer career)
    {
        if (record.Id == career.StartedId)
            return BiographyText("Personal career opened.", "Личная карьера началась.");
        if (career.Activities.FirstOrDefault(item => item.RecordId == record.Id) is { } activity)
            return $"{CareerUi($"activity-{activity.Kind}")} · {CareerUi("hours-short", activity.Hours)}";
        if (career.Commitments.Any(item => item.RecordId == record.Id && item.Kind == CareerCommitmentKind.ReturnToActivity))
            return BiographyText("Returned to active supporter life.", "Возвращение к делам группы.");
        if (career.Trips.FirstOrDefault(item => item.BookedId == record.Id) is { } trip)
            return CareerUi("offer-booked", CareerUi($"travel-{trip.Travel}"));
        return record.Description;
    }

    private string BiographyProvenance(DataProvenance provenance) => _russian
        ? provenance switch
        {
            DataProvenance.Fictional => "вымышлено",
            DataProvenance.Verified => "проверено",
            DataProvenance.Simulated => "смоделировано",
            _ => "не проверено"
        }
        : ProvenanceLabel(provenance);

    private string BiographyText(string english, string russian) => _russian ? russian : english;
}
