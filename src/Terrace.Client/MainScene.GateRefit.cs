using System;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private VBoxContainer _gateProofs;

    private string GateWorkText(GroundTransfer site,GateRefit gate,bool open)
    {
        if(!open)
            return "North Bank Ground   /   "+EndName(site.First)+"\n"+
                BiographyText("Work started","Начало работ")+" · "+LongDate(gate.Started)+"   /   "+Money(GateRefit.Price(gate.Contract))+"\n"+
                BiographyText("Scheduled opening","Открытие по плану")+" · "+LongDate(gate.Due());
        return BiographyText("North Bank Ground · gate reopened. First and last displays in the same sector.",
            "North Bank Ground · ворота открыты. Первый и прощальный показы в одном секторе.")+"\n"+
            EndName(site.First)+"   /   "+BiographyText("Returning witness","Участник обоих матчей")+" · "+CharacterName(site.First.Witness);
    }

    private void GateDesk(VBoxContainer parent,GroundTransfer site)
    {
        if(site.Settlement?.Review.Decision!=HeritageDecision.Protected) return;
        Rule(parent,RuleInk,1);
        if(site.Refit is { } works)
        {
            var opened=works.Reopened!=null;
            OverviewLabel(parent,opened ? BiographyText("Original gate reopened · anniversary printing now costs 4.",
                "Старые ворота снова открыты. Печать к годовщине теперь стоит 4.") :
                BiographyText("Closed for repairs until ","Ремонт ворот до ")+LongDate(works.Due()),18,Burgundy).Name="gate-state";
            RoomLink(parent,BiographyText("Work order","Заказ на ремонт")+"   /   "+Money(GateRefit.Price(works.Contract)),
                ()=>OpenArchiveRecord(works.Order)).Name="gate-order";
            if(works.Reopened is { } sheet)
                RoomLink(parent,BiographyText("First and farewell prints","Первый и прощальный оттиски"),
                    ()=>OpenArchiveRecord(sheet)).Name="gate-album";
            return;
        }
        var owner=site.First.Group;
        if(!_simulator.IsPlayerControlled(owner)) return;
        OverviewLabel(parent,BiographyText("Restore the old gate. The trust will mount both designs and halve the annual print cost from 8 to 4.",
            "Отремонтировать ворота. Попечители выставят оба рисунка и снизят цену печати к годовщине с 8 до 4."),18,Ink);
        foreach(var kind in Enum.GetValues<GateContract>())
        {
            if(_simulator.ReviewGate(owner,kind) is not { } quote) continue;
            var caption=kind==GateContract.Regular?BiographyText("14 days","14 дней"):BiographyText("3 days","3 дня");
            var offer=RoomLink(parent,caption+"   /   "+MatchDate(quote.Due)+"   /   "+Money(quote.Cost),
                ()=>RunCultureAction(()=>
                {
                    _simulator.RestoreGate(quote);
                    return BiographyText("Gate work paid for.","Ремонт ворот оплачен.");
                }));
            offer.Name="gate-"+kind;
            SetAvailability(offer,quote.Cost>quote.Cash?BiographyText("Insufficient funds.","Недостаточно средств."):null);
        }
    }

    private void ShowGateProofs(VisibleHistoryEntry item)
    {
        ClearChildren(_gateProofs);
        _gateProofs.Visible=false;
        if(item==null || _world.OldEnd is not { Refit:{Reopened:{ } id} works } site ||
            site.First.Group!=GetSelectedOrganization().Id || id!=item.Id) return;
        _gateProofs.Visible=true;
        void Exhibit(EventId report,DateOnly date,FixtureId match,string key)
        {
            var (_,edition)=GateRefit.Source(_world,report);
            RoomLink(_gateProofs,LongDate(date)+"   /   "+BiographyText("Matchday","День матча"),
                ()=>OpenMatchday(match)).Name=key+"-match";
            DesignImprint(_gateProofs,edition.HistoryId,date.Year,key,key+"-year");
        }
        Exhibit(site.First.Report,site.First.On,site.First.Fixture,"gate-original");
        Exhibit(site.Settlement!.Review.Art!.Value,site.LastMatch,site.Farewell,"gate-final");
        RoomLink(_gateProofs,BiographyText("Work order","Заказ на ремонт"),()=>OpenArchiveRecord(works.Order)).Name="gate-invoice";
    }
}
