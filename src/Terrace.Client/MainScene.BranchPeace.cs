using Godot;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private void BranchPeace(RegionalBranch link,OrganizationId viewer)
    {
        if(link.Split?.Kind!=SplitKind.Contested) return;
        var id=link.BranchOrganizationId;
        var parent=link.ParentId;
        var full=_simulator.RedressTerms(id,false);
        var half=_simulator.RedressTerms(id,true);
        string T(string en,string ru)=>BiographyText(en,ru);
        if((full??half) is not { } terms) return;
        if (terms.Signed is { } agreement)
        {
            RoomLink(_branchOrigins,T("Dispute settled","Спор урегулирован")+"   /   "+Money(terms.Cost),
                ()=>OpenArchiveRecord(agreement)).Name="peace-receipt-"+id.Value.ToString("N");
            return;
        }
        if(viewer!=id || terms.Step==PeaceStep.Inactive) return;

        var text=terms.Step switch
        {
            PeaceStep.Meeting=>T("Meet the founding group first. Both groups must then put on a joint display within 90 days.",
                "Сначала встретьтесь с группой-учредителем. В течение 90 дней нужно провести совместный показ на трибуне."),
            PeaceStep.JointDisplay=>T("A booking alone will not settle the dispute. Both groups must take part in the display.",
                "Для переговоров нужен состоявшийся показ с участием обеих групп."),
            PeaceStep.Reflection=>T("The stand performed together. The groups will discuss terms tomorrow.",
                "Обе группы участвовали в показе. Обсудить условия можно завтра."),
            PeaceStep.Council=>T("Both groups need leaders with a settled mandate.","Обеим группам нужны руководители с подтверждёнными полномочиями."),
            PeaceStep.Trust=>T("The founding group is unwilling to settle yet. Rebuild trust together.",
                "Учредитель пока не готов к соглашению. Восстановите доверие общими делами."),
            _=>T("A settlement closes this objection only. Both groups keep their names, accounts and other obligations.",
                "Соглашение закроет только претензию об отделении. Обе группы сохранят названия, свои счета и остальные долги.")
        };
        _branchOrigins.AddChild(new Label{Name="peace-stage",Text=T("Dispute with ","Спор с группой ")+OrganizationName(parent)+"   /   "+text,
            AutowrapMode=TextServer.AutowrapMode.WordSmart});
        if (terms.Step==PeaceStep.Meeting)
        {
            var cost=RelationshipIcebergPolicy.MeetingCost;
            var hold=RoomLink(_branchOrigins,T("Host an open meeting","Провести открытую встречу")+"   /   "+Money(cost),
                ()=>RunBranchAction(()=>HistoryText(_simulator.HoldOpenMeeting(id,parent).Id)));
            hold.Name="peace-meet";
            if (_simulator.MeetingUnavailableReason(id,parent) is { } block)
                SetAvailability(hold,T(block,_world.Organizations[id].Cash<cost?"Недостаточно денег в кассе.":"После прошлой встречи должно пройти 14 дней."));
            return;
        }
        if (terms.Step==PeaceStep.JointDisplay)
        {
            var flags=ChoreographyCatalog.Find(ChoreographyCatalog.CoordinatedFlags)!;
            var limit=_world.History.First(e=>e.Id==terms.Talk).Date.AddDays(BranchRedress.ReviewDays);
            foreach(var next in _simulator.UpcomingMatchdays(id))
            {
                if (next.Date>=limit) break;
                if (_simulator.ChoreographyFor(id,next.Id) is { } order &&
                    _world.History.FindIndex(h=>h.Id==order.ConfirmationHistoryId)>_world.History.FindIndex(h=>h.Id==terms.Talk) &&
                    ((order.OrganizationId==id && order.Partner?.OrganizationId==parent) ||
                     (order.OrganizationId==parent && order.Partner?.OrganizationId==id)))
                {
                    RoomLink(_branchOrigins,T("Joint display booked","Показ согласован")+"   /   "+OverviewDate(next.Date),
                        ()=>OpenMatchday(next.Id)).Name="peace-booked";
                    return;
                }
                if (_simulator.MatchdayVenueFor(id,next.Id)!=MatchdayVenue.Home ||
                    next.Date.DayNumber-_world.CurrentDate.DayNumber<ChoreographyCatalog.PartnerNoticeDays ||
                    _simulator.ChoreographyUnavailableReason(id,next.Id,flags.Id,parent)!=null) continue;
                RoomLink(_branchOrigins,T("Propose joint flags","Предложить совместный показ флагов")+"   /   "+OverviewDate(next.Date)+
                    T("   ·   Us ","   ·   Мы ")+Money(flags.JointOrganizerCost)+T("   ·   Partner ","   ·   Партнёр ")+Money(flags.JointPartnerCost),
                    ()=>RunBranchAction(()=>HistoryText(_simulator.ProposeJointChoreography(id,next.Id,flags.Id,parent).HistoryId))).Name="peace-display";
                return;
            }
            if (_simulator.MeetingUnavailableReason(id,parent)==null)
                RoomLink(_branchOrigins,T("Renew talks for a later fixture","Возобновить переговоры для следующего матча")+
                    "   /   "+Money(RelationshipIcebergPolicy.MeetingCost),
                    ()=>RunBranchAction(()=>HistoryText(_simulator.HoldOpenMeeting(id,parent).Id))).Name="peace-renew";
            return;
        }
        if(terms.Step is not (PeaceStep.Cash or PeaceStep.Ready)) return;
        void Offer(PeaceTerms choice,bool compromise)
        {
            var caption=compromise?T("Return half","Вернуть половину"):choice.Cost==0?
                T("Sign a settlement","Подписать соглашение"):T("Return the full grant","Вернуть всю сумму");
            if(choice.Cost>0) caption+="   /   "+Money(choice.Cost);
            if(choice.Step==PeaceStep.Trust) caption+=T("   ·   HQ requires full payment","   ·   Учредитель требует полную сумму");
            if(choice.Step==PeaceStep.Cash) caption+=T("   ·   Short of funds","   ·   Не хватает денег");
            var action=RoomLink(_branchOrigins,caption,()=>RunBranchAction(()=>
            {
                _simulator.SettleSeparation(id,compromise);
                return T("The separation dispute is settled.","Спор об отделении урегулирован.");
            }));
            action.Name=compromise?"peace-half":"peace-full";
            action.Disabled=choice.Step!=PeaceStep.Ready;
        }
        if (half!=null) Offer(half,true);
        if (full!=null) Offer(full,false);
    }

    private void PeaceSources(VisibleHistoryEntry item)
    {
        var entry=_world.History.First(e=>e.Id==item.Id);
        var ids=entry.RelatedEntityIds.ToArray();
        _lineageSheet.Visible=true;
        void Source(int index,string name,string caption)
        {
            var id=new EventId(ids[index]);
            if(_simulator.HistoryTextFor(id,GetSelectedOrganization().Id)!=null)
                RoomLink(_lineageSheet,caption,()=>OpenArchiveRecord(id)).Name=name;
        }
        Source(2,"peace-split",BiographyText("Original objection","Первоначальный спор"));
        Source(4,"peace-talk",BiographyText("Open meeting","Открытая встреча"));
        Source(5,"peace-match",BiographyText("Joint display","Совместный показ"));
    }
}
