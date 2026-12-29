using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    // One row of the dated case at a time, even in century saves.
    private void BuildAccessRegister(VBoxContainer sheet,ClubTransition policy)
    {
        if(policy.AccessReviews is not {Count:>0} hearings) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        var fold=new FoldableContainer {Name="access-register",Folded=true,
            Title=T($"Entry rules · case history ({hearings.Count})",$"Правила входа · история решений ({hearings.Count})")};
        sheet.AddChild(fold);
        var view=new VBoxContainer();
        fold.AddChild(view);
        var country=policy.Regional!=null && _world.Countries.TryGetValue(policy.CountryId,out var association)
            ? PassportCountry(association.Name) : CivicPlace(policy.CountryId);
        OverviewLabel(view,country+"   /   "+T("Fictional football association",
            "Игровая футбольная ассоциация"),17,Ink).Name="gate-country";
        SeasonLink(view,T("Trial announced ","Пробный режим объявлен ")+MatchDate(policy.AnnouncedOn)+
            T(" · starts "," · вводится ")+MatchDate(policy.TransferOn),"gate-original",()=>OpenArchiveRecord(policy.AnnouncementId));
        var choose=new OptionButton{Name="gate-hearing",FitToLongestItem=false,ClipText=true};
        view.AddChild(choose);
        foreach(var h in hearings.AsEnumerable().Reverse())
            choose.AddItem(MatchDate(h.OpenedOn)+"   /   "+(h.Decision is {} d ? AccessRulingLabel(d.Ruling)
                : T("Open consultation","Приём обращений")));
        AccessInquiry Current()=>hearings[hearings.Count-1-choose.Selected];
        var scope=OverviewLabel(view,string.Empty,17,Ink);
        scope.Name="gate-terms";
        var source=SeasonLink(view,T("Opening","Обсуждение"),"gate-open-source",()=>OpenArchiveRecord(Current().Record));
        var ruling=SeasonLink(view,T("Ruling","Решение"),"gate-rule-source",()=>OpenArchiveRecord(Current().Decision.Record));
        var active=SeasonLink(view,T("Implemented","Введено"),"gate-live-source",()=>OpenArchiveRecord(Current().Decision.Implemented.Value));
        var predecessor=SeasonLink(view,T("Earlier rule","Прежнее правило"),"gate-earlier-source",
            ()=>OpenArchiveRecord(Current().Decision.Predecessor));
        AccessContext Context() => Current().Decision is { } selected
            ? AccessContext.At(policy, selected.Record, _world.CurrentDate) : null;
        void Follow(AccessDecision change)
        {
            if (change != null) OpenArchiveRecord(change.Implemented ?? change.Record);
        }
        var previous = SeasonLink(view, T("Previous change", "Предыдущее изменение"), "gate-previous-change",
            () => Follow(Context()?.PreviousChange));
        var following = SeasonLink(view, T("Next change", "Следующее изменение"), "gate-next-change",
            () => Follow(Context()?.NextChange));
        void Point(Button button, AccessDecision change, string title)
        {
            button.Visible = change != null;
            if (change == null) return;
            button.Text = title + "   /   " + MatchDate(change.EffectiveOn) + " · " + AccessRulingLabel(change.Ruling);
            button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
        AccessSubmission Filed()=>Current().Submissions.FirstOrDefault(s=>s.Testimony!=null);
        var report=SeasonLink(view,T("Cooperative report","Отчёт через совет"),"gate-seat-report",
            ()=>OpenArchiveRecord(Filed().Record));
        var authority=SeasonLink(view,T("Mandate for this report","Основание подачи отчёта"),"gate-seat-mandate",
            ()=>OpenArchiveRecord(Filed().Testimony.Mandate));
        void Show()
        {
            var h=Current();
            report.Visible=authority.Visible=Filed()!=null;
            if (Filed() is {} filing)
                report.Text=T("Cooperative report · ","Отчёт через совет · ")+MatchDate(filing.On);
            source.Text=T("Consultation · ","Обсуждение · ")+MatchDate(h.OpenedOn);
            var decision=h.Decision;
            var context = Context();
            Point(previous, context?.PreviousChange, T("Previous change", "Предыдущее изменение"));
            Point(following, context?.NextChange, T("Next change", "Следующее изменение"));
            ruling.Visible=decision!=null;
            active.Visible=decision?.Implemented!=null;
            predecessor.Visible=decision!=null && decision.PolicyId!=decision.Predecessor;
            if(decision==null)
            {
                if (scope.HasMeta("record")) scope.RemoveMeta("record");
                scope.SetMeta("effective", false);
                scope.Text=(_world.CurrentDate<policy.TransferOn
                    ? T("Trial announced","Объявлен пробный режим")
                    : AccessScopeLabel(_world.AccessOn(policy,_world.CurrentDate),policy))+"\n"+
                    T("Decision due ","Срок решения ")+MatchDate(h.DecisionOn);
                return;
            }
            var date=MatchDate(decision.EffectiveOn);
            scope.Text=AccessScopeLabel(decision.Before,policy)+"\n"+
                (active.Visible ? T("From ","С ") : T("Due ","Вступит с "))+date+"   /   "+AccessScopeLabel(decision.After,policy)+
                "\n"+AccessAsOf(policy,decision);
            ruling.Text=T("Adopted · ","Принято · ")+MatchDate(decision.AdoptedOn);
            active.Text=T("Implementation record · ","Запись о введении · ")+date;
            if(predecessor.Visible)
            {
                var old=hearings.FirstOrDefault(prior=>prior.Decision?.Record==decision.Predecessor)?.Decision;
                predecessor.Text=T("Original terms dated ","Основание прежних правил от ")+MatchDate(old?.EffectiveOn ?? policy.TransferOn);
            }
            scope.SetMeta("effective",active.Visible);
            scope.SetMeta("record",decision.Record.Value.ToString("N"));
        }
        choose.Select(0);
        choose.ItemSelected+=_=>Show();
        Show();
    }
}
