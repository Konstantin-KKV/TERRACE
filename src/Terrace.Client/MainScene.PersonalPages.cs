using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Terrace.Core;

public partial class MainScene
{
    private ReadingDesk _journalDesk;

    private void FixtureSlips(Container parent, IEnumerable<Fixture> schedule, string prefix, Action<FixtureId> open)
    {
        var route = DocumentSurface(parent, "ticket", Sheet);
        EditorialLabel(route, BiographyText("Upcoming fixtures", "Ближайшие матчи"), 26, Ink);
        Rule(route, Ink, 2);
        var fixtures = schedule.OrderBy(item => item.Date).Take(3).ToArray();
        if (fixtures.Length == 0)
            OverviewLabel(route, BiographyText("No fixtures scheduled.", "Матчи пока не назначены."), 18, MutedInk);
        foreach (var game in fixtures)
        {
            var row = Columns(route);
            BoldLabel(row, MatchDate(game.Date), 18, Burgundy).AutowrapMode = TextServer.AutowrapMode.Off;
            var (ground, city) = _world.VenueOf(game);
            OverviewLabel(row, AtlasCityLabel(city) + "   /   " + ground, 18, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            SeasonLink(row, FixtureLabel(game), prefix + game.Id.Value, () => open(game.Id));
        }
    }

    private void JournalPages(PersonalCareer career, Character supporter, Control schedule,
        Control position, Control diary, string reopen)
    {
        var desk = _journalDesk = NewDesk(_careerMode, "journal", BiographyText("Journal", "Журнал"));
        var duties = desk.Home.FindChild("career-duties", true, false) as FoldableContainer;
        var cash = (FoldableContainer)desk.Home.FindChild("career-cashbook", true, false);
        var identity = (FoldableContainer)desk.Home.FindChild("career-identity", true, false);
        var passport = (Control)desk.Home.FindChild("career-passport", true, false);
        PaperLink(desk, "day", "Work and match", "Работа и матч", page =>
        {
            PlacePaper(page, schedule);
        });
        if (duties != null)
            PaperLink(desk, "duties", "Group duties", "Поручения", page =>
            {
                var file = DocumentSurface(page, "archive_folder", Sheet);
                UnfoldPaper(file, duties);
                if (!_careerDutiesOpen) duties.EmitSignal(FoldableContainer.SignalName.FoldingChanged, false);
                var log = DocumentSurface(page, "document", Sheet);
                EditorialLabel(log, BiographyText("Recent duties", "Последние поручения"), 24, Ink);
                Rule(log, Ink, 2);
                var count = 0;
                foreach (var task in career.Duties?.OrderByDescending(entry => entry.Day).Take(5) ?? [])
                {
                    if (!_world.Organizations.TryGetValue(task.Group, out var group)) continue;
                    PrintLine(log, MatchDate(task.Day) + "   /   " + DutyLabel(task.Kind) + " · " + group.Name,
                        task.Hours + BiographyText(" h", " ч"));
                    count++;
                }
                if (count == 0) OverviewLabel(log, BiographyText("Completed duties will appear here.", "Здесь появятся выполненные поручения."), 18, MutedInk);
                RoomLink(log, BiographyText("Check the working day", "Свериться с расписанием"), () => ReadPaper(desk, "day"));
            });
        PaperLink(desk, "personal-money", "Personal cashbook", "Личная касса", page =>
        {
            var row = Columns(page);
            var cover = ColumnBody(row, .7f);
            var name = Frontispiece(cover, "world_station_hall", BiographyText("Personal account", "Личный счёт"),
                supporter.Name, 248);
            BoldLabel(name, Money(_world.PersonalBalance(career.CharacterId)), 29, Sheet);
            UnfoldPaper(cover, identity);
            UnfoldPaper(DocumentSurface(row, "receipt", Sheet, 1.45f), cash);
        });
        PaperLink(desk, "travel-book", "Passport", "Паспорт", page =>
        {
            PlacePaper(page, passport);
            FixtureSlips(page, _simulator.UpcomingPersonalFixtures(), "passport-plan-", id =>
            {
                _personalFixture = id;
                CloseReading();
                RefreshPersonalCareer();
                ReadPaper(_journalDesk, "day");
            });
        });
        PaperLink(desk, "membership", "Group and people", "Группа и люди", page =>
        {
            var club = _world.Clubs[supporter.ClubAffinity];
            Frontispiece(page, "world_ground_gate", club.Name, supporter.Name);
            if (_careerGroup is { } id && _world.Organizations.TryGetValue(id, out var group)
                && group.Members.TryGetValue(supporter.Id, out var status) && WorldState.IsCurrentMember(status))
                GroupColours(page, group, "journal-knit", _world.Clubs[group.ClubId].Name);
            PlacePaper(page, position);
        });
        PaperLink(desk, "personal-log", "Diary", "Дневник", page =>
        {
            var row = Columns(page);
            var cover = ColumnBody(row, .68f);
            Frontispiece(cover, "hq_native", BiographyText("Working diary", "Рабочий дневник"), supporter.Name, 290);
            UnfoldPaper(cover, identity);
            PlacePaper(row, diary, 1.6f);
        });
        if (reopen != null) ReadPaper(desk, reopen);
    }
}
