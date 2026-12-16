using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using Terrace.Application;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string AwardTitle(Distinction category) => category switch
    {
        Distinction.Display => BiographyText("Complete displays","Полные перформансы"),
        Distinction.Community => BiographyText("Community projects","Общие дела"),
        Distinction.Sport => BiographyText("Best tournament finish","Лучшее место на турнире"),
        Distinction.Voices => BiographyText("Coordinated songs","Слаженное пение"),
        Distinction.Travel => BiographyText("Away attendance","Выезды"),
        Distinction.Service => BiographyText("Days on the team","Работа в команде"),
        Distinction.Creator => BiographyText("Designs on show","Авторы на трибуне"),
        Distinction.Archive => BiographyText("Restored banners raised","Возвращённые баннеры"),
        _ => BiographyText("Issues distributed","Разданные выпуски")
    };

    private string AwardSource(Citation item)
    {
        if (_world.ChantPlans.Find(c => c.Outcome?.HistoryId == item.Source) is { } song)
            return ChantName(song.MotifId,song.MotifName);
        if (_world.Choreographies.Find(c => c.Outcome?.HistoryId == item.Source) is { } display)
            return LayoutName(display.LayoutId,display.LayoutLabel);
        if (_world.CommunityEvents.Find(c => c.Outcome?.HistoryId == item.Source) is { } e &&
            e.Name == CommunityEventCatalog.Find(e.Kind).Name) return CommunityEventName(e.Kind);
        return item.Title;
    }

    private void BuildYearbook(VBoxContainer page,SupporterYearbook book)
    {
        ClearChildren(page);
        var owner = book.Personal ? _world.Characters[_world.Career.CharacterId].Name : GetSelectedOrganization().Name;
        // Reuse the journal's visibility boundary when picking a private highlight.
        var milestones = book.Personal ? PersonalStory(_world.Career).Where(e =>
            e.Commitment != null || e.Duty != null || e.Visit != null || e.Event?.Type == PressBook.Issued ||
            e.Event?.Type == "PersonalShiftChanged").GroupBy(e => e.Date.Year).ToDictionary(g => g.Key,g =>
            g.OrderByDescending(e => e.Commitment != null || e.Duty != null)
                .ThenByDescending(e => e.Event?.Type == PressBook.Issued).ThenByDescending(e => e.Date).First()) : null;
        var years = book.Years;
        var year = years.First();
        var comparison = years.Count > 1 ? years[1] : year;
        var scope = HonoursScope.Local;
        var spread = Columns(page,10);
        var sheet = DocumentSurface(spread,"fanzine",Sheet,1.35f,17,14);
        var margin = DocumentSurface(spread,"receipt",Newsprint,1f,16,14);
        var mast = Columns(sheet,12);
        EditorialLabel(mast,BiographyText("From the terraces","Итоги трибун"),34,Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var picker = new OptionButton { Name = "honours-year" };
        foreach (var season in years) picker.AddItem(season.ToString());
        mast.AddChild(picker);
        var scopes = new HFlowContainer();
        sheet.AddChild(scopes);
        var stage = ColumnBody(sheet);
        var details = ColumnBody(margin);

        void Refresh()
        {
            ClearChildren(stage);
            ClearChildren(details);
            var sheetYear = book.Review(year);
            var closed = year < _world.CurrentDate.Year;
            var previous = comparison == year ? null : book.Review(comparison);
            var rows = book.Edition(year,scope);
            foreach (var tool in scopes.GetChildren().OfType<Button>())
                tool.SetPressedNoSignal(tool.Name.ToString() == "honours-" + scope);
            CareerKicker(stage,(closed ? BiographyText("AWARDS","НАГРАДЫ") : BiographyText("NOMINATIONS","НОМИНАЦИИ")) +
                "    /    " + year + "    ·    " + (closed ? BiographyText("Year closed","Год завершён")
                    : BiographyText("Final after 31 December","Итог после 31 декабря")),Burgundy);
            Rule(stage,Ink,2);
            if (book.Personal && scope == HonoursScope.Local) AnnualPractice(stage,year);
            if (rows.Count == 0)
            {
                MemberPrint(stage,"year-blank",TerraceKitArt.Photo("world_ground_gate"),year.ToString(),
                    BiographyText("No nominations","Без номинаций"),175);
                OverviewLabel(stage,scope == HonoursScope.Members
                    ? BiographyText("Away trips, completed projects, work shown or distributed under a name and restored banners count here.",
                        "Здесь учитываются выезды, завершённые дела, показанные или розданные авторские работы и возвращённые баннеры.")
                    : BiographyText("Only completed displays, coordinated songs and successful community or sports events qualify.",
                        "Учитываем полные перформансы, слаженное пение и состоявшиеся встречи и турниры."),19,Ink);
            }
            else
            {
                var index = NewList(Math.Min(224,Math.Max(63,rows.Count * 38 + 12)));
                index.Name = "honours-index";
                StyleRegisterIndex(index);
                stage.AddChild(index);
                foreach (var row in rows)
                {
                    var name = row.Contributor is { } person ? _world.Characters[person].Name : _world.Organizations[row.Group].Name;
                    var status = row.Awarded ? BiographyText("Winner","Лауреат") : BiographyText("Nominee","Номинант");
                    var line = $"{status}   /   {AwardTitle(row.Category)}   ·   {name}";
                    int ordinal = index.AddItem(line);
                    index.SetItemTooltip(ordinal,line);
                }
                var exhibit = ColumnBody(stage);
                void Inspect(int position,int number)
                {
                    ClearChildren(exhibit);
                    var candidate = rows[position];
                    var proof = candidate.Evidence[number];
                    var fixture = _world.Fixtures.FirstOrDefault(g => g.Id == proof.Fixture);
                    var art = fixture == null ? TerraceKitArt.Photo("hq_native") :
                        StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(_world.GroundIdOf(fixture)?.Value));
                    var title = AwardSource(proof);
                    MemberPrint(exhibit,"honours-proof",art,LongDate(proof.Day) + "   /   " + AwardTitle(candidate.Category),
                        string.IsNullOrEmpty(title) && fixture != null ? FixtureLabel(fixture) : title,174,30);
                    var metric = candidate.Category == Distinction.Sport
                        ? BiographyText($"Best place · {5 - candidate.Merit} of 4",$"Лучшее место · {5 - candidate.Merit} из 4")
                        : BiographyText($"Distinct days · {candidate.Merit}",$"Дней участия · {candidate.Merit}");
                    BoldLabel(exhibit,metric + "   /   " + BiographyText($"Earlier wins · {candidate.PreviousWins}",
                        $"Побед прежде · {candidate.PreviousWins}"),18,Burgundy).Name = "honours-score";
                    if (fixture != null && !string.IsNullOrEmpty(title))
                        OverviewLabel(exhibit,FixtureLabel(fixture),18,Ink);
                    if (scope == HonoursScope.International)
                        OverviewLabel(exhibit,BiographyText("A category needs projects from two countries for an award.",
                            "Для награды в номинации нужны проекты хотя бы из двух стран."),17,MutedInk);
                    var evidence = Columns(exhibit,12);
                    if (candidate.Evidence.Count > 1)
                    {
                        var select = new OptionButton { Name = "honours-sources" };
                        foreach (var source in candidate.Evidence) select.AddItem(LongDate(source.Day));
                        select.Select(number);
                        select.ItemSelected += n => Inspect(position,(int)n);
                        evidence.AddChild(select);
                    }
                    if (!book.Personal)
                    {
                        var source = SeasonLink(evidence,BiographyText("Read the record","Читать запись"),"honours-record",
                            () => OpenArchiveRecord(proof.Source));
                        source.SetMeta("source",proof.Source.Value.ToString());
                    }
                    else if (fixture != null && _simulator.HasAttended(_world.Career.CharacterId,fixture.Id))
                        SeasonLink(evidence,BiographyText("My stamp","Мой штамп"),"honours-stamp",() =>
                        {
                            ReadPaper(_journalDesk,"travel-book");
                            _showStoryStamp?.Invoke(fixture.Id);
                        });
                    if (scope == HonoursScope.Members && candidate.Contributor is { } member)
                        MemberServiceTrail(exhibit,candidate.Group,member,sheetYear.Through);
                }
                index.ItemSelected += i => Inspect((int)i,0);
                index.Select(0);
                Inspect(0,0);
            }

            EditorialLabel(details,owner,27,Ink);
            OverviewLabel(details,LongDate(sheetYear.From) + " — " + LongDate(sheetYear.Through),18,Burgundy);
            var compare = Columns(details);
            BoldLabel(compare,years.Count > 1 ? BiographyText("Compare with","Сравнить с") : BiographyText("Coverage","Период"),17,Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            if (years.Count > 1)
            {
                var other = new OptionButton { Name = "honours-reference" };
                var alternatives = years.Where(y => y != year).ToArray();
                foreach (var season in alternatives) other.AddItem(season.ToString());
                other.Select(Array.IndexOf(alternatives,comparison));
                other.ItemSelected += i => { comparison = alternatives[(int)i]; Refresh(); };
                compare.AddChild(other);
            }
            else BoldLabel(compare,BiographyText("First year","Первый год"),17,MutedInk).AutowrapMode = TextServer.AutowrapMode.Off;
            if (previous != null && (!sheetYear.FullYear || !previous.FullYear))
                OverviewLabel(details,BiographyText("Partial year in this comparison. Totals cover recorded days only.",
                    "Есть неполный год. Сравниваются только записанные дни."),17,MutedInk);
            Rule(details,Ink,2);
            void Stat(string label,Func<YearFigures,string> field)
            {
                PrintLine(details,label,field(sheetYear) + (previous == null ? "" : "    /    " + field(previous)));
            }
            Stat(BiographyText("Calendar year","Календарный год"),v => v.From.Year.ToString());
            Stat(BiographyText("Visits · away","Матчи · выезды"),v => $"{v.Visits} · {v.Away}");
            Stat(BiographyText("Completed projects","Завершено дел"),v => v.Projects.ToString());
            Stat(BiographyText("Published","Публикации"),v => v.Publications.ToString());
            if (book.Personal)
            {
                Stat(BiographyText("Group duties","Поручения"),v => v.Duties.ToString());
                Stat(BiographyText("Personal commitments","Дела с другими"),v => v.Contacts.ToString());
            }
            else
            {
                Stat(BiographyText("Admissions · away departures","Приём · уход после выездов"),v => $"{v.Admissions} · {v.Departures}");
                Stat(BiographyText("Leadership and role changes","Смена лидеров и ролей"),v => v.Duties.ToString());
            }
            Rule(details,RuleInk,1);
            Stat(BiographyText("Money in","Приход"),v => v.Income == 0 ? "0" : "+" + Money(v.Income));
            Stat(BiographyText("Money out","Расход"),v => v.Expenses == 0 ? "0" : "−" + Money(v.Expenses));
            CareerKicker(details,BiographyText("PUBLIC PROJECTS","ОТКРЫТЫЕ ПРОЕКТЫ"),Burgundy);
            Stat(BiographyText("At the club","У клуба"),v => v.ClubProjects.ToString());
            Stat(AtlasCityLabel(book.Locality),v => v.LocalProjects.ToString());
            if (book.Country != null) Stat(_russian && book.Country == "Russia" ? "Россия" : book.Country,v => v.CountryProjects.ToString());
            Rule(details,Ink,2);
            if (book.Personal)
            {
                if (book.Correspondence(year) is { } review)
                {
                    if (review.Highlight is { } fixture && review.Day is { } date)
                    {
                        var headline = BiographyText($"Board posts · {review.Shared}    Letters · {review.Letters}",
                            $"Записи на доске · {review.Shared}    Письма · {review.Letters}");
                        var clipping = SeasonLink(details,headline + "    /    " + MatchDate(date),"honours-clipping",() =>
                        {
                            SelectReporter(_world.Career);
                            _pressFixture = fixture;
                            ReadPaper(_journalDesk,"reporting");
                        });
                        clipping.SetMeta("source",review.Source.Value.Value.ToString());
                    }
                    if (review.Issue != null)
                        OverviewLabel(details,BiographyText($"Copies handed out · {review.HandedOut}. Most read · {review.MostRead} ({review.Readers}).",
                            $"Роздано · {review.HandedOut}. Больше всего читателей · {review.MostRead} ({review.Readers})."),18,Ink);
                }
                var highlight = milestones.GetValueOrDefault(year);
                var caption = highlight == null ? BiographyText("My story","Мой путь") :
                    MatchDate(highlight.Date) + "   /   " + highlight.Heading;
                SeasonLink(details,caption,"honours-story",() =>
                {
                    _storyOwner = _world.Career.CharacterId;
                    _storyFilter = StoryKind.All;
                    _storySelection = highlight?.Id;
                    ReadPaper(_journalDesk,"career-path");
                });
            }
            else
            {
                var group = GetSelectedOrganization().Id;
                var decision = _world.History.LastOrDefault(h => h.Date.Year == year &&
                    h.Type is "LeadershipSuccession" or "PolicySettled" or "OrganizationSplit" &&
                    h.RelatedEntityIds.Contains(group.Value) && _simulator.IsHistoryVisibleTo(h,group));
                if (decision != null)
                    SeasonLink(details,MatchDate(decision.Date) + "   /   " + ArchiveKind(decision.Type),
                        "honours-decision",() => OpenArchiveRecord(decision.Id));
                RoomLink(details,BiographyText("League and finances","Лига и касса"),() => OpenAccounts("comparison"));
            }
        }
        foreach (var option in book.Scopes)
        {
            var name = option switch
            {
                HonoursScope.Local => AtlasCityLabel(book.Locality),
                HonoursScope.National => BiographyText("National","Страна"),
                HonoursScope.International => BiographyText("International","Мир"),
                _ => BiographyText("Members only","Внутри группы")
            };
            var button = AddButton(scopes,name,() => { scope = option; Refresh(); });
            button.ToggleMode = true;
            button.Name = "honours-" + option;
        }
        picker.ItemSelected += i =>
        {
            year = years[(int)i];
            if (comparison == year) comparison = years.FirstOrDefault(y => y != year,year);
            Refresh();
        };
        Refresh();
    }
}
