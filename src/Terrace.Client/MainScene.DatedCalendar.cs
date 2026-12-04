using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private FoldableContainer _weekBook;
    private VBoxContainer _weekRows;
    private Label _weekCaption;
    private DateOnly? _pinnedWeek;

    private sealed record CalendarLine(DateOnly On, string Title, FixtureId? Fixture = null, EventId? Record = null);

    private void BuildDatedCalendar(VBoxContainer world)
    {
        _weekBook = new FoldableContainer { Name = "dated-calendar", Folded = true,
            Title = FanzineCopy("The group's week book", "Недельник объединения") };
        world.AddChild(_weekBook);
        var page = new VBoxContainer();
        _weekBook.AddChild(page);
        var strip = new HFlowContainer();
        page.AddChild(strip);
        AddButton(strip, FanzineCopy("Previous week", "Предыдущая неделя"), () => StepCalendarWeek(-7));
        AddButton(strip, FanzineCopy("Today", "Сегодня"), () => { _pinnedWeek = null; RefreshDatedCalendar(); });
        AddButton(strip, FanzineCopy("Next week", "Следующая неделя"), () => StepCalendarWeek(7));
        _weekCaption = EditorialLabel(page, string.Empty, 25, Ink);
        _weekRows = new VBoxContainer { Name = "week-book-records" };
        page.AddChild(_weekRows);
        _weekBook.FoldingChanged += folded => { if (!folded) RefreshDatedCalendar(); };
    }

    private void StepCalendarWeek(int days)
    {
        var current = _pinnedWeek ?? _world.CurrentDate;
        _pinnedWeek = DateOnly.FromDayNumber(Math.Clamp(current.DayNumber + days, 0, DateOnly.MaxValue.DayNumber));
        RefreshDatedCalendar();
    }

    private void RefreshDatedCalendar()
    {
        if (_weekBook is null || _weekBook.Folded) return;
        var start = _pinnedWeek ?? _world.CurrentDate;
        var end = DateOnly.FromDayNumber(Math.Min(start.DayNumber + 6, DateOnly.MaxValue.DayNumber));
        var organization = GetSelectedOrganization();
        _weekCaption.Text = $"{MatchDate(start)} — {MatchDate(end)}";
        var entries = new List<CalendarLine>();
        bool InWeek(DateOnly date) => date >= start && date <= end;
        var plans = _world.MatchdayPlans.Where(plan => plan.OrganizationId == organization.Id)
            .ToLookup(plan => plan.FixtureId);
        foreach (var fixture in _world.Fixtures.Where(fixture => InWeek(fixture.Date)
            && _world.SupporterVenueOf(organization, fixture) is not null))
        {
            var title = FixtureLabel(fixture);
            foreach (var plan in plans[fixture.Id].Where(plan => plan.Venue == MatchdayVenue.Away))
                title += " · " + (plan.Cancellation is null ? OptionLabel(plan.OptionId) : FanzineCopy("trip cancelled", "выезд отменён"));
            entries.Add(new(fixture.Date, title, Fixture: fixture.Id));
        }
        foreach (var item in _world.CommunityEvents.Where(item => item.OrganizationId == organization.Id && InWeek(item.EventDate)))
            entries.Add(new(item.EventDate, item.Name + " · " + item.Venue, Record: item.Outcome?.HistoryId ?? item.SchedulingHistoryId));
        foreach (var work in _world.HeadquartersImprovements.Where(item => item.OrganizationId == organization.Id && InWeek(item.ReadyOn)
            && _world.HeadquartersImprovementStatusOn(item, item.ReadyOn) != HeadquartersImprovementStatus.EndedWithTenancy))
            entries.Add(new(work.ReadyOn, FanzineCopy("Room fit-out due", "Окончание работ в штабе"), Record: work.HistoryId));
        foreach (var item in _world.PolicyDisputes.Where(item => item.OrganizationId == organization.Id && InWeek(item.RaisedOn)))
            entries.Add(new(item.RaisedOn, PolicyTitle(item.PolicyId, item.Title), Record: item.RaisedHistoryId));

        ClearChildren(_weekRows);
        if (entries.Count == 0)
            OverviewLabel(_weekRows, FanzineCopy("No dated commitments this week.", "Дел с назначенной датой на эту неделю нет."), 19, MutedInk);
        foreach (var group in entries.OrderBy(item => item.On).ThenBy(item => item.Title, StringComparer.Ordinal).GroupBy(item => item.On))
        {
            Rule(_weekRows, RuleInk, 1);
            EditorialLabel(_weekRows, MatchDate(group.Key), 21, Burgundy);
            foreach (var item in group)
            {
                var link = RoomLink(_weekRows, item.Title, () =>
                {
                    if (item.Fixture is { } fixture) OpenMatchday(fixture);
                    else if (item.Record is { } record) OpenArchiveRecord(record);
                });
                link.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                link.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            }
        }
    }
}
