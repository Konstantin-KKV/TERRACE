using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    private string FirstStandReceipt(OpeningPartner pair)=>
        BiographyText($"First shift with {CharacterName(pair.Peer)} · 3 h · health −{pair.Cost}",
            $"Первая смена вместе с {CharacterName(pair.Peer)} · 3 ч · здоровье −{pair.Cost}");

    private CharacterId? BuildFirstStandShift(VBoxContainer desk,PersonalCareer career,Organization group)
    {
        if(career.StartAs is not {} start || !start.IsStandOpening() || start.Group!=group.Id) return null;
        if(career.Commitments.LastOrDefault(a=>a.OpeningPair!=null && a.On==_world.CurrentDate)?.OpeningPair is {} done)
        {
            BoldLabel(desk,FirstStandReceipt(done),20,Burgundy).Name="first-stand-done";
            return null;
        }
        if(_simulator.FirstStandShift(group.Id) is not {} offer) return null;
        var name=CharacterName(offer.Peer);
        var until=MatchDate(career.StartedOn.AddDays(OpeningPartner.Days-1));
        BoldLabel(desk,StartTitle(start.Route)+"   /   "+BiographyText($"First shift by {until}",$"Первая смена до {until}"),
            20,Burgundy).Name="first-stand-title";
        if(offer.Partner is {} partner)
            CareerActionRow(ActionGrid(desk),"first-stand-shift",BiographyText($"Work with {name} · 3 h",$"Смена с {name} · 3 ч"),
                null,()=>OwnRecordText(_simulator.WorkFirstShift(offer),career.CharacterId),
                BiographyText($"Health −{partner.Cost} together, −{offer.SoloCost} alone. The stand decision stays in force.",
                    $"Здоровье −{partner.Cost} вдвоём, −{offer.SoloCost} в одиночку. Решение группы остаётся в силе."));
        else if(offer.Conversation is {} chat)
        {
            if(StandCompact.Charters.TryGetValue(group.Id,out var charter) &&
                StandOrigins.For(group.Id).FirstOrDefault(a=>charter.Founder(a.Index)==offer.Peer) is {} note)
                OverviewLabel(desk,name+"   /   "+BiographyText(note.En,note.Ru),18,Ink);
            AddCareerChoice(ActionGrid(desk),"first-stand-meet",BiographyText($"Talk with {name} · 2 h",$"Разговор с {name} · 2 ч"),
                chat,group.Id,BiographyText($"Meet today. On another free day, a shared shift can cost {offer.SoloCost/2} health instead of {offer.SoloCost}.",
                    $"После разговора найдите общий свободный день. На совместной смене потеряете {offer.SoloCost/2} здоровья вместо {offer.SoloCost}."));
        }
        else OverviewLabel(desk,BiographyText($"No joint shift with {name} today. Wait for a free day or take the shift alone.",
            $"Сегодня совместная смена с {name} недоступна. Дождитесь свободного дня или возьмите смену самостоятельно."),18,Ink);
        Rule(desk,RuleInk,1);
        return offer.Conversation?.Counterpart;
    }
}
