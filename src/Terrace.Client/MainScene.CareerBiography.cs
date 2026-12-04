using System;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private const int CareerBiographyRecordLimit = 12;

    private void BuildCareerBiography(VBoxContainer parent, PersonalCareer career, Character character)
    {
        var panel = CareerSheet(parent);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Visible = false };
        body.AddThemeConstantOverride("separation", 6);
        var toggle = new Button
        {
            Text = BiographyText("Biography", "Биография"), Name = "career-biography",
            ToggleMode = true, Alignment = HorizontalAlignment.Left
        };
        panel.AddChild(toggle);
        panel.AddChild(body);

        var id = career.CharacterId;

        var place = character.Locality
            ?? (_world.Clubs.TryGetValue(character.ClubAffinity, out var club) ? club.City : null);
        FieldLine(body, BiographyText("Began", "Начало"),
            place is null ? LongDate(career.StartedOn) : $"{place}, {LongDate(career.StartedOn)}");

        var groups = _world.Organizations.Values.Where(item => item.Members.TryGetValue(id, out var membership)
                && WorldState.IsCurrentMember(membership))
            .OrderBy(item => item.Name, StringComparer.Ordinal).ToList();
        if (groups.Count == 0)
            FieldLine(body, BiographyText("Groups", "Группы"), BiographyText("Not on any register.", "Ни в одной группе."));
        foreach (var group in groups)
        {
            var role = MembershipStatusLabel(group.Members[id]);
            if (group.LeaderId == id) role += BiographyText(" · holds office", " · занимает должность");
            FieldLine(body, group.Name, role);
        }

        Rule(body, RuleInk, 1);
        BoldLabel(body, BiographyText("On the record", "В записях"), 19, Ink);

        toggle.Toggled += opened =>
        {
            body.Visible = opened;
            if (!opened || body.HasNode("biography-history")) return;
            var events = new VBoxContainer { Name = "biography-history" };
            body.AddChild(events);
            var count = 1 + career.Activities.Count + career.Commitments.Count
                + career.Trips.Count + career.Trips.Count(trip => trip.OutcomeId.HasValue);
            var visible = _simulator.PersonalHistory(id);

            foreach (var record in visible.Take(CareerBiographyRecordLimit))
                FieldLine(events, LongDate(record.Date),
                    $"{BiographyRecordText(record, career)} ({BiographyProvenance(record.Provenance)})");

            if (count > visible.Count)
                OverviewLabel(events, BiographyText("Some entries are unavailable in this profile.",
                    "Часть записей недоступна в этой биографии."), 17, MutedInk);
            if (visible.Count > CareerBiographyRecordLimit)
                OverviewLabel(events, BiographyText($"Showing the last {CareerBiographyRecordLimit} entries.",
                    $"Показаны последние {CareerBiographyRecordLimit} записей."), 17, MutedInk);
        };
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
