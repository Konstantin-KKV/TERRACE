using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private VBoxContainer _bookShelf;
    private int? _bookNumber;
    private int? _personalReport;

    private void OpenPersonalReport(int? number)
    {
        _personalReport = number;
        ReadPaper(_journalDesk,"city-life");
    }

    private void PersonalReportShelf(VBoxContainer shelf, int number)
    {
        var row = Columns(shelf,8);
        RoomLink(row,BiographyText("← My town","← В городе"),()=>OpenPersonalReport(null),arrow:false).Name="book-return";
        var find = new LineEdit { Name="report-find",PlaceholderText=BiographyText("Find by club, city or report number",
            "Найти по клубу, городу или номеру протокола"),ClearButtonEnabled=true,MaxLength=100,
            SizeFlagsHorizontal=SizeFlags.ExpandFill };
        find.AccessibilityName = find.PlaceholderText;
        row.AddChild(find);
        var results = new VBoxContainer {Visible=false};
        shelf.AddChild(results);
        find.TextChanged += text =>
        {
            ClearChildren(results);
            var query = text.Trim();
            results.Visible=query.Length>0;
            if (!results.Visible) return;
            var reports = ReportSearch(s=>s.Contains(query,StringComparison.OrdinalIgnoreCase));
            foreach (var sheet in reports)
                RoomLink(results,$"{sheet.On:dd.MM.yyyy}   /   "+BookCaption(sheet),()=>OpenPersonalReport(sheet.Number))
                    .Name="personal-report-"+sheet.Number;
            if (reports.Length == 0) OverviewLabel(results,BiographyText("No matching reports","Протоколов не найдено"),18,TerraceDesign.Text);
        };
        find.TextSubmitted += _ =>
        {
            if (results.Visible && results.GetChildren().OfType<Button>().FirstOrDefault() is { } first)
                first.EmitSignal(BaseButton.SignalName.Pressed);
        };
        var body = new VBoxContainer {Name="personal-matchbook"};
        shelf.AddChild(body);
        ShowReport(body,number,OpenPersonalReport,true);
    }

    private string BookPlace(BookTown town) => BiographyText(town.Name,town.Ru);
    private string BookCaption(BookMatch report)
    {
        var book = Matchbook.First;
        var home = book.Team(report.Home);
        var away = book.Team(report.Away);
        return BiographyText($"{home.Name} – {away.Name}", $"{home.Ru} – {away.Ru}") +
            "   /   " + BookPlace(book.City(report.Venue)) + " · " + BiographyText(report.Ground, report.GroundRu);
    }

    private BookMatch[] ReportSearch(Func<string,bool> match)
    {
        var book = Matchbook.First;
        bool Names(BookTown city) => match(city.Local) || match(city.Alias) || match(city.Name) || match(city.Ru);
        return book.Reports.Where(r =>
        {
            var c = book.Team(r.Home);
            return Names(book.City(c.City)) || Names(book.City(r.Venue)) || match(r.Ground) || match(r.GroundRu)
                || match(c.Name) || match(c.Local) || match(c.Ru) || match(c.Association) || match(c.League)
                || match(BiographyText("Ukraine", "Украина")) || match("Україна") || match(r.Number.ToString());
        }).ToArray();
    }

    private void OpenMatchbook(int? number)
    {
        _bookNumber = number;
        _atlasFind.Text = "";
        FindAtlasPlaces("");
        ShowMatchbook();
        if (number == null) _atlasFind.GrabFocus();
        else _campaignScroll.EnsureControlVisible(_bookShelf);
    }

    private void ShowMatchbook()
    {
        ClearChildren(_bookShelf);
        _bookShelf.Visible = _bookNumber != null;
        if (_bookNumber is { } number) ShowReport(_bookShelf,number,OpenMatchbook,false);
    }

    private void ShowReport(VBoxContainer shelf, int number, Action<int?> open, bool personal)
    {
        var book = Matchbook.First;
        if (book.Sheet(number) is not { } match) return;
        var club = book.Team(match.Home);
        var origin = book.City(club.City);
        var venue = book.City(match.Venue);
        var region = book.Regions.Single(r => r.City == origin.Key);
        var spread = Columns(shelf,8);
        var left = DocumentSurface(spread,"document",Sheet,1.3f,18,14);
        var tabs = Columns(left,12);
        foreach (var sheet in book.Reports)
        {
            var team = book.Team(sheet.Home);
            var pick = RoomLink(tabs,$"{sheet.On:dd.MM.yyyy}  ·  "+BiographyText(team.Name,team.Ru),
                ()=>open(sheet.Number),arrow:false);
            pick.Name = "book-match-"+sheet.Number;
            pick.Disabled = sheet == match;
        }
        if (!personal) RoomLink(tabs,BiographyText("Close","Свернуть"),()=>open(null),arrow:false).Name = "book-close";
        Rule(left,Burgundy,2);
        var caption = EditorialLabel(left,BookCaption(match),25,Ink);
        caption.Name = "book-venue";
        DrawBookTowns(left,origin,venue);
        OverviewLabel(left,BiographyText("Club city   /   Host city     ·     GeoNames, CC BY 4.0     ·     City centres",
            "Город клуба   /   Место игры     ·     GeoNames, CC BY 4.0     ·     Центры городов"),16,MutedInk);
        var facts = OverviewLabel(left,
            $"{origin.Local}   /   {origin.Name}   /   {origin.Ru}     ·     {club.Local}   /   {club.Association}   /   {club.League} {club.Edition}" +
            BiographyText($"   listed {club.ListedOn:dd.MM.yyyy}",$"   в календаре от {club.ListedOn:dd.MM.yyyy}"),18,Ink);
        facts.Name = "book-town";
        var context = OverviewLabel(left, BiographyText(
            $"{region.Region} · Ukraine under UNGA ES-11/4 ({region.RecognisedOn:dd.MM.yyyy}). The UN reported Russian occupation of parts of the region in the period ending {region.ObservedOn:dd.MM.yyyy}. No current control line is shown.",
            $"{region.RegionRu} · Украина по резолюции ГА ООН ES-11/4 от {region.RecognisedOn:dd.MM.yyyy}. В отчёте ООН за период по {region.ObservedOn:dd.MM.yyyy} указана российская оккупация части области. Текущие границы контроля не показаны."),17,Ink);
        context.Name = "book-region";
        var right = DocumentSurface(spread,"receipt",Sheet,1f,18,14);
        BoldLabel(right, BiographyText($"UPL 2025/26   /   MATCH REPORT {number}",$"УПЛ 2025/26   /   ПРОТОКОЛ {number}"),18,Burgundy);
        PrintLine(right,BiographyText("Home club","Хозяева"),club.Local+" · "+origin.Local);
        PrintLine(right,BiographyText("Ground","Поле"),BiographyText(match.Ground,match.GroundRu)+" · "+venue.Local);
        Rule(right,Burgundy,2);
        OverviewLabel(right,BiographyText("An archived fixture. The club name alone does not tell you where a match was played.",
            "Архивная встреча. По названию клуба нельзя определить, где прошёл матч."),18,Ink);
        if (!personal || _world.Career is not { IsPersonalMode:true } career)
        {
            OverviewLabel(right,BiographyText("Open personal career to use the report in a logistics class.",
                "В личной карьере по этому протоколу можно пройти занятие по логистике."),18,Burgundy);
            return;
        }
        ShowVenueExercise(right,career,match);
    }

    private void DrawBookTowns(VBoxContainer parent, BookTown origin, BookTown venue)
    {
        var map = new Control { Name="book-plot",CustomMinimumSize=new Vector2(260,138),SizeFlagsHorizontal=SizeFlags.ExpandFill };
        parent.AddChild(map);
        map.AccessibilityName = BookPlace(origin)+" / "+BookPlace(venue);
        map.Draw += () =>
        {
            var w = map.Size.X;
            var h = map.Size.Y;
            map.DrawRect(new Rect2(0,0,w,h),Ink);
            // Local equirectangular projection near 49°N. The dashed chord
            // compares two city centres. No route, borders or venue coordinates.
            double east = Math.Cos(49*Math.PI/180);
            double scale = Math.Min((w-142)/(Math.Abs(origin.Longitude-venue.Longitude)*east),
                (h-64)/Math.Max(0.01,Math.Abs(origin.Latitude-venue.Latitude)));
            Vector2 Point(BookTown town) => new(w/2+(float)((town.Longitude-(origin.Longitude+venue.Longitude)/2)*scale*east),
                h/2-(float)((town.Latitude-(origin.Latitude+venue.Latitude)/2)*scale));
            var a = Point(origin);
            var b = Point(venue);
            for (float x=24; x<w; x+=48) map.DrawLine(new(x,0),new(x,h),new Color("ffffff14"));
            for (float y=20; y<h; y+=32) map.DrawLine(new(0,y),new(w,y),new Color("ffffff14"));
            map.DrawDashedLine(a,b,new Color("d7b676"),2,7);
            map.DrawRect(new Rect2(a-new Vector2(6,6),new Vector2(12,12)),Sheet);
            map.DrawCircle(b,7,new Color("f5bd53"));
            map.DrawString(_displayFont,a+new Vector2(-60,25),BookPlace(origin),HorizontalAlignment.Center,120,18,Sheet);
            map.DrawString(_displayFont,b+new Vector2(-60,-12),BookPlace(venue),HorizontalAlignment.Center,120,18,Sheet);
        };
        map.Resized += map.QueueRedraw;
    }

    private void ShowVenueExercise(VBoxContainer paper,PersonalCareer career,BookMatch match)
    {
        var step = career.EducationSessions+" / "+PersonalCareer.EducationTarget;
        var available = _simulator.PersonalFreeHours(_world.CurrentDate);
        var funds = Money(_world.PersonalBalance(career.CharacterId));
        var heading = BoldLabel(paper,BiographyText("Logistics · "+step,"Логистика · "+step),21,Ink);
        heading.Name = "book-progress";
        OverviewLabel(paper,BiographyText($"Free today · {available} h     /     Personal funds · {funds}",
            $"Свободно сегодня · {available} ч     /     Личные средства · {funds}"),17,Ink).Name="book-time";
        if (career.Activities.FirstOrDefault(a=>a.ReportNumber==match.Number) is { } past)
        {
            OverviewLabel(paper,BiographyText($"Filed {past.On:dd.MM.yyyy} · {past.Hours} h. Training only. Your passport has no new stamp.",
                $"Зачтено {past.On:dd.MM.yyyy} · {past.Hours} ч. Учебная задача. Отметка о посещении не выдаётся."),18,Burgundy).Name="book-filed";
            return;
        }
        var blocked = _simulator.PersonalActivityUnavailableReason(PersonalActionKind.Study);
        if (blocked != null)
        {
            OverviewLabel(paper,CareerRestrictionText(blocked),18,Burgundy).Name = "book-blocked";
            return;
        }
        var book = Matchbook.First;
        var towns = book.Places.OrderBy(t=>BookPlace(t),StringComparer.CurrentCulture).ToList();
        var menu = new OptionButton {Name="book-destination",SizeFlagsHorizontal=SizeFlags.ExpandFill};
        menu.AddItem(BiographyText("Which city hosted the game?","В каком городе прошёл матч?"),0);
        foreach (var town in towns) menu.AddItem(BookPlace(town),town.Key);
        menu.AccessibilityName = menu.GetItemText(0);
        paper.AddChild(menu);
        var (hours,cost) = CampaignSimulator.ActivityTerms(PersonalActionKind.Study);
        var note = OverviewLabel(paper,BiographyText("Takes one of your regular classes. Pay from personal funds.",
            "Заменяет одно обычное занятие. Оплата из личных средств."),17,Ink);
        note.Name="book-feedback";
        var practice = RoomLink(paper,BiographyText($"Study the report · {hours} h · {Money(cost)}",
            $"Разобрать протокол · {hours} ч · {Money(cost)}"),()=>RunCareerAction(()=>
        {
            _simulator.StudyMatchReport(match.Number,book.City(menu.GetSelectedId()).Id);
            return BiographyText("Logistics class recorded.","Занятие по логистике зачтено.");
        }));
        practice.Name="book-study";
        practice.Disabled=true;
        menu.ItemSelected += _ =>
        {
            practice.Disabled = menu.GetSelectedId()!=match.Venue;
            note.Text = practice.Disabled
                ? BiographyText("Check the ground in the referee’s report. No charge.","Проверьте поле в протоколе судьи. Деньги не списаны.")
                : BiographyText("The ground matches. This counts as one regular class.","Поле совпадает. Это одно из обычных занятий курса.");
        };
    }
}
