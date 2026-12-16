using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private OrganizationId? _cityHost;
    private DateOnly? _visitDate;
    private CityActivity? _townFilter;
    private string ActivityTitle(CityActivity kind) => kind switch
    {
        CityActivity.PrintTable => BiographyText("At the print table","За печатным столом"),
        CityActivity.Training => BiographyText("Supporters’ training","Тренировка болельщиков"),
        _ => BiographyText("Exhibition tour","Экскурсия по выставке")
    };

    private string CityReason(CityBlock block) => block switch
    {
        CityBlock.WrongCity => BiographyText("This meeting is outside your home town.","Встреча за пределами вашего города."),
        CityBlock.MembersOnly => BiographyText("Only members can visit the group collection.","В коллекцию допускают только участников группы."),
        CityBlock.NoExhibition => BiographyText("The group has no open exhibition.","У группы сейчас нет открытой выставки."),
        CityBlock.Fixture => BiographyText("Matchday. The hosts are unavailable.","День матча. Организаторы заняты."),
        CityBlock.Reserved => BiographyText("Another gathering is already scheduled.","На этот день уже назначена встреча."),
        CityBlock.Renovation => BiographyText("The work tables are being refitted.","Идёт переоборудование рабочих мест."),
        CityBlock.Full => BiographyText("All places are taken.","Мест не осталось."),
        CityBlock.NoHost => BiographyText("No local host is available.","Сегодня некому провести встречу."),
        CityBlock.Hours => BiographyText("Two free hours are needed.","Нужны два свободных часа."),
        CityBlock.Funds => BiographyText("Your personal funds fall short.","Не хватает личных средств."),
        CityBlock.AlreadyVisited => BiographyText("A visit is on your record for today.","Сегодня вы уже были на встрече."),
        CityBlock.AlreadyMet => BiographyText("You have already met today's host.","Сегодня вы уже встречались с ведущим."),
        CityBlock.Dissolved => BiographyText("The host group has closed.","Группа прекратила работу."),
        _ => BiographyText("Closed.","Закрыто.")
    };

    private string VisitTitle(CityVisit visit) =>
        ActivityTitle(visit.Activity) + "   /   " + FiledPlace(visit.Place) + "   ·   " + _world.Characters[visit.Host].Name;

    private void BuildCityLife(VBoxContainer page,PersonalCareer career,Character supporter)
    {
        var city = supporter.Locality ?? _world.Clubs[supporter.ClubAffinity].City;
        var hosts = _simulator.CareerOrganizations().Where(o => _simulator.LocalityOf(o) == city && !_world.IsDissolved(o.Id)).ToList();
        var spread = Columns(page,9);
        var calendar = DocumentSurface(spread,"document",Sheet,1,16,14);
        var desk = DocumentSurface(spread,"fanzine",Newsprint,1.53f,17,14);
        var cash = _world.PersonalBalance(supporter.Id);
        var hours = _simulator.PersonalFreeHours(_world.CurrentDate);
        CareerKicker(calendar,BiographyText($"MY TOWN   /   {hours}h FREE   ·   {Money(cash)} IN HAND",
            $"МОЙ ГОРОД   /   СВОБОДНО {hours} Ч   ·   НА РУКАХ {Money(cash)}"),Burgundy);
        EditorialLabel(calendar,AtlasCityLabel(city),34,Ink);
        Rule(calendar,Ink,2);
        if (hosts.Count == 0)
        {
            MemberPrint(desk,"local-activity",TerraceKitArt.Photo("world_station_hall"),supporter.Name,
                BiographyText("Club calendar","Календарь клуба"),212,34);
            FixtureSlips(desk,_simulator.UpcomingPersonalFixtures().Take(3),"city-fixture-",id =>
            {
                _personalFixture = id;
                CloseReading();
                RefreshPersonalCareer();
                ReadPaper(_journalDesk,"day");
            });
            OverviewLabel(calendar,BiographyText("No local group for your club has posted dates here.",
                "В городе нет расписания групп вашего клуба."),20,Ink);
        }
        else
        {
            var choose = new OptionButton { Name = "city-group", FitToLongestItem = false };
            foreach (var group in hosts) choose.AddItem(group.Name);
            calendar.AddChild(choose);
            var position = Math.Max(0,hosts.FindIndex(g => g.Id == (_cityHost ?? _careerGroup)));
            choose.Select(position);
            choose.ItemSelected += index =>
            {
                _cityHost = hosts[(int)index].Id;
                _visitDate = null;
                ReadPaper(_journalDesk,"city-life");
            };
            var owner = hosts[position];
            var filter = new OptionButton { Name = "city-type", FitToLongestItem = false };
            filter.AddItem(BiographyText("All activities","Все встречи"));
            foreach (var kind in Enum.GetValues<CityActivity>()) filter.AddItem(ActivityTitle(kind));
            filter.Select(_townFilter is { } selectedKind ? (int)selectedKind + 1 : 0);
            calendar.AddChild(filter);
            filter.ItemSelected += index =>
            {
                _townFilter = index == 0 ? null : (CityActivity)(index - 1);
                _visitDate = null;
                ReadPaper(_journalDesk,"city-life");
            };
            var dates = _simulator.CityCalendar(owner.Id,14).Where(d => _townFilter == null || d.Activity == _townFilter).ToList();
            var list = NewList(Math.Max(92,dates.Count * 39 + 10));
            StyleRegisterIndex(list);
            list.Name = "city-calendar";
            calendar.AddChild(list);
            foreach (var row in dates)
            {
                string status = row.Day == _world.CurrentDate ? BiographyText("TODAY","СЕГОДНЯ") : row.Day.ToString("dd.MM",UiCulture);
                var line = status + "    /    " + ActivityTitle(row.Activity);
                var item = list.AddItem(line);
                list.SetItemTooltip(item,line + "  ·  " + (row.Block is { } why ? CityReason(why) : FiledPlace(row.Place)));
            }
            OverviewLabel(calendar,BiographyText("Next two weeks. Seats and costs are checked again at the door.",
                "Ближайшие две недели. Места и стоимость проверяем в день встречи."),17,MutedInk);
            void Show(int index)
            {
                ClearChildren(desk);
                var date = dates[index];
                var art = date.Activity switch
                {
                    CityActivity.Training => StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(date.Venue)),
                    CityActivity.Exhibition => PhaseSixArt.Environment("gallery"),
                    _ => date.Tenancy == null ? TerraceKitArt.Photo("hq_native") : PhaseSixArt.Environment("meeting-room")
                };
                MemberPrint(desk,"local-activity",art,LongDate(date.Day) + "    /    " + owner.Name,
                    ActivityTitle(date.Activity),212,34);
                EditorialLabel(desk,FiledPlace(date.Place),25,Ink);
                var terms = date.Activity switch
                {
                    CityActivity.PrintTable => BiographyText("Fold and stitch a sample issue. Practice counts once a week. Supplies",
                        "Сложите и сшейте пробный выпуск. Практика засчитывается раз в неделю. Материалы"),
                    CityActivity.Training => BiographyText("Meet a supporter at the training court beside the ground. Court hire",
                        "Познакомьтесь с болельщиком на площадке у стадиона. Доля аренды"),
                    _ => BiographyText("Meet the host of the group's current exhibition. Programme",
                        "Встретьтесь с ведущим действующей выставки группы. Программка")
                };
                OverviewLabel(desk,terms + " · " + Money(date.Cost),19,Ink);
                Rule(desk,RuleInk,1);
                if (date.Activity == CityActivity.PrintTable)
                {
                    var practice = _simulator.CareerPractice();
                    PrintLine(desk,BiographyText("Workshop weeks","Недель практики"),practice.HasWorkshopRoutine
                        ? BiographyText("Experienced","Есть опыт")
                        : $"{practice.WorkshopWeeks} / {PersonalPractice.WorkshopWeekTarget}");
                }
                if (date.Activity == CityActivity.Exhibition && date.Venue is { } show &&
                    _simulator.MuseumExhibitionsOf(owner.Id).FirstOrDefault(e => e.Id.Value == show) is { } current)
                {
                    var first = current.ArtifactIds.First();
                    var artifactName = _world.Banners.FirstOrDefault(b => b.Id.Value == first)?.Name ??
                        _world.Collectibles.FirstOrDefault(c => c.Id.Value == first)?.Name;
                    if (artifactName != null) PrintLine(desk,BiographyText("On display","На выставке"),artifactName);
                }
                if (date.Host is { } person)
                {
                    PrintLine(desk,BiographyText("Host","Ведущий"),_world.Characters[person].Name);
                    PrintLine(desk,BiographyText("Places remaining","Свободно мест"),
                        $"{date.Capacity - date.Crew.Count} / {date.Capacity}");
                }
                var reason = date.Block is { } blocked ? CityReason(blocked) :
                    date.Day > _world.CurrentDate ? BiographyText("Come back on the day.","Приходите в день встречи.") : null;
                if (reason != null) OverviewLabel(desk,reason,18,Burgundy).Name = "city-reason";
                var label = BiographyText("Attend · 2h · personal expense ","Прийти · 2 ч · из личных средств ") + Money(date.Cost);
                var visit = AddButton(desk,label,() => RunCareerAction(() =>
                {
                    var recorded = _simulator.AttendCitySession(date);
                    _cityHost = owner.Id;
                    _visitDate = null;
                    return VisitTitle(recorded);
                },"read-city-life"));
                visit.Name = "city-attend";
                SetAvailability(visit,reason);
                if (_simulator.UpcomingPersonalFixtures().FirstOrDefault() is { } game &&
                    game.Date.DayNumber - _world.CurrentDate.DayNumber < 14)
                    SeasonLink(desk,MatchDate(game.Date) + "   /   " + FixtureLabel(game),"city-next-match",() =>
                    {
                        _personalFixture = game.Id;
                        CloseReading();
                        RefreshPersonalCareer();
                        ReadPaper(_journalDesk,"day");
                    });
            }
            if (dates.Count > 0)
            {
                int selected = Math.Max(0,dates.FindIndex(d => d.Day == _visitDate));
                list.ItemSelected += n => { _visitDate = dates[(int)n].Day; Show((int)n); };
                list.Select(selected);
                Show(selected);
            }
        }
        if (career.CityVisits is not { Count: > 0 } visits) return;
        Rule(calendar,Ink,2);
        var last = visits[^1];
        BoldLabel(calendar,LongDate(last.On) + "   /   " + ActivityTitle(last.Activity),18,Burgundy).Name = "city-recent";
        OverviewLabel(calendar,FiledPlace(last.Place) + "  ·  " + _world.Characters[last.Host].Name,18,Ink);
        var links = Columns(calendar,8);
        SeasonLink(links,BiographyText("Meeting","Встреча"),"city-meeting",() =>
        {
            _storyOwner = career.CharacterId;
            _storyFilter = StoryKind.All;
            _storySelection = last.Meeting;
            ReadPaper(_journalDesk,"career-path");
        });
        SeasonLink(links,BiographyText("Receipt","Оплата") + "   −" + Money(CityVisit.Quote(last.Activity,last.Rate)),"city-payment",() =>
        {
            ReadPaper(_journalDesk,"personal-money");
            _showStoryPayment?.Invoke(last.Payment);
        });
    }
}
