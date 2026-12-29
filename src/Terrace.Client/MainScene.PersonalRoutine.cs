using Godot;
using System;
using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private void WeekRoutine(VBoxContainer body)
    {
        if (_simulator.PreviewPersonalRoutine() is not { } review) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var summary=string.Join(" · ",review.Sources.Select(a=>CareerUi("activity-"+a.Kind)));
        Rule(body,RuleInk,1);
        var header=T("Last week · ","На прошлой неделе · ")+OverviewDate(review.Today.AddDays(-7));
        BoldLabel(body,header,17,Burgundy).Name="week-previous";
        OverviewLabel(body,summary,17,Ink).Name="week-routine-menu";
        var done=_world.Career.Activities.Where(a=>a.On==review.Today &&
            review.Sources.Any(s=>s.Kind==a.Kind)).ToArray();
        if (done.Length>0)
        {
            foreach (var item in done)
            {
                var receipt=T("In today's diary · ","Сегодня в дневнике · ")+CareerUi("activity-"+item.Kind);
                RoomLink(body,receipt,()=>OpenLifeSource(item.RecordId)).Name="week-record-"+item.Kind;
            }
            if (done.Length==review.Sources.Count) return;
        }
        var terms=CareerUi("hours-short",review.Hours)+
            (review.Cost>0 ? " · −"+Money(review.Cost)+T(" personal funds"," из личной кассы") : "");
        var label=T("Repeat today","Повторить сегодня")+"   /   "+terms;
        var action=AddButton(body,label,()=>RunCareerAction(()=>
        {
            _simulator.RepeatPersonalRoutine(review);
            return T("In the diary · ","В дневнике · ")+summary;
        },"week-date-0"));
        action.Name="week-repeat";
        action.AccessibilityName=label+" · "+summary;
        var blocked=CareerRestrictionText(review.Blocked);
        SetAvailability(action,blocked);
        if (blocked!=null)
        {
            OverviewLabel(body,blocked+T(" You can choose activities separately below.",
                " Ниже можно выбрать занятия по отдельности."),17,Burgundy).Name="week-repeat-reason";
            return;
        }
        var rest=review.FreeBefore-review.Hours;
        var funds=review.CashBefore-review.Cost;
        var after=T("Afterwards · ","Останется · ")+CareerUi("hours-short",rest)+" · "+Money(funds)+T(" units"," ед.");
        bool Has(PersonalActionKind kind)=>review.Sources.Any(a=>a.Kind==kind);
        if (Has(PersonalActionKind.Study))
            after+=T(" · logistics "," · логистика ")+(review.Classes+1)+"/"+PersonalCareer.EducationTarget;
        if (review.HealthAfter!=review.Health)
            after+=T(" · health "," · здоровье ")+review.Health+" → "+review.HealthAfter;
        if (review.SupportAfter!=review.Support)
            after+=T(" · family "," · семья ")+review.Support+" → "+review.SupportAfter;
        if (review.Cost>0 && review.Household is { } bill && bill.Remaining<review.Cost)
            after+=T(" · check household costs"," · проверьте расходы на быт");
        OverviewLabel(body,after,17,Ink).Name="week-repeat-after";
        action.AccessibilityDescription=action.TooltipText=after;
    }
}
