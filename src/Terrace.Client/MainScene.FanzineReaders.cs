using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private OptionButton _issueHandout;
    private Label _issueAudience;
    private Button _matchReport;

    private string FanzineDistributionText(VisibleHistoryEntry entry)
    {
        var record = _world.History.Find(h => h.Id == entry.Id);
        var issue = _world.FanzineIssues.Find(i => i.OrganizationId == GetSelectedOrganization().Id &&
            i.Id.Value == record?.RelatedEntityIds.FirstOrDefault());
        return issue is null ? entry.Text : $"«{issue.Title}»   /   {ReadershipText(issue)}";
    }

    private string ReadershipText(FanzineIssue issue)
    {
        var result = _world.CirculationOf(issue);
        if (result == null) return "";
        var day = MatchDate(result.Fixture.Date) + $" · {StandConditions.For(_world,result.Fixture).KickoffHour:00}:00";
        if (result.Fixture.Result == null &&
            _simulator.CancelledMatchdayPlanFor(issue.OrganizationId,result.Fixture.Id) != null)
            return FanzineCopy($"Trip cancelled · no group handout on {day}. Printing stays paid.",
                $"Выезд отменён · раздачи от группы на игре {day} не будет. Печать уже оплачена.");
        if (result.Fixture.Result == null && issue.EditorId == null)
            return FanzineCopy($"Handout on {day} · one per attendee.",
                $"Раздача {day} · по экземпляру каждому пришедшему.");
        if (result.Fixture.Result == null)
            return FanzineCopy($"Handout on {day} · one per attendee, excluding the editor.",
                $"Раздача {day} · по экземпляру каждому пришедшему, кроме редактора.");
        var copies = result.Readers.Count;
        var line = FanzineCopy($"{day} · distributed {copies} of {issue.Copies}.",
            $"{day} · раздали {copies} из {issue.Copies} экз.");
        if (copies == 0) return line + FanzineCopy(" No readers at the match. Printing stays paid.",
            " На матче не было читателей. Печать уже оплачена.");
        if (result.FollowedUp?.EditorId != null && issue.EditorId != null)
            return line + FanzineCopy($"\n{PrintedEditor(issue)} signed the reply. Trust in {PrintedEditor(result.FollowedUp)} strengthened.",
                $"\nАвтор ответа · {PrintedEditor(issue)}. Доверие к {PrintedEditor(result.FollowedUp)} укрепилось.");
        if (result.SuggestedContributor is { } reader)
        {
            var name = CharacterName(reader);
            var open = _world.CurrentDate.DayNumber - result.Fixture.Date.DayNumber <= FanzineCirculation.FollowUpDays &&
                _world.Organizations[issue.OrganizationId].Members.TryGetValue(reader, out var role) && WorldState.IsCurrentMember(role) &&
                !_world.FanzineIssues.Any(i => i.OrganizationId == issue.OrganizationId && i.PublishedOn > issue.PublishedOn);
            line += open ? FanzineCopy($"\nInvite a reader to write next · {name}.", $"\nПредложите колонку читателю · {name}.")
                : FanzineCopy($"\nReader · {name}.", $"\nЧитатель · {name}.");
            if (result.Missed?.Outcome is { } missed)
                line += FanzineCopy($" Missed the outing on {MatchDate(missed.ResolvedOn)}.",
                    $" Вне состава {MatchDate(missed.ResolvedOn)}.");
        }
        return line;
    }

    private OptionButton NewHandoutPicker(string id) => new()
    {
        Name = id, FitToLongestItem = false, ClipText = true, SizeFlagsHorizontal = SizeFlags.ExpandFill,
        AccessibilityName = FanzineCopy("Handout date", "Когда раздавать"),
        TooltipText = FanzineCopy("One run per match in the next 28 days. Only members attending with the group receive copies. " +
            "Let a reader sign the next issue within 90 days. If the first editor receives a copy, the new contributor gains trust in them.",
            "Один тираж на матч в ближайшие 28 дней. Экземпляры получают те, кто пришёл с группой. " +
            "Поручите следующий номер читателю в течение 90 дней. Если прежний редактор прочтёт ответ, доверие нового автора к нему вырастет.")
    };

    private static FixtureId? HandoutChoice(OptionButton picker) =>
        picker.Selected >= 0 && Guid.TryParse(picker.GetItemMetadata(picker.Selected).AsString(), out var id)
            ? new FixtureId(id) : null;

    private void FillHandouts(OptionButton picker, Organization group)
    {
        var chosen = HandoutChoice(picker);
        picker.Clear();
        foreach (var date in _simulator.FanzineHandouts(group.Id))
        {
            var venue = date.HomeClubId == group.ClubId ? FanzineCopy("Home", "Дома") : FanzineCopy("Away", "Выезд");
            var paid = _simulator.MatchdayPlanFor(group.Id, date.Id) != null;
            var state = paid ? FanzineCopy("paid", "оплачено") : FanzineCopy("no booking", "нет брони");
            if (!paid && _simulator.CancelledMatchdayPlanFor(group.Id, date.Id) != null)
                state = FanzineCopy("cancelled", "отменено");
            picker.AddItem($"{OverviewDate(date.Date)} · {StandConditions.For(_world,date).KickoffHour:00}:00 · {venue} · {state}");
            picker.SetItemMetadata(picker.ItemCount - 1, date.Id.Value.ToString());
            if (chosen == date.Id) picker.Select(picker.ItemCount - 1);
        }
        picker.Disabled = picker.ItemCount == 0;
        if (picker.Disabled)
        {
            picker.AddItem(FanzineCopy("Archive only · no free fixture", "В подшивку · нет свободного матча"));
            picker.SetItemMetadata(0, "");
        }
    }

    private MatchdayPlan ReportSource(Organization group) => _world.MatchdayPlans
        .Where(p => p.OrganizationId == group.Id && p.Cost > 0 && p.Outcome is { Attendance: > 0 })
        .MaxBy(p => p.Outcome.ResolvedOn);

    private void DraftMatchReport(Organization group, LineEdit headline, TextEdit copy)
    {
        // Never overwrite player text. The source is a paid attendance
        // record, not a projection, a crowd study or a seat reservation.
        if (!string.IsNullOrWhiteSpace(copy.Text) || ReportSource(group) is not { Outcome: { } visit } plan) return;
        var match = _world.Fixtures.First(f => f.Id == plan.FixtureId);
        if (match.Result is not { } result) return;
        var home = plan.Venue == MatchdayVenue.Home;
        var caption = home ? FanzineCopy("From our stand", "С нашей трибуны") : FanzineCopy("Away diary", "Дневник выезда");
        if (string.IsNullOrWhiteSpace(headline.Text))
        {
            headline.Text = $"{caption} · {MatchDate(match.Date)}";
            headline.EmitSignal(LineEdit.SignalName.TextChanged, headline.Text);
        }
        var absent = visit.LeftBehind.Count;
        copy.Text = $"{FixtureLabel(match)}   {result.HomeGoals}–{result.AwayGoals}\n{MatchDate(match.Date)}\n\n" +
            FanzineCopy($"{group.Name} had {visit.Attendance} in the stand.",
                $"На трибуне от группы «{OrganizationName(group.Id)}» — {visit.Attendance} чел.") +
            (absent > 0 ? FanzineCopy($" Another {absent} could not join us.", $" Ещё {absent} чел. пропустили матч.") : "");
        copy.EmitSignal(TextEdit.SignalName.TextChanged);
        copy.GrabFocus();
    }
}
