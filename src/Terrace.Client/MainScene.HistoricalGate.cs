using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string GuestHeading(GuestTicket ticket,bool settled)
    {
        var match=GuestMatch.Find(ticket.Number)!;
        var state=(!settled ? null : ticket.Result?.Entry) switch
        {
            GuestEntry.Present=>BiographyText("Attended","На трибуне"),
            GuestEntry.Away=>BiographyText("Departure missed after move","После переезда не поехали"),
            GuestEntry.Health=>BiographyText("Missed through illness","Пропуск по здоровью"),
            GuestEntry.Busy=>BiographyText("Commitment conflict","Пересечение планов"),
            _=>BiographyText("Journey paid","Проезд оплачен")
        };
        return BiographyText(match.City,match.CityRu)+" · "+MatchDate(match.Day)+" · "+state;
    }

    private void GuestCalendar(VBoxContainer shelf,PersonalCareer career,int number)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var now=_world.CurrentDate;
        var notices=GuestMatch.Edition.Where(e=>e.Day<HistoricalGate.Extension || now>=new DateOnly(2026,9,22)).ToArray();
        var match=notices.FirstOrDefault(e=>e.Number==number) ??
            notices.FirstOrDefault(e=>e.Day>=now) ?? notices.Last();
        var row=new HFlowContainer();
        shelf.AddChild(row);
        RoomLink(row,T("← My town","← В городе"),()=>OpenPersonalReport(null),false).Name="guest-back";
        foreach(var item in notices)
        {
            var date=RoomLink(row,$"{item.Day:dd.MM} · "+T(item.City,item.CityRu),()=>OpenPersonalReport(-item.Number),false);
            date.Name="guest-date-"+item.Number;
            StyleIndexEntry(date,item==match);
        }
        var pages=Columns(shelf,10);
        var left=DocumentSurface(pages,"document",Sheet,1,16,12);
        var right=DocumentSurface(pages,"receipt",Sheet,1,16,12);
        var tournament=match.Gate.Stage switch
        {
            RussianStage.CupFinal=>T("Cup final","Финал Кубка России"),
            RussianStage.CupRound=>T("Cup · group stage","Кубок России · групповой этап"),
            RussianStage.League=>T("Premier League","Премьер-лига"),
            _=>T("Super Cup","Суперкубок России")
        };
        CareerKicker(left,T("RUSSIA   /   MEN   ·   ","РОССИЯ   /   МУЖЧИНЫ   ·   ")+tournament,Burgundy);
        EditorialLabel(left,T(match.Match,match.MatchRu),29,Ink).Name="guest-match";
        OverviewLabel(left,LongDate(match.Day)+" · "+T(match.Ground,match.GroundRu),18,Ink);
        Rule(left,Burgundy,1);
        var finding=match.Gate.Finding();
        var terms=finding switch
        {
            AdmissionFinding.Required=>T("Fan ID required","Карта болельщика нужна"),
            AdmissionFinding.OutsideList=>T("Fan ID not required","Карта болельщика не нужна"),
            _=>T("Scope unverified","Требования не подтверждены")
        };
        BoldLabel(left,terms,22,Burgundy).Name="guest-rule";
        var basis=match.Gate.Stage switch
        {
            RussianStage.CupRound when match.Day>=HistoricalGate.Extension=>
                T("From 1 October · this ground also hosts league games.","С 1 октября · этот стадион принимает и матчи чемпионата."),
            RussianStage.CupRound=>T("In August the Cup rule covered only the final.","В августе карта требовалась только на финале Кубка."),
            RussianStage.CupFinal=>T("The final was covered before October.","На финал карта требовалась и до октября."),
            RussianStage.League=>T("Championship match at a Premier League ground.","Матч чемпионата на стадионе Премьер-лиги."),
            _=>T("Super Cup added in 2025.","Суперкубок включён в перечень в 2025 году.")
        };
        OverviewLabel(left,basis,18,Ink);
        OverviewLabel(left,T("Historical notices · orders 1694-р, 1304-р","Архив объявлений · распоряжения 1694-р, 1304-р")+
            (match.Day>=HistoricalGate.Extension?", 2601-р":""),16,Ink);
        var source=new Uri(match.Notice).Host.Replace("www.","");
        OverviewLabel(left,T("Match notice · ","Объявление · ")+source,16,Ink);
        var receipt=career.GuestTickets?.Find(e=>e.Number==match.Number);
        var route=match.Journey==0 ? T("Moscow","Москва") : T("Moscow → ","Москва → ")+T(match.City,match.CityRu);
        MemberPrint(right,"guest-itinerary",TerraceKitArt.Photo(receipt?.Result?.Entry==GuestEntry.Present
            ? "world_ground_gate" : "world_station_platform"),T("Personal diary","Личный дневник")+"   /   "+MatchDate(match.Day),
            route,147,29);
        OverviewLabel(right,T("The journey and registration are simulated. No personal data or real ticket.",
            "Поездка и регистрация игровые. Личные данные не нужны. Реальные билеты не продаются."),17,Ink);
        if(receipt is {} paid)
        {
            BoldLabel(right,GuestHeading(paid,true),19,Burgundy).Name="guest-status";
            OverviewLabel(right,T("Personal funds · ","Из личных средств · ")+Money(match.Journey)+
                "  /  "+MatchDate(paid.On)+"  ·  "+(paid.Card==null?T("No card used","Без карты"):T("Card checked","Карта проверена")),18,Ink);
            return;
        }
        var quote=_simulator.GuestJourney(match.Number);
        if(quote.Block==GuestBlock.Date)
        {
            OverviewLabel(right,now>=match.Day ? T("Archive only · this match is past.","Матч прошёл. В архиве остались условия входа.") :
                T("Plan the journey 2 to 21 days ahead.","Планируйте поездку за 2–21 день."),18,Ink);
            return;
        }
        if(finding==AdmissionFinding.Required && career.GuestCard is {} card)
            BoldLabel(right,T("Card on file · ","Карта оформлена · ")+MatchDate(card.On),17,Burgundy).Name="guest-card";
        var leftHours=_simulator.PersonalFreeHours(match.Day);
        OverviewLabel(right,T($"Journey {Money(match.Journey)} · balance {Money(_world.PersonalBalance(career.CharacterId))} · {GuestTicket.Hours} h on matchday, {leftHours} available.",
            $"Проезд {Money(match.Journey)} · на руках {Money(_world.PersonalBalance(career.CharacterId))} · в день матча нужно {GuestTicket.Hours} ч, доступно {leftHours}."),18,Ink);
        OverviewLabel(right,T("The fare is lost if work, a move or illness prevents travel.",
            "При пропуске из-за работы, переезда или болезни плата за проезд не вернётся."),17,Ink);
        if(quote.Block==GuestBlock.Card)
        {
            var register=RoomLink(right,T("Register in game · 1 h","Оформить в игре · 1 ч"),()=>RunCareerAction(()=>
            {
                _simulator.RegisterGuestCard();
                return T("Registration recorded.","Карта оформлена.");
            }));
            register.Name="guest-register";
            register.Disabled=_simulator.GuestRegistrationBlock()!=null;
            if(register.Disabled) OverviewLabel(right,T("Free up an hour today.","Нужен час сегодня."),17,Burgundy);
        }
        else if(quote.Block is {} block)
            OverviewLabel(right,block switch
            {
                GuestBlock.Conflict=>T("Another outing is booked.","На эту дату уже есть планы."),
                GuestBlock.Location=>T("Departure from Moscow only.","Выезд только из Москвы."),
                GuestBlock.Hours=>T("Check your work schedule.","Проверьте рабочий график."),
                GuestBlock.Cash=>T("Personal funds are short.","Не хватает личных средств."),
                GuestBlock.Health=>T("Recover before travelling.","Перед поездкой нужен отдых."),
                _=>T("Check the admission notice.","Уточните правила входа.")
            },18,Burgundy).Name="guest-block";
        else
            RoomLink(right,T("Pay for travel · ","Оплатить проезд · ")+Money(match.Journey),()=>RunCareerAction(()=>
            {
                var ticket=_simulator.BookGuestJourney(match.Number);
                return GuestHeading(ticket,false);
            })).Name="guest-book";
    }
}
