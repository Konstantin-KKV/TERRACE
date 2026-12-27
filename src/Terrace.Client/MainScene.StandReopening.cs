using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private void BuildStandReturn(VBoxContainer sheet, OrganizationId owner)
    {
        if (_simulator.StandReturnAfterVote(owner) is not {} desk) return;
        string T(string en,string ru)=>BiographyText(en,ru);
        Rule(sheet, Ink, 1);
        BoldLabel(sheet, T("BACK TO THE HOME END","ВОЗВРАЩЕНИЕ НА СЕКТОР"), 17, Burgundy);
        var note = OverviewLabel(sheet, T(
            $"After repeated boycotts · ready to return {desk.Returning} · still away {desk.Waiting}",
            $"После серии бойкотов · готовы вернуться {desk.Returning} · пока не ходят {desk.Waiting}"), 18, Ink);
        note.Name="stand-reopening";
        note.SetMeta("waiting",desk.Waiting);
        note.SetMeta("ready",desk.Returning);
        SeasonLink(sheet,T("Last protest · ","Последний бойкот · ")+MatchDate(desk.LastProtest),
            "stand-protest",()=>OpenArchiveRecord(desk.Protest));
        SeasonLink(sheet,T("Entry relaxed from ","Вход без Fan ID с ")+MatchDate(desk.Since),
            "stand-reform",()=>OpenArchiveRecord(desk.Rule));
        if (desk.Waiting == 0) return;
        OverviewLabel(sheet,T(
            "Meet at a story evening with someone who kept going to games or a new supporter. One shared night can renew an old link. A new one takes two. Attendance is voluntary.",
            "На вечере историй можно встретиться с теми, кто продолжал ходить на матчи, или с новичками. Старым знакомым бывает достаточно одной встречи. Для новой связи нужны две. Участие добровольное."),17,Ink);
        if (desk.Planned is {} date)
            OverviewLabel(sheet,T("Evening booked · ","Вечер назначен · ")+MatchDate(date),17,Burgundy).Name="stand-date";
        else if (desk.Offer is {} draft)
        {
            var payment = draft.Funding.FundId == null ? T("group cash","касса") : T("community fund","целевой фонд");
            var day = MatchDate(draft.Preview.Date);
            var cost = Money(draft.Preview.Cost);
            var book = SeasonLink(sheet,T("Book evening · ","Назначить вечер · ")+day+"   /   "+cost+" · "+payment,
                "stand-book",()=>RunCultureAction(()=>
                {
                    _simulator.ArrangeReturnEvening(draft);
                    return T("Story evening booked · ","Вечер историй назначен · ")+day;
                }));
            book.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        }
        else if (desk.MissingContact)
            OverviewLabel(sheet,T("Nobody on the current guest list can reconnect the group. Invite someone who kept attending or a recent arrival first.",
                "В нынешнем составе встретиться пока не с кем. Сначала пригласите того, кто ходил на матчи, или новичка из последнего набора."),17,Burgundy).Name="stand-no-contact";
        else OverviewLabel(sheet, T("No evening available. Check the calendar, attendance and funds.",
            "Сейчас назначить вечер нельзя. Проверьте календарь, состав участников и средства."),17,Burgundy);
    }

    private string ProtestRecord(EventId record)
    {
        foreach (var policy in _world.ClubTransitions)
        foreach (var vote in policy.Boycotts)
        {
            if (vote.RecordId != record && vote.Result?.RecordId != record) continue;
            var day = _world.Fixtures.Single(f=>f.Id==vote.FixtureId);
            var heading = _world.Organizations[vote.OrganizationId].Name+"   /   "+MatchDate(day.Date)+"\n";
            if (vote.RecordId == record)
                return heading + (vote.Approved ? BiographyText("Boycott approved","Бойкот одобрен")
                    : BiographyText("Boycott declined","Бойкот отклонён")) + $" · {vote.Consent}/{vote.Required}";
            var result = vote.Result!;
            if (_world.StadiumIdentificationOn(day) == null)
                return heading + BiographyText("Called off before kick-off. Fan ID no longer required.",
                    "Бойкот снят до начала матча. Требование Fan ID уже не действовало.");
            var tally = BiographyText($"Stayed away · {result.Participation.Count} · influence {result.Influence}",
                $"Пропустили матч · {result.Participation.Count} · влияние {result.Influence}");
            var reply = result.AccessSimplified ? BiographyText("Club suspended the trial","Клуб приостановил проверку")
                : WorldState.AdoptedAccessOn(policy,day.Date)!=null
                    ? BiographyText("The association retained authority","Решение осталось за ассоциацией")
                    : BiographyText("The club kept the trial","Клуб продолжил проверку");
            return heading + AccessScopeLabel(_world.AccessOn(policy,day.Date),policy) + "\n" + tally + "\n" + reply +
                BiographyText(" · standing "," · отношения с клубом ") + result.ClubStandingChange.ToString("+0;-0;0");
        }
        return string.Empty;
    }
}
