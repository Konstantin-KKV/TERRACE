using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private void ShowAnniversary(VBoxContainer page,Organization group)
    {
        if(FoundingDay.For(_world,group.Id) is not { } origin) return;
        Rule(page,RuleInk,1);
        RoomLink(page,BiographyText("Founded","Дата основания")+"   /   "+MatchDate(origin.Founded),
            ()=>OpenArchiveRecord(origin.Source)).Name="anniversary-source";
        var last=_simulator.Anniversaries(group.Id).LastOrDefault();
        if(last is { Session:var item })
        {
            var title=CommunityEventName(item.Kind)+"   /   "+MatchDate(item.EventDate);
            var outcome=item.Outcome;
            var extra=_simulator.AnniversaryDisplay(item)?.Extra??0;
            var detail=outcome==null ? BiographyText("Booked","Оплачено")
                : outcome.Result==CommunityEventResult.Completed ? CommunityImpact(item.Kind,outcome.Impact)
                : BiographyText("Too few volunteers","Не хватило помощников");
            var turnout=outcome==null ? "" : BiographyText("Attended ","Пришло ")+outcome.Participants.Count+"   /   ";
            OverviewLabel(page,title+"\n"+FiledPlace(item.Venue)+"   /   "+Money(item.Cost+extra)+"   /   "+CharacterName(last.Organizer)
                +"\n"+turnout+detail,17,Ink).Name="anniversary-record";
            AnniversaryEditionRecord(page,last);
            RoomLink(page,outcome==null ? BiographyText("Receipt","Квитанция") : BiographyText("Report","Отчёт"),
                ()=>OpenArchiveRecord(outcome?.HistoryId??item.SchedulingHistoryId)).Name="anniversary-report";
        }
        if(origin.Next(_world.CurrentDate) is not { } next || last?.Birthday==next) return;
        var years=next.Year-origin.Founded.Year;
        var milestone=years==1 ? BiographyText("First anniversary","Первая годовщина")
            : BiographyText($"{years} years since foundation",$"{years} лет со дня основания");
        var titleLine=milestone+"   /   "+MatchDate(next);
        OverviewLabel(page,titleLine,18,Ink).Name="anniversary-next";
        var choices=_simulator.AnniversaryOptions(group.Id);
        if(choices.Count==0)
        {
            if(next.DayNumber-_world.CurrentDate.DayNumber is >=-5 and <=30 && _simulator.IsPlayerControlled(group.Id))
                OverviewLabel(page,BiographyText("No date with a leader, enough cash and volunteers.",
                    "Нет свободной даты с руководителем, деньгами и помощниками."),16,Ink);
            return;
        }
        foreach(var offer in choices)
        {
            var staff=BiographyText($"{offer.Expected} expected · {offer.Required} needed",
                $"Ожидается {offer.Expected} · нужно {offer.Required}");
            OverviewLabel(page,CommunityEventName(offer.Kind)+"   /   "+MatchDate(offer.Date)+"\n"+
                FiledPlace(offer.Venue)+"   /   "+staff,17,Ink);
            if(offer.Kind==CommunityEventKind.Culture)
            {
                AnniversaryProgrammeChoice(page,offer);
                continue;
            }
            RoomLink(page,BiographyText("Pay from group cash","Из кассы группы")+"   /   "+Money(offer.Cost),
                ()=>RunCultureAction(()=>
                {
                    var paid=_simulator.BookAnniversary(offer);
                    return CommunityUi("scheduled",CommunityEventName(paid.Kind),MatchDate(paid.EventDate));
                })).Name="anniversary-"+offer.Kind;
        }
    }
}
