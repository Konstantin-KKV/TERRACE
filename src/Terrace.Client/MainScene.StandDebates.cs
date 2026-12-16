using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private VBoxContainer _programmeDesk = null!;

    private string DebateTitle(StandReply reply) => reply switch
    {
        StandReply.Invite => BiographyText("Who writes for the stand?", "Кто пишет от имени трибуны?"),
        StandReply.Postpone => BiographyText("Another week to reply", "Ещё неделя на ответ"),
        StandReply.Decline => BiographyText("Separate letters, no contest", "Каждый пишет за себя"),
        StandReply.Withdraw => BiographyText("Proposal withdrawn", "Предложение отозвано"),
        StandReply.Discuss => BiographyText("Both groups have a voice", "Обе группы высказались"),
        StandReply.Mediate => BiographyText("Two delegates will review the byline", "Два представителя проверят текст"),
        StandReply.Accept => BiographyText("Reports from the next home match", "Отчёты с ближайшего домашнего матча"),
        StandReply.Sport => BiographyText("A joint side in the amateur cup", "Общая команда на любительском кубке"),
        StandReply.Expired => BiographyText("No reply. The other group expected one.", "Ответа не было. Соседи на него рассчитывали."),
        StandReply.Refused => BiographyText("The other group declined. No fee taken.", "Вторая группа отказалась. Списаний нет."),
        StandReply.Reconciled => BiographyText("Both delegates agreed on shared credits", "Представители договорились об общей подписи"),
        StandReply.NoMandate => BiographyText("One or both delegates were unavailable", "Обсудить текст вдвоём не удалось"),
        StandReply.JointReport => BiographyText("Two reports, one programme", "Два отчёта в одной программке"),
        StandReply.SingleReport => BiographyText("Only one group reported from the stand", "На трибуне была только одна группа"),
        StandReply.EmptyReport => BiographyText("No witnesses for the programme", "Матч некому было описать"),
        StandReply.Played => BiographyText("Both groups played in the cup", "Обе группы сыграли в кубке"),
        StandReply.ShortSide => BiographyText("Short-handed. The cup fee was spent.", "Состав не собрался. Взнос за кубок не возвращается."),
        _ => ""
    };

    private string DebateNote(DebateEntry entry)
    {
        var text=DebateTitle(entry.Reply);
        if (entry.Due is { } due)
            text+=(entry.Waiting() ? BiographyText(" · Closes "," · Вопрос закроется ") : "   /   ")+MatchDate(due);
        if (entry.People.Count>0) text+="\n"+string.Join(" · ",entry.People.Select(id=>CharacterName(id)));
        if (entry.Reply==StandReply.Accept)
            text+=BiographyText("\nOnly actual attendees can file a report. Book attendance separately.",
                "\nОтчёт напишут только те, кто попадёт на матч. Участие оформляется отдельно.");
        if (entry.Reply==StandReply.Sport)
            text+=BiographyText("\n65 paid. All four must turn up. The cup has no reserve places.",
                "\nУплачено 65. Нужны все четверо. Замен в заявке нет.");
        if (entry.Reply==StandReply.Postpone)
            text+=BiographyText("\nThe next discussion can start tomorrow.","\nПродолжить обсуждение можно со следующего дня.");
        return text;
    }

    private string ReplyLabel(DebateOffer offer) => offer.Reply switch
    {
        StandReply.Invite => BiographyText("Open the question","Вынести на обсуждение"),
        StandReply.Postpone => BiographyText("Postpone 7 days","Отложить на неделю"),
        StandReply.Decline => BiographyText("Decline","Отказаться"),
        StandReply.Withdraw => BiographyText("Withdraw","Отозвать"),
        StandReply.Discuss => BiographyText("Talk it through","Обсудить вместе"),
        StandReply.Mediate => BiographyText("Delegate review · 7 days","Через посредников · 7 дней"),
        StandReply.Accept => BiographyText("Accept · match reports","Принять · отчёты")+ "   /   "+MatchDate(offer.Due!.Value),
        StandReply.Sport => BiographyText("Offer a joint cup entry","Предложить общий кубок")+"   /   "+Money(offer.Price)+"   /   "+MatchDate(offer.Due!.Value),
        _ => ""
    };

    private void RefreshProgrammeDesk(OrganizationId owner,OrganizationId? subject)
    {
        ClearChildren(_programmeDesk);
        _programmeDesk.Visible=false;
        if (subject is not { } other) return;
        var debate=_world.ProgrammeBetween(owner,other);
        var offers=_simulator.ProgrammeReplies(owner,other);
        if (debate==null && offers.Count==0) return;
        _programmeDesk.Visible=true;
        var fresh=offers.Any(o=>o.Reply==StandReply.Invite);
        var item=debate?.Latest();
        Rule(_programmeDesk,Burgundy,1);
        BoldLabel(_programmeDesk,DebateTitle(StandReply.Invite),18,Burgundy).Name="programme-title";
        if (fresh || item?.Reply==StandReply.Invite)
            OverviewLabel(_programmeDesk,BiographyText(
                "After the meeting both groups want the byline. Compare accounts from the stand, talk, or enter a joint side in the amateur cup. The host pays only if the other group agrees.",
                "После встречи обе группы хотят подписать отчёт. Можно сравнить впечатления от матча, договориться или сыграть вместе в любительском кубке. Взнос спишут только при согласии второй группы."),17,Ink);
        if (item!=null && !fresh)
        {
            var text=item.Reply==StandReply.Invite
                ? BiographyText("Question closes ","Вопрос закроется ")+MatchDate(item.Due!.Value)
                : DebateNote(item);
            OverviewLabel(_programmeDesk,text,17,Ink).Name="programme-outcome";
        }
        var buttons=new HFlowContainer();
        _programmeDesk.AddChild(buttons);
        foreach (var offer in offers)
            RoomLink(buttons,ReplyLabel(offer),()=>RunIcebergAction(()=>
                DebateTitle(_simulator.ReplyToProgramme(offer).Latest().Reply))).Name="programme-"+offer.Reply;
        if (item!=null)
        {
            if (item.Reply==StandReply.Accept && item.Match is { } game)
                RoomLink(buttons,BiographyText("Matchday","День матча"),()=>OpenMatchday(game)).Name="programme-fixture";
            RoomLink(buttons,BiographyText("Minutes","Протокол"),()=>OpenArchiveRecord(item.Record)).Name="programme-paper";
        }
        if (debate!=null && _world.StandBreaks.LastOrDefault(b=>b.Group==owner &&
            b.CupResult==debate.Latest().Record) is { } duty)
            DutyCard(_programmeDesk,duty,"duty");
        Rule(_programmeDesk,RuleInk,1);
    }
}
