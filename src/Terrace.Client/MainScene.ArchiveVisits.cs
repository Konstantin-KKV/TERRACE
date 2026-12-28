using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string ReadingVisitLine(ArchiveVisit v,string kind)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var detail=kind switch
        {
            ArchiveVisit.Invite=>T("Novopolotsk invited the Berlin reading room.","Новополоцк пригласил читальню из Берлина."),
            ArchiveVisit.Decision=>v.Answer?.Payment!=null
                ? T($"Berlin paid {v.PaidFare()} for two places.","Берлин оплатил два места за "+v.PaidFare()+".")
                : T("The readers declined.","Читатели отказались от поездки."),
            _=>v.Result switch
            {
                VisitOutcome.Shared=>T("Nina and Ihar compared programmes with Katsiaryna. Both ties strengthened.",
                    "Нина и Игорь сверили программки с Катериной. Обе связи укрепились."),
                VisitOutcome.NoQuorum=>T("Too few hosts. The evening fell through.","Не хватило хозяев. Вечер не состоялся."),
                VisitOutcome.MissedJourney=>T("The host evening went ahead without the planned exchange. The fares were spent.",
                    "Вечер прошёл без обмена. Плата за проезд не вернулась."),
                _=>T("Only the local group met. No travel charge.","Собрались только местные. За проезд не платили.")
            }
        };
        if(kind!=ArchiveVisit.Invite && v.Answer?.Concession!=null)
            detail+=T(" · seasonal fare"," · сезонный тариф");
        return MatchDate(v.Day)+"   /   "+detail;
    }

    private void ReadingVisitDesk(VBoxContainer box,Organization group,Action<Func<string>> run)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var owner=group.Id==ArchiveVisit.Host;
        var last=_world.ArchiveVisits.LastOrDefault();
        var offer=owner ? _simulator.InviteReaders() : null;
        if(last==null && offer==null) return;
        Rule(box,RuleInk,1);
        BoldLabel(box,T("Programme exchange · Novopolotsk","Обмен программками · Новополоцк"),19,Burgundy).Name="visit-desk";
        var price=ArchiveVisit.TravelCost;
        var season=_world.ReadingSeason(last?.Room ?? offer!.Room,_world.CurrentDate);
        if(last!=null)
        {
            if(last.Answer?.Concession is {} paid)
            {
                RoomLink(box,T("Visit behind the fare","Встреча в Новополоцке"),()=>OpenArchiveRecord(paid.Exchange))
                    .Name="visit-season-exchange";
                RoomLink(box,T("Evening in Berlin","Вечер в Берлине"),()=>OpenArchiveRecord(paid.Local))
                    .Name="visit-season-local";
            }
            if(last.Result==VisitOutcome.Shared && last.Day.Year==_world.CurrentDate.Year && last.Day.Year<9999 &&
               _world.ReadingSeason(last.Room,new DateOnly(last.Day.Year+1,1,1))==null &&
               _world.CurrentDate.DayNumber+2<=ReadingConcessionProof.FollowUpDays+last.Day.DayNumber &&
               _world.CurrentDate.DayNumber+2<=new DateOnly(last.Day.Year,12,31).DayNumber)
            {
                var stop=MatchDate(DateOnly.FromDayNumber(Math.Min(new DateOnly(last.Day.Year,12,31).DayNumber,
                    last.Day.DayNumber+ReadingConcessionProof.FollowUpDays)));
                OverviewLabel(box,T($"First half of next year · two places for {ReadingConcessionProof.Cost} if Nina and Ihar attend a local reading by {stop}. Book after the trip with Berlin’s own cash.",
                    $"В первом полугодии следующего года два места за {ReadingConcessionProof.Cost}, если до {stop} Нина и Игорь придут на местный вечер. Бронь после поездки за счёт кассы Берлина."),17,Ink);
            }
            var night=_world.CommunityEvents.Single(e=>e.Id==last.Night);
            var kind=last.Result!=null ? ArchiveVisit.Report : last.Answer!=null ? ArchiveVisit.Decision : ArchiveVisit.Invite;
            RoomLink(box,ReadingVisitLine(last,kind),()=>OpenArchiveRecord(last.Paper(night,kind).Id))
                .Name=last.Result==null?"visit-status":"visit-result";
            if (last.EarlierVisit is { } source)
                RoomLink(box,T("Earlier visit · both groups","Прошлая встреча двух групп"),
                    ()=>OpenArchiveRecord(source)).Name="visit-first-source";
            if(last.Result==null && last.Answer==null)
            {
                var until=last.Day.AddDays(-ArchiveVisit.Deadline);
                if(_world.CurrentDate>until)
                {
                    OverviewLabel(box,T("The reply deadline passed. The local evening is still on.",
                        "Срок ответа вышел. Местный вечер остаётся в календаре."),17,Ink);
                    return;
                }
                var room=_world.Organizations[last.Room];
                OverviewLabel(box,T($"Reply by {MatchDate(until)}. Travel for two costs {price}. Berlin has {Money(room.Cash)}.",
                    $"Ответ до {MatchDate(until)}. Дорога на двоих стоит {price}. В кассе Берлина {Money(room.Cash)}."),17,Ink);
                var rate=_world.ReadingConcession(last,_world.CurrentDate);
                if(rate!=null)
                {
                    var limit=MatchDate(ReadingConcessionProof.Until(last));
                    OverviewLabel(box,T($"Berlin reading · two places for {ReadingConcessionProof.Cost} if paid by {limit}.",
                        $"За вечер в Берлине · два места за {ReadingConcessionProof.Cost} при оплате до {limit}."),17,Ink)
                        .Name="visit-season-terms";
                }
                if(owner)
                {
                    var gap=(rate!=null ? ReadingConcessionProof.Cost : price)-room.Cash;
                    if(gap>0 && _simulator.AllocationUnavailableReason(group.Id,room.Id,gap,null)==null)
                        RoomLink(box,T($"Give Berlin {Money(gap)} · free to decline",$"Передать Берлину {Money(gap)} · поездка по желанию"),()=>run(()=>
                        {
                            _simulator.AllocateBranchBudget(group.Id,room.Id,gap,null);
                            return T("Grant transferred. Berlin decides.","Средства переведены. Решение за Берлином.");
                        })).Name="visit-grant";
                }
                else
                {
                    var block=_simulator.VisitAnswerBlock(last,true);
                    OverviewLabel(box,block==VisitBlock.Away
                        ? T("The editors lack three clear days.","Нет трёх свободных дней для поездки.")
                        : T("Nina and Ihar need the day before and after the evening. No refunds if the exchange falls through.",
                            "Нине и Игорю нужны также дни до и после вечера. При срыве встречи проезд не возмещается."),17,Ink);
                    var row=new HFlowContainer();
                    box.AddChild(row);
                    void Answer(bool yes)=>run(()=>ReadingVisitLine(_simulator.AnswerReadingVisit(last,yes),ArchiveVisit.Decision));
                    if(rate!=null)
                    {
                        var reduced=RoomLink(row,T($"Seasonal fare · {ReadingConcessionProof.Cost}",
                            $"Сезонный тариф · {ReadingConcessionProof.Cost}"),
                            ()=>run(()=>ReadingVisitLine(_simulator.AnswerReadingVisit(last,true,true),ArchiveVisit.Decision)));
                        reduced.Name="visit-season-pay";
                        reduced.Disabled=_simulator.VisitAnswerBlock(last,true,true)!=VisitBlock.None;
                    }
                    var pay=RoomLink(row,T($"Book two places · {price}",$"Оплатить два места · {price}"),()=>Answer(true));
                    pay.Name="visit-pay";
                    pay.Disabled=block!=VisitBlock.None;
                    RoomLink(row,T("Stay in Berlin","Остаться в Берлине"),()=>Answer(false)).Name="visit-decline";
                }
            }
        }
        if (owner && _simulator.InviteReturningReaders() is { } early)
        {
            var reply = MatchDate(early.On.AddDays(-ArchiveVisit.Deadline));
            var earlier = MatchDate(last.Day);
            OverviewLabel(box, T($"After the visit on {earlier}, both groups can arrange an earlier date. Berlin has until {reply} to pay {price} for two.",
                $"После встречи {earlier} группы могут договориться на более раннюю дату. Берлину нужно до {reply} оплатить два места за {price}."),
                17, Ink).Name="visit-earlier-terms";
            var start=MatchDate(early.On);
            var quick=RoomLink(box,T($"Invite for {start} · {Money(early.Cost)}",
                $"Позвать на {start} · {Money(early.Cost)}"),
                ()=>run(()=>ReadingVisitLine(_simulator.BookReadingVisit(early),ArchiveVisit.Invite)));
            quick.Name="visit-earlier";
            quick.Disabled=group.Cash<early.Cost;
        }
        if(offer==null) return;
        if(season!=null)
        {
            var limit=MatchDate(ReadingConcessionProof.Until(offer.Today.Year,offer.On));
            OverviewLabel(box,T($"Regular date only · Berlin can pay {ReadingConcessionProof.Cost} by {limit} after last year’s reading.",
                $"Только на обычную дату · за прошлогоднее чтение Берлин может заплатить {ReadingConcessionProof.Cost} до {limit}."),17,Ink)
                .Name="visit-season-offer";
        }
        OverviewLabel(box,T("A local evening will go ahead even if the readers decline. Berlin pays for its own travel.",
            "Если гости откажутся, местный вечер останется в календаре. Проезд оплачивает Берлин."),17,Ink);
        var date=MatchDate(offer.On);
        var invite=RoomLink(box,T($"Book {date} and invite Berlin · {Money(offer.Cost)}",
            $"Оплатить вечер {date} и позвать Берлин · {Money(offer.Cost)}"),()=>run(()=>
                ReadingVisitLine(_simulator.BookReadingVisit(offer),ArchiveVisit.Invite)));
        invite.Name="visit-book";
        invite.Disabled=group.Cash<offer.Cost;
    }
}
