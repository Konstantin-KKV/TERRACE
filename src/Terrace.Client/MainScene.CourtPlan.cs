using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string CourtPlanText(DecisionEntry entry,CourtSession session)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var slot=session.Slot();
        var title=CourtTitle(slot.Class);
        if (session.Result.HasValue)
            return title+" · "+CourtNotice(session)+(session.Charge.HasValue
                ? T(" · paid "," · оплачено ")+Money(entry.Amount) : T(" · no charge"," · без списания"));
        var price=Money(slot.Fee(session.Rate));
        if (entry.Priority==DecisionPriority.Deadline)
        {
            if (entry.Amount>0) title+=T(" · short "," · не хватает ")+Money(entry.Amount);
            if (entry.BelowCondition) title+=T(" · health below "," · здоровье ниже ")+CourtSlot.MinimumCondition;
            return title+T(" · last day to withdraw"," · последний день отмены");
        }
        return title+" · "+CareerUi("hours-short",session.ReservedHours())+
            T(" · on attendance "," · при участии ")+price+
            T(" · withdraw by "," · отмена по ")+OverviewDate(session.Day.AddDays(-1));
    }

    private void CourtWithdrawalTerms(Container host,CourtSession session)
    {
        if (_simulator.CourtDeadline() is not { } entry || entry.Court.Reservation!=session.Reservation) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var warning=CourtPlanText(entry,session);
        if (entry.Amount>0 && session.Day.DayOfWeek==System.DayOfWeek.Monday)
            warning+=T(". Entry is checked before Monday pay.",". Взнос проверят до начисления зарплаты в понедельник.");
        var note=OverviewLabel(host,warning,18,Burgundy);
        note.Name="sport-last-day";
        if (!entry.BelowCondition || _simulator.PersonalActivityUnavailableReason(PersonalActionKind.Rest)!=null) return;
        var hours=CampaignSimulator.ActivityTerms(PersonalActionKind.Rest).Hours;
        var label=T("Review rest today · ","Посмотреть отдых на сегодня · ")+CareerUi("hours-short",hours);
        RoomLink(host,label,()=>
        {
            ReadPaper(_journalDesk,"day");
            FocusCareer("act-Rest");
        }).Name="sport-review-rest";
    }

    private void ReviewCourtPlan(CourtSession session)
    {
        if (session.Record is { } result)
        {
            OpenLifeSource(result,StoryKind.All);
            return;
        }
        var slot=session.Slot();
        _sportBook=null;
        if (slot.Meet!=null) SelectMeet(slot.Class,slot.Day);
        else SelectCourtPage(slot.IsShift,slot.Day,hall:slot.IsHall);
        ReadPaper(_journalDesk,"sport");
        // Reading a reminder must not put keyboard activation on withdrawal.
        FocusCareer(slot.Meet!=null ? "meet-return" : $"sport-date-{slot.Day:yyyyMMdd}");
    }
}
