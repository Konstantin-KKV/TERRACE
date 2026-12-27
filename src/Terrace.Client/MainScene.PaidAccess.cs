using Godot;
using Terrace.Core;

public partial class MainScene
{
    private void BuildPaidAccessNotice(VBoxContainer sheet,OrganizationId owner)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var changes=_simulator.PaidAccessChanges(owner);
        if(changes.Count==0) return;
        Rule(sheet,Ink,1);
        BoldLabel(sheet,T("PAID MATCHES · ENTRY CHANGED","ОПЛАЧЕННЫЕ МАТЧИ · ИЗМЕНИЛСЯ ВХОД"),17,Burgundy)
            .Name="gate-changes";
        foreach(var change in changes)
        {
            var match=change.Match;
            var name=match.Id.Value.ToString("N");
            var date=MatchDate(match.Date);
            var paid=Money(change.Paid.Cost);
            var effective=MatchDate(change.Notice.Effective);
            var required=change.Notice.Required;
            var scope=required ? T("Fan ID required","Нужен Fan ID") : T("No Fan ID required","Fan ID больше не нужен");
            var link=SeasonLink(sheet,date+"   /   "+FixtureLabel(match),"gate-booking-"+name,()=>OpenMatchday(match.Id));
            link.AutowrapMode=TextServer.AutowrapMode.WordSmart;
            var text=scope+"   ·   "+T($"from {effective}. Paid {paid}.",$"с {effective}. Оплачено {paid}.");
            if(required && change.Missing>0)
                text+=T($" Without ID among those available: {change.Missing}.",$" Среди готовых поехать без Fan ID — {change.Missing}.");
            if(change.Return is {CanCancel:true} refund)
            {
                var quote=Money(refund.Refund);
                text+=T($" Cancel today for {quote}.",$" При отмене сегодня вернётся {quote}.");
                if(refund.Refund>0 && refund.HalfRefundUntil is {} until)
                    text+=T(" Half back through "," Половина суммы по ")+MatchDate(until)+".";
            }
            var line=OverviewLabel(sheet,text,17,Ink);
            line.Name="gate-change-"+name;
            line.SetMeta("missing",change.Missing);
            line.SetMeta("required",required);
            var notice=change.Notice;
            SeasonLink(sheet,T("Notice of ","Решение от ")+MatchDate(notice.Announced),"gate-source-"+name,
                ()=>OpenArchiveRecord(notice.Notice));
        }
    }
}
