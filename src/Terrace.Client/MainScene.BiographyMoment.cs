using System.Linq;
using Godot;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private void ShowBiographyMoment(VBoxContainer card,BiographyMoment moment)
    {
        ClearChildren(card);
        if (card.HasMeta("source")) card.RemoveMeta("source");
        if (moment==null) return;
        card.SetMeta("source",moment.Source.Value.ToString());
        string T(string en,string ru)=>BiographyText(en,ru);
        CareerKicker(card,T("PRIVATE   /   ","ЛИЧНОЕ   /   ")+LongDate(moment.Day)
            +T("   /   Age ","   /   Возраст · ")+moment.Age,Burgundy).Name="biography-date";
        Rule(card,RuleInk,1);
        var city=AtlasCityLabel(moment.Residence);
        var matches=_world.Cities.Values.Where(c=>c.Name==moment.Residence).Take(2).ToArray();
        if (matches.Length==1 && _world.Countries.TryGetValue(matches[0].CountryId,out var country))
            city+=", "+PassportCountry(country.Name);
        var home=OverviewLabel(card,city+"   /   "+_world.Clubs[moment.Club].Name,19,Ink);
        home.Name="biography-residence";
        home.SetMeta("address",moment.Residence);
        home.SetMeta("club",moment.Club.Value.ToString());
        var work=CareerUi($"job-{moment.Employment}");
        if (moment.Retired) work+="   /   "+T("Stepped back","Вне активной работы группы");
        OverviewLabel(card,work,17,Ink).Name="biography-job";
        if (moment.Nickname.Length>0)
            OverviewLabel(card,(moment.PublicName?T("Signature · ","Подпись · "):T("Private nickname · ","Личное прозвище · "))+moment.Nickname,
                17,Ink).Name="biography-alias";
        if (moment.Birthplace.Length>0)
            OverviewLabel(card,T("Born in · ","Место рождения · ")+moment.Birthplace,17,Ink).Name="biography-birth";
        if (moment.Portrait!=0)
            OverviewLabel(card,PortraitCaption(moment.Portrait),17,Ink).Name="biography-portrait";
        if (moment.Goal!=CareerAim.None)
            OverviewLabel(card,T("Goal · ","Цель · ")+AimTitle(moment.Goal),17,Burgundy).Name="biography-goal";
    }
}
