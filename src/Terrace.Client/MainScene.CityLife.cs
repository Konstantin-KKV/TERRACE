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

    private string CityReplyText(CityVisit visit,HistoricalEvent reply)
    {
        if (reply.Type == CityVisit.Declined) return BiographyText("You left after the meeting.","Вы ушли после встречи.");
        return visit.Activity switch
        {
            CityActivity.PrintTable => BiographyText("You stayed for a volunteer shift at the print table.",
                "Вы остались помогать в печатной мастерской."),
            CityActivity.Training => BiographyText("You attended a logistics class after training.",
                "После тренировки вы сходили на занятие по логистике."),
            _ => BiographyText("You worked a group shift after the tour.",
                "После экскурсии вы отработали смену в мастерской группы.")
        };
    }

    private void ShowCityEncounter(VBoxContainer desk,CityVisit visit)
    {
        var host = _world.Characters[visit.Host].Name;
        var reply = _simulator.CityReply(visit);
        if (reply != null)
        {
            OverviewLabel(desk,CityReplyText(visit,reply),20,Burgundy).Name = "city-answer";
            return;
        }
        var offer = _simulator.CurrentCityInvitation();
        if (offer == null)
        {
            OverviewLabel(desk,BiographyText("The visit is over.","Встреча окончена."),19,Burgundy);
            return;
        }
        string question = visit.Activity switch
        {
            CityActivity.PrintTable => BiographyText("“We still have a stack to fold. Can you do a volunteer shift?”",
                "«У нас ещё целая стопка. Останешься помочь с фальцовкой?»"),
            CityActivity.Training => BiographyText("“There’s a logistics class after training. Want to come along?”",
                "«После тренировки занятие по логистике. Пойдём вместе?»"),
            _ => BiographyText("“We need a hand with the display mounts. Can you work a group shift?”",
                "«Надо помочь с креплениями для экспонатов. Выйдешь на смену в мастерской?»")
        };
        var exchange = Columns(desk,12);
        AddCareerPortrait(exchange,_world.Characters[visit.Host],100);
        var voice = ColumnBody(exchange);
        BoldLabel(voice,host,20,Burgundy).Name = "city-speaker";
        OverviewLabel(voice,question,21,Ink);
        var terms = BiographyText($"Stay · {offer.Hours}h",$"Остаться · {offer.Hours} ч");
        if (offer.Cost > 0) terms += BiographyText(" · fee "," · оплата ") + Money(offer.Cost);
        if (offer.Fatigue > 0) terms += BiographyText(" · health −"," · здоровье −") + offer.Fatigue;
        void Reply(bool stay) => RunCareerAction(() => CityReplyText(visit,_simulator.AnswerCityInvitation(offer,stay)),"read-city-life");
        var choices = Columns(desk,8);
        var agree = AddButton(choices,terms,() => Reply(true));
        agree.Name = "city-stay";
        agree.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        agree.SizeFlagsStretchRatio = 2f;
        var blocked = CareerRestrictionText(offer.Blocked);
        SetAvailability(agree,blocked);
        SeasonLink(choices,BiographyText("Leave","Уйти"),"city-leave",() => Reply(false));
        if (blocked != null) OverviewLabel(desk,blocked,18,Burgundy);
    }

    private void ReadLocalMeeting(CityVisit visit)
    {
        _storyOwner = _world.Career!.CharacterId;
        _storyFilter = StoryKind.All;
        _storySelection = visit.Meeting;
        ReadPaper(_journalDesk,"career-path");
    }

    private void BuildCityLife(VBoxContainer page,PersonalCareer career,Character supporter)
    {
        if (_personalReport is { } number)
        {
            PersonalReportShelf(page,number);
            return;
        }
        var city = supporter.Locality ?? _world.Clubs[supporter.ClubAffinity].City;
        var hosts = _simulator.CareerOrganizations().Where(o => _simulator.LocalityOf(o) == city && !_world.IsDissolved(o.Id)).ToList();
        var spread = Columns(page,9);
        var calendar = DocumentSurface(spread,"document",Sheet,1,16,14);
        var desk = DocumentSurface(spread,"fanzine",Newsprint,1.53f,17,14);
        var cash = _world.PersonalBalance(supporter.Id);
        var hours = _simulator.PersonalFreeHours(_world.CurrentDate);
        CareerKicker(calendar,BiographyText($"MY TOWN   /   {hours}h FREE   ·   {Money(cash)} IN HAND",
            $"МОЙ ГОРОД   /   СВОБОДНО {hours} Ч   ·   НА РУКАХ {Money(cash)}"),Burgundy);
        var cityHeader = Columns(calendar,8);
        EditorialLabel(cityHeader,AtlasCityLabel(city),34,Ink).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        RoomLink(cityHeader,BiographyText("Match reports","Протоколы"),
            ()=>OpenPersonalReport(Matchbook.First.Reports[0].Number)).Name="city-reports";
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
            if (career.IsPersonalMode && _simulator.PreviewHouseholdMove() is { } offer)
                RoomLink(calendar,MoveTitle(offer),()=>
                {
                    ReadPaper(_journalDesk,"day");
                    FocusCareer("move-terms");
                }).Name="city-move";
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
            void Show(int index,CharacterId? preferred = null)
            {
                ClearChildren(desk);
                var slot = dates[index];
                var date = preferred == null ? slot :
                    _simulator.PreviewCitySession(owner.Id,slot.Activity,slot.Day,preferred);
                var lastEntry = career.CityVisits?.LastOrDefault();
                var recent = lastEntry != null && lastEntry.On == date.Day && lastEntry.Group == date.Group &&
                    lastEntry.Activity == date.Activity ? lastEntry : null;
                var art = date.Activity switch
                {
                    CityActivity.Training => StandSectionProof.GroundPhoto(StandSectionProof.ForFixture(recent?.Venue ?? date.Venue)),
                    CityActivity.Exhibition => PhaseSixArt.Environment("gallery"),
                    _ => (recent == null ? date.Tenancy : recent.Tenancy) == null
                        ? TerraceKitArt.Photo("hq_native") : PhaseSixArt.Environment("meeting-room")
                };
                MemberPrint(desk,"local-activity",art,LongDate(date.Day) + "    /    " + owner.Name,
                    ActivityTitle(date.Activity),212,34);
                EditorialLabel(desk,FiledPlace(recent?.Place ?? date.Place),25,Ink);
                if (recent != null) ShowCityEncounter(desk,recent);
                else
                {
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
                        if (artifactName == null && _simulator.MuseumTicketsOf(owner.Id).FirstOrDefault(t => t.Id == first) is { } ticket)
                            artifactName = MuseumStubLabel(ticket);
                        if (artifactName != null) PrintLine(desk,BiographyText("On display","На выставке"),artifactName);
                    }
                    if (date.Host is { } person)
                    {
                        var regulars = date.Block == null && career.CityVisits is { Count: >= 2 }
                            ? _simulator.CityCircle(owner.Id,date.Activity,date.Day) : [];
                        var choices = regulars.Where(r => r.Person != slot.Host).Select(r => r.Person).ToList();
                        if (choices.Count > 0 && date.Day == _world.CurrentDate && slot.Host is { } firstHost)
                        {
                            choices.Insert(0,firstHost);
                            var hostsRow = Columns(desk,10);
                            var caption = BoldLabel(hostsRow,BiographyText("Whom to join","С кем заниматься"),18,Burgundy);
                            caption.AutowrapMode = TextServer.AutowrapMode.Off;
                            caption.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                            var pick = new OptionButton { Name = "city-regular", FitToLongestItem = false,
                                SizeFlagsHorizontal = SizeFlags.ExpandFill };
                            foreach (var candidate in choices)
                                pick.AddItem(_world.Characters[candidate].Name + (candidate == firstHost
                                    ? BiographyText("   ·   on duty","   ·   дежурит") : ""));
                            pick.Select(choices.IndexOf(person));
                            pick.ItemSelected += n => Show(index,n == 0 ? null : choices[(int)n]);
                            hostsRow.AddChild(pick);
                        }
                        else PrintLine(desk,BiographyText("Host","Ведущий"),_world.Characters[person].Name);
                        if (regulars.FirstOrDefault(r => r.Person == person) is { } regular)
                        {
                            var text = BiographyText($"Together {regular.Visits} times · Hosted {regular.Hosted} · Last on ",
                                $"Общих встреч {regular.Visits} · В роли ведущего {regular.Hosted} · Последняя ") +
                                MatchDate(regular.LastTogether.On);
                            SeasonLink(desk,text,"city-last-together",() => ReadLocalMeeting(regular.LastTogether));
                        }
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
                }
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
        SeasonLink(links,BiographyText("Meeting","Встреча"),"city-meeting",() => ReadLocalMeeting(last));
        SeasonLink(links,BiographyText("Receipt","Оплата") + "   −" + Money(CityVisit.Quote(last.Activity,last.Rate)),"city-payment",() =>
        {
            ReadPaper(_journalDesk,"personal-money");
            _showStoryPayment?.Invoke(last.Payment);
        });
    }
}
