using System;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private VBoxContainer _matchGrants = null!;

    private void RefreshMatchGrants(Organization group)
    {
        ClearChildren(_matchGrants);
        _matchGrants.Visible=MatchGrant.LocalProjects(_world,group);
        if (!_matchGrants.Visible) return;
        var grants=_simulator.MatchGrants(group.Id);
        var last=_world.History.LastOrDefault(h=>h.Type==MatchGrant.Evidence && h.RestrictedTo?.Contains(group.Id)==true);
        OverviewLabel(_matchGrants,BiographyText(
            "After the match, claim once within 28 days. Travel gifts cover attended away trips and banner gifts cover home materials.",
            "В течение 28 дней с матча можно возместить один расход по каждой квитанции. Нужна явка. Сбор на выезд покрывает дорогу, на баннер — домашнее оформление."),
            17,Ink).Name="match-grant-terms";
        foreach (var claim in grants)
        {
            var booking=_world.MatchdayPlans.First(b=>b.Id==claim.Plan);
            var match=_world.Fixtures.First(f=>f.Id==booking.FixtureId);
            var party=booking.Outcome!.Attendance;
            var until=MatchDate(match.Date.AddDays(MatchGrant.Days-1));
            var amount=Money(claim.Amount);
            var cost=Money(claim.Invoice);
            var balance=Money(claim.Available-claim.Amount);
            var row=new HFlowContainer();
            _matchGrants.AddChild(row);
            RoomLink(row,$"{MatchDate(match.Date)}   {FixtureLabel(match)}",()=>OpenMatchday(match.Id));
            var button=AddButton(row,BiographyText(
                $"Reimburse {amount} of {cost} · {LedgerPurpose(claim.Purpose)}",
                $"Возместить {amount} из {cost} · {LedgerPurpose(claim.Purpose)}"),()=>RunBudgetAction(()=>
                {
                    _simulator.SettleMatchGrant(claim);
                    return BiographyText($"Reimbursed {amount}. The fund retains {balance}.",$"В кассу возвращено {amount}. В фонде осталось {balance}.");
                }));
            button.Name="match-grant-"+(claim.Away?"away":"home")+"-"+match.Date.ToString("yyyyMMdd");
            OverviewLabel(_matchGrants,BiographyText($"Attended {party} · claim by {until} · fund after {balance}",
                $"Пришли {party} · до {until} включительно · в фонде останется {balance}"),17,Burgundy).Name="match-grant-line-"+match.Date.ToString("yyyyMMdd");
        }
        if (last!=null)
            RoomLink(_matchGrants,BiographyText($"Reimbursement receipt · {MatchDate(last.Date)}",
                $"Квитанция о возмещении · {MatchDate(last.Date)}"),()=>OpenArchiveRecord(last.Id)).Name="match-grant-receipt";
        if (grants.Count==0 && _world.Fixtures.Where(f=>f.Result==null && f.Date>_world.CurrentDate &&
            (f.HomeClubId==group.ClubId || f.AwayClubId==group.ClubId) && f.Kind!=FootballFixtureKind.NationalFriendly)
            .MinBy(f=>f.Date) is { } next)
            RoomLink(_matchGrants,BiographyText("Next match","Следующий матч")+" · "+FixtureLabel(next),()=>OpenMatchday(next.Id))
                .Name="match-grant-next";
    }

    private string GrantSummary(RestrictedFund fund,FundMovement move)
    {
        var booking=_world.MatchdayPlans.First(p=>MatchGrant.Prefix+p.Id.Value.ToString("N")==move.ExpenseId);
        var match=_world.Fixtures.First(f=>f.Id==booking.FixtureId);
        var after=fund.Movements.TakeWhile(m=>m.HistoryId!=move.HistoryId)
            .Sum(m=>m.Kind==FundMovementKind.Credit?m.Amount:-m.Amount)-move.Amount;
        return $"{FixtureLabel(match)}   /   {MatchDate(match.Date)}\n"+LedgerPurpose(fund.PurposeId)+"   /   "+
            BiographyText($"Attended {booking.Outcome!.Attendance}\nPaid {Money(booking.Cost)} · reimbursed {Money(move.Amount)} · from cash {Money(booking.Cost-move.Amount)}\nRestricted balance after the claim {Money(after)}",
                $"Пришли {booking.Outcome!.Attendance}\nОплачено {Money(booking.Cost)} · возмещено {Money(move.Amount)} · из кассы {Money(booking.Cost-move.Amount)}\nВ фонде после выплаты {Money(after)}");
    }
}
