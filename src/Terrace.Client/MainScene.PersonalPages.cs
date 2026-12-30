using Terrace.Application;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private ReadingDesk _journalDesk;
    private Control _journalRail;

    // Keep the print and every live caption independent. A long subject expands the binding.
    private VBoxContainer MemberPrint(BoxContainer parent, string id, Texture2D photo, string caption, string title,
        int height, int typeSize = 34, float ratio = 1f, bool gateFallback = true)
    {
        var lettering = Panel(parent, PaperStyle(Ink, Ink, 18, 12), ratio);
        var mount = lettering.GetParent<Control>();
        mount.Name = id;
        mount.CustomMinimumSize = new Vector2(0, height);
        // A missing sightline is not a request for the portrait contact sheet.
        // Show a labelled illustration and retain the ink panel without the kit.
        if(gateFallback && photo==null && TerraceKitArt.Photo("world_ground_gate") is { } generic)
        {
            photo=generic;
            caption+=BiographyText("   /   Illustration","   /   Иллюстрация");
            mount.SetMeta("illustration","world_ground_gate");
        }
        PrintPhoto(mount,photo,.46f,.43f);
        lettering.AddThemeConstantOverride("separation", 3);
        lettering.Alignment = BoxContainer.AlignmentMode.End;
        var line = BoldLabel(lettering, caption.ToUpper(UiCulture), 17, new Color("f6ce8e"));
        line.AddThemeFontOverride("font", _figureFont);
        var name = EditorialLabel(lettering, title, typeSize, Sheet);
        if (_displayFont != null) name.AddThemeFontOverride("font", TerraceDesign.BoldCondensed(_displayFont));
        foreach (var label in new[] { line, name })
        {
            label.AddThemeColorOverride("font_shadow_color", Ink);
            label.AddThemeConstantOverride("shadow_offset_y", 2);
        }
        return lettering;
    }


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
            var (_, city) = _world.VenueOf(game);
            OverviewLabel(row, AtlasCityLabel(city) + "   /   " + GroundName(game), 18, Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            SeasonLink(row, FixtureLabel(game), prefix + game.Id.Value, () => open(game.Id));
        }
    }

    private void JournalPages(PersonalCareer career, Character supporter, PassportView visits, FinancialTransaction[] payments,
        Control schedule,
        Control position, Control diary, string reopen)
    {
        var desk = _journalDesk = NewDesk(_careerMode, "journal", BiographyText("Journal", "Журнал"));
        // Keep all chapters and the real return button within reach even deep in the register.
        var body = _campaignScroll.GetParent();
        _journalRail = desk.Index.GetParent<Control>();
        _journalRail.Name = "journal-binding";
        _journalRail.Reparent(body.GetParent(), false);
        body.GetParent().MoveChild(_journalRail, body.GetIndex());
        _journalRail.Visible = _careerPanel.Visible;
        var duties = desk.Home.FindChild("career-duties", true, false) as FoldableContainer;
        var cash = (FoldableContainer)desk.Home.FindChild("career-cashbook", true, false);
        var identity = (FoldableContainer)desk.Home.FindChild("career-identity", true, false);
        var passport = (Control)desk.Home.FindChild("career-passport", true, false);
        PaperLink(desk, "career-path", "My story", "Мой путь", page =>
            BuildCareerPath(page, career, supporter, visits, payments));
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
                    PrintLine(log, MatchDate(task.Day) + "   /   " + DutyLabel(task.Kind) + " · " + OrganizationName(group.Id),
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
                CharacterName(supporter.Id), 248);
            BoldLabel(name, Money(_world.PersonalBalance(career.CharacterId)), 29, Sheet);
            var month = payments.Where(item => item.Date.Year == _world.CurrentDate.Year
                && item.Date.Month == _world.CurrentDate.Month).ToArray();
            var totals = DocumentSurface(cover, "receipt", Sheet);
            BoldLabel(totals, _world.CurrentDate.ToString("MMMM yyyy", UiCulture).ToUpper(UiCulture), 18, Burgundy);
            Rule(totals, Ink, 2);
            PrintLine(totals, BiographyText("In", "Поступления"), Money(month.Where(item => item.Amount > 0).Sum(item => item.Amount)));
            PrintLine(totals, BiographyText("Out", "Расходы"), Money(-month.Where(item => item.Amount < 0).Sum(item => item.Amount)));
            Rule(totals, RuleInk, 1);
            PrintLine(totals, BiographyText("Net", "Изменение"), Money(month.Sum(item => item.Amount)));
            UnfoldPaper(ColumnBody(row, 1.45f), cash);
        });
        PaperLink(desk, "travel-book", "Passport", "Паспорт", page =>
        {
            if (_programmeJump is { } serial)
            {
                _programmeJump = null;
                ProgrammeDesk(page,career,serial);
                return;
            }
            var holdings = Columns(page,8);
            var objects = ColumnBody(holdings,1);
            CollectionBrowser(objects,true);
            RoomLink(holdings,BiographyText("Programme fair","Ярмарка программок"),()=>OpenProgrammeFair())
                .Name="programme-market";
            PlacePaper(page, passport);
            FixtureSlips(page, _simulator.UpcomingPersonalFixtures(), "passport-plan-", id =>
            {
                _personalFixture = id;
                CloseReading();
                RefreshPersonalCareer();
                ReadPaper(_journalDesk, "day");
            });
        });
        if (career.Trips.Any(t => t.Result == PersonalTripResult.Attended && t.Cost > 0))
        {
            PaperLink(desk,"ticket-box","Ticket auction","Аукцион билетов",page => BuildTicketCharity(page,career,supporter));
            PaperLink(desk,"shirt-counter","Shirts","Футболки",page => BuildShirtCounter(page,career,supporter));
        }
        PaperLink(desk, "reporting", "Press", "Пресса", page =>
            BuildReporting(page,career,supporter,visits));
        PaperLink(desk, "city-life", "In town", "В городе", page =>
            BuildCityLife(page,career,supporter));
        PaperLink(desk, "sport", "Sport", "Спорт", page => BuildAmateurSport(page, career, supporter));
        PaperLink(desk, "membership", "Group and people", "Группа и люди", page =>
        {
            var club = _world.Clubs[_world.PrimaryClub(supporter.Id)];
            Frontispiece(page, "world_ground_gate", ClubTableName(club.Id), CharacterName(supporter.Id));
            PlacePaper(page, position);
        });
        PaperLink(desk, "personal-log", "Diary", "Дневник", page =>
        {
            var row = Columns(page);
            var cover = ColumnBody(row, .68f);
            Frontispiece(cover, "hq_native", BiographyText("Working diary", "Рабочий дневник"), CharacterName(supporter.Id), 290);
            var story = RoomLink(cover, BiographyText("Trace my story", "Мой путь"), () => ReadPaper(desk, "career-path"));
            story.Name = "diary-open-path";
            PlacePaper(row, diary, 1.6f);
        });
        PaperLink(desk, "annual", "Yearbook", "Ежегодник", page =>
            BuildYearbook(page,SupporterYearbook.ForCareer(_world,career.CharacterId)));
        PaperLink(desk, "personal-profile", "Profile", "Профиль", page => BuildSelfNotebook(page,identity,career));
        FitJournalIndex(desk);
        if (reopen != null) ReadPaper(desk, reopen);
    }
}
