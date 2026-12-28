using System;
using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private string NorthernStatus(NorhavenRegister file,DateOnly date)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        if(file.Terms(_world,date) is not {} rules)
            return T("Norhaven · friendlies only. Two people on a Northport club exchange before the first league closes shorten the cup wait from 28 to 7 days after admission.",
                "Норхейвен · только товарищеские матчи. Двое на обмене с клубом Нортпорта до конца первого сезона сократят ожидание кубка после вступления с 28 до 7 дней.");
        var member=MatchDate(rules.Member);
        var cup=MatchDate(rules.Eligible);
        string membership=date<rules.Member ? T("Membership from ","Вступление с ") : T("Member since ","Членство с ");
        string eligibility=date<rules.Eligible ? T("Friendlies only · cup from ","Только товарищеские · кубок с ") :
            T("Eligible for the cup since ","Допуск к кубку с ");
        return T("Norhaven","Норхейвен")+"   /   "+membership+member+"   ·   "+eligibility+cup;
    }

    private string NorthportRecord(NorhavenRegister file,VisibleHistoryEntry entry)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        string action=Enum.GetValues<PortNotice>().Single(x=>NorhavenRegister.Id(x)==entry.Id) switch
        {
            PortNotice.Municipal=>T("Local administration transferred to the borough.","Управление перешло к муниципалитету."),
            PortNotice.Gazette=>T("The national register now recognises the borough.","Национальный реестр признал муниципалитет."),
            PortNotice.Member=>T("The football association approved membership.","Футбольная ассоциация одобрила вступление."),
            PortNotice.Admitted=>T("The national side may now enter the Three Nations Cup.","Сборная допущена к Кубку трёх сборных."),
            _=>T("Application to the football association filed.","Заявка на вступление в футбольную ассоциацию подана.")
        };
        return action+"\n"+T("Local administration · ","Управление · ")+file.Administration(entry.Date,_russian)+
            "\n"+T("National register · ","В реестре страны · ")+file.Recognised(entry.Date,_russian)+"\n"+
            NorthernStatus(file,entry.Date);
    }

    private void ShowNorthportRegister(NorhavenRegister file)
    {
        string T(string en,string ru)=>BiographyText(en,ru);
        var day=_world.CurrentDate;
        _atlasRegistration.Text=T("Administration · ","Управление · ")+file.Administration(day,_russian)+
            "\n"+T("National register · ","В реестре страны · ")+file.Recognised(day,_russian);
        _atlasRegistration.Show();
        OverviewLabel(_atlasFacts,NorthernStatus(file,day),17,MutedInk).Name="northport-clearance";
        var desk=new HFlowContainer();
        _atlasFacts.AddChild(desk);
        foreach(var notice in file.Papers(_world,day).OrderByDescending(h=>h.Date))
        {
            var name=Enum.GetValues<PortNotice>().Single(x=>NorhavenRegister.Id(x)==notice.Id);
            var title=name switch
            {
                PortNotice.Municipal=>T("Council","Управление"),
                PortNotice.Gazette=>T("Gazette","Реестр"),
                PortNotice.Member=>T("Association","Ассоциация"),
                PortNotice.Admitted=>T("Cup","Кубок"),
                _=>T("Application","Заявка")
            };
            RoomLink(desk,title+" · "+MatchDate(notice.Date),()=>OpenArchiveRecord(notice.Id),false)
                .Name="northport-paper-"+(int)name;
        }
        if(file.Terms(_world,day)?.Evidence is {} proof)
            RoomLink(desk,T("Exchange report","Отчёт об обмене"),()=>OpenArchiveRecord(proof)).Name="northport-exchange";
    }
}
