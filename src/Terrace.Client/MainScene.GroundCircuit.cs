using System;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private void OpenGroundTicket(FixtureId id)
    {
        if(_readingKey=="travel-book") CloseReading();
        _personalFixture=id;
        RefreshPersonalCareer();
        if(_careerMode.FindChild("career-fixture-page",true,false) is not Control page) return;
        page.FocusMode=FocusModeEnum.All;
        Callable.From(()=>
        {
            if(IsInstanceValid(page) && page.IsVisibleInTree()) FocusIntakeTarget(page);
        }).CallDeferred();
    }

    private void GroundNotebook(Container holder,GroundCircuit circuit)
    {
        Rule(holder,Burgundy,2);
        var count=circuit.Firsts.Length;
        var title=BoldLabel(holder,BiographyText($"First visits on this goal   /   {count} of {circuit.Target}",
            $"Первые визиты по цели   /   {count} из {circuit.Target}"),19,Burgundy);
        title.Name="ground-goal-progress";
        title.SetMeta("count",count);
        if(count>0)
        {
            var line=Columns(holder);
            var first=new OptionButton {Name="ground-goal-list",FitToLongestItem=false,
                SizeFlagsHorizontal=SizeFlags.ExpandFill,TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis};
            line.AddChild(first);
            for(int i=0;i<count;i++)
            {
                var visit=circuit.Firsts[i];
                var row=$"{i+1}   /   {MatchDate(visit.Date)}   /   {visit.Ground}";
                first.AddItem(row);
                first.SetItemTooltip(i,row+" · "+AtlasCityLabel(visit.City));
            }
            first.Select(count-1);
            RoomLink(line,BiographyText("Show stamp","К штампу"),
                ()=>_showStoryStamp?.Invoke(circuit.Firsts[first.Selected].FixtureId)).Name="ground-goal-stamp";
        }
        if(circuit.Next is not {} choice)
        {
            OverviewLabel(holder,BiographyText("No new ground with a ticket you can book today. Reservations count only after entry.",
                "Сегодня нет доступного билета на новый стадион. Бронь засчитается только после входа."),17,MutedInk);
            return;
        }
        var offer=choice.Ticket;
        var amount=Money(offer.Cost+offer.LocalFare);
        OverviewLabel(holder,$"{MatchDate(choice.Match.Date)}   /   {AtlasCityLabel(choice.City)}   /   {choice.Ground}",
            17,Ink).Name="ground-goal-next";
        var go=RoomLink(holder,BiographyText($"Check ticket · {amount} · {offer.Hours} h",
            $"Проверить билет · {amount} · {offer.Hours} ч"),()=>OpenGroundTicket(choice.Match.Id));
        go.Name="ground-goal-ticket";
        go.SetMeta("fixture",choice.Match.Id.Value.ToString());
    }
}
