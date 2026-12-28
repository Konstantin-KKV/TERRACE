using System;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private string FoodVerdict(DriveDecision decision) => decision switch
    {
        DriveDecision.Cancelled => BiographyText("Cancelled before collection","Отменили до сбора"),
        DriveDecision.Short => BiographyText("Not enough pledges · no charge","Не хватило взносов · списаний нет"),
        DriveDecision.Unavailable => BiographyText("Date or funds changed · no charge","Изменились условия · списаний нет"),
        DriveDecision.Reduced => BiographyText("Reduced to a local drive","Сократили до местной раздачи"),
        DriveDecision.Open => BiographyText("Open drive paid","Открытая раздача оплачена"),
        _ => BiographyText("Local drive paid","Местная раздача оплачена")
    };

    private string FoodNote(FoodCall call,bool settled)
    {
        var caption=LongDate(call.Drive)+"   /   "+OrganizationName(call.Owner);
        var people=settled ? call.Donors() : call.Signers;
        var scope=call.AllowSmaller ? BiographyText("Local fallback allowed","Допустима местная раздача") :
            call.Scale==CommunityEventScale.Open ? BiographyText("Open drive only","Только открытая раздача") :
            BiographyText("Local drive","Местная раздача");
        var amount=settled ? FoodVerdict(call.Answer.Decision)+"   ·   "+Money(call.Received) :
            scope+"   ·   "+Money(call.Pledged)+"   /   "+LongDate(call.Due);
        return caption+"\n"+amount+(people.Length==0 ? "" : "\n"+string.Join(", ",people.Select(id=>CharacterName(id))));
    }

    private void ShowDriveReceipt(FoodCall order)
    {
        _driveFields.Visible=_driveBookings.Visible=false;
        _driveReturn.Visible=true;
        _communityConflict.Visible=_otherCommunityDate.Visible=_communityPantry.Visible=false;
        ResetTeamQuote();
        _eventDate.Text=LongDate(order.Drive);
        var actual=order.Answer?.Scale ?? order.Scale;
        var scope=actual==CommunityEventScale.Open ? BiographyText("Open drive","Открытая раздача") :
            BiographyText("Local drive","Местная раздача");
        _communityQuote.Text=scope+"   /   "+Money(FoodCall.Cost(actual))+"\n"+
            BiographyText("Food fund · ","Фонд продуктов · ")+Money(order.Prior)+"   +   "+
            BiographyText("Contributions · ","Взносы · ")+Money(order.Received);
        if(order.Answer==null)
            _communityQuote.Text+="\n"+(order.AllowSmaller
                ? BiographyText("Local fallback authorized for 60.","Разрешена местная раздача за 60.")
                : BiographyText("Only the requested scale is authorized.","Разрешён только указанный масштаб."));
        else if(order.Answer.Booking is {} id && _world.CommunityEvents.Find(e=>e.Id==id) is {} drive)
        {
            _eventPlace.Text=FiledPlace(drive.Venue);
            _communityQuote.Text+="\n"+BiographyText("Paid from the food fund · ","Из фонда продуктов оплачено · ")+
                MatchDate(drive.ScheduledOn)+"   /   "+Money(drive.Cost)+"\n"+
                BiographyText("Volunteers needed · ","Нужно добровольцев · ")+drive.RequiredParticipants;
            if(drive.Outcome is {} outcome)
                _communityQuote.Text+="\n"+BiographyText("Attended · ","Пришли · ")+outcome.Participants.Count+
                    "   /   "+CommunityImpact(drive.Kind,outcome.Impact);
        }
        else _communityQuote.Text+="\n"+BiographyText("No booking or payment.","Брони и списаний нет.");
    }

    private void ShowFoodCall(OrganizationId owner,DateOnly date)
    {
        var desk=_foodCallDesk;
        ClearChildren(desk);
        var last=_world.FoodCalls.FindLast(c=>c.Owner==owner);
        var scale=DraftEnum<CommunityEventScale>(_communityScale);
        var proposal=_simulator.PreviewFoodCall(owner,scale,date,false);
        desk.Visible=last!=null || proposal!=null;
        if(!desk.Visible) return;
        Rule(desk,RuleInk,1);
        if(last!=null && last.Record!=_driveRecord)
            SeasonLink(desk,BiographyText("Pledge register · ","Ведомость взносов · ")+LongDate(last.Drive),
                "drive-view",()=> { _driveRecord=last.Record; ShowCommunityPreview(); });
        if(last!=null && last.Record==_driveRecord)
        {
            var answer=last.Answer;
            var caption=answer==null ? BiographyText("Check pledges on ","Сверка взносов ")+MatchDate(last.Due) :
                FoodVerdict(answer.Decision);
            BoldLabel(desk,caption,18,Burgundy).Name="drive-verdict";
            PrintLine(desk,BiographyText("Pledged / received","Обещано / получено"),
                Money(last.Pledged)+" / "+Money(last.Received)).Name="drive-paid";
            var names=answer==null ? last.Signers : last.Donors();
            if(names.Length>0) OverviewLabel(desk,string.Join(", ",names.Select(id=>CharacterName(id))),17,Ink).Name="drive-signers";
            var record=answer?.Record ?? last.Record;
            SeasonLink(desk,BiographyText("Drive minutes · ","Протокол сбора · ")+MatchDate(last.Drive),
                "drive-report",()=>OpenArchiveRecord(record));
            if(answer==null)
            {
                SeasonLink(desk,BiographyText("Cancel pledges","Отменить сбор"),"drive-cancel",()=>RunCultureAction(()=>
                {
                    _simulator.CancelFoodCall(owner,last.Record);
                    return FoodVerdict(DriveDecision.Cancelled);
                }));
                return;
            }
            if(answer.Booking is {} key && _world.CommunityEvents.Find(e=>e.Id==key) is {} paid)
            {
                var label=paid.Outcome is { } done ? CommunityImpact(paid.Kind,done.Impact) :
                    BiographyText("Paid · ","Оплачено · ")+Money(paid.Cost);
                SeasonLink(desk,label,"drive-receipt",()=>OpenArchiveRecord(paid.SchedulingHistoryId,transaction:paid.TransactionId));
            }
        }
        if(proposal==null || last!=null && last.Record==_driveRecord) return;
        var need=FoodCall.Cost(scale);
        BoldLabel(desk,BiographyText("Member pledges · tomorrow","Взносы участников · завтра"),18,Burgundy);
        PrintLine(desk,BiographyText("Fund + pledges / target","В фонде + обещано / цель"),
            $"{Money(proposal.Prior)} + {Money(proposal.Pledged)} / {Money(need)}").Name="drive-goal";
        OverviewLabel(desk,BiographyText(
            "Each signer offers 15. Tomorrow we collect only what the booking needs. If it falls short, no one pays.",
            "Каждый обещает 15. Завтра соберём ровно столько, сколько нужно на раздачу. Если не хватит, взносы не спишут."),17,Ink);
        void Offer(FoodCall call,string label,string key) =>
            SeasonLink(desk,label,key,()=>RunCultureAction(()=>
            {
                _driveRecord=_simulator.AskForFood(call).Record;
                return BiographyText("Pledges recorded. Check tomorrow.","Обещания записаны. Сверка завтра.");
            }));
        Offer(proposal,BiographyText("Collect for this plan only","Собрать только на этот план"),"drive-strict");
        if(scale==CommunityEventScale.Open && _simulator.PreviewFoodCall(owner,scale,date,true) is {} flexible)
            Offer(flexible,BiographyText("Allow a local drive for 60","Разрешить местную раздачу за 60"),"drive-flexible");
    }
}
